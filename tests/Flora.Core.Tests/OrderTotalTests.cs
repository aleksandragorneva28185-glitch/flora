using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Сумма заказа хранится в самом заказе (orders.total_kopecks): договорная
/// сумма фиксируется при оформлении, переносится при изменении заказа
/// и не пересчитывается отчётами; отрицательная сумма запрещена CHECK-ом.
/// </summary>
public class OrderTotalTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IOrderRepository Orders => new EfOrderRepository(_fixture.Factory);

    private (long ClientId, long BouquetId) Seed()
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        var client = new Client { Name = "Иванова Анна" };
        db.Clients.Add(client);
        var bouquet = new Bouquet { Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00 };
        db.Bouquets.Add(bouquet);
        db.SaveChanges();
        return (client.Id, bouquet.Id);
    }

    private static Order NewOrder(long clientId, long bouquetId, long totalKopecks) =>
        new()
        {
            ClientId = clientId,
            BouquetId = bouquetId,
            CreatedOn = new DateOnly(2026, 12, 18),
            ReadyOn = new DateOnly(2026, 12, 20),
            Status = OrderStatus.New,
            DeliveryNeeded = true,
            Address = "ул. Мира, 5",
            DeliveryDate = new DateOnly(2026, 12, 20),
            DeliveryCostKopecks = 350_00,
            TotalKopecks = totalKopecks,
        };

    [Fact]
    public void Add_PersistsTotalKopecks_AndListAllReturnsIt()
    {
        (long clientId, long bouquetId) = Seed();
        long id = Orders.Add(NewOrder(clientId, bouquetId, 2_850_00));

        Order saved = Assert.Single(Orders.ListAll());

        Assert.Equal(id, saved.Id);
        Assert.Equal(2_850_00, saved.TotalKopecks);
        Assert.Equal(350_00, saved.DeliveryCostKopecks);
    }

    [Fact]
    public void Add_WithoutExplicitTotal_PersistsZero()
    {
        (long clientId, long bouquetId) = Seed();
        Order order = NewOrder(clientId, bouquetId, 0);
        Orders.Add(order);

        Assert.Equal(0, Assert.Single(Orders.ListAll()).TotalKopecks);
    }

    [Fact]
    public void Update_CopiesTotalKopecks_ToStoredOrder()
    {
        (long clientId, long bouquetId) = Seed();
        Order order = NewOrder(clientId, bouquetId, 2_850_00);
        long id = Orders.Add(order);

        order.TotalKopecks = 3_000_00;
        order.Note = "сумма пересчитана";
        Orders.Update(order);

        Order stored = Assert.Single(Orders.ListAll());
        Assert.Equal(id, stored.Id);
        Assert.Equal(3_000_00, stored.TotalKopecks);
        Assert.Equal("сумма пересчитана", stored.Note);
    }

    [Fact]
    public void Add_NegativeTotal_RejectedByCheckConstraint()
    {
        (long clientId, long bouquetId) = Seed();
        Order order = NewOrder(clientId, bouquetId, -1);

        Assert.Throws<DbUpdateException>(() => Orders.Add(order));
        Assert.Empty(Orders.ListAll());
    }
}
