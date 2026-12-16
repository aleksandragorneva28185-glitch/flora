using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Граничные значения CHECK-ов шага 1: что схема разрешает,
/// что запрещает и какой пробел остаётся (remaining &gt; quantity).
/// </summary>
public class BoundaryContractTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private FloraDbContext NewDb() => _fixture.Factory.CreateDbContext();

    [Fact]
    public void Flower_ZeroPrice_IsAllowedByCheckConstraint()
    {
        using FloraDbContext db = NewDb();
        var flower = new Flower
        {
            Name = "Роза", PriceKopecks = 0, ShelfLifeDays = 7,
        };
        db.Flowers.Add(flower);
        db.SaveChanges();

        using FloraDbContext check = NewDb();
        Assert.Equal(0, check.Flowers.Single(f => f.Id == flower.Id).PriceKopecks);
    }

    [Fact]
    public void Flower_ShelfLifeOneDay_IsAllowedByCheckConstraint()
    {
        using FloraDbContext db = NewDb();
        var flower = new Flower
        {
            Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 1,
        };
        db.Flowers.Add(flower);
        db.SaveChanges();

        using FloraDbContext check = NewDb();
        Assert.Equal(1, check.Flowers.Single(f => f.Id == flower.Id).ShelfLifeDays);
    }

    [Fact]
    public void FlowerBatch_QuantityOne_IsAllowedByCheckConstraint()
    {
        (long flowerId, long supplierId) = SeedFlowerAndSupplier();

        using FloraDbContext db = NewDb();
        var batch = new FlowerBatch
        {
            FlowerId = flowerId,
            SupplierId = supplierId,
            Quantity = 1,
            Remaining = 1,
            ArrivedOn = new DateOnly(2026, 12, 1),
            ExpiresOn = new DateOnly(2026, 12, 8),
            PurchasePriceKopecks = 70_00,
        };
        db.FlowerBatches.Add(batch);
        db.SaveChanges();

        using FloraDbContext check = NewDb();
        FlowerBatch saved = check.FlowerBatches.Single(b => b.Id == batch.Id);
        Assert.Equal(1, saved.Quantity);
        Assert.Equal(1, saved.Remaining);
    }

    [Fact]
    public void FlowerBatch_NegativeRemaining_IsRejectedByCheckConstraint()
    {
        (long flowerId, long supplierId) = SeedFlowerAndSupplier();

        using FloraDbContext db = NewDb();
        db.FlowerBatches.Add(new FlowerBatch
        {
            FlowerId = flowerId,
            SupplierId = supplierId,
            Quantity = 10,
            Remaining = -1,
            ArrivedOn = new DateOnly(2026, 12, 1),
            ExpiresOn = new DateOnly(2026, 12, 8),
            PurchasePriceKopecks = 70_00,
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void FlowerBatch_RemainingGreaterThanQuantity_IsRejectedByCheckConstraint()
    {
        // Остаток не может превышать поступившее количество:
        // CHECK ck_flower_batches_remaining_not_above_quantity.
        (long flowerId, long supplierId) = SeedFlowerAndSupplier();

        using FloraDbContext db = NewDb();
        db.FlowerBatches.Add(new FlowerBatch
        {
            FlowerId = flowerId,
            SupplierId = supplierId,
            Quantity = 5,
            Remaining = 10,
            ArrivedOn = new DateOnly(2026, 12, 1),
            ExpiresOn = new DateOnly(2026, 12, 8),
            PurchasePriceKopecks = 70_00,
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    private (long FlowerId, long SupplierId) SeedFlowerAndSupplier()
    {
        using FloraDbContext db = NewDb();
        var flower = new Flower
        {
            Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        };
        var supplier = new Supplier { Name = "Теплица № 1" };
        db.Flowers.Add(flower);
        db.Suppliers.Add(supplier);
        db.SaveChanges();
        return (flower.Id, supplier.Id);
    }
}
