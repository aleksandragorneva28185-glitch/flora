using Microsoft.EntityFrameworkCore;

namespace Flora.Core.Data;

/// <summary>
/// Полное удаление данных: одной транзакцией очищаются все таблицы
/// (зависимые раньше справочников). Запросы — средствами EF Core
/// (ExecuteDelete), без ручного SQL.
/// </summary>
public sealed class EfDataResetRepository : IDataResetRepository
{
    private readonly IDbContextFactory<FloraDbContext> _factory;

    public EfDataResetRepository(IDbContextFactory<FloraDbContext> factory) => _factory = factory;

    public void ResetAll()
    {
        using FloraDbContext db = _factory.CreateDbContext();
        using var transaction = db.Database.BeginTransaction();

        db.OrderStockUses.ExecuteDelete();
        db.Orders.ExecuteDelete();
        db.BouquetItems.ExecuteDelete();
        db.Bouquets.ExecuteDelete();
        db.BatchWriteOffs.ExecuteDelete();
        db.FlowerBatches.ExecuteDelete();
        db.Packagings.ExecuteDelete();
        db.Flowers.ExecuteDelete();
        db.Suppliers.ExecuteDelete();
        db.Clients.ExecuteDelete();
        db.Settings.ExecuteDelete();

        transaction.Commit();
    }
}
