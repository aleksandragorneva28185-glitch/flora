using System.Windows;
using Flora.Core.Storage;
using Flora.Core.Time;
using Microsoft.Extensions.DependencyInjection;

namespace Flora.App;

/// <summary>
/// Точка входа приложения. На шаге 0 здесь только каркас: источник
/// времени, пути к данным и главное окно. Контекст EF Core и репозитории
/// появятся на шаге 1, модели представления — на шаге 2.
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

        var services = new ServiceCollection();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton(paths);
        services.AddSingleton<MainWindow>();
        _services = services.BuildServiceProvider();

        MainWindow window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
