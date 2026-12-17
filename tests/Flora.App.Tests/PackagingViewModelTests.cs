using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>Справочник упаковки: цена, поставщик (необязательно), удаление с защитой.</summary>
public class PackagingViewModelTests
{
    private readonly FakePackagingRepository _packaging = new();
    private readonly FakeSupplierRepository _suppliers = new();

    private PackagingViewModel Create() => new(_packaging, _suppliers);

    [Fact]
    public void Options_StartWithoutSupplier_ThenSuppliers()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        PackagingViewModel viewModel = Create();

        Assert.Equal(2, viewModel.SupplierOptions.Count);
        Assert.Null(viewModel.SupplierOptions[0].Id);
        Assert.Equal("Теплица № 1", viewModel.SupplierOptions[1].Name);
        Assert.Equal(viewModel.SupplierOptions[0], viewModel.NewSupplier);
    }

    [Fact]
    public void Add_WithSupplier_SavesSupplierId()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        PackagingViewModel viewModel = Create();
        viewModel.NewName = "Крафт";
        viewModel.NewPriceText = "120,00";
        viewModel.NewSupplier = viewModel.SupplierOptions.Single(o => o.Id == 1);

        viewModel.AddCommand.Execute(null);

        Packaging saved = Assert.Single(_packaging.Packagings);
        Assert.Equal("Крафт", saved.Name);
        Assert.Equal(120_00, saved.PriceKopecks);
        Assert.Equal(1, saved.SupplierId);
        PackagingViewModel.PackagingItemViewModel row = Assert.Single(viewModel.Packaging);
        Assert.Equal("Теплица № 1", row.SupplierText);
        Assert.Equal("120,00 ₽", row.PriceText);
    }

    [Fact]
    public void Add_WithoutSupplier_SavesNull()
    {
        PackagingViewModel viewModel = Create();
        viewModel.NewName = "Плёнка";
        viewModel.NewPriceText = "50";

        viewModel.AddCommand.Execute(null);

        Packaging saved = Assert.Single(_packaging.Packagings);
        Assert.Null(saved.SupplierId);
        Assert.Equal("—", Assert.Single(viewModel.Packaging).SupplierText);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-1")]
    public void Add_BadPrice_ShowsError(string price)
    {
        PackagingViewModel viewModel = Create();
        viewModel.NewName = "Плёнка";
        viewModel.NewPriceText = price;

        viewModel.AddCommand.Execute(null);

        Assert.Empty(_packaging.Packagings);
        Assert.Contains("Цена", viewModel.ValidationSummary);
    }

    [Fact]
    public void SaveChanges_UpdatesSelectedPackaging()
    {
        _packaging.Packagings.Add(new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 });
        PackagingViewModel viewModel = Create();
        viewModel.SelectedPackaging = Assert.Single(viewModel.Packaging);
        Assert.Equal("120,00", viewModel.EditPriceText);
        viewModel.EditName = "Крафт большой";
        viewModel.EditPriceText = "150,50";

        viewModel.SaveChangesCommand.Execute(null);

        Packaging updated = Assert.Single(_packaging.Packagings);
        Assert.Equal("Крафт большой", updated.Name);
        Assert.Equal(150_50, updated.PriceKopecks);
        Assert.Equal("Крафт большой", viewModel.SelectedPackaging!.Name);
    }

    [Fact]
    public void Delete_InUse_ShowsReason_AndKeepsRecord()
    {
        _packaging.Packagings.Add(new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 });
        _packaging.InUseResult = DeleteResult.InUse("упаковка используется в букетах");
        PackagingViewModel viewModel = Create();
        viewModel.SelectedPackaging = Assert.Single(viewModel.Packaging);

        viewModel.DeleteCommand.Execute(null);

        Assert.Single(_packaging.Packagings);
        Assert.Contains("Удаление запрещено", viewModel.ValidationSummary);
        Assert.Contains("букетах", viewModel.ValidationSummary);
    }
}
