using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Flora.Core.Data;

/// <summary>Репозитории справочников и партий на EF Core (короткие контексты).</summary>
public sealed class EfSupplierRepository : ISupplierRepository
{
    private readonly IDbContextFactory<FloraDbContext> _factory;

    public EfSupplierRepository(IDbContextFactory<FloraDbContext> factory) => _factory = factory;

    public IReadOnlyList<Supplier> ListAll()
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Suppliers.OrderBy(s => s.Name).ToList();
    }

    public Supplier? GetById(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Suppliers.SingleOrDefault(s => s.Id == id);
    }

    public long Add(Supplier supplier)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.Suppliers.Add(supplier);
        db.SaveChanges();
        return supplier.Id;
    }

    public void Update(Supplier supplier)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.Suppliers.Update(supplier);
        db.SaveChanges();
    }

    public DeleteResult Delete(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        Supplier? supplier = db.Suppliers.SingleOrDefault(s => s.Id == id);
        if (supplier is null)
        {
            return DeleteResult.NotFound();
        }

        if (db.FlowerBatches.Any(b => b.SupplierId == id) || db.Packagings.Any(p => p.SupplierId == id))
        {
            return DeleteResult.InUse("поставщик используется в поступлениях или упаковке");
        }

        db.Suppliers.Remove(supplier);
        db.SaveChanges();
        return DeleteResult.Ok();
    }
}

public sealed class EfFlowerRepository : IFlowerRepository
{
    private readonly IDbContextFactory<FloraDbContext> _factory;

    public EfFlowerRepository(IDbContextFactory<FloraDbContext> factory) => _factory = factory;

    public IReadOnlyList<Flower> ListAll()
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Flowers.OrderBy(f => f.Name).ToList();
    }

    public Flower? GetById(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Flowers.SingleOrDefault(f => f.Id == id);
    }

    public long Add(Flower flower)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.Flowers.Add(flower);
        db.SaveChanges();
        return flower.Id;
    }

    public void Update(Flower flower)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.Flowers.Update(flower);
        db.SaveChanges();
    }

    public DeleteResult Delete(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        Flower? flower = db.Flowers.SingleOrDefault(f => f.Id == id);
        if (flower is null)
        {
            return DeleteResult.NotFound();
        }

        if (db.FlowerBatches.Any(b => b.FlowerId == id) || db.BouquetItems.Any(i => i.FlowerId == id))
        {
            return DeleteResult.InUse("цветок используется в поступлениях или букетах");
        }

        db.Flowers.Remove(flower);
        db.SaveChanges();
        return DeleteResult.Ok();
    }
}

public sealed class EfFlowerBatchRepository : IFlowerBatchRepository
{
    private readonly IDbContextFactory<FloraDbContext> _factory;

    public EfFlowerBatchRepository(IDbContextFactory<FloraDbContext> factory) => _factory = factory;

    public IReadOnlyList<FlowerBatch> ListAll()
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.FlowerBatches.OrderBy(b => b.ExpiresOn).ThenBy(b => b.Id).ToList();
    }

    public IReadOnlyList<FlowerBatch> ListByFlower(long flowerId)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.FlowerBatches
            .Where(b => b.FlowerId == flowerId)
            .OrderBy(b => b.ExpiresOn)
            .ThenBy(b => b.Id)
            .ToList();
    }

    public FlowerBatch? GetById(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.FlowerBatches.SingleOrDefault(b => b.Id == id);
    }

    public long Add(FlowerBatch batch)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.FlowerBatches.Add(batch);
        db.SaveChanges();
        return batch.Id;
    }

    public void Update(FlowerBatch batch)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.FlowerBatches.Update(batch);
        db.SaveChanges();
    }

    public DeleteResult Delete(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        FlowerBatch? batch = db.FlowerBatches.SingleOrDefault(b => b.Id == id);
        if (batch is null)
        {
            return DeleteResult.NotFound();
        }

        if (db.OrderStockUses.Any(u => u.BatchId == id))
        {
            return DeleteResult.InUse("партия использована в заказах");
        }

        db.FlowerBatches.Remove(batch);
        db.SaveChanges();
        return DeleteResult.Ok();
    }

    public BatchWriteOff WriteOff(long batchId, int quantity, string reason, DateOnly date)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(quantity), quantity, "Количество списания положительное.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("Причина списания обязательна.", nameof(reason));
        }

        using FloraDbContext db = _factory.CreateDbContext();
        FlowerBatch batch = db.FlowerBatches.SingleOrDefault(b => b.Id == batchId)
            ?? throw new InvalidOperationException($"Партия не найдена: {batchId}.");

        if (quantity > batch.Remaining)
        {
            throw new InvalidOperationException(
                $"Нельзя списать {quantity}: остаток партии {batch.Remaining}.");
        }

        // Остаток и запись истории сохраняются одним SaveChanges —
        // одной транзакцией: полусостояния не бывает.
        batch.Remaining -= quantity;
        var writeOff = new BatchWriteOff
        {
            BatchId = batchId,
            Quantity = quantity,
            Reason = reason.Trim(),
            Date = date,
        };
        db.BatchWriteOffs.Add(writeOff);
        db.SaveChanges();
        return writeOff;
    }

    public IReadOnlyList<BatchWriteOff> ListWriteOffs(long? batchId = null)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.BatchWriteOffs
            .Where(w => batchId == null || w.BatchId == batchId)
            .OrderByDescending(w => w.Date)
            .ThenByDescending(w => w.Id)
            .ToList();
    }
}

public sealed class EfPackagingRepository : IPackagingRepository
{
    private readonly IDbContextFactory<FloraDbContext> _factory;

    public EfPackagingRepository(IDbContextFactory<FloraDbContext> factory) => _factory = factory;

    public IReadOnlyList<Packaging> ListAll()
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Packagings.OrderBy(p => p.Name).ToList();
    }

    public Packaging? GetById(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Packagings.SingleOrDefault(p => p.Id == id);
    }

    public long Add(Packaging packaging)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.Packagings.Add(packaging);
        db.SaveChanges();
        return packaging.Id;
    }

    public void Update(Packaging packaging)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.Packagings.Update(packaging);
        db.SaveChanges();
    }

    public DeleteResult Delete(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        Packaging? packaging = db.Packagings.SingleOrDefault(p => p.Id == id);
        if (packaging is null)
        {
            return DeleteResult.NotFound();
        }

        if (db.Bouquets.Any(b => b.PackagingId == id))
        {
            return DeleteResult.InUse("упаковка используется в букетах");
        }

        db.Packagings.Remove(packaging);
        db.SaveChanges();
        return DeleteResult.Ok();
    }
}

public sealed class EfClientRepository : IClientRepository
{
    private readonly IDbContextFactory<FloraDbContext> _factory;

    public EfClientRepository(IDbContextFactory<FloraDbContext> factory) => _factory = factory;

    public IReadOnlyList<Client> ListAll()
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Clients.OrderBy(c => c.Name).ToList();
    }

    public Client? GetById(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        return db.Clients.SingleOrDefault(c => c.Id == id);
    }

    public long Add(Client client)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.Clients.Add(client);
        db.SaveChanges();
        return client.Id;
    }

    public void Update(Client client)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        db.Clients.Update(client);
        db.SaveChanges();
    }

    public DeleteResult Delete(long id)
    {
        using FloraDbContext db = _factory.CreateDbContext();
        Client? client = db.Clients.SingleOrDefault(c => c.Id == id);
        if (client is null)
        {
            return DeleteResult.NotFound();
        }

        if (db.Orders.Any(o => o.ClientId == id))
        {
            return DeleteResult.InUse("клиент используется в заказах");
        }

        db.Clients.Remove(client);
        db.SaveChanges();
        return DeleteResult.Ok();
    }
}
