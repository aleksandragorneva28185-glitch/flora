using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>Справочник поставщиков: добавление, изменение, удаление с защитой.</summary>
public class SuppliersViewModelTests
{
    private readonly FakeSupplierRepository _suppliers = new();

    private SuppliersViewModel Create() => new(_suppliers);

    [Fact]
    public void Add_Valid_AddsSupplier_AndClearsFields()
    {
        SuppliersViewModel viewModel = Create();
        viewModel.NewName = "Теплица № 1";
        viewModel.NewPhone = "+7 900 000-00-00";
        viewModel.NewNote = "розы и тюльпаны";

        viewModel.AddCommand.Execute(null);

        Supplier supplier = Assert.Single(_suppliers.Suppliers);
        Assert.Equal("Теплица № 1", supplier.Name);
        Assert.Equal("+7 900 000-00-00", supplier.Phone);
        Assert.Single(viewModel.Suppliers);
        Assert.Equal(string.Empty, viewModel.NewName);
        Assert.Equal(string.Empty, viewModel.NewPhone);
        Assert.Equal(string.Empty, viewModel.NewNote);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Add_EmptyName_ShowsError()
    {
        SuppliersViewModel viewModel = Create();
        viewModel.AddCommand.Execute(null);

        Assert.Empty(_suppliers.Suppliers);
        Assert.Contains("название", viewModel.ValidationSummary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Add_DuplicateName_ShowsError()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        SuppliersViewModel viewModel = Create();
        viewModel.NewName = "Теплица № 1";

        viewModel.AddCommand.Execute(null);

        Assert.Single(_suppliers.Suppliers);
        Assert.Contains("уже есть", viewModel.ValidationSummary);
    }

    [Fact]
    public void SaveChanges_UpdatesSelectedSupplier()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1", Phone = "+7 900 000-00-00" });
        SuppliersViewModel viewModel = Create();
        viewModel.SelectedSupplier = Assert.Single(viewModel.Suppliers);
        Assert.Equal("+7 900 000-00-00", viewModel.EditPhone);
        viewModel.EditName = "Теплица № 2";
        viewModel.EditPhone = "+7 900 111-11-11";

        viewModel.SaveChangesCommand.Execute(null);

        Supplier updated = Assert.Single(_suppliers.Suppliers);
        Assert.Equal("Теплица № 2", updated.Name);
        Assert.Equal("+7 900 111-11-11", updated.Phone);
    }

    [Fact]
    public void Delete_InUse_ShowsReason_AndKeepsRecord()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        _suppliers.InUseResult = DeleteResult.InUse("поставщик используется в поступлениях или упаковке");
        SuppliersViewModel viewModel = Create();
        viewModel.SelectedSupplier = Assert.Single(viewModel.Suppliers);

        viewModel.DeleteCommand.Execute(null);

        Assert.Single(_suppliers.Suppliers);
        Assert.Contains("Удаление запрещено", viewModel.ValidationSummary);
        Assert.Contains("поступлениях", viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_Free_RemovesAndClearsSelection()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Свободный" });
        SuppliersViewModel viewModel = Create();
        viewModel.SelectedSupplier = Assert.Single(viewModel.Suppliers);

        viewModel.DeleteCommand.Execute(null);

        Assert.Empty(_suppliers.Suppliers);
        Assert.Null(viewModel.SelectedSupplier);
    }
}
