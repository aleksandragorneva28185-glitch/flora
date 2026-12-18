using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт ручного списания шага 4: схема batch_write_offs, ветки
/// WriteOff, неизменность при отказе, история и каскад при удалении партии.
/// </summary>
public class BatchWriteOffContractTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IFlowerBatchRepository Batches => new EfFlowerBatchRepository(_fixture.Factory);

    [Fact]
    public void Database_HasBatchWriteOffsTable_WithColumnsCheckCascadeAndIndex()
    {
        using FloraDbContext db = NewDb();

        List<string[]> columns = QueryRows(db, "PRAGMA table_info(batch_write_offs)");
        Assert.Equal(
            new[] { "id", "batch_id", "quantity", "reason", "date" },
            columns.Select(c => c[1]).ToArray());
        Assert.All(columns, c => Assert.Equal("1", c[3])); // NOT NULL у всех колонок
        Assert.Equal("1", columns.Single(c => c[1] == "id")[5]); // PRIMARY KEY

        List<string[]> foreignKeys = QueryRows(db, "PRAGMA foreign_key_list(batch_write_offs)");
        string[] foreignKey = Assert.Single(foreignKeys);
        Assert.Equal("flower_batches", foreignKey[2]);
        Assert.Equal("batch_id", foreignKey[3]);
        Assert.Equal("id", foreignKey[4]);
        Assert.Equal("CASCADE", foreignKey[6]);

        List<string> indexes = QueryRows(
                db,
                "SELECT name FROM sqlite_master WHERE type = 'index' AND tbl_name = 'batch_write_offs'")
            .Select(r => r[0])
            .ToList();
        Assert.Contains("IX_batch_write_offs_batch_id", indexes);

        string sql = Assert.Single(QueryRows(
            db,
            "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'batch_write_offs'"))[0];
        Assert.Contains("ck_batch_write_offs_quantity_positive", sql);
        Assert.Contains("quantity > 0", sql);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void BatchWriteOff_NonPositiveQuantity_IsRejectedByCheckConstraint(int quantity)
    {
        (long flowerId, long supplierId) = SeedReference();
        long batchId = AddBatch(flowerId, supplierId);

        using FloraDbContext db = NewDb();
        db.BatchWriteOffs.Add(new BatchWriteOff
        {
            BatchId = batchId,
            Quantity = quantity,
            Reason = "бой",
            Date = new DateOnly(2026, 12, 3),
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-5)]
    public void WriteOff_NonPositiveQuantity_ThrowsAndChangesNothing(int quantity)
    {
        (long batchId, int remaining) = SeedBatchWithRemaining(20);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => Batches.WriteOff(batchId, quantity, "бой", new DateOnly(2026, 12, 3)));

        Assert.Equal(remaining, Batches.GetById(batchId)!.Remaining);
        Assert.Empty(Batches.ListWriteOffs());
        Assert.Empty(Batches.ListWriteOffs(batchId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void WriteOff_EmptyReason_ThrowsArgumentException(string? reason)
    {
        (long batchId, int remaining) = SeedBatchWithRemaining(20);

        Assert.Throws<ArgumentException>(
            () => Batches.WriteOff(batchId, 1, reason!, new DateOnly(2026, 12, 3)));

        Assert.Equal(remaining, Batches.GetById(batchId)!.Remaining);
        Assert.Empty(Batches.ListWriteOffs());
    }

    [Fact]
    public void WriteOff_UnknownBatch_ThrowsInvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(
            () => Batches.WriteOff(9999, 1, "бой", new DateOnly(2026, 12, 3)));

        Assert.Empty(Batches.ListWriteOffs());
    }

    [Fact]
    public void WriteOff_MoreThanRemaining_ThrowsAndKeepsRemainingAndHistory()
    {
        (long batchId, int remaining) = SeedBatchWithRemaining(5);

        Assert.Throws<InvalidOperationException>(
            () => Batches.WriteOff(batchId, 6, "бой", new DateOnly(2026, 12, 3)));

        Assert.Equal(remaining, Batches.GetById(batchId)!.Remaining);
        Assert.Empty(Batches.ListWriteOffs());
        Assert.Empty(Batches.ListWriteOffs(batchId));
    }

    [Fact]
    public void WriteOff_Valid_ReducesRemainingAndLeavesOtherBatchFieldsUntouched()
    {
        (long flowerId, long supplierId) = SeedReference();
        long batchId = AddBatch(flowerId, supplierId, quantity: 20, remaining: 12);
        DateOnly date = new(2026, 12, 3);

        BatchWriteOff writeOff = Batches.WriteOff(batchId, 5, "бой", date);

        Assert.True(writeOff.Id > 0);
        Assert.Equal(batchId, writeOff.BatchId);
        Assert.Equal(5, writeOff.Quantity);
        Assert.Equal("бой", writeOff.Reason);
        Assert.Equal(date, writeOff.Date);

        FlowerBatch updated = Batches.GetById(batchId)!;
        Assert.Equal(7, updated.Remaining);
        Assert.Equal(20, updated.Quantity);
        Assert.Equal(flowerId, updated.FlowerId);
        Assert.Equal(supplierId, updated.SupplierId);
        Assert.Equal(new DateOnly(2026, 12, 1), updated.ArrivedOn);
        Assert.Equal(new DateOnly(2026, 12, 7), updated.ExpiresOn);
        Assert.Equal(70_00, updated.PurchasePriceKopecks);
        Assert.Equal("партия утренняя", updated.Note);

        BatchWriteOff saved = Assert.Single(Batches.ListWriteOffs(batchId));
        Assert.Equal(writeOff.Id, saved.Id);
        Assert.Equal(5, saved.Quantity);
        Assert.Equal("бой", saved.Reason);
        Assert.Equal(date, saved.Date);
    }

    [Fact]
    public void WriteOff_AllRemaining_SetsZeroAndKeepsBatchInDatabase()
    {
        (long batchId, _) = SeedBatchWithRemaining(5);
        DateOnly date = new(2026, 12, 3);

        Batches.WriteOff(batchId, 5, "потеря", date);

        FlowerBatch batch = Batches.GetById(batchId)!;
        Assert.Equal(0, batch.Remaining);
        Assert.Equal(5, batch.Quantity);
        BatchWriteOff saved = Assert.Single(Batches.ListWriteOffs(batchId));
        Assert.Equal(5, saved.Quantity);
        Assert.Equal(date, saved.Date);
    }

    [Fact]
    public void WriteOff_SeriesUntilZero_AccumulatesHistoryAndRejectsFurtherWriteOff()
    {
        (long batchId, _) = SeedBatchWithRemaining(5);

        BatchWriteOff first = Batches.WriteOff(
            batchId, 2, "бой", new DateOnly(2026, 12, 1));
        BatchWriteOff second = Batches.WriteOff(
            batchId, 3, "потеря", new DateOnly(2026, 12, 2));

        Assert.Equal(0, Batches.GetById(batchId)!.Remaining);
        List<BatchWriteOff> history = Batches.ListWriteOffs(batchId).ToList();
        Assert.Equal(new[] { second.Id, first.Id }, history.Select(w => w.Id).ToArray());

        Assert.Throws<InvalidOperationException>(
            () => Batches.WriteOff(batchId, 1, "ещё", new DateOnly(2026, 12, 3)));

        Assert.Equal(0, Batches.GetById(batchId)!.Remaining);
        Assert.Equal(2, Batches.ListWriteOffs(batchId).Count);
    }

    [Fact]
    public void ListWriteOffs_OrdersByDateThenIdDescending_AllAndByBatch()
    {
        (long batch1, _) = SeedBatchWithRemaining(20);
        (long batch2, _) = SeedBatchWithRemaining(20);

        BatchWriteOff w1 = Batches.WriteOff(batch1, 1, "w1", new DateOnly(2026, 12, 2));
        BatchWriteOff w2 = Batches.WriteOff(batch1, 1, "w2", new DateOnly(2026, 12, 5));
        BatchWriteOff w3 = Batches.WriteOff(batch1, 1, "w3", new DateOnly(2026, 12, 5));
        BatchWriteOff w4 = Batches.WriteOff(batch2, 1, "w4", new DateOnly(2026, 12, 5));
        BatchWriteOff w5 = Batches.WriteOff(batch2, 1, "w5", new DateOnly(2026, 12, 4));

        List<BatchWriteOff> all = Batches.ListWriteOffs().ToList();
        Assert.Equal(
            new[] { w4.Id, w3.Id, w2.Id, w5.Id, w1.Id },
            all.Select(w => w.Id).ToArray());
        Assert.Equal(
            new[] { "w4", "w3", "w2", "w5", "w1" },
            all.Select(w => w.Reason).ToArray());

        Assert.Equal(
            new[] { w3.Id, w2.Id, w1.Id },
            Batches.ListWriteOffs(batch1).Select(w => w.Id).ToArray());
        Assert.Equal(
            new[] { w4.Id, w5.Id },
            Batches.ListWriteOffs(batch2).Select(w => w.Id).ToArray());
    }

    [Fact]
    public void DeleteBatch_CascadesOnlyItsWriteOffs()
    {
        (long batch1, _) = SeedBatchWithRemaining(10);
        (long batch2, _) = SeedBatchWithRemaining(10);
        Batches.WriteOff(batch1, 1, "бой", new DateOnly(2026, 12, 2));
        Batches.WriteOff(batch2, 2, "потеря", new DateOnly(2026, 12, 4));

        Assert.True(Batches.Delete(batch1).Deleted);

        Assert.Empty(Batches.ListWriteOffs(batch1));
        Assert.Single(Batches.ListWriteOffs(batch2));
        using FloraDbContext db = NewDb();
        BatchWriteOff remaining = Assert.Single(db.BatchWriteOffs.ToList());
        Assert.Equal(batch2, remaining.BatchId);
    }

    [Fact]
    public void WriteOff_Date_IsPersistedAsIsoDateText_RawSql()
    {
        (long batchId, _) = SeedBatchWithRemaining(10);
        Batches.WriteOff(batchId, 1, "бой", new DateOnly(2026, 12, 3));

        using FloraDbContext db = NewDb();
        string[] row = Assert.Single(QueryRows(db, "SELECT date, typeof(date) FROM batch_write_offs"));

        Assert.Equal("2026-12-03", row[0]);
        Assert.Equal("text", row[1]);
    }

    private FloraDbContext NewDb() => _fixture.Factory.CreateDbContext();

    private (long FlowerId, long SupplierId) SeedReference()
    {
        using FloraDbContext db = NewDb();
        Flower? flower = db.Flowers.FirstOrDefault();
        if (flower is null)
        {
            flower = new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 };
            db.Flowers.Add(flower);
        }

        Supplier? supplier = db.Suppliers.FirstOrDefault();
        if (supplier is null)
        {
            supplier = new Supplier { Name = "Теплица № 1" };
            db.Suppliers.Add(supplier);
        }

        db.SaveChanges();
        return (flower.Id, supplier.Id);
    }

    private long AddBatch(
        long flowerId, long supplierId, int quantity = 20, int? remaining = null)
    {
        var batch = new FlowerBatch
        {
            FlowerId = flowerId,
            SupplierId = supplierId,
            Quantity = quantity,
            Remaining = remaining ?? quantity,
            ArrivedOn = new DateOnly(2026, 12, 1),
            ExpiresOn = new DateOnly(2026, 12, 7),
            PurchasePriceKopecks = 70_00,
            Note = "партия утренняя",
        };
        return Batches.Add(batch);
    }

    private (long BatchId, int Remaining) SeedBatchWithRemaining(int remaining)
    {
        (long flowerId, long supplierId) = SeedReference();
        long batchId = AddBatch(
            flowerId, supplierId, quantity: Math.Max(remaining, 1), remaining: remaining);
        return (batchId, remaining);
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
