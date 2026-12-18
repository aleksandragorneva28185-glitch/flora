using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Каталог букетов главного окна: у готового — заданная цена,
/// у сборки — цена по текущим остаткам с уценкой (и упаковка);
/// не хватает цветов — «—». Команда открытия окна букетов.
/// </summary>
public class MainViewModelBouquetPriceTests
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
        var rose = new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 };
        _flowers.Flowers.Add(rose);
        return rose;
    }

    private Flower SeedChrys()
    {
        var chrys = new Flower { Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5 };
        _flowers.Flowers.Add(chrys);
        return chrys;
    }

    private void SeedBatches()
    {
        // 18.12.2026: роза 19.12 — дней 2 → уценка 20 % (120,00);
        // роза 25.12 — свежая 150,00; хризантема 25.12 — свежая 80,00.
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

    private Bouquet AddBouquet(
        long id, string name, BouquetKind kind, long? price, IEnumerable<(Flower Flower, int Quantity)> items,
        Packaging? packaging = null)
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
            bouquet.Items.Add(new BouquetItem { Flower = flower, FlowerId = flower.Id, Quantity = quantity });
        }

        _bouquets.Bouquets.Add(bouquet);
        return bouquet;
    }

    [Fact]
    public void ReadyBouquet_ShowsItsOwnPrice()
    {
        Flower rose = SeedRose();
        SeedBatches();
        AddBouquet(1, "Нежность", BouquetKind.Ready, 2_500_00, new[] { (rose, 5) });

        MainViewModel viewModel = Create();

        Assert.Equal(MoneyText.Format(2_500_00), Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void CustomBouquet_PriceIsComputedFromStockWithDiscount()
    {
        Flower rose = SeedRose();
        SeedBatches();
        AddBouquet(1, "Сборка", BouquetKind.Custom, null, new[] { (rose, 2) });

        MainViewModel viewModel = Create();

        BouquetRowViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("в сборке", row.KindText);
        Assert.Equal(MoneyText.Format(240_00), row.PriceText); // 2 × 120,00 (уценённая партия)
    }

    [Fact]
    public void CustomBouquet_WithPackaging_AddsPackagingPrice()
    {
        Flower rose = SeedRose();
        SeedBatches();
        var kraft = new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 };
        AddBouquet(1, "Сборка", BouquetKind.Custom, null, new[] { (rose, 2) }, kraft);

        MainViewModel viewModel = Create();

        BouquetRowViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("Крафт", row.PackagingText);
        Assert.Equal(MoneyText.Format(360_00), row.PriceText); // 240,00 + 120,00
    }

    [Fact]
    public void CustomBouquet_SeveralFlowers_SumsLinesAndPackaging()
    {
        Flower rose = SeedRose();
        Flower chrys = SeedChrys();
        SeedBatches();
        var kraft = new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 };
        AddBouquet(
            1, "Сборка", BouquetKind.Custom, null,
            new[] { (rose, 2), (chrys, 1) }, kraft);

        MainViewModel viewModel = Create();

        // 2 × 120,00 + 1 × 80,00 + 120,00 = 440,00
        Assert.Equal(MoneyText.Format(440_00), Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void CustomBouquet_NotEnoughStock_ShowsDash()
    {
        Flower rose = SeedRose();
        SeedBatches();
        AddBouquet(1, "Много роз", BouquetKind.Custom, null, new[] { (rose, 20) }); // остатков 15

        MainViewModel viewModel = Create();

        Assert.Equal("—", Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void CustomBouquet_OnlyExpiredBatch_IsNotSold_ShowsDash()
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
    public void CustomBouquet_ZeroRemainingBatch_IsIgnored_OtherBatchUsed()
    {
        Flower rose = SeedRose();
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 5, Remaining = 0,
            ExpiresOn = new DateOnly(2026, 12, 19), // уценённая, но остаток 0
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = 1, SupplierId = 1, Quantity = 10, Remaining = 10,
            ExpiresOn = new DateOnly(2026, 12, 25), // свежая 150,00
        });
        AddBouquet(1, "Сборка", BouquetKind.Custom, null, new[] { (rose, 2) });

        MainViewModel viewModel = Create();

        Assert.Equal(MoneyText.Format(300_00), Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void CustomBouquet_DiscountDisabledBySettings_UsesFullPrice()
    {
        Flower rose = SeedRose();
        SeedBatches();
        _settings.Set(SettingsKeys.DiscountPercent, "0");
        AddBouquet(1, "Сборка", BouquetKind.Custom, null, new[] { (rose, 2) });

        MainViewModel viewModel = Create();

        // Скидка 0 %: партия 19.12 — «скоро завянет», цена 150,00 → 2 × 150,00
        Assert.Equal(MoneyText.Format(300_00), Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void ShowBouquetsCommand_CallsDialogAndReloadsCatalog()
    {
        Flower rose = SeedRose();
        MainViewModel viewModel = Create();
        Assert.Empty(viewModel.Bouquets);

        // Диалог «добавил букет»: после закрытия окна главное обновляется само.
        AddBouquet(1, "Нежность", BouquetKind.Ready, 2_500_00, new[] { (rose, 5) });

        viewModel.ShowBouquetsCommand.Execute(null);

        Assert.Equal(1, _dialogs.BouquetsShown);
        Assert.Equal("Нежность", Assert.Single(viewModel.Bouquets).Name);
        Assert.Equal("Букетов: 1, партий с остатком: 0", viewModel.StatusText);
    }
}
