using Flora.Core.Domain;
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
        existing.Note = order.Note;

        db.SaveChanges();
    }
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
