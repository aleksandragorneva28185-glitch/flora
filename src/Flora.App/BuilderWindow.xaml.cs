using System.Windows;
using Flora.App.Presentation;

namespace Flora.App;

/// <summary>Конструктор букета из остатков: склад, состав, цена, сохранение «в сборке».</summary>
public partial class BuilderWindow : Window
{
    public BuilderWindow(BuilderViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
