using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Flora.Core.Data;

/// <summary>
/// Фабрика контекста для инструментов EF (dotnet ef): миграции создаются
/// из проекта Core без запуска приложения. Строка подключения
/// дизайн-тайм — фиктивная, база при генерации миграции не открывается.
/// </summary>
public sealed class FloraDbContextFactory : IDesignTimeDbContextFactory<FloraDbContext>
{
    public FloraDbContext CreateDbContext(string[] args)
    {
        DbContextOptions<FloraDbContext> options = new DbContextOptionsBuilder<FloraDbContext>()
            .UseSqlite("Data Source=flora.designtime.db")
            .Options;
        return new FloraDbContext(options);
    }
}
