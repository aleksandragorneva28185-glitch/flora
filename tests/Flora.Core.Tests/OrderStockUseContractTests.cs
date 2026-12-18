using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт шага 8 на реальной SQLite: таблица order_stock_uses,
/// все ветки ChangeStatus (статусы, списание, возврат, отказы),
/// запрет удаления использованной партии и каскад по заказу.
/// </summary>
public class OrderStockUseContractTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IOrderRepository Orders => new EfOrderRepository(_fixture.Factory);

    private IFlowerBatchRepository Batches => new EfFlowerBatchRepository(_fixture.Factory);

    private sealed record SeedData(
        long OrderId,
        long ClientId,
        long BouquetId,
        long RoseBatchA,
        long RoseBatchB,
        long ChrysBatchC,
        long ExpiredRoseBatchD);

    private SeedData Seed(int roseQty = 7, int chrysQty = 3, string suffix = "")
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        var rose = new Flower
        {
            Name = "Роза" + suffix, PriceKopecks = 150_00, ShelfLifeDays = 7,
        };
        var chrys = new Flower
        {
            Name = "Хризантема" + suffix, PriceKopecks = 80_00, ShelfLifeDays = 5,
        };
        var supplier = new Supplier { Name = "Теплица № 1" + suffix };
        var client = new Client { Name = "Иванова Анна" + suffix };
        db.AddRange(rose, chrys, supplier, client);
        db.SaveChanges();

        var bouquet = new Bouquet
        {
            Name = "Сборка" + suffix,
            Kind = BouquetKind.Custom,
            Items =
            {
                new BouquetItem { FlowerId = rose.Id, Quantity = roseQty },
                new BouquetItem { FlowerId = chrys.Id, Quantity = chrysQty },
            },
        };
        db.Bouquets.Add(bouquet);
        db.SaveChanges();

        FlowerBatch a = NewBatch(rose.Id, supplier.Id, 5, new DateOnly(2026, 12, 19));
        FlowerBatch b = NewBatch(rose.Id, supplier.Id, 10, new DateOnly(2026, 12, 25));
        FlowerBatch c = NewBatch(chrys.Id, supplier.Id, 10, new DateOnly(2026, 12, 25));
        FlowerBatch d = NewBatch(rose.Id, supplier.Id, 3, new DateOnly(2026, 12, 17));
        db.FlowerBatches.AddRange(a, b, c, d);
        db.SaveChanges();

        var order = new Order
        {
            ClientId = client.Id,
            BouquetId = bouquet.Id,
            CreatedOn = Today,
            ReadyOn = new DateOnly(2026, 12, 20),
            Status = OrderStatus.New,
        };
        db.Orders.Add(order);
        db.SaveChanges();

        return new SeedData(order.Id, client.Id, bouquet.Id, a.Id, b.Id, c.Id, d.Id);
    }

    private static FlowerBatch NewBatch(
        long flowerId, long supplierId, int quantity, DateOnly expiresOn) => new()
    {
        FlowerId = flowerId,
        SupplierId = supplierId,
        Quantity = quantity,
        Remaining = quantity,
        ArrivedOn = expiresOn.AddDays(-6),
        ExpiresOn = expiresOn,
        PurchasePriceKopecks = 70_00,
    };

    private int Remaining(long batchId)
    {
        using FloraDbContext db = NewDb();
        return db.FlowerBatches.Single(b => b.Id == batchId).Remaining;
    }

    private OrderStatus Status(long orderId)
    {
        using FloraDbContext db = NewDb();
        return db.Orders.Single(o => o.Id == orderId).Status;
    }

    private List<OrderStockUse> Uses(long orderId)
    {
        using FloraDbContext db = NewDb();
        return db.OrderStockUses
            .Where(u => u.OrderId == orderId)
            .OrderBy(u => u.Id)
            .ToList();
    }

    private FloraDbContext NewDb() => _fixture.Factory.CreateDbContext();

    [Fact]
    public void Database_HasOrderStockUsesTable_WithColumnsCheckForeignKeysAndIndexes()
    {
        using FloraDbContext db = NewDb();

        List<string[]> columns = QueryRows(db, "PRAGMA table_info(order_stock_uses)");
        Assert.Equal(
            new[] { "id", "order_id", "batch_id", "quantity" },
            columns.Select(c => c[1]).ToArray());
        Assert.All(columns, c => Assert.Equal("1", c[3]));
        Assert.Equal("1", columns.Single(c => c[1] == "id")[5]);

        List<string[]> foreignKeys = QueryRows(db, "PRAGMA foreign_key_list(order_stock_uses)");
        Assert.Equal(2, foreignKeys.Count);
        Assert.Contains(foreignKeys, fk =>
            fk[2] == "orders" && fk[3] == "order_id" && fk[4] == "id" && fk[6] == "CASCADE");
        Assert.Contains(foreignKeys, fk =>
            fk[2] == "flower_batches" && fk[3] == "batch_id" && fk[4] == "id" && fk[6] == "RESTRICT");

        string sql = Assert.Single(QueryRows(
            db,
            "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'order_stock_uses'"))[0];
        Assert.Contains("ck_order_stock_uses_quantity_positive", sql);
        Assert.Contains("quantity > 0", sql);

        List<string> indexes = QueryRows(
                db,
                "SELECT name FROM sqlite_master WHERE type = 'index' AND tbl_name = 'order_stock_uses'")
            .Select(r => r[0])
            .ToList();
        Assert.Contains("IX_order_stock_uses_order_id", indexes);
        Assert.Contains("IX_order_stock_uses_batch_id", indexes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void OrderStockUse_NonPositiveQuantity_IsRejectedByCheckConstraint(int quantity)
    {
        SeedData data = Seed();
        using FloraDbContext db = NewDb();
        db.OrderStockUses.Add(new OrderStockUse
        {
            OrderId = data.OrderId,
            BatchId = data.RoseBatchA,
            Quantity = quantity,
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void ChangeStatus_NewToInProgress_ChangesOnlyStatus()
    {
        SeedData data = Seed();

        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);

        Assert.Equal(OrderStatus.InProgress, Status(data.OrderId));
        Assert.Equal(5, Remaining(data.RoseBatchA));
        Assert.Equal(10, Remaining(data.RoseBatchB));
        Assert.Equal(10, Remaining(data.ChrysBatchC));
        Assert.Empty(Uses(data.OrderId));
    }

    [Fact]
    public void ChangeStatus_NewToCancelled_DoesNotTouchStock()
    {
        SeedData data = Seed();

        Orders.ChangeStatus(data.OrderId, OrderStatus.Cancelled, Today);

        Assert.Equal(OrderStatus.Cancelled, Status(data.OrderId));
        Assert.Equal(5, Remaining(data.RoseBatchA));
        Assert.Equal(10, Remaining(data.RoseBatchB));
        Assert.Empty(Uses(data.OrderId));
    }

    [Fact]
    public void ChangeStatus_InProgressToCancelled_DoesNotTouchStock()
    {
        SeedData data = Seed();
        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);

        Orders.ChangeStatus(data.OrderId, OrderStatus.Cancelled, Today);

        Assert.Equal(OrderStatus.Cancelled, Status(data.OrderId));
        Assert.Equal(5, Remaining(data.RoseBatchA));
        Assert.Equal(10, Remaining(data.RoseBatchB));
        Assert.Empty(Uses(data.OrderId));
    }

    [Fact]
    public void ChangeStatus_InProgressToReady_SpendsFromEarliestNonExpiredBatches()
    {
        SeedData data = Seed(); // роза 7: A 5 + B 2; хризантема 3: C 3; завядшая D не трогается
        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);

        Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today);

        Assert.Equal(OrderStatus.Ready, Status(data.OrderId));
        Assert.Equal(0, Remaining(data.RoseBatchA));
        Assert.Equal(8, Remaining(data.RoseBatchB));
        Assert.Equal(7, Remaining(data.ChrysBatchC));
        Assert.Equal(3, Remaining(data.ExpiredRoseBatchD));

        List<OrderStockUse> uses = Uses(data.OrderId);
        Assert.Equal(3, uses.Count);
        Assert.Contains(uses, u => u.BatchId == data.RoseBatchA && u.Quantity == 5);
        Assert.Contains(uses, u => u.BatchId == data.RoseBatchB && u.Quantity == 2);
        Assert.Contains(uses, u => u.BatchId == data.ChrysBatchC && u.Quantity == 3);
        Assert.DoesNotContain(uses, u => u.BatchId == data.ExpiredRoseBatchD);
        Assert.All(uses, u => Assert.Equal(data.OrderId, u.OrderId));
    }

    [Fact]
    public void ChangeStatus_InProgressToReady_EqualExpiry_LowerBatchIdFirst()
    {
        long orderId;
        long firstBatchId;
        long secondBatchId;
        using (FloraDbContext db = NewDb())
        {
            var rose = new Flower
            {
                Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
            };
            var supplier = new Supplier { Name = "Теплица № 1" };
            var client = new Client { Name = "Иванова Анна" };
            db.AddRange(rose, supplier, client);
            db.SaveChanges();

            var bouquet = new Bouquet
            {
                Name = "Сборка",
                Kind = BouquetKind.Custom,
                Items = { new BouquetItem { FlowerId = rose.Id, Quantity = 3 } },
            };
            db.Bouquets.Add(bouquet);
            db.SaveChanges();

            FlowerBatch first = NewBatch(rose.Id, supplier.Id, 2, new DateOnly(2026, 12, 25));
            FlowerBatch second = NewBatch(rose.Id, supplier.Id, 5, new DateOnly(2026, 12, 25));
            db.FlowerBatches.AddRange(first, second);
            db.SaveChanges();
            firstBatchId = first.Id;
            secondBatchId = second.Id;

            var order = new Order
            {
                ClientId = client.Id,
                BouquetId = bouquet.Id,
                CreatedOn = Today,
                ReadyOn = new DateOnly(2026, 12, 20),
                Status = OrderStatus.New,
            };
            db.Orders.Add(order);
            db.SaveChanges();
            orderId = order.Id;
        }

        Orders.ChangeStatus(orderId, OrderStatus.InProgress, Today);
        Orders.ChangeStatus(orderId, OrderStatus.Ready, Today);

        Assert.Equal(0, Remaining(firstBatchId));
        Assert.Equal(4, Remaining(secondBatchId));
        List<OrderStockUse> uses = Uses(orderId);
        Assert.Equal(2, uses.Count);
        Assert.Contains(uses, u => u.BatchId == firstBatchId && u.Quantity == 2);
        Assert.Contains(uses, u => u.BatchId == secondBatchId && u.Quantity == 1);
    }

    [Fact]
    public void ChangeStatus_ToReady_NotEnoughStock_ThrowsWithFlowerNameAndChangesNothing()
    {
        SeedData data = Seed(roseQty: 20, chrysQty: 3); // живых роз 15
        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today));

        Assert.Contains("Роза", error.Message);
        Assert.Contains("20", error.Message);
        Assert.Contains("15", error.Message);
        Assert.Equal(OrderStatus.InProgress, Status(data.OrderId));
        Assert.Equal(5, Remaining(data.RoseBatchA));
        Assert.Equal(10, Remaining(data.RoseBatchB));
        Assert.Equal(10, Remaining(data.ChrysBatchC));
        Assert.Empty(Uses(data.OrderId));
    }

    [Fact]
    public void ChangeStatus_ToReady_OnlyExpiredBatches_ThrowsAndChangesNothing()
    {
        SeedData data = Seed(roseQty: 2, chrysQty: 3);
        using (FloraDbContext db = NewDb())
        {
            db.FlowerBatches.Single(b => b.Id == data.RoseBatchA).Remaining = 0;
            db.FlowerBatches.Single(b => b.Id == data.RoseBatchB).Remaining = 0;
            db.SaveChanges();
        }

        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today));

        Assert.Contains("Роза", error.Message);
        Assert.Equal(OrderStatus.InProgress, Status(data.OrderId));
        Assert.Equal(3, Remaining(data.ExpiredRoseBatchD));
        Assert.Empty(Uses(data.OrderId));
    }

    [Fact]
    public void ChangeStatus_CancelFromReady_ReturnsStockToSameBatchesAndRemovesUses()
    {
        SeedData data = Seed();
        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);
        Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today);
        Assert.Equal(0, Remaining(data.RoseBatchA));
        Assert.Equal(8, Remaining(data.RoseBatchB));

        Orders.ChangeStatus(data.OrderId, OrderStatus.Cancelled, Today);

        Assert.Equal(OrderStatus.Cancelled, Status(data.OrderId));
        Assert.Equal(5, Remaining(data.RoseBatchA));
        Assert.Equal(10, Remaining(data.RoseBatchB));
        Assert.Equal(10, Remaining(data.ChrysBatchC));
        Assert.Equal(3, Remaining(data.ExpiredRoseBatchD));
        Assert.Empty(Uses(data.OrderId));
    }

    [Fact]
    public void ChangeStatus_DeliveredAfterReady_KeepsSpendAndUses()
    {
        SeedData data = Seed();
        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);
        Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today);

        Orders.ChangeStatus(data.OrderId, OrderStatus.Delivered, Today);

        Assert.Equal(OrderStatus.Delivered, Status(data.OrderId));
        Assert.Equal(0, Remaining(data.RoseBatchA));
        Assert.Equal(8, Remaining(data.RoseBatchB));
        Assert.Equal(7, Remaining(data.ChrysBatchC));
        Assert.Equal(3, Uses(data.OrderId).Count);
    }

    [Fact]
    public void ChangeStatus_ForbiddenTransitions_ThrowAndChangeNothing()
    {
        SeedData data = Seed();

        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Delivered, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.New, Today));
        Assert.Equal(OrderStatus.New, Status(data.OrderId));
        Assert.Equal(5, Remaining(data.RoseBatchA));
        Assert.Empty(Uses(data.OrderId));

        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.New, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Delivered, Today));
        Assert.Equal(OrderStatus.InProgress, Status(data.OrderId));

        Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today);
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.New, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today));
        Assert.Equal(OrderStatus.Ready, Status(data.OrderId));

        Orders.ChangeStatus(data.OrderId, OrderStatus.Delivered, Today);
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.New, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Cancelled, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Delivered, Today));
        Assert.Equal(OrderStatus.Delivered, Status(data.OrderId));
        Assert.Equal(3, Uses(data.OrderId).Count);

        long secondOrderId;
        using (FloraDbContext db = NewDb())
        {
            var second = new Order
            {
                ClientId = data.ClientId,
                BouquetId = data.BouquetId,
                CreatedOn = Today,
                ReadyOn = new DateOnly(2026, 12, 20),
                Status = OrderStatus.New,
            };
            db.Orders.Add(second);
            db.SaveChanges();
            secondOrderId = second.Id;
        }

        Orders.ChangeStatus(secondOrderId, OrderStatus.Cancelled, Today);
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(secondOrderId, OrderStatus.New, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(secondOrderId, OrderStatus.InProgress, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(secondOrderId, OrderStatus.Ready, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(secondOrderId, OrderStatus.Delivered, Today));
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(secondOrderId, OrderStatus.Cancelled, Today));
        Assert.Equal(OrderStatus.Cancelled, Status(secondOrderId));
    }

    [Fact]
    public void ChangeStatus_UnknownOrder_ThrowsInvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(9999, OrderStatus.InProgress, Today));
    }

    [Fact]
    public void DeleteBatch_SpentInOrder_ReturnsInUseWithReason_AndUnusedBatchDeletes()
    {
        SeedData data = Seed();
        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);
        Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today);

        DeleteResult inUse = Batches.Delete(data.RoseBatchA);

        Assert.Equal(DeleteOutcome.InUse, inUse.Outcome);
        Assert.Equal("партия использована в заказах", inUse.Reason);
        Assert.NotNull(Batches.GetById(data.RoseBatchA));

        DeleteResult free = Batches.Delete(data.ExpiredRoseBatchD);

        Assert.Equal(DeleteOutcome.Deleted, free.Outcome);
        Assert.Null(Batches.GetById(data.ExpiredRoseBatchD));
    }

    [Fact]
    public void OrderStockUses_CascadeOnOrderDelete()
    {
        SeedData data = Seed();
        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);
        Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today);
        Assert.Equal(3, Uses(data.OrderId).Count);

        using (FloraDbContext db = NewDb())
        {
            Order order = db.Orders.Single(o => o.Id == data.OrderId);
            db.Orders.Remove(order);
            db.SaveChanges();
        }

        Assert.Empty(Uses(data.OrderId));
        Assert.Equal(0, Remaining(data.RoseBatchA));
        Assert.Equal(8, Remaining(data.RoseBatchB));
    }

    private static List<string[]> QueryRows(FloraDbContext db, string sql)
    {
        var rows = new List<string[]>();
        using var connection = db.Database.GetDbConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            string[] values = new string[reader.FieldCount];
            for (int i = 0; i < reader.FieldCount; i++)
            {
                values[i] = reader.IsDBNull(i)
                    ? string.Empty
                    : reader.GetValue(i)?.ToString() ?? string.Empty;
            }

            rows.Add(values);
        }

        return rows;
    }
}
