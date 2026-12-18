using Flora.Core.Domain;

namespace Flora.Core.Data;

/// <summary>Букеты: каталог с составом (цветок — количество) и упаковкой.</summary>
public interface IBouquetRepository
{
    IReadOnlyList<Bouquet> ListAll();

    Bouquet? GetById(long id);

    long Add(Bouquet bouquet);

    void Update(Bouquet bouquet);

    DeleteResult Delete(long id);
}

/// <summary>Заказы клиентов с доставкой и статусами.</summary>
public interface IOrderRepository
{
    IReadOnlyList<Order> ListAll();

    Order? GetById(long id);

    long Add(Order order);

    void Update(Order order);

    /// <summary>
    /// Меняет статус заказа по цепочке (OrderEngine.CanTransition).
    /// При переводе в «готов» состав букета списывается с остатков партий
    /// (не завядшие, сначала истекающие; расход пишется в order_stock_uses);
    /// при отмене из «готов» списанное возвращается на те же партии.
    /// Отказ — InvalidOperationException, ничего не меняется.
    /// </summary>
    void ChangeStatus(long orderId, OrderStatus newStatus, DateOnly today);
}

/// <summary>Настройки: ключ — значение.</summary>
public interface ISettingsRepository
{
    string? Get(string key);

    void Set(string key, string value);
}
