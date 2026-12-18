using System.Windows;
using Flora.App.Presentation;

namespace Flora.App;

/// <summary>Каталог букетов: готовые и в сборке, состав, упаковка, цена.</summary>
public partial class BouquetsWindow : Window
{
    public BouquetsWindow(BouquetsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
