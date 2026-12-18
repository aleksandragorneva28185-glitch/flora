using Flora.Core.Domain;

namespace Flora.Core.Data;

/// <summary>Поставщики: справочник с проверкой использования при удалении.</summary>
public interface ISupplierRepository
{
    IReadOnlyList<Supplier> ListAll();

    Supplier? GetById(long id);

    long Add(Supplier supplier);

    void Update(Supplier supplier);

    DeleteResult Delete(long id);
}

/// <summary>Цветы: справочник с ценой и сроком хранения.</summary>
public interface IFlowerRepository
{
    IReadOnlyList<Flower> ListAll();

    Flower? GetById(long id);

    long Add(Flower flower);

    void Update(Flower flower);

    DeleteResult Delete(long id);
}

/// <summary>Партии цветов: поступления, остатки, сроки годности.</summary>
public interface IFlowerBatchRepository
{
    IReadOnlyList<FlowerBatch> ListAll();

    IReadOnlyList<FlowerBatch> ListByFlower(long flowerId);

    FlowerBatch? GetById(long id);

    long Add(FlowerBatch batch);

    void Update(FlowerBatch batch);

    DeleteResult Delete(long id);

    /// <summary>
    /// Списывает quantity штук с партии и пишет запись в историю
    /// (одной транзакцией). Отказ: количество ≤ 0, партия не найдена,
    /// количество больше остатка, пустая причина.
    /// </summary>
    BatchWriteOff WriteOff(long batchId, int quantity, string reason, DateOnly date);

    /// <summary>История списаний: все или по одной партии (новые сверху).</summary>
    IReadOnlyList<BatchWriteOff> ListWriteOffs(long? batchId = null);
}

/// <summary>Упаковка: справочник с ценой.</summary>
public interface IPackagingRepository
{
    IReadOnlyList<Packaging> ListAll();

    Packaging? GetById(long id);

    long Add(Packaging packaging);

    void Update(Packaging packaging);

    DeleteResult Delete(long id);
}

/// <summary>Клиенты: справочник.</summary>
public interface IClientRepository
{
    IReadOnlyList<Client> ListAll();

    Client? GetById(long id);

    long Add(Client client);

    void Update(Client client);

    DeleteResult Delete(long id);
}
