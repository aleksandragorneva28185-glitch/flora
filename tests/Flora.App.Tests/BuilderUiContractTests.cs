using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт команды конструктора в главном окне: ShowBuilderCommand
/// вызывает IDialogService.ShowBuilder и перечитывает каталог букетов.
/// </summary>
public class BuilderUiContractTests
{
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };
    private readonly FakeDialogService _dialogs = new();

    private MainViewModel Create() =>
        new(_bouquets, _batches, _flowers, _settings, _clock, _dialogs);

    private void Seed()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 10, Remaining = 10,
            ExpiresOn = new DateOnly(2026, 12, 25),
        });
    }

    [Fact]
    public void ShowBuilderCommand_CallsDialogAndReloadsAddedCustomBouquet()
    {
        Seed();
        MainViewModel viewModel = Create();
        Assert.Empty(viewModel.Bouquets);
        Assert.True(viewModel.ShowBuilderCommand.CanExecute(null));

        // Диалог конструктора сохранил букет «в сборке» — после закрытия
        // главное окно должно перечитать каталог и посчитать цену по остаткам.
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Сборка",
            Kind = BouquetKind.Custom,
            Items = { new BouquetItem { FlowerId = 1, Quantity = 2 } },
        });
        viewModel.ShowBuilderCommand.Execute(null);

        Assert.Equal(1, _dialogs.BuilderShown);
        BouquetRowViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("Сборка", row.Name);
        Assert.Equal("в сборке", row.KindText);
        Assert.Equal("300,00 ₽", row.PriceText);
        Assert.Equal("Букетов: 1, партий с остатком: 1", viewModel.StatusText);
    }

    [Fact]
    public void ShowBuilderCommand_ExecutedTwice_CallsDialogAndReloadsEachTime()
    {
        MainViewModel viewModel = Create();

        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Первая", Kind = BouquetKind.Custom,
        });
        viewModel.ShowBuilderCommand.Execute(null);
        Assert.Equal(1, _dialogs.BuilderShown);
        Assert.Single(viewModel.Bouquets);

        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 2, Name = "Вторая", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
        });
        viewModel.ShowBuilderCommand.Execute(null);

        Assert.Equal(2, _dialogs.BuilderShown);
        Assert.Equal(2, viewModel.Bouquets.Count);
        Assert.Equal("Букетов: 2, партий с остатком: 0", viewModel.StatusText);
    }
}
