using System.Windows;
using Flora.App.Presentation;
using Flora.Core.Storage;

namespace Flora.App;

/// <summary>
/// Главное окно. Вся логика — в MainViewModel, окно показывает её
/// через привязки; статусная строка хранилища — служебный текст
/// (путь к базе), он не относится к бизнес-логике.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel, AppPaths paths)
    {
        InitializeComponent();

        DataContext = viewModel;

        string demoSuffix = paths.IsDemo ? " (демо-режим)" : string.Empty;
        DatabaseStatusText.Text = $"База данных: {paths.DatabasePath}{demoSuffix}";
    }
}
