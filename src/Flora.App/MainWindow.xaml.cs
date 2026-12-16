using System.Windows;
using Flora.Core.Storage;

namespace Flora.App;

/// <summary>
/// Главное окно. На шаге 0 — пустое: показывает название и путь к базе.
/// Логика появится в MainViewModel на шаге 2.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow(AppPaths paths)
    {
        InitializeComponent();

        string demoSuffix = paths.IsDemo ? " (демо-режим)" : string.Empty;
        DatabaseStatusText.Text = $"База данных: {paths.DatabasePath}{demoSuffix}";
    }
}
