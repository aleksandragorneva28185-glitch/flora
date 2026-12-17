using System.Collections.ObjectModel;
using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Flora.App.Presentation;

/// <summary>
/// Справочник клиентов: список, добавление, изменение контактов,
/// удаление с защитой истории (клиент с заказами не удаляется).
/// </summary>
public sealed class ClientsViewModel : ViewModelBase
{
    private readonly IClientRepository _clients;

    private ClientItemViewModel? _selectedClient;
    private string _editName = string.Empty;
    private string _editPhone = string.Empty;
    private string _editNote = string.Empty;

    private string _newName = string.Empty;
    private string _newPhone = string.Empty;
    private string _newNote = string.Empty;

    private string _validationSummary = string.Empty;

    public ClientsViewModel(IClientRepository clients)
    {
        _clients = clients;

        Clients = new ObservableCollection<ClientItemViewModel>();
        AddCommand = new RelayCommand(Add);
        SaveChangesCommand = new RelayCommand(SaveChanges, () => SelectedClient is not null);
        DeleteCommand = new RelayCommand(Delete, () => SelectedClient is not null);

        Reload();
    }

    public ObservableCollection<ClientItemViewModel> Clients { get; }

    public ClientItemViewModel? SelectedClient
    {
        get => _selectedClient;
        set
        {
            if (SetProperty(ref _selectedClient, value))
            {
                EditName = value?.Name ?? string.Empty;
                EditPhone = value?.Phone ?? string.Empty;
                EditNote = value?.Note ?? string.Empty;
                SaveChangesCommand.RaiseCanExecuteChanged();
                DeleteCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string EditName
    {
        get => _editName;
        set => SetProperty(ref _editName, value);
    }

    public string EditPhone
    {
        get => _editPhone;
        set => SetProperty(ref _editPhone, value);
    }

    public string EditNote
    {
        get => _editNote;
        set => SetProperty(ref _editNote, value);
    }

    public string NewName
    {
        get => _newName;
        set => SetProperty(ref _newName, value);
    }

    public string NewPhone
    {
        get => _newPhone;
        set => SetProperty(ref _newPhone, value);
    }

    public string NewNote
    {
        get => _newNote;
        set => SetProperty(ref _newNote, value);
    }

    public string ValidationSummary
    {
        get => _validationSummary;
        private set => SetProperty(ref _validationSummary, value);
    }

    public RelayCommand AddCommand { get; }

    public RelayCommand SaveChangesCommand { get; }

    public RelayCommand DeleteCommand { get; }

    public void Reload()
    {
        Clients.Clear();
        foreach (Client client in _clients.ListAll())
        {
            Clients.Add(new ClientItemViewModel(client.Id, client.Name, client.Phone, client.Note));
        }
    }

    private void Add()
    {
        string name = NewName.Trim();
        if (name.Length == 0)
        {
            ValidationSummary = "Введите имя клиента.";
            return;
        }

        try
        {
            _clients.Add(new Client
            {
                Name = name,
                Phone = Normalize(NewPhone),
                Note = Normalize(NewNote),
            });
        }
        catch (DbUpdateException)
        {
            ValidationSummary = "Клиент не сохранён: база отклонила запись.";
            return;
        }

        NewName = string.Empty;
        NewPhone = string.Empty;
        NewNote = string.Empty;
        ValidationSummary = string.Empty;
        Reload();
    }

    private void SaveChanges()
    {
        if (SelectedClient is null)
        {
            return;
        }

        string name = EditName.Trim();
        if (name.Length == 0)
        {
            ValidationSummary = "Имя клиента не может быть пустым.";
            return;
        }

        try
        {
            _clients.Update(new Client
            {
                Id = SelectedClient.Id,
                Name = name,
                Phone = Normalize(EditPhone),
                Note = Normalize(EditNote),
            });
        }
        catch (DbUpdateException)
        {
            ValidationSummary = "Клиент не сохранён: база отклонила запись.";
            return;
        }

        ValidationSummary = string.Empty;
        long selectedId = SelectedClient.Id;
        Reload();
        SelectedClient = Clients.FirstOrDefault(c => c.Id == selectedId);
    }

    private void Delete()
    {
        if (SelectedClient is null)
        {
            return;
        }

        DeleteResult result = _clients.Delete(SelectedClient.Id);
        switch (result.Outcome)
        {
            case DeleteOutcome.Deleted:
                ValidationSummary = string.Empty;
                Reload();
                SelectedClient = null;
                break;
            case DeleteOutcome.InUse:
                ValidationSummary = $"Удаление запрещено: {result.Reason}.";
                break;
            default:
                ValidationSummary = "Клиент уже удалён.";
                Reload();
                SelectedClient = null;
                break;
        }
    }

    private static string? Normalize(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    public sealed record ClientItemViewModel(long Id, string Name, string? Phone, string? Note)
    {
        public string PhoneText => string.IsNullOrWhiteSpace(Phone) ? "—" : Phone;

        public string NoteText => string.IsNullOrWhiteSpace(Note) ? "—" : Note;
    }
}
