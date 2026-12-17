using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт справочника упаковки: необязательный поставщик,
/// список «без поставщика», цена, изменение и удаление с защитой.
/// </summary>
public class PackagingViewModelContractTests
{
    private readonly FakePackagingRepository _packaging = new();
    private readonly FakeSupplierRepository _suppliers = new();

    private PackagingViewModel Create() => new(_packaging, _suppliers);

    [Fact]
    public void SupplierOptions_FirstIsWithoutSupplier_ThenSuppliers()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        _suppliers.Suppliers.Add(new Supplier { Id = 2, Name = "Альфа" });

        PackagingViewModel viewModel = Create();

        Assert.Equal(3, viewModel.SupplierOptions.Count);
        Assert.Null(viewModel.SupplierOptions[0].Id);
        Assert.Equal("— без поставщика —", viewModel.SupplierOptions[0].Name);
        Assert.Equal("Альфа", viewModel.SupplierOptions[1].Name);
        Assert.Equal(2, viewModel.SupplierOptions[1].Id);
        Assert.Equal("Теплица № 1", viewModel.SupplierOptions[2].Name);
        Assert.Equal(1, viewModel.SupplierOptions[2].Id);
        Assert.Equal(viewModel.SupplierOptions[0], viewModel.NewSupplier);
    }

    [Fact]
    public void Add_WithSupplier_SavesSupplierIdAndResetsSupplierSelection()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        PackagingViewModel viewModel = Create();
        viewModel.NewName = "Крафт";
        viewModel.NewPriceText = "120,00";
        viewModel.NewNote = "крафт-бумага";
        viewModel.NewSupplier = viewModel.SupplierOptions.Single(o => o.Id == 1);

        viewModel.AddCommand.Execute(null);

        Packaging saved = Assert.Single(_packaging.Packagings);
        Assert.Equal("Крафт", saved.Name);
        Assert.Equal(120_00, saved.PriceKopecks);
        Assert.Equal(1, saved.SupplierId);
        Assert.Equal("крафт-бумага", saved.Note);

        PackagingViewModel.PackagingItemViewModel row =
            Assert.Single(viewModel.Packaging);
        Assert.Equal("Теплица № 1", row.SupplierText);
        Assert.Equal("120,00 ₽", row.PriceText);

        Assert.Equal(string.Empty, viewModel.NewName);
        Assert.Equal(string.Empty, viewModel.NewPriceText);
        Assert.Equal(string.Empty, viewModel.NewNote);
        Assert.Null(viewModel.NewSupplier?.Id);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Add_WithoutSupplier_SavesNullSupplierIdAndShowsDash()
    {
        PackagingViewModel viewModel = Create();
        viewModel.NewName = "Плёнка";
        viewModel.NewPriceText = "50";

        viewModel.AddCommand.Execute(null);

        Packaging saved = Assert.Single(_packaging.Packagings);
        Assert.Equal("Плёнка", saved.Name);
        Assert.Equal(50_00, saved.PriceKopecks);
        Assert.Null(saved.SupplierId);
        Assert.Equal("—", Assert.Single(viewModel.Packaging).SupplierText);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Reload_PackagingWithoutSupplier_ShowsDashInSupplierText()
    {
        _packaging.Packagings.Add(new Packaging
        {
            Id = 1, Name = "Плёнка", PriceKopecks = 50_00, SupplierId = null,
        });

        PackagingViewModel viewModel = Create();

        PackagingViewModel.PackagingItemViewModel row =
            Assert.Single(viewModel.Packaging);
        Assert.Equal("Плёнка", row.Name);
        Assert.Equal("50,00 ₽", row.PriceText);
        Assert.Equal("—", row.SupplierText);
        Assert.Equal("—", row.NoteText);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("-5")]
    public void Add_BadPrice_ShowsErrorAndLeavesRepositoryUnchanged(string price)
    {
        PackagingViewModel viewModel = Create();
        viewModel.NewName = "Плёнка";
        viewModel.NewPriceText = price;

        viewModel.AddCommand.Execute(null);

        Assert.Empty(_packaging.Packagings);
        Assert.Empty(viewModel.Packaging);
        Assert.Contains("Цена", viewModel.ValidationSummary);
    }

    [Fact]
    public void SaveChanges_ChangesPrice_AndKeepsSelection()
    {
        _packaging.Packagings.Add(new Packaging
        {
            Id = 1, Name = "Крафт", PriceKopecks = 120_00,
        });
        PackagingViewModel viewModel = Create();
        viewModel.SelectedPackaging = Assert.Single(viewModel.Packaging);
        Assert.Equal("120,00", viewModel.EditPriceText);

        viewModel.EditName = "Крафт большой";
        viewModel.EditPriceText = "150,50";
        viewModel.SaveChangesCommand.Execute(null);

        Packaging updated = Assert.Single(_packaging.Packagings);
        Assert.Equal("Крафт большой", updated.Name);
        Assert.Equal(150_50, updated.PriceKopecks);

        Assert.NotNull(viewModel.SelectedPackaging);
        Assert.Equal("Крафт большой", viewModel.SelectedPackaging!.Name);
        Assert.Equal(150_50, viewModel.SelectedPackaging.PriceKopecks);
        Assert.Equal("150,50 ₽", viewModel.SelectedPackaging.PriceText);
        Assert.Equal("150,50", viewModel.EditPriceText);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_InUse_ShowsForbiddenWithReasonAndKeepsRecord()
    {
        _packaging.Packagings.Add(new Packaging
        {
            Id = 1, Name = "Крафт", PriceKopecks = 120_00,
        });
        const string reason = "упаковка используется в букетах";
        _packaging.InUseResult = DeleteResult.InUse(reason);
        PackagingViewModel viewModel = Create();
        viewModel.SelectedPackaging = Assert.Single(viewModel.Packaging);

        viewModel.DeleteCommand.Execute(null);

        Assert.Single(_packaging.Packagings);
        Assert.Single(viewModel.Packaging);
        Assert.NotNull(viewModel.SelectedPackaging);
        Assert.Contains("Удаление запрещено", viewModel.ValidationSummary);
        Assert.Contains("букетах", viewModel.ValidationSummary);
    }
}
