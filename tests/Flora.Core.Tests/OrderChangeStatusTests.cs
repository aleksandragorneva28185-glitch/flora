using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Смена статуса заказа на реальной SQLite: переходы цепочки,
/// списание состава при «готов» (сначала истекающие, не завядшие),
/// запись расхода по партиям, возврат при отмене, отказы без изменений.
/// </summary>
public class OrderChangeStatusTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IOrderRepository Orders => new EfOrderRepository(_fixture.Factory);

    private IFlowerBatchRepository Batches => new EfFlowerBatchRepository(_fixture.Factory);

    private sealed record SeedData(
        long OrderId,
        long RoseBatchA,
        long RoseBatchB,
        long ChrysBatchC,
        long ExpiredRoseBatchD);

    private SeedData Seed(int roseQty = 7, int chrysQty = 3, string suffix = "")
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        var rose = new Flower { Name = "Роза" + suffix, PriceKopecks = 150_00, ShelfLifeDays = 7 };
        var chrys = new Flower { Name = "Хризантема" + suffix, PriceKopecks = 80_00, ShelfLifeDays = 5 };
        var supplier = new Supplier { Name = "Теплица № 1" + suffix };
        var client = new Client { Name = "Иванова Анна" };
        db.AddRange(rose, chrys, supplier, client);
        db.SaveChanges();

        var bouquet = new Bouquet
        {
            Name = "Сборка",
            Kind = BouquetKind.Custom,
            Items =
            {
                new BouquetItem { FlowerId = rose.Id, Quantity = roseQty },
                new BouquetItem { FlowerId = chrys.Id, Quantity = chrysQty },
            },
        };
        db.Bouquets.Add(bouquet);

        // 18.12.2026: A — роза 19.12 (5 шт), B — роза 25.12 (10 шт),
        // C — хризантема 25.12 (10 шт), D — роза 17.12 (завяла, 3 шт).
        var a = NewBatch(rose.Id, supplier.Id, 5, new DateOnly(2026, 12, 19));
        var b = NewBatch(rose.Id, supplier.Id, 10, new DateOnly(2026, 12, 25));
        var c = NewBatch(chrys.Id, supplier.Id, 10, new DateOnly(2026, 12, 25));
        var d = NewBatch(rose.Id, supplier.Id, 3, new DateOnly(2026, 12, 17));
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

        return new SeedData(order.Id, a.Id, b.Id, c.Id, d.Id);
    }

    private static FlowerBatch NewBatch(long flowerId, long supplierId, int quantity, DateOnly expiresOn) =>
        new()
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
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        return db.FlowerBatches.Single(b => b.Id == batchId).Remaining;
    }

    private OrderStatus Status(long orderId)
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        return db.Orders.Single(o => o.Id == orderId).Status;
    }

    private List<OrderStockUse> Uses(long orderId)
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        return db.OrderStockUses.Where(u => u.OrderId == orderId).OrderBy(u => u.Id).ToList();
    }

    [Fact]
    public void ChangeStatus_ToInProgress_ChangesOnlyStatus()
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
    public void ChangeStatus_ToReady_SpendsCompositionFromEarliestNonExpiredBatches()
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
    }

    [Fact]
    public void ChangeStatus_ToReady_WhenNotEnoughStock_ThrowsAndChangesNothing()
    {
        SeedData data = Seed(roseQty: 20, chrysQty: 3); // роз: живых 15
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
    public void ChangeStatus_ToReady_OnlyExpiredBatches_Throws()
    {
        SeedData data = Seed(roseQty: 2, chrysQty: 3);
        using (FloraDbContext db = _fixture.Factory.CreateDbContext())
        {
            // Убираем живые партии роз — остаётся только завядшая D.
            db.FlowerBatches.RemoveRange(
                db.FlowerBatches.Where(b => b.Id == data.RoseBatchA || b.Id == data.RoseBatchB).ToList());
            db.SaveChanges();
        }

        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);

        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today));
        Assert.Equal(OrderStatus.InProgress, Status(data.OrderId));
        Assert.Equal(3, Remaining(data.ExpiredRoseBatchD));
        Assert.Empty(Uses(data.OrderId));
    }

    [Fact]
    public void ChangeStatus_CancelFromReady_ReturnsStockToSameBatches_AndRemovesUses()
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
    public void ChangeStatus_CancelFromNew_DoesNotTouchStock()
    {
        SeedData data = Seed();

        Orders.ChangeStatus(data.OrderId, OrderStatus.Cancelled, Today);

        Assert.Equal(OrderStatus.Cancelled, Status(data.OrderId));
        Assert.Equal(5, Remaining(data.RoseBatchA));
        Assert.Equal(10, Remaining(data.RoseBatchB));
        Assert.Empty(Uses(data.OrderId));
    }

    [Fact]
    public void ChangeStatus_CancelFromInProgress_DoesNotTouchStock()
    {
        SeedData data = Seed();

        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);
        Orders.ChangeStatus(data.OrderId, OrderStatus.Cancelled, Today);

        Assert.Equal(OrderStatus.Cancelled, Status(data.OrderId));
        Assert.Equal(10, Remaining(data.RoseBatchB));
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
        Assert.Equal(OrderStatus.New, Status(data.OrderId));
        Assert.Equal(5, Remaining(data.RoseBatchA));

        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Delivered, Today));
        Assert.Equal(OrderStatus.New, Status(data.OrderId));

        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);
        Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today);
        Orders.ChangeStatus(data.OrderId, OrderStatus.Delivered, Today);

        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(data.OrderId, OrderStatus.Cancelled, Today));
        Assert.Equal(OrderStatus.Delivered, Status(data.OrderId));
        Assert.Equal(3, Uses(data.OrderId).Count);

        SeedData cancelled = Seed(suffix: " 2");
        Orders.ChangeStatus(cancelled.OrderId, OrderStatus.Cancelled, Today);
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(cancelled.OrderId, OrderStatus.InProgress, Today));
        Assert.Equal(OrderStatus.Cancelled, Status(cancelled.OrderId));
    }

    [Fact]
    public void ChangeStatus_UnknownOrder_Throws()
    {
        Assert.Throws<InvalidOperationException>(
            () => Orders.ChangeStatus(9999, OrderStatus.InProgress, Today));
    }

    [Fact]
    public void FlowerBatch_SpentInOrder_CannotBeDeleted_AndUnusedStillCan()
    {
        SeedData data = Seed();
        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);
        Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today);

        DeleteResult used = Batches.Delete(data.RoseBatchA);
        Assert.Equal(DeleteOutcome.InUse, used.Outcome);
        Assert.Contains("заказах", used.Reason);
        Assert.NotNull(Batches.GetById(data.RoseBatchA));

        // Завядшая партия D в заказе не участвовала — удаляется.
        Assert.True(Batches.Delete(data.ExpiredRoseBatchD).Deleted);
        Assert.Null(Batches.GetById(data.ExpiredRoseBatchD));
    }

    [Fact]
    public void OrderStockUses_CascadeOnOrderDelete()
    {
        SeedData data = Seed();
        Orders.ChangeStatus(data.OrderId, OrderStatus.InProgress, Today);
        Orders.ChangeStatus(data.OrderId, OrderStatus.Ready, Today);
        Assert.Equal(3, Uses(data.OrderId).Count);

        using (FloraDbContext db = _fixture.Factory.CreateDbContext())
        {
            Order order = db.Orders.Single(o => o.Id == data.OrderId);
            db.Orders.Remove(order);
            db.SaveChanges();
        }

        Assert.Empty(Uses(data.OrderId));
    }

    [Fact]
    public void OrderStockUses_Schema_ColumnsCheckForeignKeysIndexes()
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        using var connection = db.Database.GetDbConnection();
        connection.Open();

        List<string[]> Rows(string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            using var reader = command.ExecuteReader();
            var rows = new List<string[]>();
            while (reader.Read())
            {
                string[] values = new string[reader.FieldCount];
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    values[i] = reader.IsDBNull(i) ? string.Empty : reader.GetValue(i)?.ToString() ?? string.Empty;
                }

                rows.Add(values);
            }

            return rows;
        }

        List<string[]> columns = Rows("PRAGMA table_info(order_stock_uses)");
        Assert.Equal(
            new[] { "id", "order_id", "batch_id", "quantity" },
            columns.Select(c => c[1]).ToArray());

        List<string[]> foreignKeys = Rows("PRAGMA foreign_key_list(order_stock_uses)");
        Assert.Equal(2, foreignKeys.Count);
        Assert.Contains(foreignKeys, fk => fk[2] == "orders" && fk[3] == "order_id" && fk[6] == "CASCADE");
        Assert.Contains(foreignKeys, fk => fk[2] == "flower_batches" && fk[3] == "batch_id" && fk[6] == "RESTRICT");

        string sql = Rows(
            "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'order_stock_uses'")[0][0];
        Assert.Contains("ck_order_stock_uses_quantity_positive", sql);
        Assert.Contains("quantity > 0", sql);

        List<string> indexes = Rows(
                "SELECT name FROM sqlite_master WHERE type = 'index' AND tbl_name = 'order_stock_uses'")
            .Select(r => r[0])
            .ToList();
        Assert.Contains("IX_order_stock_uses_order_id", indexes);
        Assert.Contains("IX_order_stock_uses_batch_id", indexes);
    }
}
