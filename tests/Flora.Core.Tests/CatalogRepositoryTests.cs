using Flora.Core.Data;
using Flora.Core.Domain;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Партии, букеты с составом, заказы и настройки на реальной SQLite.
/// </summary>
public class CatalogRepositoryTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IFlowerRepository Flowers => new EfFlowerRepository(_fixture.Factory);

    private ISupplierRepository Suppliers => new EfSupplierRepository(_fixture.Factory);

    private IFlowerBatchRepository Batches => new EfFlowerBatchRepository(_fixture.Factory);

    private IBouquetRepository Bouquets => new EfBouquetRepository(_fixture.Factory);

    private IClientRepository Clients => new EfClientRepository(_fixture.Factory);

    private IOrderRepository Orders => new EfOrderRepository(_fixture.Factory);

    private ISettingsRepository Settings => new EfSettingsRepository(_fixture.Factory);

    [Fact]
    public void Batch_Add_ListByFlower_ReturnsOnlyItsBatches()
    {
        long roseId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        long tulipId = Flowers.Add(new Flower { Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 5 });
        long supplierId = Suppliers.Add(new Supplier { Name = "Теплица № 1" });

        long batchId = Batches.Add(ReferenceRepositoryTests.NewBatch(roseId, supplierId));
        Batches.Add(ReferenceRepositoryTests.NewBatch(tulipId, supplierId));

        List<FlowerBatch> roseBatches = Batches.ListByFlower(roseId).ToList();
        Assert.Single(roseBatches);
        Assert.Equal(batchId, roseBatches[0].Id);
        Assert.Equal(20, roseBatches[0].Remaining);
        Assert.Equal(new DateOnly(2026, 12, 8), roseBatches[0].ExpiresOn);
        Assert.Equal(2, Batches.ListAll().Count);
    }

    [Fact]
    public void Batch_Remaining_CanBeUpdated()
    {
        long flowerId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        long supplierId = Suppliers.Add(new Supplier { Name = "Теплица № 1" });
        long batchId = Batches.Add(ReferenceRepositoryTests.NewBatch(flowerId, supplierId));

        FlowerBatch batch = Batches.GetById(batchId)!;
        batch.Remaining = 12;
        Batches.Update(batch);

        Assert.Equal(12, Batches.GetById(batchId)!.Remaining);
        Assert.Equal(20, Batches.GetById(batchId)!.Quantity);
    }

    [Fact]
    public void Bouquet_WithItems_AddAndRead_RoundTrip()
    {
        long roseId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        long chrysId = Flowers.Add(new Flower { Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 10 });

        long bouquetId = Bouquets.Add(new Bouquet
        {
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
            Items =
            {
                new BouquetItem { FlowerId = roseId, Quantity = 5 },
                new BouquetItem { FlowerId = chrysId, Quantity = 3 },
            },
        });

        Bouquet? loaded = Bouquets.GetById(bouquetId);
        Assert.NotNull(loaded);
        Assert.Equal("Нежность", loaded!.Name);
        Assert.Equal(BouquetKind.Ready, loaded.Kind);
        Assert.Equal(2, loaded.Items.Count);
        Assert.Contains(loaded.Items, i => i.FlowerId == roseId && i.Quantity == 5);
        Assert.Contains(loaded.Items, i => i.FlowerId == chrysId && i.Quantity == 3);
        Assert.NotNull(loaded.Items[0].Flower);
    }

    [Fact]
    public void Bouquet_Update_ReplacesItems()
    {
        long roseId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        long tulipId = Flowers.Add(new Flower { Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 5 });
        long bouquetId = Bouquets.Add(new Bouquet
        {
            Name = "Сборка",
            Kind = BouquetKind.Custom,
            Items = { new BouquetItem { FlowerId = roseId, Quantity = 5 } },
        });

        Bouquet bouquet = Bouquets.GetById(bouquetId)!;
        bouquet.Name = "Сборка «Весна»";
        bouquet.PriceKopecks = 1_200_00;
        bouquet.Items.Clear();
        bouquet.Items.Add(new BouquetItem { FlowerId = tulipId, Quantity = 7 });
        Bouquets.Update(bouquet);

        Bouquet? updated = Bouquets.GetById(bouquetId);
        Assert.Equal("Сборка «Весна»", updated!.Name);
        Assert.Equal(1_200_00, updated.PriceKopecks);
        Assert.Single(updated.Items);
        Assert.Equal(tulipId, updated.Items[0].FlowerId);
        Assert.Equal(7, updated.Items[0].Quantity);
    }

    [Fact]
    public void Bouquet_UsedInOrder_CannotBeDeleted()
    {
        long flowerId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        long bouquetId = Bouquets.Add(new Bouquet
        {
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
            Items = { new BouquetItem { FlowerId = flowerId, Quantity = 5 } },
        });
        long clientId = Clients.Add(new Client { Name = "Иванова Анна" });
        Orders.Add(new Order
        {
            ClientId = clientId,
            BouquetId = bouquetId,
            CreatedOn = new DateOnly(2026, 12, 7),
            ReadyOn = new DateOnly(2026, 12, 7),
            Status = OrderStatus.New,
        });

        DeleteResult result = Bouquets.Delete(bouquetId);

        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
        Assert.Contains("заказах", result.Reason);
    }

    [Fact]
    public void Bouquet_Delete_Unused_RemovesItems()
    {
        long flowerId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        long bouquetId = Bouquets.Add(new Bouquet
        {
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
            Items = { new BouquetItem { FlowerId = flowerId, Quantity = 5 } },
        });

        Assert.True(Bouquets.Delete(bouquetId).Deleted);
        Assert.Null(Bouquets.GetById(bouquetId));
        Assert.Empty(Bouquets.ListAll());
    }

    [Fact]
    public void Order_Add_ReadWithClientAndBouquet_AndUpdateStatus()
    {
        long flowerId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        long bouquetId = Bouquets.Add(new Bouquet
        {
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
            Items = { new BouquetItem { FlowerId = flowerId, Quantity = 5 } },
        });
        long clientId = Clients.Add(new Client { Name = "Иванова Анна" });

        long orderId = Orders.Add(new Order
        {
            ClientId = clientId,
            BouquetId = bouquetId,
            CreatedOn = new DateOnly(2026, 12, 7),
            ReadyOn = new DateOnly(2026, 12, 8),
            Status = OrderStatus.New,
            DeliveryNeeded = true,
            Address = "ул. Ленина, 12, кв. 5",
            DeliveryDate = new DateOnly(2026, 12, 8),
            DeliveryCostKopecks = 350_00,
        });

        Order? loaded = Orders.GetById(orderId);
        Assert.NotNull(loaded);
        Assert.Equal("Иванова Анна", loaded!.Client!.Name);
        Assert.Equal("Нежность", loaded.Bouquet!.Name);
        Assert.Equal(OrderStatus.New, loaded.Status);
        Assert.True(loaded.DeliveryNeeded);
        Assert.Equal(350_00, loaded.DeliveryCostKopecks);

        loaded.Status = OrderStatus.Ready;
        Orders.Update(loaded);

        Assert.Equal(OrderStatus.Ready, Orders.GetById(orderId)!.Status);
    }

    [Fact]
    public void Order_Update_DoesNotOverwriteClientAndBouquet()
    {
        // Заказ загружен с навигациями (Client, Bouquet). Обновление
        // заказа не должно откатывать чужие изменения: клиент
        // переименован, а в объекте заказа осталось старое имя.
        long flowerId = Flowers.Add(new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        long bouquetId = Bouquets.Add(new Bouquet
        {
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
            Items = { new BouquetItem { FlowerId = flowerId, Quantity = 5 } },
        });
        long clientId = Clients.Add(new Client { Name = "Иванова Анна" });
        long orderId = Orders.Add(new Order
        {
            ClientId = clientId,
            BouquetId = bouquetId,
            CreatedOn = new DateOnly(2026, 12, 7),
            ReadyOn = new DateOnly(2026, 12, 8),
            Status = OrderStatus.New,
        });

        Order loaded = Orders.GetById(orderId)!;
        Assert.NotNull(loaded.Client);

        Client client = Clients.GetById(clientId)!;
        client.Name = "Иванова Анна Сергеевна";
        Clients.Update(client);

        loaded.Status = OrderStatus.Ready;
        Orders.Update(loaded);

        Assert.Equal("Иванова Анна Сергеевна", Clients.GetById(clientId)!.Name);
        Assert.Equal(OrderStatus.Ready, Orders.GetById(orderId)!.Status);
    }

    [Fact]
    public void Settings_GetMissing_ReturnsNull_AndSet_Overwrites()
    {
        Assert.Null(Settings.Get(SettingsKeys.WarningDays));

        Settings.Set(SettingsKeys.WarningDays, "3");
        Assert.Equal("3", Settings.Get(SettingsKeys.WarningDays));

        Settings.Set(SettingsKeys.WarningDays, "5");
        Assert.Equal("5", Settings.Get(SettingsKeys.WarningDays));
    }
}
