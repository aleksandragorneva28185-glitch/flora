using System.Windows;
using Flora.App.Presentation;

namespace Flora.App;

/// <summary>Окно справочника цветов: список и панели добавления/изменения.</summary>
public partial class FlowersWindow : Window
{
    public FlowersWindow(FlowersViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
