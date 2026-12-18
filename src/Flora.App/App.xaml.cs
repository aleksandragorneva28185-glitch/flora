using System.Windows;
using Flora.App.Presentation;
using Flora.Core.Data;
using Flora.Core.Storage;
using Flora.Core.Time;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Flora.App;

/// <summary>
/// Точка входа приложения. Здесь собирается контейнер зависимостей:
/// источник времени, пути к данным, фабрика контекста EF Core,
/// репозитории. База создаётся и мигрирует до показа окна: первый
/// запуск обязан закончиться готовой базой, а не пустым экраном.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool demo = e.Args.Contains("--demo", StringComparer.OrdinalIgnoreCase);
        AppPaths paths = demo ? AppPaths.ForDemo() : AppPaths.ForDefault();

        if (!paths.EnsureDataDirectory())
        {
            MessageBox.Show(
                $"Не удалось создать каталог данных:\n{paths.DataDirectory}",
                "Флора",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
            return;
        }

        try
        {
            // WAL хранится в самом файле базы: включаем один раз,
            // дальше режим переживает любые соединения (включая EF).
            EnableWal(paths.DatabasePath);

            // Создание схемы и применение миграций EF Core.
            DbContextOptions<FloraDbContext> options = new DbContextOptionsBuilder<FloraDbContext>()
                .UseSqlite($"Data Source={paths.DatabasePath}")
                .Options;
            using (var context = new FloraDbContext(options))
            {
                context.Database.Migrate();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось открыть или подготовить базу данных:\n{paths.DatabasePath}\n\n{ex.Message}",
                "Флора",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
            return;
        }

        var services = new ServiceCollection();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton(paths);
        services.AddDbContextFactory<FloraDbContext>(options =>
            options.UseSqlite($"Data Source={paths.DatabasePath}"));
        services.AddSingleton<IFlowerRepository, EfFlowerRepository>();
        services.AddSingleton<ISupplierRepository, EfSupplierRepository>();
        services.AddSingleton<IFlowerBatchRepository, EfFlowerBatchRepository>();
        services.AddSingleton<IPackagingRepository, EfPackagingRepository>();
        services.AddSingleton<IClientRepository, EfClientRepository>();
        services.AddSingleton<IBouquetRepository, EfBouquetRepository>();
        services.AddSingleton<IOrderRepository, EfOrderRepository>();
        services.AddSingleton<ISettingsRepository, EfSettingsRepository>();
        services.AddSingleton<IDataResetRepository, EfDataResetRepository>();
        services.AddSingleton<IDialogService, WpfDialogService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        _services = services.BuildServiceProvider();

        if (demo)
        {
            // Демо-режим (ФТ-8): пустая демо-база заполняется демо-магазином;
            // на непустой базе повторный запуск данные не дублирует.
            try
            {
                IDbContextFactory<FloraDbContext> factory =
                    _services.GetRequiredService<IDbContextFactory<FloraDbContext>>();
                DateOnly today = DateOnly.FromDateTime(_services.GetRequiredService<IClock>().Now);
                DemoDataSeeder.SeedIfEmpty(factory, today);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Не удалось подготовить демонстрационные данные:\n{paths.DatabasePath}\n\n{ex.Message}",
                    "Флора",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                _services.Dispose();
                _services = null;
                Shutdown(-1);
                return;
            }
        }

        MainWindow window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        if (demo)
        {
            window.Title += " (демо)";
        }

        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Включает журнальный режим WAL: целостность базы при сбое питания.</summary>
    private static void EnableWal(string databasePath)
    {
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode = WAL;";
        command.ExecuteNonQuery();
    }
}
