using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>Справочник цветов: добавление, изменение, удаление с защитой истории.</summary>
public class FlowersViewModelTests
{
    private readonly FakeFlowerRepository _flowers = new();

    private FlowersViewModel Create() => new(_flowers);

    [Fact]
    public void Add_Valid_AddsFlower_AndClearsFields()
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
        Assert.Equal("150,50 ₽", Assert.Single(viewModel.Flowers).PriceText);
        Assert.Equal(string.Empty, viewModel.NewName);
        Assert.Equal(string.Empty, viewModel.NewPriceText);
        Assert.Equal(string.Empty, viewModel.NewShelfLifeText);
        Assert.Equal(string.Empty, viewModel.NewNote);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Add_EmptyName_ShowsError()
    {
        FlowersViewModel viewModel = Create();
        viewModel.NewPriceText = "150";
        viewModel.NewShelfLifeText = "7";

        viewModel.AddCommand.Execute(null);

        Assert.Empty(_flowers.Flowers);
        Assert.Contains("название", viewModel.ValidationSummary, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("-5")]
    public void Add_BadPrice_ShowsError(string price)
    {
        FlowersViewModel viewModel = Create();
        viewModel.NewName = "Роза";
        viewModel.NewPriceText = price;
        viewModel.NewShelfLifeText = "7";

        viewModel.AddCommand.Execute(null);

        Assert.Empty(_flowers.Flowers);
        Assert.Contains("Цена", viewModel.ValidationSummary);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("")]
    public void Add_BadShelfLife_ShowsError(string shelfLife)
    {
        FlowersViewModel viewModel = Create();
        viewModel.NewName = "Роза";
        viewModel.NewPriceText = "150";
        viewModel.NewShelfLifeText = shelfLife;

        viewModel.AddCommand.Execute(null);

        Assert.Empty(_flowers.Flowers);
        Assert.Contains("Срок хранения", viewModel.ValidationSummary);
    }

    [Fact]
    public void Add_DuplicateName_ShowsError()
    {
        _flowers.Flowers.Add(new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        FlowersViewModel viewModel = Create();
        viewModel.NewName = "роза";
        viewModel.NewPriceText = "200";
        viewModel.NewShelfLifeText = "5";

        viewModel.AddCommand.Execute(null);

        Assert.Single(_flowers.Flowers);
        Assert.Contains("уже есть", viewModel.ValidationSummary);
    }

    [Fact]
    public void SaveChanges_UpdatesSelectedFlower()
    {
        _flowers.Flowers.Add(new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        FlowersViewModel viewModel = Create();
        viewModel.SelectedFlower = Assert.Single(viewModel.Flowers);
        Assert.Equal("150,00", viewModel.EditPriceText);
        viewModel.EditName = "Роза красная";
        viewModel.EditPriceText = "180";
        viewModel.EditShelfLifeText = "10";
        viewModel.EditNote = "класс А";

        viewModel.SaveChangesCommand.Execute(null);

        Flower updated = Assert.Single(_flowers.Flowers);
        Assert.Equal("Роза красная", updated.Name);
        Assert.Equal(180_00, updated.PriceKopecks);
        Assert.Equal(10, updated.ShelfLifeDays);
        Assert.Equal("класс А", updated.Note);
        Assert.Equal("Роза красная", viewModel.SelectedFlower!.Name);
    }

    [Fact]
    public void Delete_Free_RemovesAndClearsSelection()
    {
        _flowers.Flowers.Add(new Flower { Id = 1, Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 5 });
        FlowersViewModel viewModel = Create();
        viewModel.SelectedFlower = Assert.Single(viewModel.Flowers);

        viewModel.DeleteCommand.Execute(null);

        Assert.Empty(_flowers.Flowers);
        Assert.Empty(viewModel.Flowers);
        Assert.Null(viewModel.SelectedFlower);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_InUse_ShowsReason_AndKeepsRecord()
    {
        _flowers.Flowers.Add(new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        _flowers.InUseResult = DeleteResult.InUse("цветок используется в поступлениях или букетах");
        FlowersViewModel viewModel = Create();
        viewModel.SelectedFlower = Assert.Single(viewModel.Flowers);

        viewModel.DeleteCommand.Execute(null);

        Assert.Single(_flowers.Flowers);
        Assert.Contains("Удаление запрещено", viewModel.ValidationSummary);
        Assert.Contains("поступлениях", viewModel.ValidationSummary);
    }

    [Fact]
    public void Commands_Disabled_WithoutSelection()
    {
        FlowersViewModel viewModel = Create();

        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.DeleteCommand.CanExecute(null));
        Assert.True(viewModel.AddCommand.CanExecute(null));
    }
}
