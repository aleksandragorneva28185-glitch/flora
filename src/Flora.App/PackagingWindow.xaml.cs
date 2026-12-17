using System.Windows;
using Flora.App.Presentation;

namespace Flora.App;

/// <summary>Окно справочника упаковки.</summary>
public partial class PackagingWindow : Window
{
    public PackagingWindow(PackagingViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
