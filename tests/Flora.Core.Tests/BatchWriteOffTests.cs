using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Ручное списание с партии: уменьшение остатка и запись истории
/// одной операцией, отказы на недопустимых количествах.
/// </summary>
public class BatchWriteOffTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IFlowerBatchRepository Batches => new EfFlowerBatchRepository(_fixture.Factory);

    private (long FlowerId, long SupplierId) SeedReference()
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        var flower = new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 };
        var supplier = new Supplier { Name = "Теплица № 1" };
        db.Flowers.Add(flower);
        db.Suppliers.Add(supplier);
        db.SaveChanges();
        return (flower.Id, supplier.Id);
    }

    private long AddBatch(long flowerId, long supplierId, int quantity = 20)
    {
        var batch = new FlowerBatch
        {
            FlowerId = flowerId,
            SupplierId = supplierId,
            Quantity = quantity,
            Remaining = quantity,
            ArrivedOn = new DateOnly(2026, 12, 1),
            ExpiresOn = new DateOnly(2026, 12, 7),
            PurchasePriceKopecks = 70_00,
        };
        return Batches.Add(batch);
    }

    [Fact]
    public void WriteOff_ReducesRemaining_AndAddsHistory()
    {
        (long flowerId, long supplierId) = SeedReference();
        long batchId = AddBatch(flowerId, supplierId);

        BatchWriteOff writeOff = Batches.WriteOff(batchId, 3, "бой", new DateOnly(2026, 12, 3));

        Assert.True(writeOff.Id > 0);
        Assert.Equal(17, Batches.GetById(batchId)!.Remaining);
        BatchWriteOff saved = Assert.Single(Batches.ListWriteOffs(batchId));
        Assert.Equal(3, saved.Quantity);
        Assert.Equal("бой", saved.Reason);
        Assert.Equal(new DateOnly(2026, 12, 3), saved.Date);
    }

    [Fact]
    public void WriteOff_AllRemaining_SetsZero()
    {
        (long flowerId, long supplierId) = SeedReference();
        long batchId = AddBatch(flowerId, supplierId, quantity: 5);

        Batches.WriteOff(batchId, 5, "потеря", new DateOnly(2026, 12, 3));

        Assert.Equal(0, Batches.GetById(batchId)!.Remaining);
    }

    [Fact]
    public void WriteOff_MoreThanRemaining_Throws_AndNothingChanges()
    {
        (long flowerId, long supplierId) = SeedReference();
        long batchId = AddBatch(flowerId, supplierId, quantity: 5);

        Assert.Throws<InvalidOperationException>(
            () => Batches.WriteOff(batchId, 6, "бой", new DateOnly(2026, 12, 3)));

        Assert.Equal(5, Batches.GetById(batchId)!.Remaining);
        Assert.Empty(Batches.ListWriteOffs(batchId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void WriteOff_NonPositiveQuantity_Throws(int quantity)
    {
        (long flowerId, long supplierId) = SeedReference();
        long batchId = AddBatch(flowerId, supplierId);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => Batches.WriteOff(batchId, quantity, "бой", new DateOnly(2026, 12, 3)));
    }

    [Fact]
    public void WriteOff_EmptyReason_Throws()
    {
        (long flowerId, long supplierId) = SeedReference();
        long batchId = AddBatch(flowerId, supplierId);

        Assert.Throws<ArgumentException>(
            () => Batches.WriteOff(batchId, 1, "   ", new DateOnly(2026, 12, 3)));
    }

    [Fact]
    public void WriteOff_UnknownBatch_Throws()
    {
        Assert.Throws<InvalidOperationException>(
            () => Batches.WriteOff(9999, 1, "бой", new DateOnly(2026, 12, 3)));
    }

    [Fact]
    public void ListWriteOffs_AllAndByBatch_NewestFirst()
    {
        (long flowerId, long supplierId) = SeedReference();
        long first = AddBatch(flowerId, supplierId);
        long second = AddBatch(flowerId, supplierId);

        Batches.WriteOff(first, 1, "бой", new DateOnly(2026, 12, 2));
        Batches.WriteOff(first, 2, "потеря", new DateOnly(2026, 12, 5));
        Batches.WriteOff(second, 4, "бой", new DateOnly(2026, 12, 4));

        List<BatchWriteOff> all = Batches.ListWriteOffs().ToList();
        Assert.Equal(3, all.Count);
        Assert.Equal(new DateOnly(2026, 12, 5), all[0].Date);

        List<BatchWriteOff> firstOnly = Batches.ListWriteOffs(first).ToList();
        Assert.Equal(2, firstOnly.Count);
        Assert.Equal(new DateOnly(2026, 12, 5), firstOnly[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 2), firstOnly[1].Date);
    }

    [Fact]
    public void DeleteBatch_CascadesWriteOffs()
    {
        (long flowerId, long supplierId) = SeedReference();
        long batchId = AddBatch(flowerId, supplierId);
        Batches.WriteOff(batchId, 1, "бой", new DateOnly(2026, 12, 2));

        Assert.True(Batches.Delete(batchId).Deleted);

        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        Assert.Empty(db.BatchWriteOffs.ToList());
    }
}
