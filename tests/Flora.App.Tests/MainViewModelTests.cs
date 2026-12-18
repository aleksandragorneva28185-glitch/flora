using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Главное окно: каталог букетов и панель сроков. Модель представления
/// проверяется без интерфейса — на фейках репозиториев.
/// </summary>
public class MainViewModelTests
{
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new();
    private readonly FakeDialogService _dialogs = new();

    private MainViewModel Create() => new(_bouquets, _batches, _flowers, _settings, _clock, _dialogs);

    private Flower SeedFlower(long id, string name)
    {
        var flower = new Flower { Id = id, Name = name, PriceKopecks = 150_00, ShelfLifeDays = 7 };
        _flowers.Flowers.Add(flower);
        return flower;
    }

    [Fact]
    public void Reload_ShowsBouquetWithCompositionPackagingAndPrice()
    {
        Flower rose = SeedFlower(1, "Роза");
        Flower chrys = SeedFlower(2, "Хризантема");
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
            Packaging = new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 },
            Items =
            {
                new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 5 },
                new BouquetItem { Flower = chrys, FlowerId = chrys.Id, Quantity = 3 },
            },
        });

        MainViewModel viewModel = Create();

        BouquetRowViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("Нежность", row.Name);
        Assert.Equal("готовый", row.KindText);
        Assert.Equal("Роза ×5, Хризантема ×3", row.CompositionText);
        Assert.Equal("Крафт", row.PackagingText);
        Assert.Equal("2\u00A0500,00 ₽", row.PriceText);
    }

    [Fact]
    public void Reload_CustomBouquetWithoutPrice_ShowsDashes()
    {
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Сборка",
            Kind = BouquetKind.Custom,
        });

        MainViewModel viewModel = Create();

        BouquetRowViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("в сборке", row.KindText);
        Assert.Equal("—", row.CompositionText);
        Assert.Equal("—", row.PackagingText);
        Assert.Equal("—", row.PriceText);
    }

    [Fact]
    public void Reload_Batches_OnlyWithRemaining_OrderedByExpiry()
    {
        Flower rose = SeedFlower(1, "Роза");
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = rose.Id, Quantity = 20, Remaining = 5,
            ExpiresOn = new DateOnly(2026, 12, 10),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = rose.Id, Quantity = 20, Remaining = 20,
            ExpiresOn = new DateOnly(2026, 12, 8),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 3, FlowerId = rose.Id, Quantity = 20, Remaining = 0,
            ExpiresOn = new DateOnly(2026, 12, 1),
        });

        MainViewModel viewModel = Create();

        Assert.Equal(2, viewModel.Batches.Count);
        Assert.Equal(new DateOnly(2026, 12, 8), viewModel.Batches[0].ExpiresOn);
        Assert.Equal("08.12.2026", viewModel.Batches[0].ExpiresText);
        Assert.Equal(20, viewModel.Batches[0].Remaining);
        Assert.Equal("Роза", viewModel.Batches[0].FlowerName);
        Assert.Equal(new DateOnly(2026, 12, 10), viewModel.Batches[1].ExpiresOn);
        Assert.Equal(5, viewModel.Batches[1].Remaining);
    }

    [Fact]
    public void Reload_BatchWithUnknownFlower_ShowsDash()
    {
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 99, Quantity = 5, Remaining = 5,
            ExpiresOn = new DateOnly(2026, 12, 8),
        });

        MainViewModel viewModel = Create();

        Assert.Equal("—", Assert.Single(viewModel.Batches).FlowerName);
    }

    [Fact]
    public void Reload_Empty_ShowsEmptyStateAndCounts()
    {
        MainViewModel viewModel = Create();

        Assert.Empty(viewModel.Bouquets);
        Assert.Empty(viewModel.Batches);
        Assert.False(viewModel.HasBouquets);
        Assert.True(viewModel.NoBouquets);
        Assert.False(viewModel.HasBatches);
        Assert.True(viewModel.NoBatches);
        Assert.Equal("Букетов: 0, партий с остатком: 0", viewModel.StatusText);
    }

    [Fact]
    public void RefreshCommand_ReloadsNewDataFromStorage()
    {
        MainViewModel viewModel = Create();
        Assert.True(viewModel.NoBouquets);

        _bouquets.Bouquets.Add(new Bouquet { Id = 1, Name = "Нежность", Kind = BouquetKind.Ready });
        viewModel.RefreshCommand.Execute(null);

        Assert.Single(viewModel.Bouquets);
        Assert.False(viewModel.NoBouquets);
        Assert.Equal("Букетов: 1, партий с остатком: 0", viewModel.StatusText);
    }

    [Fact]
    public void Reload_RaisesPropertyChanged_ForStateProperties()
    {
        MainViewModel viewModel = Create();
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Данные изменились — значит, меняется и статус («Букетов: 0» →
        // «Букетов: 1»); без изменения SetProperty молчит намеренно.
        _bouquets.Bouquets.Add(new Bouquet { Id = 1, Name = "Нежность", Kind = BouquetKind.Ready });
        viewModel.Reload();

        Assert.Contains(nameof(MainViewModel.HasBouquets), changed);
        Assert.Contains(nameof(MainViewModel.NoBouquets), changed);
        Assert.Contains(nameof(MainViewModel.HasBatches), changed);
        Assert.Contains(nameof(MainViewModel.NoBatches), changed);
        Assert.Contains(nameof(MainViewModel.StatusText), changed);
    }

    [Fact]
    public void ShowCommands_CallDialogService()
    {
        MainViewModel viewModel = Create();

        viewModel.ShowFlowersCommand.Execute(null);
        viewModel.ShowSuppliersCommand.Execute(null);
        viewModel.ShowPackagingCommand.Execute(null);
        viewModel.ShowClientsCommand.Execute(null);
        viewModel.ShowBatchesCommand.Execute(null);
        viewModel.ShowBouquetsCommand.Execute(null);
        viewModel.ShowBuilderCommand.Execute(null);
        viewModel.ShowOrdersCommand.Execute(null);
        viewModel.ShowReportsCommand.Execute(null);
        viewModel.ShowSettingsCommand.Execute(null);

        Assert.Equal(1, _dialogs.FlowersShown);
        Assert.Equal(1, _dialogs.SuppliersShown);
        Assert.Equal(1, _dialogs.PackagingShown);
        Assert.Equal(1, _dialogs.ClientsShown);
        Assert.Equal(1, _dialogs.BatchesShown);
        Assert.Equal(1, _dialogs.BouquetsShown);
        Assert.Equal(1, _dialogs.BuilderShown);
        Assert.Equal(1, _dialogs.OrdersShown);
        Assert.Equal(1, _dialogs.ReportsShown);
        Assert.Equal(1, _dialogs.SettingsShown);
    }

    [Fact]
    public void ShowBatchesCommand_ReloadsAfterDialogCloses()
    {
        MainViewModel viewModel = Create();
        Assert.Empty(viewModel.Batches);

        // Диалог «добавил партию»: после закрытия окна главное обновляется само.
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, Quantity = 10, Remaining = 10,
            ExpiresOn = new DateOnly(2026, 12, 10),
        });

        viewModel.ShowBatchesCommand.Execute(null);

        Assert.Single(viewModel.Batches);
        Assert.Equal("Букетов: 0, партий с остатком: 1", viewModel.StatusText);
    }
}
