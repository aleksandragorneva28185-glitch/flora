using Flora.App.Presentation;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Time;

namespace Flora.App.Tests;

/// <summary>Фиксированный источник времени для тестов представления.</summary>
public sealed class FakeClock : IClock
{
    public DateTime Now { get; set; } = new(2026, 12, 18, 10, 0, 0);

    public DateTime UtcNow => Now.ToUniversalTime();
}

/// <summary>Настройки в памяти: словарь «ключ — значение».</summary>
public sealed class FakeSettingsRepository : ISettingsRepository
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

    public string? Get(string key) => Values.TryGetValue(key, out string? value) ? value : null;

    public void Set(string key, string value) => Values[key] = value;
}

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

    public int BatchesShown { get; private set; }

    public int BouquetsShown { get; private set; }

    public int BuilderShown { get; private set; }

    public int OrdersShown { get; private set; }

    public int ReportsShown { get; private set; }

    public int SettingsShown { get; private set; }

    public int ConfirmCalls { get; private set; }

    /// <summary>Ответ на подтверждение (по умолчанию — «да»).</summary>
    public bool ConfirmResult { get; set; } = true;

    /// <summary>Текст последнего запроса подтверждения.</summary>
    public string? LastConfirmMessage { get; private set; }

    public void ShowFlowers() => FlowersShown++;

    public void ShowSuppliers() => SuppliersShown++;

    public void ShowPackaging() => PackagingShown++;

    public void ShowClients() => ClientsShown++;

    public void ShowBatches() => BatchesShown++;

    public void ShowBouquets() => BouquetsShown++;

    public void ShowBuilder() => BuilderShown++;

    public void ShowOrders() => OrdersShown++;

    public void ShowReports() => ReportsShown++;

    public void ShowSettings() => SettingsShown++;

    public bool Confirm(string message)
    {
        ConfirmCalls++;
        LastConfirmMessage = message;
        return ConfirmResult;
    }
}

/// <summary>Сброс данных в памяти: считает вызовы ResetAll.</summary>
public sealed class FakeDataResetRepository : IDataResetRepository
{
    public int ResetCalls { get; private set; }

    public void ResetAll() => ResetCalls++;
}

/// <summary>Заказы в памяти: смена статуса по цепочке (без списания остатков).</summary>
public sealed class FakeOrderRepository : IOrderRepository
{
    public List<Order> Orders { get; } = new();

    /// <summary>Если задано — ChangeStatus бросает это сообщение (эмуляция отказа).</summary>
    public string? ChangeStatusError { get; set; }

    public IReadOnlyList<Order> ListAll() =>
        Orders.OrderBy(o => o.ReadyOn).ThenBy(o => o.Id).ToList();

    public Order? GetById(long id) => Orders.SingleOrDefault(o => o.Id == id);

    public long Add(Order order)
    {
        if (order.Id == 0)
        {
            order.Id = Orders.Count == 0 ? 1 : Orders.Max(o => o.Id) + 1;
        }

        Orders.Add(order);
        return order.Id;
    }

    public void Update(Order order)
    {
        Orders.RemoveAll(o => o.Id == order.Id);
        Orders.Add(order);
    }

    public void ChangeStatus(long orderId, OrderStatus newStatus, DateOnly today)
    {
        if (ChangeStatusError is not null)
        {
            throw new InvalidOperationException(ChangeStatusError);
        }

        Order order = Orders.SingleOrDefault(o => o.Id == orderId)
            ?? throw new InvalidOperationException($"Заказ не найден: {orderId}.");
        if (!Flora.Core.Engines.OrderEngine.CanTransition(order.Status, newStatus))
        {
            throw new InvalidOperationException("Переход статуса невозможен.");
        }

        order.Status = newStatus;
    }
}

public sealed class FakeBouquetRepository : IBouquetRepository
{
    public List<Bouquet> Bouquets { get; } = new();

    /// <summary>Результат удаления «используемого» букета; по умолчанию — Ok.</summary>
    public DeleteResult InUseResult { get; set; } = DeleteResult.Ok();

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
        Bouquet? bouquet = Bouquets.SingleOrDefault(b => b.Id == id);
        if (bouquet is null)
        {
            return DeleteResult.NotFound();
        }

        if (!InUseResult.Deleted)
        {
            return InUseResult;
        }

        Bouquets.Remove(bouquet);
        return DeleteResult.Ok();
    }
}

public sealed class FakeFlowerBatchRepository : IFlowerBatchRepository
{
    public List<FlowerBatch> Batches { get; } = new();

    public List<BatchWriteOff> WriteOffs { get; } = new();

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

    public BatchWriteOff WriteOff(long batchId, int quantity, string reason, DateOnly date)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("Причина списания обязательна.", nameof(reason));
        }

        FlowerBatch batch = Batches.SingleOrDefault(b => b.Id == batchId)
            ?? throw new InvalidOperationException("Партия не найдена.");
        if (quantity > batch.Remaining)
        {
            throw new InvalidOperationException("Нельзя списать больше остатка.");
        }

        batch.Remaining -= quantity;
        var writeOff = new BatchWriteOff
        {
            Id = WriteOffs.Count == 0 ? 1 : WriteOffs.Max(w => w.Id) + 1,
            BatchId = batchId,
            Quantity = quantity,
            Reason = reason.Trim(),
            Date = date,
        };
        WriteOffs.Add(writeOff);
        return writeOff;
    }

    public IReadOnlyList<BatchWriteOff> ListWriteOffs(long? batchId = null) =>
        WriteOffs
            .Where(w => batchId is null || w.BatchId == batchId)
            .OrderByDescending(w => w.Date)
            .ThenByDescending(w => w.Id)
            .ToList();

    public DeleteResult Delete(long id)
    {
        int removed = Batches.RemoveAll(b => b.Id == id);
        if (removed > 0)
        {
            WriteOffs.RemoveAll(w => w.BatchId == id);
        }

        return removed == 0 ? DeleteResult.NotFound() : DeleteResult.Ok();
    }
}
