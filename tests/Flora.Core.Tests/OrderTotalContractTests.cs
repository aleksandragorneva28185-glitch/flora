using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт шага 9 для суммы заказа: свойство TotalKopecks, колонка
/// orders.total_kopecks с CHECK, миграция AddOrderTotal в истории,
/// сохранение/обновление репозиторием и отказ на отрицательной сумме.
/// </summary>
public class OrderTotalContractTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IOrderRepository Orders => new EfOrderRepository(_fixture.Factory);

    private FloraDbContext NewDb() => _fixture.Factory.CreateDbContext();

    private (long ClientId, long BouquetId) SeedReferences()
    {
        using FloraDbContext db = NewDb();
        var client = new Client { Name = "Иванова Анна" };
        db.Clients.Add(client);
        db.SaveChanges();

        var bouquet = new Bouquet
        {
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
        };
        db.Bouquets.Add(bouquet);
        db.SaveChanges();
        return (client.Id, bouquet.Id);
    }

    private static Order NewOrder(long clientId, long bouquetId, long totalKopecks) => new()
    {
        ClientId = clientId,
        BouquetId = bouquetId,
        CreatedOn = new DateOnly(2026, 12, 18),
        ReadyOn = new DateOnly(2026, 12, 20),
        Status = OrderStatus.New,
        DeliveryNeeded = false,
        DeliveryCostKopecks = 0,
        TotalKopecks = totalKopecks,
    };

    [Fact]
    public void Order_DefaultTotalKopecks_IsZero()
    {
        Assert.Equal(0, new Order().TotalKopecks);
    }

    [Fact]
    public void Database_OrdersTable_HasTotalKopecksColumnAndCheckConstraint()
    {
        using FloraDbContext db = NewDb();

        List<string[]> columns = QueryRows(db, "PRAGMA table_info(orders)");
        string[] total = Assert.Single(columns, c => c[1] == "total_kopecks");
        Assert.Equal("1", total[3]);

        string sql = Assert.Single(QueryRows(
            db,
            "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'orders'"))[0];
        Assert.Contains("ck_orders_total_nonnegative", sql);
        Assert.Contains("total_kopecks >= 0", sql);
    }

    [Fact]
    public void Migration_AddOrderTotal_ExistsInCoreAssembly_AndIsInMigrationHistory()
    {
        bool typeExists = typeof(FloraDbContext).Assembly.GetTypes()
            .Any(t => t.Name.Contains("AddOrderTotal", StringComparison.Ordinal));
        Assert.True(typeExists, "Миграция AddOrderTotal не найдена в сборке Flora.Core");

        using FloraDbContext db = NewDb();
        List<string[]> rows = QueryRows(
            db, "SELECT MigrationId FROM __EFMigrationsHistory");
        Assert.Contains(rows, r => r[0].Contains("AddOrderTotal", StringComparison.Ordinal));
    }

    [Fact]
    public void OrderRepository_Add_SavesTotalKopecks_AndListAllReturnsIt()
    {
        (long clientId, long bouquetId) = SeedReferences();

        long id = Orders.Add(NewOrder(clientId, bouquetId, 2_850_00));

        Order saved = Orders.GetById(id)!;
        Assert.Equal(2_850_00, saved.TotalKopecks);
        Assert.Equal(2_850_00, Assert.Single(Orders.ListAll()).TotalKopecks);
    }

    [Fact]
    public void OrderRepository_Update_TransfersTotalKopecksToDatabase()
    {
        (long clientId, long bouquetId) = SeedReferences();
        long id = Orders.Add(NewOrder(clientId, bouquetId, 100_00));
        Order order = Orders.GetById(id)!;

        order.TotalKopecks = 250_00;
        order.Note = "изменено";
        Orders.Update(order);

        Order updated = Orders.GetById(id)!;
        Assert.Equal(250_00, updated.TotalKopecks);
        Assert.Equal("изменено", updated.Note);
    }

    [Fact]
    public void OrderRepository_Add_NegativeTotalKopecks_ThrowsDbUpdateException_AndSavesNothing()
    {
        (long clientId, long bouquetId) = SeedReferences();

        Assert.Throws<DbUpdateException>(
            () => Orders.Add(NewOrder(clientId, bouquetId, -1)));

        Assert.Empty(Orders.ListAll());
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
