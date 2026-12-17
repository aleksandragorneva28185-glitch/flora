using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>Справочник клиентов: добавление, изменение, удаление с защитой.</summary>
public class ClientsViewModelTests
{
    private readonly FakeClientRepository _clients = new();

    private ClientsViewModel Create() => new(_clients);

    [Fact]
    public void Add_Valid_AddsClient()
    {
        ClientsViewModel viewModel = Create();
        viewModel.NewName = "Иванова Анна";
        viewModel.NewPhone = "+7 900 111-22-33";

        viewModel.AddCommand.Execute(null);

        Client client = Assert.Single(_clients.Clients);
        Assert.Equal("Иванова Анна", client.Name);
        Assert.Equal("+7 900 111-22-33", client.Phone);
        Assert.Single(viewModel.Clients);
        Assert.Equal(string.Empty, viewModel.NewName);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Add_EmptyName_ShowsError()
    {
        ClientsViewModel viewModel = Create();
        viewModel.AddCommand.Execute(null);

        Assert.Empty(_clients.Clients);
        Assert.Contains("имя", viewModel.ValidationSummary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SaveChanges_UpdatesSelectedClient()
    {
        _clients.Clients.Add(new Client { Id = 1, Name = "Иванова Анна", Phone = "+7 900 111-22-33" });
        ClientsViewModel viewModel = Create();
        viewModel.SelectedClient = Assert.Single(viewModel.Clients);
        Assert.Equal("Иванова Анна", viewModel.EditName);
        viewModel.EditName = "Иванова Анна Сергеевна";
        viewModel.EditPhone = "+7 900 444-55-66";

        viewModel.SaveChangesCommand.Execute(null);

        Client updated = Assert.Single(_clients.Clients);
        Assert.Equal("Иванова Анна Сергеевна", updated.Name);
        Assert.Equal("+7 900 444-55-66", updated.Phone);
    }

    [Fact]
    public void Delete_InUse_ShowsReason_AndKeepsRecord()
    {
        _clients.Clients.Add(new Client { Id = 1, Name = "Иванова Анна" });
        _clients.InUseResult = DeleteResult.InUse("клиент используется в заказах");
        ClientsViewModel viewModel = Create();
        viewModel.SelectedClient = Assert.Single(viewModel.Clients);

        viewModel.DeleteCommand.Execute(null);

        Assert.Single(_clients.Clients);
        Assert.Contains("Удаление запрещено", viewModel.ValidationSummary);
        Assert.Contains("заказах", viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_Free_RemovesAndClearsSelection()
    {
        _clients.Clients.Add(new Client { Id = 1, Name = "Свободный клиент" });
        ClientsViewModel viewModel = Create();
        viewModel.SelectedClient = Assert.Single(viewModel.Clients);

        viewModel.DeleteCommand.Execute(null);

        Assert.Empty(_clients.Clients);
        Assert.Null(viewModel.SelectedClient);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }
}
