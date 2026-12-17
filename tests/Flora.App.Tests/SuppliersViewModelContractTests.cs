using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт справочника поставщиков: добавление, уникальность,
/// изменение и удаление с защитой истории.
/// </summary>
public class SuppliersViewModelContractTests
{
    private readonly FakeSupplierRepository _suppliers = new();

    private SuppliersViewModel Create() => new(_suppliers);

    [Fact]
    public void Add_ValidFields_AddsSupplierAndClearsFields()
    {
        SuppliersViewModel viewModel = Create();
        viewModel.NewName = "Теплица № 1";
        viewModel.NewPhone = "+7 900 000-00-00";
        viewModel.NewNote = "розы и тюльпаны";

        viewModel.AddCommand.Execute(null);

        Supplier supplier = Assert.Single(_suppliers.Suppliers);
        Assert.Equal("Теплица № 1", supplier.Name);
        Assert.Equal("+7 900 000-00-00", supplier.Phone);
        Assert.Equal("розы и тюльпаны", supplier.Note);

        SuppliersViewModel.SupplierItemViewModel row = Assert.Single(viewModel.Suppliers);
        Assert.Equal("Теплица № 1", row.Name);
        Assert.Equal("+7 900 000-00-00", row.PhoneText);
        Assert.Equal("розы и тюльпаны", row.NoteText);

        Assert.Equal(string.Empty, viewModel.NewName);
        Assert.Equal(string.Empty, viewModel.NewPhone);
        Assert.Equal(string.Empty, viewModel.NewNote);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Add_EmptyName_ShowsErrorAndLeavesRepositoryUnchanged()
    {
        SuppliersViewModel viewModel = Create();
        viewModel.NewName = string.Empty;

        viewModel.AddCommand.Execute(null);

        Assert.Empty(_suppliers.Suppliers);
        Assert.Empty(viewModel.Suppliers);
        Assert.Contains("название", viewModel.ValidationSummary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Add_DuplicateNameInOtherCase_ShowsErrorAndLeavesRepositoryUnchanged()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        SuppliersViewModel viewModel = Create();
        viewModel.NewName = "теплица № 1";

        viewModel.AddCommand.Execute(null);

        Supplier original = Assert.Single(_suppliers.Suppliers);
        Assert.Equal("Теплица № 1", original.Name);
        Assert.Contains("уже есть", viewModel.ValidationSummary);
    }

    [Fact]
    public void SaveChanges_UpdatesSelectedSupplier_AndKeepsSelection()
    {
        _suppliers.Suppliers.Add(new Supplier
        {
            Id = 1, Name = "Теплица № 1", Phone = "+7 900 000-00-00", Note = "розы",
        });
        SuppliersViewModel viewModel = Create();
        viewModel.SelectedSupplier = Assert.Single(viewModel.Suppliers);

        viewModel.EditName = "Теплица № 2";
        viewModel.EditPhone = "+7 900 111-11-11";
        viewModel.EditNote = "тюльпаны";
        viewModel.SaveChangesCommand.Execute(null);

        Supplier updated = Assert.Single(_suppliers.Suppliers);
        Assert.Equal("Теплица № 2", updated.Name);
        Assert.Equal("+7 900 111-11-11", updated.Phone);
        Assert.Equal("тюльпаны", updated.Note);

        Assert.NotNull(viewModel.SelectedSupplier);
        Assert.Equal("Теплица № 2", viewModel.SelectedSupplier!.Name);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_InUse_ShowsForbiddenWithReasonAndKeepsRecord()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        const string reason = "поставщик используется в поступлениях или упаковке";
        _suppliers.InUseResult = DeleteResult.InUse(reason);
        SuppliersViewModel viewModel = Create();
        viewModel.SelectedSupplier = Assert.Single(viewModel.Suppliers);

        viewModel.DeleteCommand.Execute(null);

        Assert.Single(_suppliers.Suppliers);
        Assert.Single(viewModel.Suppliers);
        Assert.NotNull(viewModel.SelectedSupplier);
        Assert.Contains("Удаление запрещено", viewModel.ValidationSummary);
        Assert.Contains("поступлениях", viewModel.ValidationSummary);
        Assert.Contains("упаковке", viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_Free_RemovesSupplierAndClearsSelection()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Свободный" });
        SuppliersViewModel viewModel = Create();
        viewModel.SelectedSupplier = Assert.Single(viewModel.Suppliers);

        viewModel.DeleteCommand.Execute(null);

        Assert.Empty(_suppliers.Suppliers);
        Assert.Empty(viewModel.Suppliers);
        Assert.Null(viewModel.SelectedSupplier);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }
}
