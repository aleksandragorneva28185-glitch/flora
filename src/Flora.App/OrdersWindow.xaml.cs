using System.Windows;
using Flora.App.Presentation;

namespace Flora.App;

/// <summary>Окно заказов: клиент, букет, сроки, статусы, доставка.</summary>
public partial class OrdersWindow : Window
{
    public OrdersWindow(OrdersViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
