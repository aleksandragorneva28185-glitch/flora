using Flora.Core.Domain;
using Flora.Core.Engines;
using Microsoft.EntityFrameworkCore;

namespace Flora.Core.Data;

/// <summary>
/// Букеты: читаются с составом (и цветком строки) и упаковкой.
/// Состав обновляется заменой строк: букет редактируется целиком.
/// </summary>
public sealed class EfBouquetRepository : IBouquetRepository
{
    private readonly IDbContextFactory<FloraDbContext> _factory;

    public EfBouquetRepository(IDbContextFactory<FloraDbContext> factory) => _factory = factory;

    public IReadOnlyList<Bouquet> ListAll()
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Bouquets
            .Include(b => b.Items).ThenInclude(i => i.Flower)
            .Include(b => b.Packaging)
            .OrderBy(b => b.Name)
            .ToList();
    }

    public Bouquet? GetById(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Bouquets
            .Include(b => b.Items).ThenInclude(i => i.Flower)
            .Include(b => b.Packaging)
            .SingleOrDefault(b => b.Id == id);
    }

    public long Add(Bouquet bouquet)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.Bouquets.Add(bouquet);
        db.SaveChanges();
        return bouquet.Id;
    }

    public void Update(Bouquet bouquet)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        Bouquet existing = db.Bouquets
            .Include(b => b.Items)
            .SingleOrDefault(b => b.Id == bouquet.Id)
            ?? throw new InvalidOperationException($"Букет не найден: {bouquet.Id}.");

        existing.Name = bouquet.Name;
        existing.Kind = bouquet.Kind;
        existing.PackagingId = bouquet.PackagingId;
        existing.PriceKopecks = bouquet.PriceKopecks;
        existing.Note = bouquet.Note;

        // Состав заменяется целиком: старые строки удаляются,
        // новые добавляются в той же транзакции SaveChanges.
        db.BouquetItems.RemoveRange(existing.Items);
        existing.Items.Clear();
        foreach (BouquetItem item in bouquet.Items)
        {
            existing.Items.Add(new BouquetItem
            {
                BouquetId = existing.Id,
                FlowerId = item.FlowerId,
                Quantity = item.Quantity,
            });
        }

        db.SaveChanges();
    }

    public DeleteResult Delete(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        Bouquet? bouquet = db.Bouquets.SingleOrDefault(b => b.Id == id);
        if (bouquet is null)
        {
            return DeleteResult.NotFound();
        }

        if (db.Orders.Any(o => o.BouquetId == id))
        {
            return DeleteResult.InUse("букет используется в заказах");
        }

        db.Bouquets.Remove(bouquet);
        db.SaveChanges();
        return DeleteResult.Ok();
    }
}

/// <summary>Заказы: читаются с клиентом и букетом.</summary>
public sealed class EfOrderRepository : IOrderRepository
{
    private readonly IDbContextFactory<FloraDbContext> _factory;

    public EfOrderRepository(IDbContextFactory<FloraDbContext> factory) => _factory = factory;

    public IReadOnlyList<Order> ListAll()
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Orders
            .Include(o => o.Client)
            .Include(o => o.Bouquet)
            .OrderBy(o => o.ReadyOn)
            .ThenBy(o => o.Id)
            .ToList();
    }

    public Order? GetById(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Orders
            .Include(o => o.Client)
            .Include(o => o.Bouquet)
            .SingleOrDefault(o => o.Id == id);
    }

    public long Add(Order order)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.Orders.Add(order);
        db.SaveChanges();
        return order.Id;
    }

    public void Update(Order order)
    {
        // Скалярные поля переносятся в загруженную запись, а не через
        // db.Orders.Update(order): Update пометил бы как изменённый весь
        // граф — и навигации Client/Bouquet перезаписали бы чужие
        // изменения (например, переименованного клиента).
        using FloraDbContext db = _factory.CreateDbContext();
        Order existing = db.Orders.SingleOrDefault(o => o.Id == order.Id)
            ?? throw new InvalidOperationException($"Заказ не найден: {order.Id}.");

        existing.ClientId = order.ClientId;
        existing.BouquetId = order.BouquetId;
        existing.CreatedOn = order.CreatedOn;
        existing.ReadyOn = order.ReadyOn;
        existing.Status = order.Status;
        existing.DeliveryNeeded = order.DeliveryNeeded;
        existing.Address = order.Address;
        existing.DeliveryDate = order.DeliveryDate;
        existing.DeliveryCostKopecks = order.DeliveryCostKopecks;
        existing.TotalKopecks = order.TotalKopecks;
        existing.Note = order.Note;

        db.SaveChanges();
    }

    public void ChangeStatus(long orderId, OrderStatus newStatus, DateOnly today)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        Order order = db.Orders.SingleOrDefault(o => o.Id == orderId)
            ?? throw new InvalidOperationException($"Заказ не найден: {orderId}.");

        if (!OrderEngine.CanTransition(order.Status, newStatus))
        {
            throw new InvalidOperationException(
                $"Переход статуса невозможен: {Describe(order.Status)} → {Describe(newStatus)}.");
        }

        if (newStatus == OrderStatus.Ready)
        {
            WriteOffComposition(db, order, today);
        }
        else if (newStatus == OrderStatus.Cancelled && order.Status == OrderStatus.Ready)
        {
            ReturnComposition(db, order);
        }

        order.Status = newStatus;

        // Один SaveChanges — одна транзакция: статус, остатки и расход
        // сохраняются вместе или не меняется ничего.
        db.SaveChanges();
    }

    private static void WriteOffComposition(FloraDbContext db, Order order, DateOnly today)
    {
        Dictionary<long, int> needs = db.BouquetItems
            .Where(i => i.BouquetId == order.BouquetId)
            .ToList()
            .GroupBy(i => i.FlowerId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

        var uses = new List<OrderStockUse>();
        foreach ((long flowerId, int need) in needs)
        {
            int left = need;
            List<FlowerBatch> batches = db.FlowerBatches
                .Where(b => b.FlowerId == flowerId && b.Remaining > 0 && b.ExpiresOn >= today)
                .OrderBy(b => b.ExpiresOn)
                .ThenBy(b => b.Id)
                .ToList();

            foreach (FlowerBatch batch in batches)
            {
                if (left == 0)
                {
                    break;
                }

                int take = Math.Min(left, batch.Remaining);
                batch.Remaining -= take;
                left -= take;
                uses.Add(new OrderStockUse
                {
                    OrderId = order.Id,
                    BatchId = batch.Id,
                    Quantity = take,
                });
            }

            if (left > 0)
            {
                string? flowerName = db.Flowers
                    .Where(f => f.Id == flowerId)
                    .Select(f => f.Name)
                    .FirstOrDefault();
                throw new InvalidOperationException(
                    $"Не хватает остатка цветка «{flowerName ?? flowerId.ToString()}»: "
                    + $"нужно {need}, доступно {need - left}.");
            }
        }

        db.OrderStockUses.AddRange(uses);
    }

    private static void ReturnComposition(FloraDbContext db, Order order)
    {
        List<OrderStockUse> uses = db.OrderStockUses
            .Where(u => u.OrderId == order.Id)
            .ToList();
        foreach (OrderStockUse use in uses)
        {
            FlowerBatch batch = db.FlowerBatches.Single(b => b.Id == use.BatchId);
            batch.Remaining += use.Quantity;
        }

        db.OrderStockUses.RemoveRange(uses);
    }

    private static string Describe(OrderStatus status) => status switch
    {
        OrderStatus.New => "новый",
        OrderStatus.InProgress => "в сборке",
        OrderStatus.Ready => "готов",
        OrderStatus.Delivered => "доставлен",
        OrderStatus.Cancelled => "отменён",
        _ => status.ToString(),
    };
}

/// <summary>Настройки: чтение и запись ключа.</summary>
public sealed class EfSettingsRepository : ISettingsRepository
{
    private readonly IDbContextFactory<FloraDbContext> _factory;

    public EfSettingsRepository(IDbContextFactory<FloraDbContext> factory) => _factory = factory;

    public string? Get(string key)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Settings.SingleOrDefault(s => s.Key == key)?.Value;
    }

    public void Set(string key, string value)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        Setting? setting = db.Settings.SingleOrDefault(s => s.Key == key);
        if (setting is null)
        {
            db.Settings.Add(new Setting { Key = key, Value = value });
        }
        else
        {
            setting.Value = value;
        }

        db.SaveChanges();
    }
}
