using System.Windows;
using Flora.App.Presentation;

namespace Flora.App;

/// <summary>Окно справочника клиентов.</summary>
public partial class ClientsWindow : Window
{
    public ClientsWindow(ClientsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
