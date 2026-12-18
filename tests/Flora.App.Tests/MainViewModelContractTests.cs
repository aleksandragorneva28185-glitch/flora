using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт MainViewModel шага 2: пустое состояние, строки каталога
/// букетов и панели сроков, RefreshCommand, уведомления Reload.
/// </summary>
public class MainViewModelContractTests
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
        var flower = new Flower
        {
            Id = id, Name = name, PriceKopecks = 150_00, ShelfLifeDays = 7,
        };
        _flowers.Flowers.Add(flower);
        return flower;
    }

    [Fact]
    public void EmptyStorage_ShowsEmptyStateFlagsStatusAndEmptyCollections()
    {
        MainViewModel viewModel = Create();

        Assert.True(viewModel.NoBouquets);
        Assert.False(viewModel.HasBouquets);
        Assert.True(viewModel.NoBatches);
        Assert.False(viewModel.HasBatches);
        Assert.Empty(viewModel.Bouquets);
        Assert.Empty(viewModel.Batches);
        Assert.Equal("Букетов: 0, партий с остатком: 0", viewModel.StatusText);
    }

    [Fact]
    public void ReadyBouquetWithItemsAndPackaging_FormatsAllRowFields()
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
    public void CustomBouquetWithoutPricePackagingAndItems_ShowsThreeDashes()
    {
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Сборка",
            Kind = BouquetKind.Custom,
        });

        MainViewModel viewModel = Create();

        BouquetRowViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("Сборка", row.Name);
        Assert.Equal("в сборке", row.KindText);
        Assert.Equal("—", row.CompositionText);
        Assert.Equal("—", row.PackagingText);
        Assert.Equal("—", row.PriceText);
    }

    [Fact]
    public void CompositionWithDuplicateFlowerNames_DoesNotMergeLines_AndKeepsItemOrder()
    {
        Flower roseA = SeedFlower(1, "Роза");
        Flower roseB = SeedFlower(2, "Роза");
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Две розы",
            Kind = BouquetKind.Custom,
            Items =
            {
                new BouquetItem { Flower = roseB, FlowerId = roseB.Id, Quantity = 2 },
                new BouquetItem { Flower = roseA, FlowerId = roseA.Id, Quantity = 5 },
            },
        });

        MainViewModel viewModel = Create();

        BouquetRowViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("Роза ×2, Роза ×5", row.CompositionText);
    }

    [Fact]
    public void Batches_ShowOnlyPositiveRemaining_OrderedByExpiresOnThenId()
    {
        Flower rose = SeedFlower(1, "Роза");
        Flower tulip = SeedFlower(2, "Тюльпан");
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = rose.Id, Quantity = 20, Remaining = 5,
            ExpiresOn = new DateOnly(2026, 12, 10),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = tulip.Id, Quantity = 20, Remaining = 20,
            ExpiresOn = new DateOnly(2026, 12, 8),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 3, FlowerId = rose.Id, Quantity = 10, Remaining = 3,
            ExpiresOn = new DateOnly(2026, 12, 8),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 4, FlowerId = rose.Id, Quantity = 8, Remaining = 0,
            ExpiresOn = new DateOnly(2026, 12, 5),
        });

        MainViewModel viewModel = Create();

        Assert.Equal(
            new[] { "Тюльпан", "Роза", "Роза" },
            viewModel.Batches.Select(b => b.FlowerName).ToArray());
        Assert.Equal(
            new[] { 20, 3, 5 },
            viewModel.Batches.Select(b => b.Remaining).ToArray());
        Assert.Equal(
            new[] { "08.12.2026", "08.12.2026", "10.12.2026" },
            viewModel.Batches.Select(b => b.ExpiresText).ToArray());
    }

    [Fact]
    public void BatchWithUnknownFlower_ShowsDash_AndExpiresTextIsDdMmYyyy()
    {
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 99, Quantity = 7, Remaining = 7,
            ExpiresOn = new DateOnly(2026, 12, 8),
        });

        MainViewModel viewModel = Create();

        BatchRowViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal("—", row.FlowerName);
        Assert.Equal(7, row.Remaining);
        Assert.Equal(new DateOnly(2026, 12, 8), row.ExpiresOn);
        Assert.Equal("08.12.2026", row.ExpiresText);
    }

    [Fact]
    public void RefreshCommand_AfterAddingData_ReloadsCollectionsAndStatus_CanExecuteTrue()
    {
        MainViewModel viewModel = Create();
        Assert.True(viewModel.RefreshCommand.CanExecute(null));
        Assert.Empty(viewModel.Bouquets);
        Assert.Empty(viewModel.Batches);

        Flower rose = SeedFlower(1, "Роза");
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = rose.Id, Quantity = 20, Remaining = 4,
            ExpiresOn = new DateOnly(2026, 12, 8),
        });

        viewModel.RefreshCommand.Execute(null);

        Assert.Single(viewModel.Bouquets);
        Assert.Single(viewModel.Batches);
        Assert.False(viewModel.NoBouquets);
        Assert.False(viewModel.NoBatches);
        Assert.Equal("Букетов: 1, партий с остатком: 1", viewModel.StatusText);
        Assert.True(viewModel.RefreshCommand.CanExecute(null));
    }

    [Fact]
    public void Reload_WhenDataAppearsAndDisappears_TogglesFlagsAndRaisesAllStateNotifications()
    {
        MainViewModel viewModel = Create();
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        Flower rose = SeedFlower(1, "Роза");

        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Нежность", Kind = BouquetKind.Ready,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = rose.Id, Quantity = 10, Remaining = 10,
            ExpiresOn = new DateOnly(2026, 12, 8),
        });
        viewModel.Reload();

        Assert.True(viewModel.HasBouquets);
        Assert.False(viewModel.NoBouquets);
        Assert.True(viewModel.HasBatches);
        Assert.False(viewModel.NoBatches);
        Assert.Equal("Букетов: 1, партий с остатком: 1", viewModel.StatusText);
        Assert.Contains(nameof(MainViewModel.HasBouquets), changed);
        Assert.Contains(nameof(MainViewModel.NoBouquets), changed);
        Assert.Contains(nameof(MainViewModel.HasBatches), changed);
        Assert.Contains(nameof(MainViewModel.NoBatches), changed);
        Assert.Contains(nameof(MainViewModel.StatusText), changed);

        changed.Clear();
        _bouquets.Bouquets.Clear();
        _batches.Batches.Clear();
        viewModel.Reload();

        Assert.False(viewModel.HasBouquets);
        Assert.True(viewModel.NoBouquets);
        Assert.False(viewModel.HasBatches);
        Assert.True(viewModel.NoBatches);
        Assert.Equal("Букетов: 0, партий с остатком: 0", viewModel.StatusText);
        Assert.Contains(nameof(MainViewModel.HasBouquets), changed);
        Assert.Contains(nameof(MainViewModel.NoBouquets), changed);
        Assert.Contains(nameof(MainViewModel.HasBatches), changed);
        Assert.Contains(nameof(MainViewModel.NoBatches), changed);
        Assert.Contains(nameof(MainViewModel.StatusText), changed);
    }

    [Fact]
    public void Reload_WithUnchangedData_DoesNotRaiseStatusText()
    {
        MainViewModel viewModel = Create();
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.Reload();

        Assert.Equal("Букетов: 0, партий с остатком: 0", viewModel.StatusText);
        Assert.DoesNotContain(nameof(MainViewModel.StatusText), changed);
    }
}
