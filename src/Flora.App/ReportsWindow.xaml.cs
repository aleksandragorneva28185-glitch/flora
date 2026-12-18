using System.Windows;
using Flora.App.Presentation;

namespace Flora.App;

/// <summary>Окно отчётов: сроки, остатки, продажи за период.</summary>
public partial class ReportsWindow : Window
{
    public ReportsWindow(ReportsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
