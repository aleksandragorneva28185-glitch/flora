using System.Collections.ObjectModel;
using System.Globalization;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Microsoft.EntityFrameworkCore;

namespace Flora.App.Presentation;

/// <summary>
/// Справочник цветов: список, добавление, изменение цены и срока
/// хранения, удаление с защитой истории (используемый цветок
/// не удаляется — причина отказа показывается пользователю).
/// Не знает о View — тестируется без интерфейса.
/// </summary>
public sealed class FlowersViewModel : ViewModelBase
{
    private readonly IFlowerRepository _flowers;

    private FlowerItemViewModel? _selectedFlower;
    private string _editName = string.Empty;
    private string _editPriceText = string.Empty;
    private string _editShelfLifeText = string.Empty;
    private string _editNote = string.Empty;

    private string _newName = string.Empty;
    private string _newPriceText = string.Empty;
    private string _newShelfLifeText = string.Empty;
    private string _newNote = string.Empty;

    private string _validationSummary = string.Empty;

    public FlowersViewModel(IFlowerRepository flowers)
    {
        _flowers = flowers;

        Flowers = new ObservableCollection<FlowerItemViewModel>();
        AddCommand = new RelayCommand(Add);
        SaveChangesCommand = new RelayCommand(SaveChanges, () => SelectedFlower is not null);
        DeleteCommand = new RelayCommand(Delete, () => SelectedFlower is not null);

        Reload();
    }

    public ObservableCollection<FlowerItemViewModel> Flowers { get; }

    /// <summary>Выбранный в списке цветок; заполняет панель редактирования.</summary>
    public FlowerItemViewModel? SelectedFlower
    {
        get => _selectedFlower;
        set
        {
            if (SetProperty(ref _selectedFlower, value))
            {
                EditName = value?.Name ?? string.Empty;
                EditPriceText = value is null ? string.Empty : MoneyText.FormatForEdit(value.PriceKopecks);
                EditShelfLifeText = value is null
                    ? string.Empty
                    : value.ShelfLifeDays.ToString(CultureInfo.InvariantCulture);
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

    public string EditShelfLifeText
    {
        get => _editShelfLifeText;
        set => SetProperty(ref _editShelfLifeText, value);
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

    public string NewShelfLifeText
    {
        get => _newShelfLifeText;
        set => SetProperty(ref _newShelfLifeText, value);
    }

    public string NewNote
    {
        get => _newNote;
        set => SetProperty(ref _newNote, value);
    }

    /// <summary>Ошибки последней операции, построчно.</summary>
    public string ValidationSummary
    {
        get => _validationSummary;
        private set => SetProperty(ref _validationSummary, value);
    }

    public RelayCommand AddCommand { get; }

    public RelayCommand SaveChangesCommand { get; }

    public RelayCommand DeleteCommand { get; }

    /// <summary>Перечитывает список цветов из репозитория.</summary>
    public void Reload()
    {
        Flowers.Clear();
        foreach (Flower flower in _flowers.ListAll())
        {
            Flowers.Add(new FlowerItemViewModel(
                flower.Id, flower.Name, flower.PriceKopecks, flower.ShelfLifeDays, flower.Note));
        }
    }

    private void Add()
    {
        string name = NewName.Trim();
        if (!ValidateFields(name, NewPriceText, NewShelfLifeText, excludeId: null))
        {
            return;
        }

        MoneyParser.TryParse(NewPriceText, out long price);
        int.TryParse(NewShelfLifeText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int shelf);

        try
        {
            _flowers.Add(new Flower
            {
                Name = name,
                PriceKopecks = price,
                ShelfLifeDays = shelf,
                Note = NormalizeNote(NewNote),
            });
        }
        catch (DbUpdateException)
        {
            // Страховка на случай, если база изменилась между проверкой
            // и записью: уникальность имени держит и индекс.
            ValidationSummary = $"Цветок «{name}» уже есть в справочнике.";
            return;
        }

        NewName = string.Empty;
        NewPriceText = string.Empty;
        NewShelfLifeText = string.Empty;
        NewNote = string.Empty;
        ValidationSummary = string.Empty;
        Reload();
    }

    private void SaveChanges()
    {
        if (SelectedFlower is null)
        {
            return;
        }

        string name = EditName.Trim();
        if (!ValidateFields(name, EditPriceText, EditShelfLifeText, excludeId: SelectedFlower.Id))
        {
            return;
        }

        MoneyParser.TryParse(EditPriceText, out long price);
        int.TryParse(EditShelfLifeText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int shelf);

        try
        {
            _flowers.Update(new Flower
            {
                Id = SelectedFlower.Id,
                Name = name,
                PriceKopecks = price,
                ShelfLifeDays = shelf,
                Note = NormalizeNote(EditNote),
            });
        }
        catch (DbUpdateException)
        {
            ValidationSummary = $"Цветок «{name}» уже есть в справочнике.";
            return;
        }

        ValidationSummary = string.Empty;
        long selectedId = SelectedFlower.Id;
        Reload();
        SelectedFlower = Flowers.FirstOrDefault(f => f.Id == selectedId);
    }

    private void Delete()
    {
        if (SelectedFlower is null)
        {
            return;
        }

        DeleteResult result = _flowers.Delete(SelectedFlower.Id);
        switch (result.Outcome)
        {
            case DeleteOutcome.Deleted:
                ValidationSummary = string.Empty;
                Reload();
                SelectedFlower = null;
                break;
            case DeleteOutcome.InUse:
                ValidationSummary = $"Удаление запрещено: {result.Reason}.";
                break;
            default:
                ValidationSummary = "Цветок уже удалён.";
                Reload();
                SelectedFlower = null;
                break;
        }
    }

    private bool ValidateFields(string name, string priceText, string shelfLifeText, long? excludeId)
    {
        if (name.Length == 0)
        {
            ValidationSummary = "Введите название цветка.";
            return false;
        }

        if (!MoneyParser.TryParse(priceText, out _))
        {
            ValidationSummary = "Цена — число рублей, например 150,50.";
            return false;
        }

        if (!int.TryParse(
                shelfLifeText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int shelf)
            || shelf <= 0)
        {
            ValidationSummary = "Срок хранения — целое число дней больше нуля.";
            return false;
        }

        if (NameExists(name, excludeId))
        {
            ValidationSummary = $"Цветок «{name}» уже есть в справочнике.";
            return false;
        }

        return true;
    }

    private bool NameExists(string name, long? excludeId) =>
        _flowers.ListAll().Any(f =>
            f.Id != excludeId
            && string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));

    private static string? NormalizeNote(string note)
    {
        string trimmed = note.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    /// <summary>Строка списка цветов.</summary>
    public sealed record FlowerItemViewModel(
        long Id, string Name, long PriceKopecks, int ShelfLifeDays, string? Note)
    {
        public string PriceText => MoneyText.Format(PriceKopecks);

        public string ShelfLifeText => $"{ShelfLifeDays} дн.";

        public string NoteText => string.IsNullOrWhiteSpace(Note) ? "—" : Note;
    }
}
