using System.Windows;
using Flora.App.Presentation;

namespace Flora.App;

/// <summary>Окно настроек: пороги сроков и уценки, полное удаление данных.</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
