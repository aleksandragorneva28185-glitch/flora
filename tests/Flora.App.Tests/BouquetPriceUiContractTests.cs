using Flora.App.Presentation;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт отображения цен букетов шага 6: BouquetRowViewModel и
/// каталог главного окна — готовая цена, сборка по остаткам с уценкой
/// на дату IClock и настройки, упаковка, пустой состав/нехватка,
/// команда ShowBouquetsCommand.
/// </summary>
public class BouquetPriceUiContractTests
{
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };
    private readonly FakeDialogService _dialogs = new();

    private MainViewModel Create() =>
        new(_bouquets, _batches, _flowers, _settings, _clock, _dialogs);

    private Flower SeedRose()
    {
        var rose = new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        };
        _flowers.Flowers.Add(rose);
        return rose;
    }

    private Flower SeedChrys()
    {
        var chrys = new Flower
        {
            Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5,
        };
        _flowers.Flowers.Add(chrys);
        return chrys;
    }

    private void SeedBatches()
    {
        // 18.12.2026: роза 19.12 — дней 2 → уценка 20 % (120,00);
        // роза 25.12 — свежая (150,00); хризантема 25.12 — свежая (80,00).
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 5, Remaining = 5,
            ExpiresOn = new DateOnly(2026, 12, 19),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = 1, SupplierId = 1, Quantity = 10, Remaining = 10,
            ExpiresOn = new DateOnly(2026, 12, 25),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 3, FlowerId = 2, SupplierId = 1, Quantity = 10, Remaining = 10,
            ExpiresOn = new DateOnly(2026, 12, 25),
        });
    }

    private void AddBouquet(
        long id, string name, BouquetKind kind, long? price,
        IEnumerable<(Flower Flower, int Quantity)> items, Packaging? packaging = null)
    {
        var bouquet = new Bouquet
        {
            Id = id,
            Name = name,
            Kind = kind,
            PriceKopecks = price,
            Packaging = packaging,
            PackagingId = packaging?.Id,
        };
        foreach ((Flower flower, int quantity) in items)
        {
            bouquet.Items.Add(new BouquetItem
            {
                Flower = flower, FlowerId = flower.Id, Quantity = quantity,
            });
        }

        _bouquets.Bouquets.Add(bouquet);
    }

    [Fact]
    public void BouquetRowViewModel_ReadyWithItemsPackagingAndPrice_FormatsAllFields()
    {
        var rose = new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 };
        var chrys = new Flower { Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5 };
        var bouquet = new Bouquet
        {
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            Packaging = new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 },
            Items =
            {
                new BouquetItem { Flower = rose, FlowerId = 1, Quantity = 5 },
                new BouquetItem { Flower = chrys, FlowerId = 2, Quantity = 3 },
            },
        };

        var row = new BouquetRowViewModel(bouquet, 2_500_00);

        Assert.Equal("Нежность", row.Name);
        Assert.Equal("готовый", row.KindText);
        Assert.Equal("Роза ×5, Хризантема ×3", row.CompositionText);
        Assert.Equal("Крафт", row.PackagingText);
        Assert.Equal("2\u00A0500,00 ₽", row.PriceText);
    }

    [Fact]
    public void BouquetRowViewModel_CustomWithoutPriceItemsPackaging_ShowsDashes()
    {
        var bouquet = new Bouquet
        {
            Name = "Сборка",
            Kind = BouquetKind.Custom,
        };

        var row = new BouquetRowViewModel(bouquet, null);

        Assert.Equal("в сборке", row.KindText);
        Assert.Equal("—", row.CompositionText);
        Assert.Equal("—", row.PackagingText);
        Assert.Equal("—", row.PriceText);
    }

    [Fact]
    public void BouquetRowViewModel_NullBouquet_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => new BouquetRowViewModel(null!, 100_00));
    }

    [Fact]
    public void MainViewModel_ReadyBouquet_ShowsOwnPrice_AndDashWhenPriceMissing()
    {
        Flower rose = SeedRose();
        SeedBatches();
        AddBouquet(1, "Готовый", BouquetKind.Ready, 2_500_00, new[] { (rose, 5) });
        AddBouquet(2, "Без цены", BouquetKind.Ready, null, new[] { (rose, 1) });

        MainViewModel viewModel = Create();

        BouquetRowViewModel priced =
            viewModel.Bouquets.Single(b => b.Name == "Готовый");
        Assert.Equal("готовый", priced.KindText);
        Assert.Equal("2\u00A0500,00 ₽", priced.PriceText);

        BouquetRowViewModel unpriced =
            viewModel.Bouquets.Single(b => b.Name == "Без цены");
        Assert.Equal("—", unpriced.PriceText);
    }

    [Fact]
    public void MainViewModel_CustomBouquet_ComputesStockPriceWithDiscountAndPackaging()
    {
        Flower rose = SeedRose();
        Flower chrys = SeedChrys();
        SeedBatches();
        var kraft = new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 };
        AddBouquet(
            1, "Сборка", BouquetKind.Custom, null,
            new[] { (rose, 2), (chrys, 1) }, kraft);

        MainViewModel viewModel = Create();

        BouquetRowViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("в сборке", row.KindText);
        Assert.Equal("Роза ×2, Хризантема ×1", row.CompositionText);
        Assert.Equal("Крафт", row.PackagingText);
        Assert.Equal("440,00 ₽", row.PriceText); // 2 × 120,00 + 80,00 + 120,00
    }

    [Fact]
    public void MainViewModel_CustomBouquet_EmptyCompositionOrNotEnoughStock_ShowsDash()
    {
        Flower rose = SeedRose();
        SeedBatches();
        AddBouquet(1, "Пустой", BouquetKind.Custom, null, Array.Empty<(Flower, int)>());
        AddBouquet(2, "Много роз", BouquetKind.Custom, null, new[] { (rose, 20) });

        MainViewModel viewModel = Create();

        Assert.Equal("—", viewModel.Bouquets.Single(b => b.Name == "Пустой").PriceText);
        Assert.Equal("—", viewModel.Bouquets.Single(b => b.Name == "Много роз").PriceText);
    }

    [Fact]
    public void MainViewModel_CustomBouquet_OnlyExpiredBatch_ShowsDash()
    {
        Flower rose = SeedRose();
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 5, Remaining = 5,
            ExpiresOn = new DateOnly(2026, 12, 17), // завяла
        });
        AddBouquet(1, "Сборка", BouquetKind.Custom, null, new[] { (rose, 2) });

        MainViewModel viewModel = Create();

        Assert.Equal("—", Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void MainViewModel_CustomBouquet_ZeroRemainingBatch_IsIgnored()
    {
        Flower rose = SeedRose();
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 5, Remaining = 0,
            ExpiresOn = new DateOnly(2026, 12, 19), // уценённая, но остатка нет
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = 1, SupplierId = 1, Quantity = 10, Remaining = 10,
            ExpiresOn = new DateOnly(2026, 12, 25), // свежая 150,00
        });
        AddBouquet(1, "Сборка", BouquetKind.Custom, null, new[] { (rose, 2) });

        MainViewModel viewModel = Create();

        Assert.Equal("300,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void MainViewModel_CustomBouquet_SettingsChangePercent_ChangesPrice()
    {
        Flower rose = SeedRose();
        SeedBatches();
        AddBouquet(1, "Сборка", BouquetKind.Custom, null, new[] { (rose, 2) });
        _settings.Set(SettingsKeys.DiscountPercent, "0");
        MainViewModel viewModel = Create();

        Assert.Equal("300,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);

        _settings.Set(SettingsKeys.DiscountPercent, "50");
        viewModel.Reload();

        Assert.Equal("150,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void MainViewModel_CustomBouquet_ClockChange_ReloadRecalculatesPrice()
    {
        Flower rose = SeedRose();
        SeedBatches();
        AddBouquet(1, "Сборка", BouquetKind.Custom, null, new[] { (rose, 5) });
        MainViewModel viewModel = Create();
        Assert.Equal("600,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);

        _clock.Now = new DateTime(2026, 12, 20, 10, 0, 0);
        viewModel.Reload();

        Assert.Equal("750,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void MainViewModel_ShowBouquetsCommand_CallsDialogAndReloadsCatalog()
    {
        Flower rose = SeedRose();
        MainViewModel viewModel = Create();
        Assert.Empty(viewModel.Bouquets);
        Assert.True(viewModel.ShowBouquetsCommand.CanExecute(null));

        AddBouquet(1, "Нежность", BouquetKind.Ready, 2_500_00, new[] { (rose, 5) });
        viewModel.ShowBouquetsCommand.Execute(null);

        Assert.Equal(1, _dialogs.BouquetsShown);
        Assert.Equal("Нежность", Assert.Single(viewModel.Bouquets).Name);
        Assert.Equal("Букетов: 1, партий с остатком: 0", viewModel.StatusText);
    }
}
