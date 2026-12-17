using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт справочника клиентов: добавление, изменение и удаление
/// с защитой от удаления клиента с заказами.
/// </summary>
public class ClientsViewModelContractTests
{
    private readonly FakeClientRepository _clients = new();

    private ClientsViewModel Create() => new(_clients);

    [Fact]
    public void Add_ValidFields_AddsClientAndClearsFields()
    {
        ClientsViewModel viewModel = Create();
        viewModel.NewName = "Иванова Анна";
        viewModel.NewPhone = "+7 900 111-22-33";
        viewModel.NewNote = "постоянный клиент";

        viewModel.AddCommand.Execute(null);

        Client client = Assert.Single(_clients.Clients);
        Assert.Equal("Иванова Анна", client.Name);
        Assert.Equal("+7 900 111-22-33", client.Phone);
        Assert.Equal("постоянный клиент", client.Note);

        ClientsViewModel.ClientItemViewModel row = Assert.Single(viewModel.Clients);
        Assert.Equal("Иванова Анна", row.Name);
        Assert.Equal("+7 900 111-22-33", row.PhoneText);
        Assert.Equal("постоянный клиент", row.NoteText);

        Assert.Equal(string.Empty, viewModel.NewName);
        Assert.Equal(string.Empty, viewModel.NewPhone);
        Assert.Equal(string.Empty, viewModel.NewNote);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Add_EmptyName_ShowsErrorAndLeavesRepositoryUnchanged()
    {
        ClientsViewModel viewModel = Create();
        viewModel.NewName = string.Empty;

        viewModel.AddCommand.Execute(null);

        Assert.Empty(_clients.Clients);
        Assert.Empty(viewModel.Clients);
        Assert.Contains("имя", viewModel.ValidationSummary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SaveChanges_UpdatesSelectedClient_AndKeepsSelection()
    {
        _clients.Clients.Add(new Client
        {
            Id = 1, Name = "Иванова Анна", Phone = "+7 900 111-22-33", Note = "постоянный",
        });
        ClientsViewModel viewModel = Create();
        viewModel.SelectedClient = Assert.Single(viewModel.Clients);

        viewModel.EditName = "Иванова Анна Сергеевна";
        viewModel.EditPhone = "+7 900 444-55-66";
        viewModel.EditNote = "VIP";
        viewModel.SaveChangesCommand.Execute(null);

        Client updated = Assert.Single(_clients.Clients);
        Assert.Equal("Иванова Анна Сергеевна", updated.Name);
        Assert.Equal("+7 900 444-55-66", updated.Phone);
        Assert.Equal("VIP", updated.Note);

        Assert.NotNull(viewModel.SelectedClient);
        Assert.Equal("Иванова Анна Сергеевна", viewModel.SelectedClient!.Name);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_InUse_ShowsForbiddenWithReasonAndKeepsRecord()
    {
        _clients.Clients.Add(new Client { Id = 1, Name = "Иванова Анна" });
        const string reason = "клиент используется в заказах";
        _clients.InUseResult = DeleteResult.InUse(reason);
        ClientsViewModel viewModel = Create();
        viewModel.SelectedClient = Assert.Single(viewModel.Clients);

        viewModel.DeleteCommand.Execute(null);

        Assert.Single(_clients.Clients);
        Assert.Single(viewModel.Clients);
        Assert.NotNull(viewModel.SelectedClient);
        Assert.Contains("Удаление запрещено", viewModel.ValidationSummary);
        Assert.Contains("заказах", viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_Free_RemovesClientAndClearsSelection()
    {
        _clients.Clients.Add(new Client { Id = 1, Name = "Свободный клиент" });
        ClientsViewModel viewModel = Create();
        viewModel.SelectedClient = Assert.Single(viewModel.Clients);

        viewModel.DeleteCommand.Execute(null);

        Assert.Empty(_clients.Clients);
        Assert.Empty(viewModel.Clients);
        Assert.Null(viewModel.SelectedClient);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }
}
