using Flora.Core.Data;
using Flora.Core.Domain;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт репозиториев шага 1 через интерфейсы: NotFound/InUse с
/// причиной и сохранением записи, замена состава букета целиком,
/// обновление заказа, перезапись настроек, сортировка партий.
/// </summary>
public class RepositoryContractTests : IDisposable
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

    private ISettingsRepository Settings => new EfSettingsRepository(_fixture.Factory);

    [Fact]
    public void Flower_Delete_Unused_ThenRepeated_ReturnsDeletedThenNotFound()
    {
        long id = Flowers.Add(new Flower
        {
            Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 5,
        });

        Assert.Equal(DeleteOutcome.Deleted, Flowers.Delete(id).Outcome);
        Assert.Null(Flowers.GetById(id));
        Assert.Equal(DeleteOutcome.NotFound, Flowers.Delete(id).Outcome);
    }

    [Fact]
    public void Supplier_Delete_Unused_ThenRepeated_ReturnsDeletedThenNotFound()
    {
        long id = Suppliers.Add(new Supplier { Name = "Теплица № 1" });

        Assert.Equal(DeleteOutcome.Deleted, Suppliers.Delete(id).Outcome);
        Assert.Null(Suppliers.GetById(id));
        Assert.Equal(DeleteOutcome.NotFound, Suppliers.Delete(id).Outcome);
    }

    [Fact]
    public void Packaging_Delete_Unused_ThenRepeated_ReturnsDeletedThenNotFound()
    {
        long id = Packagings.Add(new Packaging { Name = "Крафт", PriceKopecks = 120_00 });

        Assert.Equal(DeleteOutcome.Deleted, Packagings.Delete(id).Outcome);
        Assert.Null(Packagings.GetById(id));
        Assert.Equal(DeleteOutcome.NotFound, Packagings.Delete(id).Outcome);
    }

    [Fact]
    public void Client_Delete_Unused_ThenRepeated_ReturnsDeletedThenNotFound()
    {
        long id = Clients.Add(new Client { Name = "Иванова Анна" });

        Assert.Equal(DeleteOutcome.Deleted, Clients.Delete(id).Outcome);
        Assert.Null(Clients.GetById(id));
        Assert.Equal(DeleteOutcome.NotFound, Clients.Delete(id).Outcome);
    }

    [Fact]
    public void FlowerBatch_Delete_Unused_ThenRepeated_ReturnsDeletedThenNotFound()
    {
        long flowerId = AddFlower();
        long supplierId = AddSupplier();
        long id = Batches.Add(NewBatch(flowerId, supplierId));

        Assert.Equal(DeleteOutcome.Deleted, Batches.Delete(id).Outcome);
        Assert.Null(Batches.GetById(id));
        Assert.Equal(DeleteOutcome.NotFound, Batches.Delete(id).Outcome);
    }

    [Fact]
    public void Bouquet_Delete_Unused_ThenRepeated_ReturnsDeletedThenNotFound()
    {
        long id = Bouquets.Add(new Bouquet
        {
            Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
        });

        Assert.Equal(DeleteOutcome.Deleted, Bouquets.Delete(id).Outcome);
        Assert.Null(Bouquets.GetById(id));
        Assert.Equal(DeleteOutcome.NotFound, Bouquets.Delete(id).Outcome);
    }

    [Fact]
    public void Flower_Delete_UsedInBatch_ReturnsInUse_WithReason_AndRecordStays()
    {
        long flowerId = AddFlower();
        long supplierId = AddSupplier();
        Batches.Add(NewBatch(flowerId, supplierId));

        DeleteResult result = Flowers.Delete(flowerId);

        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
        Assert.NotNull(Flowers.GetById(flowerId));
    }

    [Fact]
    public void Flower_Delete_UsedInBouquet_ReturnsInUse_WithReason_AndRecordStays()
    {
        long flowerId = AddFlower();
        Bouquets.Add(NewBouquet(flowerId));

        DeleteResult result = Flowers.Delete(flowerId);

        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
        Assert.NotNull(Flowers.GetById(flowerId));
    }

    [Fact]
    public void Supplier_Delete_UsedInBatch_ReturnsInUse_WithReason_AndRecordStays()
    {
        long flowerId = AddFlower();
        long supplierId = AddSupplier();
        Batches.Add(NewBatch(flowerId, supplierId));

        DeleteResult result = Suppliers.Delete(supplierId);

        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
        Assert.NotNull(Suppliers.GetById(supplierId));
    }

    [Fact]
    public void Supplier_Delete_UsedInPackaging_ReturnsInUse_WithReason_AndRecordStays()
    {
        long supplierId = AddSupplier();
        Packagings.Add(new Packaging
        {
            Name = "Крафт", PriceKopecks = 120_00, SupplierId = supplierId,
        });

        DeleteResult result = Suppliers.Delete(supplierId);

        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
        Assert.NotNull(Suppliers.GetById(supplierId));
    }

    [Fact]
    public void Packaging_Delete_UsedInBouquet_ReturnsInUse_WithReason_AndRecordStays()
    {
        long flowerId = AddFlower();
        long packagingId = Packagings.Add(new Packaging
        {
            Name = "Крафт", PriceKopecks = 120_00,
        });
        Bouquets.Add(NewBouquet(flowerId, packagingId: packagingId));

        DeleteResult result = Packagings.Delete(packagingId);

        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
        Assert.NotNull(Packagings.GetById(packagingId));
    }

    [Fact]
    public void Client_Delete_UsedInOrder_ReturnsInUse_WithReason_AndRecordStays()
    {
        long flowerId = AddFlower();
        long bouquetId = Bouquets.Add(NewBouquet(flowerId));
        long clientId = Clients.Add(new Client { Name = "Иванова Анна" });
        Orders.Add(NewOrder(clientId, bouquetId));

        DeleteResult result = Clients.Delete(clientId);

        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
        Assert.NotNull(Clients.GetById(clientId));
    }

    [Fact]
    public void Bouquet_Delete_UsedInOrder_ReturnsInUse_WithReason_AndRecordStays()
    {
        long flowerId = AddFlower();
        long bouquetId = Bouquets.Add(NewBouquet(flowerId));
        long clientId = Clients.Add(new Client { Name = "Иванова Анна" });
        Orders.Add(NewOrder(clientId, bouquetId));

        DeleteResult result = Bouquets.Delete(bouquetId);

        Assert.Equal(DeleteOutcome.InUse, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
        Assert.NotNull(Bouquets.GetById(bouquetId));
    }

    [Fact]
    public void Bouquet_Update_ReplacesComposition_OldRowsRemoved_NewRowsPersisted()
    {
        long roseId = Flowers.Add(new Flower
        {
            Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        long tulipId = Flowers.Add(new Flower
        {
            Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 5,
        });
        long bouquetId = Bouquets.Add(new Bouquet
        {
            Name = "Сборка",
            Kind = BouquetKind.Custom,
            Items = { new BouquetItem { FlowerId = roseId, Quantity = 5 } },
        });

        Bouquet bouquet = Bouquets.GetById(bouquetId)!;
        bouquet.Name = "Сборка «Весна»";
        bouquet.Items.Clear();
        bouquet.Items.Add(new BouquetItem { FlowerId = tulipId, Quantity = 7 });
        Bouquets.Update(bouquet);

        Bouquet updated = Bouquets.GetById(bouquetId)!;
        Assert.Equal("Сборка «Весна»", updated.Name);
        Assert.Single(updated.Items);
        Assert.Equal(tulipId, updated.Items[0].FlowerId);
        Assert.Equal(7, updated.Items[0].Quantity);

        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        List<BouquetItem> rows = db.BouquetItems
            .Where(i => i.BouquetId == bouquetId)
            .ToList();
        Assert.Single(rows);
        Assert.Equal(tulipId, rows[0].FlowerId);
        Assert.Equal(7, rows[0].Quantity);
        Assert.DoesNotContain(rows, i => i.FlowerId == roseId);
    }

    [Fact]
    public void Bouquet_Update_ToEmptyComposition_RemovesAllRowsAndSaves()
    {
        long flowerId = AddFlower();
        long bouquetId = Bouquets.Add(NewBouquet(flowerId));
        Assert.Single(Bouquets.GetById(bouquetId)!.Items);

        Bouquet bouquet = Bouquets.GetById(bouquetId)!;
        bouquet.Name = "Без состава";
        bouquet.Items.Clear();
        Bouquets.Update(bouquet);

        Bouquet updated = Bouquets.GetById(bouquetId)!;
        Assert.Equal("Без состава", updated.Name);
        Assert.Empty(updated.Items);

        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        Assert.Equal(0, db.BouquetItems.Count(i => i.BouquetId == bouquetId));
    }

    [Fact]
    public void Bouquet_WithoutItems_AddAndUpdate_Persists()
    {
        long bouquetId = Bouquets.Add(new Bouquet
        {
            Name = "Пустой", Kind = BouquetKind.Custom,
        });

        Bouquet bouquet = Bouquets.GetById(bouquetId)!;
        Assert.Empty(bouquet.Items);

        bouquet.Name = "Пустой обновлённый";
        bouquet.PriceKopecks = 1_000_00;
        Bouquets.Update(bouquet);

        Bouquet updated = Bouquets.GetById(bouquetId)!;
        Assert.Equal("Пустой обновлённый", updated.Name);
        Assert.Equal(1_000_00, updated.PriceKopecks);
        Assert.Empty(updated.Items);
    }

    [Fact]
    public void Order_Update_ChangesStatusAddressAndDeliveryCost()
    {
        long flowerId = AddFlower();
        long bouquetId = Bouquets.Add(NewBouquet(flowerId));
        long clientId = Clients.Add(new Client { Name = "Иванова Анна" });
        long orderId = Orders.Add(NewOrder(clientId, bouquetId));

        Order order = Orders.GetById(orderId)!;
        order.Status = OrderStatus.Delivered;
        order.Address = "ул. Мира, 1";
        order.DeliveryCostKopecks = 500_00;
        Orders.Update(order);

        Order updated = Orders.GetById(orderId)!;
        Assert.Equal(OrderStatus.Delivered, updated.Status);
        Assert.Equal("ул. Мира, 1", updated.Address);
        Assert.Equal(500_00, updated.DeliveryCostKopecks);
    }

    [Fact]
    public void Settings_Set_OverwritesExistingValue()
    {
        Settings.Set(SettingsKeys.WarningDays, "3");
        Settings.Set(SettingsKeys.WarningDays, "5");

        Assert.Equal("5", Settings.Get(SettingsKeys.WarningDays));
    }

    [Fact]
    public void Settings_Get_AfterKeyRemovedDirectly_ReturnsNull()
    {
        Assert.Null(Settings.Get(SettingsKeys.WarningDays));

        Settings.Set(SettingsKeys.WarningDays, "5");
        using (FloraDbContext db = _fixture.Factory.CreateDbContext())
        {
            Setting row = db.Settings.Single(s => s.Key == SettingsKeys.WarningDays);
            db.Settings.Remove(row);
            db.SaveChanges();
        }

        Assert.Null(Settings.Get(SettingsKeys.WarningDays));
    }

    [Fact]
    public void FlowerBatch_ListAll_OrdersByExpiresOnThenById()
    {
        long roseId = Flowers.Add(new Flower
        {
            Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        long tulipId = Flowers.Add(new Flower
        {
            Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 5,
        });
        long supplierId = AddSupplier();

        long lateRose = Batches.Add(NewBatch(roseId, supplierId, new DateOnly(2026, 12, 10)));
        long earlyTulip = Batches.Add(NewBatch(tulipId, supplierId, new DateOnly(2026, 12, 8)));
        long sameDayRose = Batches.Add(NewBatch(roseId, supplierId, new DateOnly(2026, 12, 8)));
        long earliestRose = Batches.Add(NewBatch(roseId, supplierId, new DateOnly(2026, 12, 5)));

        List<FlowerBatch> all = Batches.ListAll().ToList();

        Assert.Equal(
            new[] { earliestRose, earlyTulip, sameDayRose, lateRose },
            all.Select(b => b.Id).ToArray());
    }

    [Fact]
    public void FlowerBatch_ListByFlower_ReturnsOnlyBatchesOfThatFlower_InOrder()
    {
        long roseId = Flowers.Add(new Flower
        {
            Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        long tulipId = Flowers.Add(new Flower
        {
            Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 5,
        });
        long supplierId = AddSupplier();

        long lateRose = Batches.Add(NewBatch(roseId, supplierId, new DateOnly(2026, 12, 10)));
        long earlyTulip = Batches.Add(NewBatch(tulipId, supplierId, new DateOnly(2026, 12, 8)));
        long sameDayRose = Batches.Add(NewBatch(roseId, supplierId, new DateOnly(2026, 12, 8)));
        long earliestRose = Batches.Add(NewBatch(roseId, supplierId, new DateOnly(2026, 12, 5)));

        List<FlowerBatch> roseBatches = Batches.ListByFlower(roseId).ToList();

        Assert.Equal(
            new[] { earliestRose, sameDayRose, lateRose },
            roseBatches.Select(b => b.Id).ToArray());
        Assert.All(roseBatches, b => Assert.Equal(roseId, b.FlowerId));
        Assert.DoesNotContain(roseBatches, b => b.Id == earlyTulip);
    }

    private long AddFlower() => Flowers.Add(new Flower
    {
        Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
    });

    private long AddSupplier() => Suppliers.Add(new Supplier { Name = "Теплица № 1" });

    private static FlowerBatch NewBatch(
        long flowerId, long supplierId, DateOnly? expiresOn = null) => new()
    {
        FlowerId = flowerId,
        SupplierId = supplierId,
        Quantity = 20,
        Remaining = 20,
        ArrivedOn = new DateOnly(2026, 12, 1),
        ExpiresOn = expiresOn ?? new DateOnly(2026, 12, 8),
        PurchasePriceKopecks = 70_00,
    };

    private static Bouquet NewBouquet(long flowerId, long? packagingId = null) => new()
    {
        Name = "Нежность",
        Kind = BouquetKind.Ready,
        PackagingId = packagingId,
        PriceKopecks = 2_500_00,
        Items = { new BouquetItem { FlowerId = flowerId, Quantity = 5 } },
    };

    private static Order NewOrder(long clientId, long bouquetId) => new()
    {
        ClientId = clientId,
        BouquetId = bouquetId,
        CreatedOn = new DateOnly(2026, 12, 7),
        ReadyOn = new DateOnly(2026, 12, 8),
        Status = OrderStatus.New,
        DeliveryNeeded = true,
        Address = "ул. Ленина, 12",
        DeliveryDate = new DateOnly(2026, 12, 8),
        DeliveryCostKopecks = 350_00,
    };
}
