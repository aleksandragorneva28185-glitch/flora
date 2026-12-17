using Flora.App.Presentation;
using Flora.Core.Data;
using Flora.Core.Domain;

namespace Flora.App.Tests;

/// <summary>Фейки репозиториев и диалогов для тестов представления: без базы и окон.</summary>
public sealed class FakeFlowerRepository : IFlowerRepository
{
    public List<Flower> Flowers { get; } = new();

    /// <summary>Результат удаления «используемой» записи; по умолчанию — Ok.</summary>
    public DeleteResult InUseResult { get; set; } = DeleteResult.Ok();

    public IReadOnlyList<Flower> ListAll() =>
        Flowers.OrderBy(f => f.Name, StringComparer.Ordinal).ToList();

    public Flower? GetById(long id) => Flowers.SingleOrDefault(f => f.Id == id);

    public long Add(Flower flower)
    {
        if (flower.Id == 0)
        {
            flower.Id = Flowers.Count == 0 ? 1 : Flowers.Max(f => f.Id) + 1;
        }

        Flowers.Add(flower);
        return flower.Id;
    }

    public void Update(Flower flower)
    {
        Flowers.RemoveAll(f => f.Id == flower.Id);
        Flowers.Add(flower);
    }

    public DeleteResult Delete(long id)
    {
        Flower? flower = Flowers.SingleOrDefault(f => f.Id == id);
        if (flower is null)
        {
            return DeleteResult.NotFound();
        }

        if (!InUseResult.Deleted)
        {
            return InUseResult;
        }

        Flowers.Remove(flower);
        return DeleteResult.Ok();
    }
}

public sealed class FakeSupplierRepository : ISupplierRepository
{
    public List<Supplier> Suppliers { get; } = new();

    public DeleteResult InUseResult { get; set; } = DeleteResult.Ok();

    public IReadOnlyList<Supplier> ListAll() =>
        Suppliers.OrderBy(s => s.Name, StringComparer.Ordinal).ToList();

    public Supplier? GetById(long id) => Suppliers.SingleOrDefault(s => s.Id == id);

    public long Add(Supplier supplier)
    {
        if (supplier.Id == 0)
        {
            supplier.Id = Suppliers.Count == 0 ? 1 : Suppliers.Max(s => s.Id) + 1;
        }

        Suppliers.Add(supplier);
        return supplier.Id;
    }

    public void Update(Supplier supplier)
    {
        Suppliers.RemoveAll(s => s.Id == supplier.Id);
        Suppliers.Add(supplier);
    }

    public DeleteResult Delete(long id)
    {
        Supplier? supplier = Suppliers.SingleOrDefault(s => s.Id == id);
        if (supplier is null)
        {
            return DeleteResult.NotFound();
        }

        if (!InUseResult.Deleted)
        {
            return InUseResult;
        }

        Suppliers.Remove(supplier);
        return DeleteResult.Ok();
    }
}

public sealed class FakePackagingRepository : IPackagingRepository
{
    public List<Packaging> Packagings { get; } = new();

    public DeleteResult InUseResult { get; set; } = DeleteResult.Ok();

    public IReadOnlyList<Packaging> ListAll() =>
        Packagings.OrderBy(p => p.Name, StringComparer.Ordinal).ToList();

    public Packaging? GetById(long id) => Packagings.SingleOrDefault(p => p.Id == id);

    public long Add(Packaging packaging)
    {
        if (packaging.Id == 0)
        {
            packaging.Id = Packagings.Count == 0 ? 1 : Packagings.Max(p => p.Id) + 1;
        }

        Packagings.Add(packaging);
        return packaging.Id;
    }

    public void Update(Packaging packaging)
    {
        Packagings.RemoveAll(p => p.Id == packaging.Id);
        Packagings.Add(packaging);
    }

    public DeleteResult Delete(long id)
    {
        Packaging? packaging = Packagings.SingleOrDefault(p => p.Id == id);
        if (packaging is null)
        {
            return DeleteResult.NotFound();
        }

        if (!InUseResult.Deleted)
        {
            return InUseResult;
        }

        Packagings.Remove(packaging);
        return DeleteResult.Ok();
    }
}

public sealed class FakeClientRepository : IClientRepository
{
    public List<Client> Clients { get; } = new();

    public DeleteResult InUseResult { get; set; } = DeleteResult.Ok();

    public IReadOnlyList<Client> ListAll() =>
        Clients.OrderBy(c => c.Name, StringComparer.Ordinal).ToList();

    public Client? GetById(long id) => Clients.SingleOrDefault(c => c.Id == id);

    public long Add(Client client)
    {
        if (client.Id == 0)
        {
            client.Id = Clients.Count == 0 ? 1 : Clients.Max(c => c.Id) + 1;
        }

        Clients.Add(client);
        return client.Id;
    }

    public void Update(Client client)
    {
        Clients.RemoveAll(c => c.Id == client.Id);
        Clients.Add(client);
    }

    public DeleteResult Delete(long id)
    {
        Client? client = Clients.SingleOrDefault(c => c.Id == id);
        if (client is null)
        {
            return DeleteResult.NotFound();
        }

        if (!InUseResult.Deleted)
        {
            return InUseResult;
        }

        Clients.Remove(client);
        return DeleteResult.Ok();
    }
}

public sealed class FakeDialogService : IDialogService
{
    public int FlowersShown { get; private set; }

    public int SuppliersShown { get; private set; }

    public int PackagingShown { get; private set; }

    public int ClientsShown { get; private set; }

    public void ShowFlowers() => FlowersShown++;

    public void ShowSuppliers() => SuppliersShown++;

    public void ShowPackaging() => PackagingShown++;

    public void ShowClients() => ClientsShown++;
}

public sealed class FakeBouquetRepository : IBouquetRepository
{
    public List<Bouquet> Bouquets { get; } = new();

    public IReadOnlyList<Bouquet> ListAll() =>
        Bouquets.OrderBy(b => b.Name, StringComparer.Ordinal).ToList();

    public Bouquet? GetById(long id) => Bouquets.SingleOrDefault(b => b.Id == id);

    public long Add(Bouquet bouquet)
    {
        if (bouquet.Id == 0)
        {
            bouquet.Id = Bouquets.Count == 0 ? 1 : Bouquets.Max(b => b.Id) + 1;
        }

        Bouquets.Add(bouquet);
        return bouquet.Id;
    }

    public void Update(Bouquet bouquet)
    {
        Bouquets.RemoveAll(b => b.Id == bouquet.Id);
        Bouquets.Add(bouquet);
    }

    public DeleteResult Delete(long id)
    {
        int removed = Bouquets.RemoveAll(b => b.Id == id);
        return removed == 0 ? DeleteResult.NotFound() : DeleteResult.Ok();
    }
}

public sealed class FakeFlowerBatchRepository : IFlowerBatchRepository
{
    public List<FlowerBatch> Batches { get; } = new();

    public IReadOnlyList<FlowerBatch> ListAll() =>
        Batches.OrderBy(b => b.ExpiresOn).ThenBy(b => b.Id).ToList();

    public IReadOnlyList<FlowerBatch> ListByFlower(long flowerId) =>
        Batches
            .Where(b => b.FlowerId == flowerId)
            .OrderBy(b => b.ExpiresOn)
            .ThenBy(b => b.Id)
            .ToList();

    public FlowerBatch? GetById(long id) => Batches.SingleOrDefault(b => b.Id == id);

    public long Add(FlowerBatch batch)
    {
        if (batch.Id == 0)
        {
            batch.Id = Batches.Count == 0 ? 1 : Batches.Max(b => b.Id) + 1;
        }

        Batches.Add(batch);
        return batch.Id;
    }

    public void Update(FlowerBatch batch)
    {
        Batches.RemoveAll(b => b.Id == batch.Id);
        Batches.Add(batch);
    }

    public DeleteResult Delete(long id)
    {
        int removed = Batches.RemoveAll(b => b.Id == id);
        return removed == 0 ? DeleteResult.NotFound() : DeleteResult.Ok();
    }
}
