using System.Collections.ObjectModel;
using System.Globalization;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Microsoft.EntityFrameworkCore;

namespace Flora.App.Presentation;

/// <summary>
/// Справочник упаковки: название, цена, поставщик (необязателен),
/// удаление с защитой истории (упаковка из букета не удаляется).
/// </summary>
public sealed class PackagingViewModel : ViewModelBase
{
    private readonly IPackagingRepository _packaging;
    private readonly ISupplierRepository _suppliers;

    private PackagingItemViewModel? _selectedPackaging;
    private string _editName = string.Empty;
    private string _editPriceText = string.Empty;
    private SupplierOption? _editSupplier;
    private string _editNote = string.Empty;

    private string _newName = string.Empty;
    private string _newPriceText = string.Empty;
    private SupplierOption? _newSupplier;
    private string _newNote = string.Empty;

    private string _validationSummary = string.Empty;

    public PackagingViewModel(IPackagingRepository packaging, ISupplierRepository suppliers)
    {
        _packaging = packaging;
        _suppliers = suppliers;

        Packaging = new ObservableCollection<PackagingItemViewModel>();
        SupplierOptions = new ObservableCollection<SupplierOption>();
        AddCommand = new RelayCommand(Add);
        SaveChangesCommand = new RelayCommand(SaveChanges, () => SelectedPackaging is not null);
        DeleteCommand = new RelayCommand(Delete, () => SelectedPackaging is not null);

        Reload();
    }

    public ObservableCollection<PackagingItemViewModel> Packaging { get; }

    /// <summary>Поставщики для выбора: первая позиция — «без поставщика».</summary>
    public ObservableCollection<SupplierOption> SupplierOptions { get; }

    public PackagingItemViewModel? SelectedPackaging
    {
        get => _selectedPackaging;
        set
        {
            if (SetProperty(ref _selectedPackaging, value))
            {
                EditName = value?.Name ?? string.Empty;
                EditPriceText = value is null ? string.Empty : MoneyText.FormatForEdit(value.PriceKopecks);
                EditSupplier = value is null
                    ? SupplierOptions.FirstOrDefault()
                    : SupplierOptions.FirstOrDefault(o => o.Id == value.SupplierId) ?? SupplierOptions.FirstOrDefault();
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

    public string EditPriceText
    {
        get => _editPriceText;
        set => SetProperty(ref _editPriceText, value);
    }

    public SupplierOption? EditSupplier
    {
        get => _editSupplier;
        set => SetProperty(ref _editSupplier, value);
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

    public string NewPriceText
    {
        get => _newPriceText;
        set => SetProperty(ref _newPriceText, value);
    }

    public SupplierOption? NewSupplier
    {
        get => _newSupplier;
        set => SetProperty(ref _newSupplier, value);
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
        SupplierOptions.Clear();
        SupplierOptions.Add(new SupplierOption(null, "— без поставщика —"));
        foreach (Supplier supplier in _suppliers.ListAll())
        {
            SupplierOptions.Add(new SupplierOption(supplier.Id, supplier.Name));
        }

        if (NewSupplier is null || !SupplierOptions.Contains(NewSupplier))
        {
            NewSupplier = SupplierOptions[0];
        }

        Packaging.Clear();
        foreach (Packaging item in _packaging.ListAll())
        {
            string? supplierName = item.SupplierId is long supplierId
                ? SupplierOptions.FirstOrDefault(o => o.Id == supplierId)?.Name
                : null;
            Packaging.Add(new PackagingItemViewModel(
                item.Id, item.Name, item.PriceKopecks, item.SupplierId, supplierName, item.Note));
        }
    }

    private void Add()
    {
        string name = NewName.Trim();
        if (!ValidateFields(name, NewPriceText, excludeId: null))
        {
            return;
        }

        MoneyParser.TryParse(NewPriceText, out long price);

        try
        {
            _packaging.Add(new Packaging
            {
                Name = name,
                PriceKopecks = price,
                SupplierId = NewSupplier?.Id,
                Note = Normalize(NewNote),
            });
        }
        catch (DbUpdateException)
        {
            ValidationSummary = $"Упаковка «{name}» уже есть в справочнике.";
            return;
        }

        NewName = string.Empty;
        NewPriceText = string.Empty;
        NewSupplier = SupplierOptions.FirstOrDefault();
        NewNote = string.Empty;
        ValidationSummary = string.Empty;
        Reload();
    }

    private void SaveChanges()
    {
        if (SelectedPackaging is null)
        {
            return;
        }

        string name = EditName.Trim();
        if (!ValidateFields(name, EditPriceText, excludeId: SelectedPackaging.Id))
        {
            return;
        }

        MoneyParser.TryParse(EditPriceText, out long price);

        try
        {
            _packaging.Update(new Packaging
            {
                Id = SelectedPackaging.Id,
                Name = name,
                PriceKopecks = price,
                SupplierId = EditSupplier?.Id,
                Note = Normalize(EditNote),
            });
        }
        catch (DbUpdateException)
        {
            ValidationSummary = $"Упаковка «{name}» уже есть в справочнике.";
            return;
        }

        ValidationSummary = string.Empty;
        long selectedId = SelectedPackaging.Id;
        Reload();
        SelectedPackaging = Packaging.FirstOrDefault(p => p.Id == selectedId);
    }

    private void Delete()
    {
        if (SelectedPackaging is null)
        {
            return;
        }

        DeleteResult result = _packaging.Delete(SelectedPackaging.Id);
        switch (result.Outcome)
        {
            case DeleteOutcome.Deleted:
                ValidationSummary = string.Empty;
                Reload();
                SelectedPackaging = null;
                break;
            case DeleteOutcome.InUse:
                ValidationSummary = $"Удаление запрещено: {result.Reason}.";
                break;
            default:
                ValidationSummary = "Упаковка уже удалена.";
                Reload();
                SelectedPackaging = null;
                break;
        }
    }

    private bool ValidateFields(string name, string priceText, long? excludeId)
    {
        if (name.Length == 0)
        {
            ValidationSummary = "Введите название упаковки.";
            return false;
        }

        if (!MoneyParser.TryParse(priceText, out _))
        {
            ValidationSummary = "Цена — число рублей, например 120,00.";
            return false;
        }

        if (_packaging.ListAll().Any(p =>
                p.Id != excludeId
                && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            ValidationSummary = $"Упаковка «{name}» уже есть в справочнике.";
            return false;
        }

        return true;
    }

    private static string? Normalize(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    public sealed record SupplierOption(long? Id, string Name);

    public sealed record PackagingItemViewModel(
        long Id, string Name, long PriceKopecks, long? SupplierId, string? SupplierName, string? Note)
    {
        public string PriceText => MoneyText.Format(PriceKopecks);

        public string SupplierText => string.IsNullOrWhiteSpace(SupplierName) ? "—" : SupplierName;

        public string NoteText => string.IsNullOrWhiteSpace(Note) ? "—" : Note;
    }
}
