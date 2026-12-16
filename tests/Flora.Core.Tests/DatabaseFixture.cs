using Flora.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace Flora.Core.Tests;

/// <summary>
/// Временная база SQLite для тестов хранилища: собственный файл
/// на тест, миграции применены при создании.
/// </summary>
public sealed class DatabaseFixture : IDisposable
{
    private readonly string _directory;

    public DatabaseFixture()
    {
        _directory = Path.Combine(
            Path.GetTempPath(), "flora-core-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);

        DbContextOptions<FloraDbContext> options = new DbContextOptionsBuilder<FloraDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_directory, "flora.db")}")
            .Options;
        Factory = new SimpleFactory(options);

        using FloraDbContext db = Factory.CreateDbContext();
        db.Database.Migrate();
    }

    public IDbContextFactory<FloraDbContext> Factory { get; }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Временная папка системе не мешает.
        }
    }

    private sealed class SimpleFactory(DbContextOptions<FloraDbContext> options)
        : IDbContextFactory<FloraDbContext>
    {
        public FloraDbContext CreateDbContext() => new(options);
    }
}
