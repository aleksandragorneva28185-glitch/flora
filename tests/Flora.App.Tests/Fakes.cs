using Flora.Core.Data;
using Flora.Core.Domain;

namespace Flora.App.Tests;

/// <summary>Фейки репозиториев для тестов моделей представления: без базы.</summary>
public sealed class FakeFlowerRepository : IFlowerRepository
{
    public List<Flower> Flowers { get; } = new();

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
        int removed = Flowers.RemoveAll(f => f.Id == id);
        return removed == 0 ? DeleteResult.NotFound() : DeleteResult.Ok();
    }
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
