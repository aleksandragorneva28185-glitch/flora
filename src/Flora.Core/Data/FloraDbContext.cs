using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Flora.Core.Data;

/// <summary>
/// Контекст данных «Флоры». Схема настраивается конфигурациями
/// в Data/Configurations; запросы идут через репозитории (EF Core, LINQ).
/// </summary>
public sealed class FloraDbContext : DbContext
{
    public FloraDbContext(DbContextOptions<FloraDbContext> options) : base(options)
    {
    }

    public DbSet<Supplier> Suppliers => Set<Supplier>();

    public DbSet<Flower> Flowers => Set<Flower>();

    public DbSet<FlowerBatch> FlowerBatches => Set<FlowerBatch>();

    public DbSet<BatchWriteOff> BatchWriteOffs => Set<BatchWriteOff>();

    public DbSet<Packaging> Packagings => Set<Packaging>();

    public DbSet<Client> Clients => Set<Client>();

    public DbSet<Bouquet> Bouquets => Set<Bouquet>();

    public DbSet<BouquetItem> BouquetItems => Set<BouquetItem>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderStockUse> OrderStockUses => Set<OrderStockUse>();

    public DbSet<Setting> Settings => Set<Setting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FloraDbContext).Assembly);
}
