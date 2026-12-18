using Flora.Core.Domain;
using Flora.Core.Engines;
using Microsoft.EntityFrameworkCore;

namespace Flora.Core.Data;

/// <summary>
/// Демонстрационные данные (ФТ-8, режим --demo): пустая демо-база
/// заполняется реалистичным магазином — поставщики, цветы разных сроков
/// (свежие, «скоро завянет», уценённые, завядшие), партии, упаковка,
/// клиенты, букеты (готовые и в сборке) и заказы (доставка, все статусы,
/// просроченный). Все даты считаются от today, поэтому демо-магазин всегда
/// привязан к текущей дате. На непустой базе ничего не делает.
/// </summary>
public static class DemoDataSeeder
{
    private const string NoteDemo = "демо-данные";

    /// <summary>Заполняет пустую базу через фабрику контекстов (реальные репозитории).</summary>
    public static bool SeedIfEmpty(IDbContextFactory<FloraDbContext> factory, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return SeedIfEmpty(
            new EfFlowerRepository(factory),
            new EfSupplierRepository(factory),
            new EfPackagingRepository(factory),
            new EfClientRepository(factory),
            new EfFlowerBatchRepository(factory),
            new EfBouquetRepository(factory),
            new EfOrderRepository(factory),
            today);
    }

    /// <summary>
    /// Заполняет пустую базу. Возвращает true, если данные добавлены;
    /// false — если в базе уже что-то есть (повторный запуск --demo
    /// ничего не дублирует).
    /// </summary>
    public static bool SeedIfEmpty(
        IFlowerRepository flowers,
        ISupplierRepository suppliers,
        IPackagingRepository packaging,
        IClientRepository clients,
        IFlowerBatchRepository batches,
        IBouquetRepository bouquets,
        IOrderRepository orders,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(flowers);
        ArgumentNullException.ThrowIfNull(suppliers);
        ArgumentNullException.ThrowIfNull(packaging);
        ArgumentNullException.ThrowIfNull(clients);
        ArgumentNullException.ThrowIfNull(batches);
        ArgumentNullException.ThrowIfNull(bouquets);
        ArgumentNullException.ThrowIfNull(orders);

        if (HasAnyData(flowers, suppliers, packaging, clients, batches, bouquets, orders))
        {
            return false;
        }

        // Поставщики.
        Supplier greenhouse = AddSupplier(suppliers, "Теплица «Розарий»", "+7 913 555-01-01");
        Supplier baseWarehouse = AddSupplier(suppliers, "Цветочная база «Весна»", "+7 913 555-01-02");
        Supplier import = AddSupplier(suppliers, "Импорт-Флора", "+7 913 555-01-03");

        // Цветы: цена продажи и срок хранения.
        Flower rose = AddFlower(flowers, "Роза", 150_00, 7);
        Flower chrys = AddFlower(flowers, "Хризантема", 80_00, 5);
        Flower tulip = AddFlower(flowers, "Тюльпан", 90_00, 4);
        Flower gerbera = AddFlower(flowers, "Гербера", 70_00, 6);
        Flower lily = AddFlower(flowers, "Лилия", 180_00, 5);
        Flower gypsophila = AddFlower(flowers, "Гипсофила", 60_00, 10);

        // Упаковка.
        Packaging kraft = AddPackaging(packaging, "Крафт", 120_00, baseWarehouse);
        Packaging film = AddPackaging(packaging, "Плёнка", 60_00, baseWarehouse);
        Packaging box = AddPackaging(packaging, "Коробка подарочная", 250_00, import);

        // Клиенты.
        Client ivanova = AddClient(clients, "Иванова Анна", "+7 913 555-02-01");
        Client petrov = AddClient(clients, "Петров Иван", "+7 913 555-02-02");
        Client smirnova = AddClient(clients, "Смирнова Елена", "+7 913 555-02-03");
        Client kuznetsov = AddClient(clients, "Кузнецов Дмитрий", "+7 913 555-02-04");

        // Партии: срок годности = поступление + срок хранения − 1.
        // При порогах по умолчанию (3 / 2 / 20 %) получаются все статусы:
        // свежие, «скоро завянет» (3 дня), уценка (2 и 1 день), завядшие.
        AddBatch(batches, today, rose, greenhouse, quantity: 25, remaining: 20, arrivedDaysAgo: 2, purchase: 90_00);    // 5 дней — свежая
        AddBatch(batches, today, rose, baseWarehouse, quantity: 12, remaining: 12, arrivedDaysAgo: 4, purchase: 85_00); // 3 дня — скоро завянет
        AddBatch(batches, today, rose, import, quantity: 15, remaining: 8, arrivedDaysAgo: 5, purchase: 95_00);         // 2 дня — уценка 20 %
        AddBatch(batches, today, rose, baseWarehouse, quantity: 6, remaining: 3, arrivedDaysAgo: 9, purchase: 80_00);   // завяла
        AddBatch(batches, today, chrys, greenhouse, quantity: 30, remaining: 24, arrivedDaysAgo: 1, purchase: 45_00);  // 5 дней — свежая
        AddBatch(batches, today, chrys, baseWarehouse, quantity: 10, remaining: 5, arrivedDaysAgo: 4, purchase: 42_00); // 1 день — уценка
        AddBatch(batches, today, tulip, greenhouse, quantity: 40, remaining: 36, arrivedDaysAgo: 1, purchase: 55_00);  // 4 дня — свежая
        AddBatch(batches, today, tulip, baseWarehouse, quantity: 20, remaining: 12, arrivedDaysAgo: 2, purchase: 50_00); // 3 дня — скоро завянет
        AddBatch(batches, today, gerbera, greenhouse, quantity: 18, remaining: 15, arrivedDaysAgo: 1, purchase: 60_00); // 6 дней — свежая
        AddBatch(batches, today, lily, import, quantity: 8, remaining: 6, arrivedDaysAgo: 4, purchase: 110_00);        // 1 день — уценка
        AddBatch(batches, today, gypsophila, greenhouse, quantity: 25, remaining: 22, arrivedDaysAgo: 0, purchase: 30_00); // 10 дней — свежая

        // Букеты: три готовых с ценой и один «в сборке» без цены.
        var tenderness = new Bouquet
        {
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PackagingId = kraft.Id,
            PriceKopecks = 2_500_00,
            Note = "Классика: розы и хризантемы",
            Items =
            {
                new BouquetItem { FlowerId = rose.Id, Quantity = 5 },
                new BouquetItem { FlowerId = chrys.Id, Quantity = 3 },
            },
        };
        var spring = new Bouquet
        {
            Name = "Весенний",
            Kind = BouquetKind.Ready,
            PackagingId = box.Id,
            PriceKopecks = 1_900_00,
            Note = "Тюльпаны с гипсофилой в коробке",
            Items =
            {
                new BouquetItem { FlowerId = tulip.Id, Quantity = 7 },
                new BouquetItem { FlowerId = gypsophila.Id, Quantity = 3 },
            },
        };
        var sunny = new Bouquet
        {
            Name = "Солнечный",
            Kind = BouquetKind.Ready,
            PackagingId = film.Id,
            PriceKopecks = 1_350_00,
            Note = "Герберы с хризантемами",
            Items =
            {
                new BouquetItem { FlowerId = gerbera.Id, Quantity = 5 },
                new BouquetItem { FlowerId = chrys.Id, Quantity = 2 },
            },
        };
        var custom = new Bouquet
        {
            Name = "Сборка на заказ",
            Kind = BouquetKind.Custom,
            PackagingId = kraft.Id,
            PriceKopecks = null,
            Note = "Цена считается по остаткам с уценкой",
            Items =
            {
                new BouquetItem { FlowerId = rose.Id, Quantity = 3 },
                new BouquetItem { FlowerId = gerbera.Id, Quantity = 2 },
            },
        };
        bouquets.Add(tenderness);
        bouquets.Add(spring);
        bouquets.Add(sunny);
        bouquets.Add(custom);

        // Заказ 1 — доставлен, с доставкой: «Нежность» + 350,00 = 2 850,00.
        // Проходит цепочку «новый → в сборке → готов → доставлен»:
        // при «готов» состав списывается с остатков.
        long deliveredId = AddOrder(
            orders,
            today,
            ivanova,
            tenderness,
            createdDaysAgo: 6,
            readyInDays: -5,
            bouquetPrice: tenderness.PriceKopecks!.Value,
            delivery: true,
            address: "ул. Ленина, 12, кв. 5",
            deliveryInDays: -5,
            deliveryCost: 350_00,
            note: "Доставка курьером");
        orders.ChangeStatus(deliveredId, OrderStatus.InProgress, today);
        orders.ChangeStatus(deliveredId, OrderStatus.Ready, today);
        orders.ChangeStatus(deliveredId, OrderStatus.Delivered, today);

        // Заказ 2 — готов к выдаче, без доставки: «Нежность» 2 500,00.
        long readyId = AddOrder(
            orders,
            today,
            petrov,
            tenderness,
            createdDaysAgo: 1,
            readyInDays: 1,
            bouquetPrice: tenderness.PriceKopecks!.Value,
            delivery: false,
            address: null,
            deliveryInDays: null,
            deliveryCost: 0);
        orders.ChangeStatus(readyId, OrderStatus.InProgress, today);
        orders.ChangeStatus(readyId, OrderStatus.Ready, today);

        // Заказ 3 — в сборке, с доставкой: букет «в сборке» (цена по остаткам
        // на сегодня) + 400,00.
        Dictionary<long, Flower> flowersById = flowers.ListAll().ToDictionary(f => f.Id);
        IReadOnlyList<StockOffer> offers = BouquetPriceEngine.BuildOffers(
            batches.ListAll(), flowersById, today, ShelfPolicy.Default);
        long customPrice = BouquetPriceEngine.CustomPriceKopecks(
                new[] { new BouquetLine(rose.Id, 3), new BouquetLine(gerbera.Id, 2) },
                offers,
                kraft.PriceKopecks)
            ?? throw new InvalidOperationException("Демо-данные: не хватает остатков для сборки.");
        long inProgressId = AddOrder(
            orders,
            today,
            smirnova,
            custom,
            createdDaysAgo: 0,
            readyInDays: 2,
            bouquetPrice: customPrice,
            delivery: true,
            address: "пр. Академика Лаврентьева, 6, кв. 42",
            deliveryInDays: 2,
            deliveryCost: 400_00,
            note: "Собрать из свежих роз");
        orders.ChangeStatus(inProgressId, OrderStatus.InProgress, today);

        // Заказ 4 — новый, просроченный: срок готовности вчера.
        AddOrder(
            orders,
            today,
            kuznetsov,
            spring,
            createdDaysAgo: 4,
            readyInDays: -1,
            bouquetPrice: spring.PriceKopecks!.Value,
            delivery: false,
            address: null,
            deliveryInDays: null,
            deliveryCost: 0);

        // Заказ 5 — новый, в срок.
        AddOrder(
            orders,
            today,
            ivanova,
            sunny,
            createdDaysAgo: 0,
            readyInDays: 3,
            bouquetPrice: sunny.PriceKopecks!.Value,
            delivery: false,
            address: null,
            deliveryInDays: null,
            deliveryCost: 0);

        // Заказ 6 — отменён.
        long cancelledId = AddOrder(
            orders,
            today,
            petrov,
            spring,
            createdDaysAgo: 2,
            readyInDays: 0,
            bouquetPrice: spring.PriceKopecks!.Value,
            delivery: false,
            address: null,
            deliveryInDays: null,
            deliveryCost: 0,
            note: "Отменён клиентом");
        orders.ChangeStatus(cancelledId, OrderStatus.Cancelled, today);

        return true;
    }

    private static bool HasAnyData(
        IFlowerRepository flowers,
        ISupplierRepository suppliers,
        IPackagingRepository packaging,
        IClientRepository clients,
        IFlowerBatchRepository batches,
        IBouquetRepository bouquets,
        IOrderRepository orders) =>
        suppliers.ListAll().Count > 0
        || flowers.ListAll().Count > 0
        || packaging.ListAll().Count > 0
        || clients.ListAll().Count > 0
        || batches.ListAll().Count > 0
        || bouquets.ListAll().Count > 0
        || orders.ListAll().Count > 0;

    private static Supplier AddSupplier(ISupplierRepository suppliers, string name, string phone)
    {
        var supplier = new Supplier { Name = name, Phone = phone, Note = NoteDemo };
        suppliers.Add(supplier);
        return supplier;
    }

    private static Flower AddFlower(IFlowerRepository flowers, string name, long priceKopecks, int shelfLifeDays)
    {
        var flower = new Flower
        {
            Name = name,
            PriceKopecks = priceKopecks,
            ShelfLifeDays = shelfLifeDays,
            Note = NoteDemo,
        };
        flowers.Add(flower);
        return flower;
    }

    private static Packaging AddPackaging(
        IPackagingRepository packaging, string name, long priceKopecks, Supplier supplier)
    {
        var item = new Packaging
        {
            Name = name,
            PriceKopecks = priceKopecks,
            SupplierId = supplier.Id,
            Note = NoteDemo,
        };
        packaging.Add(item);
        return item;
    }

    private static Client AddClient(IClientRepository clients, string name, string phone)
    {
        var client = new Client { Name = name, Phone = phone, Note = NoteDemo };
        clients.Add(client);
        return client;
    }

    private static void AddBatch(
        IFlowerBatchRepository batches,
        DateOnly today,
        Flower flower,
        Supplier supplier,
        int quantity,
        int remaining,
        int arrivedDaysAgo,
        long purchase)
    {
        DateOnly arrivedOn = today.AddDays(-arrivedDaysAgo);
        var batch = new FlowerBatch
        {
            FlowerId = flower.Id,
            SupplierId = supplier.Id,
            Quantity = quantity,
            Remaining = remaining,
            ArrivedOn = arrivedOn,
            ExpiresOn = arrivedOn.AddDays(flower.ShelfLifeDays - 1),
            PurchasePriceKopecks = purchase,
            Note = NoteDemo,
        };
        batches.Add(batch);
    }

    private static long AddOrder(
        IOrderRepository orders,
        DateOnly today,
        Client client,
        Bouquet bouquet,
        int createdDaysAgo,
        int readyInDays,
        long bouquetPrice,
        bool delivery,
        string? address,
        int? deliveryInDays,
        long deliveryCost,
        string? note = null)
    {
        long total = OrderEngine.TotalKopecks(bouquetPrice, delivery, deliveryCost)
            ?? throw new InvalidOperationException("Демо-данные: цена букета неизвестна.");
        var order = new Order
        {
            ClientId = client.Id,
            BouquetId = bouquet.Id,
            CreatedOn = today.AddDays(-createdDaysAgo),
            ReadyOn = today.AddDays(readyInDays),
            Status = OrderStatus.New,
            DeliveryNeeded = delivery,
            Address = address,
            DeliveryDate = deliveryInDays is int days ? today.AddDays(days) : null,
            DeliveryCostKopecks = deliveryCost,
            TotalKopecks = total,
            Note = note,
        };
        return orders.Add(order);
    }
}
