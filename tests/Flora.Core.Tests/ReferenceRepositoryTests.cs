using Flora.Core.Data;
using Flora.Core.Domain;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Репозитории справочников на реальной SQLite: CRUD, проверка
/// использования при удалении, причина отказа.
/// </summary>
public class ReferenceRepositoryTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IFlowerRepository Flowers => new EfFlowerRepository(_fixture.Factory);

    private ISupplierRepository Suppliers => new EfSupplierRepository(_fixture.Factory);

    private IPackagingRepository Packagings => new EfPackagingRepository(_fixture.Factory);

    private IClientRepository Clients => new EfClientRepository(_fixture.Factory);

    private IFlowerBatchRepository Batches => new EfFlowerBatchRepository(_fixture.Factory);

    private IBouquetRepository Bouquets => new EfBouquetRepository(_fixture.Factory);

    private IOrderRepository Orders => new EfOrderRepository(_fixture.Factory);

    [Fact]
    public void Flower_Add_Get_Update_List()
    {
        long id = Flowers.Add(new Flower
        {
            Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7, Note = "класс А",
        });

        Flower? loaded = Flowers.GetById(id);
        Assert.NotNull(loaded);
        Assert.Equal("Роза", loaded!.Name);
        Assert.Equal(150_00, loaded.PriceKopecks);
        Assert.Equal(7, loaded.ShelfLifeDays);

        loaded.PriceKopecks = 180_00;
        loaded.ShelfLifeDays = 10;
        Flowers.Update(loaded);

        Flower? updated = Flowers.GetById(id);
        Assert.Equal(180_00, updated!.PriceKopecks);
        Assert.Equal(10, updated.ShelfLifeDays);
        Assert.Single(Flowers.ListAll());
    }

    [Fact]
    public void Flower_Delete_Unused_Succeeds()
    {
        long id = Flowers.Add(new Flower { Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 5 });

        DeleteResult result = Flowers.Delete(id);

        Assert.True(result.Deleted);
        Assert.Null(Flowers.GetById(id));
    }

    [Fact]
    public void Flower_Delete_NotFound_ReturnsNotFound()
    {
        DeleteResult result = Flowers.Delete(9999);

        Assert.Equal(DeleteOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public void Flower_UsedInBatch_CannotBeDeleted_WithReason()
    {
        long flowerId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        long supplierId = Suppliers.Add(new Supplier { Name = "Теплица № 1" });
        Batches.Add(NewBatch(flowerId, supplierId));

        DeleteResult result = Flowers.Delete(flowerId);

        Assert.False(result.Deleted);
        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
        Assert.Contains("поступлениях", result.Reason);
        Assert.NotNull(Flowers.GetById(flowerId));
    }

    [Fact]
    public void Flower_UsedInBouquet_CannotBeDeleted()
    {
        long flowerId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        Bouquets.Add(new Bouquet
        {
            Name = "Букет «Тест»",
            Kind = BouquetKind.Ready,
            PriceKopecks = 1_000_00,
            Items = { new BouquetItem { FlowerId = flowerId, Quantity = 3 } },
        });

        DeleteResult result = Flowers.Delete(flowerId);

        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
    }

    [Fact]
    public void Supplier_Delete_Unused_Succeeds_AndUsedInBatch_Rejected()
    {
        long supplierId = Suppliers.Add(new Supplier { Name = "Теплица № 1", Phone = "+7 900 000-00-00" });
        long flowerId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        Batches.Add(NewBatch(flowerId, supplierId));

        DeleteResult inUse = Suppliers.Delete(supplierId);
        Assert.Equal(DeleteOutcome.InUse, inUse.Outcome);
        Assert.Contains("поступлениях", inUse.Reason);

        long spareId = Suppliers.Add(new Supplier { Name = "Свободный поставщик" });
        Assert.True(Suppliers.Delete(spareId).Deleted);
    }

    [Fact]
    public void Packaging_Delete_UsedInBouquet_Rejected()
    {
        long packagingId = Packagings.Add(new Packaging { Name = "Крафт", PriceKopecks = 120_00 });
        long flowerId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        Bouquets.Add(new Bouquet
        {
            Name = "Букет «Тест»",
            Kind = BouquetKind.Ready,
            PackagingId = packagingId,
            PriceKopecks = 1_000_00,
            Items = { new BouquetItem { FlowerId = flowerId, Quantity = 3 } },
        });

        DeleteResult result = Packagings.Delete(packagingId);

        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
        Assert.Contains("букетах", result.Reason);
    }

    [Fact]
    public void Client_Delete_UsedInOrder_Rejected_AndUnused_Deleted()
    {
        long clientId = Clients.Add(new Client { Name = "Иванова Анна", Phone = "+7 900 111-22-33" });
        long flowerId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        long bouquetId = Bouquets.Add(new Bouquet
        {
            Name = "Букет «Тест»",
            Kind = BouquetKind.Ready,
            PriceKopecks = 1_000_00,
            Items = { new BouquetItem { FlowerId = flowerId, Quantity = 3 } },
        });
        Orders.Add(new Order
        {
            ClientId = clientId,
            BouquetId = bouquetId,
            CreatedOn = new DateOnly(2026, 12, 7),
            ReadyOn = new DateOnly(2026, 12, 7),
            Status = OrderStatus.New,
        });

        DeleteResult inUse = Clients.Delete(clientId);
        Assert.Equal(DeleteOutcome.InUse, inUse.Outcome);
        Assert.Contains("заказах", inUse.Reason);

        long spareId = Clients.Add(new Client { Name = "Свободный клиент" });
        Assert.True(Clients.Delete(spareId).Deleted);
    }

    internal static FlowerBatch NewBatch(long flowerId, long supplierId) => new()
    {
        FlowerId = flowerId,
        SupplierId = supplierId,
        Quantity = 20,
        Remaining = 20,
        ArrivedOn = new DateOnly(2026, 12, 1),
        ExpiresOn = new DateOnly(2026, 12, 8),
        PurchasePriceKopecks = 70_00,
    };
}
