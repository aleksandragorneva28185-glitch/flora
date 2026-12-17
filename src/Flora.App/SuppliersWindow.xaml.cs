using System.Windows;
using Flora.App.Presentation;

namespace Flora.App;

/// <summary>Окно справочника поставщиков.</summary>
public partial class SuppliersWindow : Window
{
    public SuppliersWindow(SuppliersViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
