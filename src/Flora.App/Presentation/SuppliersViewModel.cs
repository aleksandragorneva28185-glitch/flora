using System.Collections.ObjectModel;
using System.Globalization;
using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Flora.App.Presentation;

/// <summary>
/// Справочник поставщиков: список, добавление, изменение контактов,
/// удаление с защитой истории (поставщик, используемый в поступлениях
/// или упаковке, не удаляется — причина отказа показывается).
/// </summary>
public sealed class SuppliersViewModel : ViewModelBase
{
    private readonly ISupplierRepository _suppliers;

    private SupplierItemViewModel? _selectedSupplier;
    private string _editName = string.Empty;
    private string _editPhone = string.Empty;
    private string _editNote = string.Empty;

    private string _newName = string.Empty;
    private string _newPhone = string.Empty;
    private string _newNote = string.Empty;

    private string _validationSummary = string.Empty;

    public SuppliersViewModel(ISupplierRepository suppliers)
    {
        _suppliers = suppliers;

        Suppliers = new ObservableCollection<SupplierItemViewModel>();
        AddCommand = new RelayCommand(Add);
        SaveChangesCommand = new RelayCommand(SaveChanges, () => SelectedSupplier is not null);
        DeleteCommand = new RelayCommand(Delete, () => SelectedSupplier is not null);

        Reload();
    }

    public ObservableCollection<SupplierItemViewModel> Suppliers { get; }

    public SupplierItemViewModel? SelectedSupplier
    {
        get => _selectedSupplier;
        set
        {
            if (SetProperty(ref _selectedSupplier, value))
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
        Suppliers.Clear();
        foreach (Supplier supplier in _suppliers.ListAll())
        {
            Suppliers.Add(new SupplierItemViewModel(
                supplier.Id, supplier.Name, supplier.Phone, supplier.Note));
        }
    }

    private void Add()
    {
        string name = NewName.Trim();
        if (!ValidateName(name, excludeId: null))
        {
            return;
        }

        try
        {
            _suppliers.Add(new Supplier
            {
                Name = name,
                Phone = Normalize(NewPhone),
                Note = Normalize(NewNote),
            });
        }
        catch (DbUpdateException)
        {
            ValidationSummary = $"Поставщик «{name}» уже есть в справочнике.";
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
        if (SelectedSupplier is null)
        {
            return;
        }

        string name = EditName.Trim();
        if (!ValidateName(name, excludeId: SelectedSupplier.Id))
        {
            return;
        }

        try
        {
            _suppliers.Update(new Supplier
            {
                Id = SelectedSupplier.Id,
                Name = name,
                Phone = Normalize(EditPhone),
                Note = Normalize(EditNote),
            });
        }
        catch (DbUpdateException)
        {
            ValidationSummary = $"Поставщик «{name}» уже есть в справочнике.";
            return;
        }

        ValidationSummary = string.Empty;
        long selectedId = SelectedSupplier.Id;
        Reload();
        SelectedSupplier = Suppliers.FirstOrDefault(s => s.Id == selectedId);
    }

    private void Delete()
    {
        if (SelectedSupplier is null)
        {
            return;
        }

        DeleteResult result = _suppliers.Delete(SelectedSupplier.Id);
        switch (result.Outcome)
        {
            case DeleteOutcome.Deleted:
                ValidationSummary = string.Empty;
                Reload();
                SelectedSupplier = null;
                break;
            case DeleteOutcome.InUse:
                ValidationSummary = $"Удаление запрещено: {result.Reason}.";
                break;
            default:
                ValidationSummary = "Поставщик уже удалён.";
                Reload();
                SelectedSupplier = null;
                break;
        }
    }

    private bool ValidateName(string name, long? excludeId)
    {
        if (name.Length == 0)
        {
            ValidationSummary = "Введите название поставщика.";
            return false;
        }

        if (_suppliers.ListAll().Any(s =>
                s.Id != excludeId
                && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            ValidationSummary = $"Поставщик «{name}» уже есть в справочнике.";
            return false;
        }

        return true;
    }

    private static string? Normalize(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    public sealed record SupplierItemViewModel(long Id, string Name, string? Phone, string? Note)
    {
        public string PhoneText => string.IsNullOrWhiteSpace(Phone) ? "—" : Phone;

        public string NoteText => string.IsNullOrWhiteSpace(Note) ? "—" : Note;
    }
}
