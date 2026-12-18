using System.Windows;
using Flora.App.Presentation;

namespace Flora.App;

/// <summary>Окно поступлений: партии цветов, списание, история списаний.</summary>
public partial class BatchesWindow : Window
{
    public BatchesWindow(BatchesViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
