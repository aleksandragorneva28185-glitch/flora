using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт справочника цветов: добавление с ценой в копейках,
/// валидация, редактирование через FormatForEdit, удаление с защитой.
/// </summary>
public class FlowersViewModelContractTests
{
    private readonly FakeFlowerRepository _flowers = new();

    private FlowersViewModel Create() => new(_flowers);

    [Fact]
    public void Add_ValidFields_AddsFlowerInKopecksClearsFieldsAndValidation()
    {
        FlowersViewModel viewModel = Create();
        viewModel.NewName = "Роза";
        viewModel.NewPriceText = "150,50";
        viewModel.NewShelfLifeText = "7";
        viewModel.NewNote = "класс А";

        viewModel.AddCommand.Execute(null);

        Flower flower = Assert.Single(_flowers.Flowers);
        Assert.Equal("Роза", flower.Name);
        Assert.Equal(150_50, flower.PriceKopecks);
        Assert.Equal(7, flower.ShelfLifeDays);
        Assert.Equal("класс А", flower.Note);

        FlowerItemViewModelAssertions(viewModel);

        Assert.Equal(string.Empty, viewModel.NewName);
        Assert.Equal(string.Empty, viewModel.NewPriceText);
        Assert.Equal(string.Empty, viewModel.NewShelfLifeText);
        Assert.Equal(string.Empty, viewModel.NewNote);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    private static void FlowerItemViewModelAssertions(FlowersViewModel viewModel)
    {
        FlowersViewModel.FlowerItemViewModel row = Assert.Single(viewModel.Flowers);
        Assert.Equal("Роза", row.Name);
        Assert.Equal("150,50 ₽", row.PriceText);
        Assert.Equal("7 дн.", row.ShelfLifeText);
        Assert.Equal("класс А", row.NoteText);
    }

    [Fact]
    public void Add_EmptyName_ShowsErrorAndLeavesRepositoryUnchanged()
    {
        FlowersViewModel viewModel = Create();
        viewModel.NewName = string.Empty;
        viewModel.NewPriceText = "150";
        viewModel.NewShelfLifeText = "7";

        viewModel.AddCommand.Execute(null);

        Assert.Empty(_flowers.Flowers);
        Assert.Empty(viewModel.Flowers);
        Assert.Contains("название", viewModel.ValidationSummary, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("-5")]
    public void Add_BadPrice_ShowsErrorAndLeavesRepositoryUnchanged(string price)
    {
        FlowersViewModel viewModel = Create();
        viewModel.NewName = "Роза";
        viewModel.NewPriceText = price;
        viewModel.NewShelfLifeText = "7";

        viewModel.AddCommand.Execute(null);

        Assert.Empty(_flowers.Flowers);
        Assert.Empty(viewModel.Flowers);
        Assert.Contains("Цена", viewModel.ValidationSummary);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("")]
    public void Add_BadShelfLife_ShowsErrorAndLeavesRepositoryUnchanged(string shelfLife)
    {
        FlowersViewModel viewModel = Create();
        viewModel.NewName = "Роза";
        viewModel.NewPriceText = "150";
        viewModel.NewShelfLifeText = shelfLife;

        viewModel.AddCommand.Execute(null);

        Assert.Empty(_flowers.Flowers);
        Assert.Empty(viewModel.Flowers);
        Assert.Contains("Срок хранения", viewModel.ValidationSummary);
    }

    [Fact]
    public void Add_DuplicateNameInOtherCase_ShowsErrorAndLeavesRepositoryUnchanged()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        FlowersViewModel viewModel = Create();
        viewModel.NewName = "роза";
        viewModel.NewPriceText = "200";
        viewModel.NewShelfLifeText = "5";

        viewModel.AddCommand.Execute(null);

        Flower original = Assert.Single(_flowers.Flowers);
        Assert.Equal("Роза", original.Name);
        Assert.Equal(150_00, original.PriceKopecks);
        Assert.Equal(7, original.ShelfLifeDays);
        Assert.Contains("уже есть", viewModel.ValidationSummary);
    }

    [Fact]
    public void SelectedFlower_FillsEditFieldsWithFormattedPriceShelfLifeAndNote()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_50,
            ShelfLifeDays = 7, Note = "класс А",
        });
        FlowersViewModel viewModel = Create();

        viewModel.SelectedFlower = Assert.Single(viewModel.Flowers);

        Assert.Equal("Роза", viewModel.EditName);
        Assert.Equal(MoneyText.FormatForEdit(150_50), viewModel.EditPriceText);
        Assert.Equal("150,50", viewModel.EditPriceText);
        Assert.Equal("7", viewModel.EditShelfLifeText);
        Assert.Equal("класс А", viewModel.EditNote);
        Assert.True(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.True(viewModel.DeleteCommand.CanExecute(null));
    }

    [Fact]
    public void SaveChanges_UpdatesSelectedFlower_AndKeepsSelection()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_50,
            ShelfLifeDays = 7, Note = "класс А",
        });
        FlowersViewModel viewModel = Create();
        viewModel.SelectedFlower = Assert.Single(viewModel.Flowers);
        Assert.Equal("150,50", viewModel.EditPriceText);

        viewModel.EditName = "Роза красная";
        viewModel.EditPriceText = "180,25";
        viewModel.EditShelfLifeText = "10";
        viewModel.EditNote = "класс Б";
        viewModel.SaveChangesCommand.Execute(null);

        Flower updated = Assert.Single(_flowers.Flowers);
        Assert.Equal("Роза красная", updated.Name);
        Assert.Equal(180_25, updated.PriceKopecks);
        Assert.Equal(10, updated.ShelfLifeDays);
        Assert.Equal("класс Б", updated.Note);

        Assert.NotNull(viewModel.SelectedFlower);
        Assert.Equal(1, viewModel.SelectedFlower!.Id);
        Assert.Equal("Роза красная", viewModel.SelectedFlower.Name);
        Assert.Equal("Роза красная", viewModel.EditName);
        Assert.Equal("180,25", viewModel.EditPriceText);
        Assert.Equal("10", viewModel.EditShelfLifeText);
        Assert.Equal("класс Б", viewModel.EditNote);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void SaveChanges_EmptyName_ShowsErrorAndKeepsOriginalValues()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        FlowersViewModel viewModel = Create();
        viewModel.SelectedFlower = Assert.Single(viewModel.Flowers);
        viewModel.EditName = string.Empty;

        viewModel.SaveChangesCommand.Execute(null);

        Flower original = Assert.Single(_flowers.Flowers);
        Assert.Equal("Роза", original.Name);
        Assert.Equal(150_00, original.PriceKopecks);
        Assert.Equal(7, original.ShelfLifeDays);
        Assert.Contains("название", viewModel.ValidationSummary, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(viewModel.SelectedFlower);
    }

    [Fact]
    public void Delete_Free_RemovesFlowerAndClearsSelection()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 5,
        });
        FlowersViewModel viewModel = Create();
        viewModel.SelectedFlower = Assert.Single(viewModel.Flowers);

        viewModel.DeleteCommand.Execute(null);

        Assert.Empty(_flowers.Flowers);
        Assert.Empty(viewModel.Flowers);
        Assert.Null(viewModel.SelectedFlower);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_InUse_ShowsForbiddenWithReasonAndKeepsRecord()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        const string reason = "цветок используется в поступлениях или букетах";
        _flowers.InUseResult = DeleteResult.InUse(reason);
        FlowersViewModel viewModel = Create();
        viewModel.SelectedFlower = Assert.Single(viewModel.Flowers);

        viewModel.DeleteCommand.Execute(null);

        Assert.Single(_flowers.Flowers);
        Assert.Single(viewModel.Flowers);
        Assert.NotNull(viewModel.SelectedFlower);
        Assert.Contains("Удаление запрещено", viewModel.ValidationSummary);
        Assert.Contains(reason, viewModel.ValidationSummary);
    }

    [Fact]
    public void SaveAndDeleteCommands_WithoutSelection_AreDisabled()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        FlowersViewModel viewModel = Create();

        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.DeleteCommand.CanExecute(null));
        Assert.True(viewModel.AddCommand.CanExecute(null));

        viewModel.SelectedFlower = Assert.Single(viewModel.Flowers);
        Assert.True(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.True(viewModel.DeleteCommand.CanExecute(null));

        viewModel.SelectedFlower = null;
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.DeleteCommand.CanExecute(null));
    }
}
