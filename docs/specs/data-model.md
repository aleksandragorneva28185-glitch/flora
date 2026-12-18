# Спецификация модели данных

Нормативный документ: описывает хранилище «Флоры» так, как оно
реализовано в коде. При расхождении приоритет: `readme.md` → этот
документ → код.

- Хранилище: SQLite, файл `%LOCALAPPDATA%\Flora\flora.db`
  (демо-режим — `flora.demo.db`).
- Доступ: Entity Framework Core (`Microsoft.EntityFrameworkCore.Sqlite`),
  контекст `FloraDbContext` (EF-модель — в `Flora.Core/Data`); запросы —
  LINQ, доменный SQL вручную не пишется.
- Режим: `PRAGMA journal_mode = WAL` — включается один раз при старте;
  внешние ключи EF включает на каждом соединении.
- Контексты: фабрика `IDbContextFactory<FloraDbContext>`; репозиторий
  создаёт контекст на операцию — короткие `using`.

## 1. Суммы, даты и перечисления

| Понятие | Хранение | Причина |
| --- | --- | --- |
| Сумма | целые копейки, `INTEGER` (C# — `long`) | нет ошибок плавающей точки; рубли — только на выводе |
| Дата | текст `ГГГГ-ММ-ДД` (C# — `DateOnly`) | сортируется как текст, читается глазами |
| Тип букета | текст `ready` / `custom` | читается в базе; конвертер EF, `CHECK` в схеме |
| Статус заказа | текст `new` / `in_progress` / `ready` / `delivered` / `cancelled` | то же |
| Булевы признаки | `0 / 1`, в модели — `bool` | SQLite не имеет отдельного булева типа |

## 2. Таблицы

### suppliers — поставщики

| Поле | Тип | Ограничения |
| --- | --- | --- |
| id | INTEGER | PRIMARY KEY |
| name | TEXT | NOT NULL; уникальный индекс `ix_suppliers_name` |
| phone | TEXT | NULL |
| note | TEXT | NULL |

### flowers — цветы (номенклатура)

| Поле | Тип | Ограничения |
| --- | --- | --- |
| id | INTEGER | PRIMARY KEY |
| name | TEXT | NOT NULL; уникальный индекс `ix_flowers_name` |
| price_kopecks | INTEGER | NOT NULL, CHECK (≥ 0): `ck_flowers_price_nonnegative` |
| shelf_life_days | INTEGER | NOT NULL, CHECK (> 0): `ck_flowers_shelf_life_positive` |
| note | TEXT | NULL |

### flower_batches — партии цветов (поступления)

| Поле | Тип | Ограничения |
| --- | --- | --- |
| id | INTEGER | PRIMARY KEY |
| flower_id | INTEGER | NOT NULL, FK → flowers, ON DELETE RESTRICT |
| supplier_id | INTEGER | NOT NULL, FK → suppliers, ON DELETE RESTRICT |
| quantity | INTEGER | NOT NULL, CHECK (> 0): `ck_flower_batches_quantity_positive` |
| remaining | INTEGER | NOT NULL, CHECK (≥ 0): `ck_flower_batches_remaining_nonnegative`; CHECK (≤ quantity): `ck_flower_batches_remaining_not_above_quantity` |
| arrived_on | TEXT | NOT NULL, дата поступления |
| expires_on | TEXT | NOT NULL, дата годности (поступление + срок хранения) |
| purchase_price_kopecks | INTEGER | NOT NULL, CHECK (≥ 0): `ck_flower_batches_purchase_price_nonnegative` |
| note | TEXT | NULL |

Индексы: `IX_flower_batches_flower_id`, `IX_flower_batches_supplier_id`,
`ix_flower_batches_expires_on` (отчёт по срокам и уценка).

### batch_write_offs — ручные списания с партий

| Поле | Тип | Ограничения |
| --- | --- | --- |
| id | INTEGER | PRIMARY KEY |
| batch_id | INTEGER | NOT NULL, FK → flower_batches, ON DELETE CASCADE |
| quantity | INTEGER | NOT NULL, CHECK (> 0): `ck_batch_write_offs_quantity_positive` |
| reason | TEXT | NOT NULL, причина списания |
| date | TEXT | NOT NULL, дата списания |

Индекс: `IX_batch_write_offs_batch_id`. Списание — одна операция
репозитория: уменьшает `flower_batches.remaining` и добавляет строку
истории; количество больше остатка отклоняется до записи. Нулевой
остаток не удаляет партию — она остаётся в истории поступлений.
При удалении партии её списания удаляются каскадом.

### packaging — упаковка

| Поле | Тип | Ограничения |
| --- | --- | --- |
| id | INTEGER | PRIMARY KEY |
| name | TEXT | NOT NULL; уникальный индекс `ix_packaging_name` |
| price_kopecks | INTEGER | NOT NULL, CHECK (≥ 0): `ck_packaging_price_nonnegative` |
| supplier_id | INTEGER | NULL, FK → suppliers, ON DELETE RESTRICT |
| note | TEXT | NULL |

Индекс: `IX_packaging_supplier_id` (создан EF по внешнему ключу).

### clients — клиенты

| Поле | Тип | Ограничения |
| --- | --- | --- |
| id | INTEGER | PRIMARY KEY |
| name | TEXT | NOT NULL |
| phone | TEXT | NULL |
| note | TEXT | NULL |

### bouquets — букеты

| Поле | Тип | Ограничения |
| --- | --- | --- |
| id | INTEGER | PRIMARY KEY |
| name | TEXT | NOT NULL |
| kind | TEXT | NOT NULL, CHECK (IN ('ready', 'custom')): `ck_bouquets_kind` |
| packaging_id | INTEGER | NULL, FK → packaging, ON DELETE RESTRICT |
| price_kopecks | INTEGER | NULL, CHECK (NULL или ≥ 0): `ck_bouquets_price_nonnegative` |
| note | TEXT | NULL |

Индекс: `ix_bouquets_kind`, `IX_bouquets_packaging_id` (по внешнему ключу).
У готового букета `price_kopecks` заполнен (цена вручную или по составу);
у букета «в сборке» — `NULL`: цена рассчитывается по текущим остаткам
при показе (`BouquetPriceEngine`, `docs/specs/finance-rules.md`, раздел 6).

### bouquet_items — состав букета

| Поле | Тип | Ограничения |
| --- | --- | --- |
| id | INTEGER | PRIMARY KEY |
| bouquet_id | INTEGER | NOT NULL, FK → bouquets, ON DELETE CASCADE |
| flower_id | INTEGER | NOT NULL, FK → flowers, ON DELETE RESTRICT |
| quantity | INTEGER | NOT NULL, CHECK (> 0): `ck_bouquet_items_quantity_positive` |

Индексы: `IX_bouquet_items_bouquet_id`, `IX_bouquet_items_flower_id`.

Состав принадлежит букету: при удалении букета строки состава
удаляются каскадом; сам букет, использованный в заказе, не удаляется.

### orders — заказы

| Поле | Тип | Ограничения |
| --- | --- | --- |
| id | INTEGER | PRIMARY KEY |
| client_id | INTEGER | NOT NULL, FK → clients, ON DELETE RESTRICT |
| bouquet_id | INTEGER | NOT NULL, FK → bouquets, ON DELETE RESTRICT |
| created_on | TEXT | NOT NULL |
| ready_on | TEXT | NOT NULL, планируемый срок готовности |
| status | TEXT | NOT NULL, CHECK (IN ('new','in_progress','ready','delivered','cancelled')): `ck_orders_status` |
| delivery_needed | INTEGER | NOT NULL |
| address | TEXT | NULL |
| delivery_date | TEXT | NULL |
| delivery_cost_kopecks | INTEGER | NOT NULL, CHECK (≥ 0): `ck_orders_delivery_cost_nonnegative` |
| total_kopecks | INTEGER | NOT NULL, DEFAULT 0, CHECK (≥ 0): `ck_orders_total_nonnegative` — договорная сумма заказа (букет + доставка), фиксируется при оформлении и изменении заказа |
| note | TEXT | NULL |

Индексы: `IX_orders_client_id`, `IX_orders_bouquet_id`, `ix_orders_status`.
Сумма заказа хранится в самой строке (`total_kopecks`) и не пересчитывается
при показе списка и в отчётах: изменение цен цветов, остатков или даты
не меняет сумму уже оформленного заказа. У заказов, созданных до миграции
`AddOrderTotal`, сумма — 0.

### order_stock_uses — расход состава заказа по партиям

| Поле | Тип | Ограничения |
| --- | --- | --- |
| id | INTEGER | PRIMARY KEY |
| order_id | INTEGER | NOT NULL, FK → orders, ON DELETE CASCADE |
| batch_id | INTEGER | NOT NULL, FK → flower_batches, ON DELETE RESTRICT |
| quantity | INTEGER | NOT NULL, CHECK (> 0): `ck_order_stock_uses_quantity_positive` |

Индексы: `IX_order_stock_uses_order_id`, `IX_order_stock_uses_batch_id`.
Строки пишутся при переводе заказа в «готов» (списание состава
с партий); при отмене из «готов» списанное возвращается на те же
партии, строки удаляются. Партия с расходом в заказах не удаляется
(`DeleteResult.InUse`); при удалении заказа строки уходят каскадом.

### settings — настройки

| Поле | Тип | Ограничения |
| --- | --- | --- |
| key | TEXT | NOT NULL, PRIMARY KEY |
| value | TEXT | NOT NULL |

Ключи: `warning_days` (порог «скоро завянет», дней), `discount_days`
(порог уценки, дней), `discount_percent` (скидка уценки, %).

## 3. Нормализация

- **1НФ**: поля атомарны.
- **2НФ/3НФ**: имена цветов, поставщиков, упаковки и клиентов — только
  в справочниках; партии, букеты и заказы ссылаются по `id`.
- Состав букета — отдельная таблица `bouquet_items` (букет — цветок —
  количество): один букет содержит много цветов, один цветок входит
  во многие букеты.

## 4. Версионирование схемы

- Версионирование — миграциями EF Core; журнал применённых миграций —
  `__EFMigrationsHistory` в самой базе.
- Миграция `InitialCreate` создаёт все таблицы, индексы, ограничения
  и внешние ключи; миграция `AddRemainingNotAboveQuantity` добавляет
  CHECK `ck_flower_batches_remaining_not_above_quantity`
  (`remaining <= quantity`) — остаток партии не может превышать
  поступившее количество; миграция `AddBatchWriteOffs` добавляет
  таблицу `batch_write_offs` (история ручных списаний); миграция
  `AddOrderStockUses` добавляет таблицу `order_stock_uses` (расход
  состава заказа по партиям); миграция `AddOrderTotal` добавляет
  колонку `orders.total_kopecks` (NOT NULL, DEFAULT 0) и CHECK
  `ck_orders_total_nonnegative` (`total_kopecks >= 0`).
- Применение — `context.Database.Migrate()` при старте приложения;
  повторный запуск ничего не делает.

## 5. Отображение в коде

| Таблица | Сущность домена | Репозиторий |
| --- | --- | --- |
| suppliers | `Domain.Supplier` | `EfSupplierRepository` : `ISupplierRepository` |
| flowers | `Domain.Flower` | `EfFlowerRepository` : `IFlowerRepository` |
| flower_batches | `Domain.FlowerBatch` | `EfFlowerBatchRepository` : `IFlowerBatchRepository` |
| batch_write_offs | `Domain.BatchWriteOff` | через `EfFlowerBatchRepository` (`WriteOff`, `ListWriteOffs`) |
| order_stock_uses | `Domain.OrderStockUse` | через `EfOrderRepository` (`ChangeStatus`) |
| packaging | `Domain.Packaging` | `EfPackagingRepository` : `IPackagingRepository` |
| clients | `Domain.Client` | `EfClientRepository` : `IClientRepository` |
| bouquets | `Domain.Bouquet` | `EfBouquetRepository` : `IBouquetRepository` |
| bouquet_items | `Domain.BouquetItem` | через `EfBouquetRepository` (состав букета) |
| orders | `Domain.Order` | `EfOrderRepository` : `IOrderRepository` |
| settings | `Domain.Setting` | `EfSettingsRepository` : `ISettingsRepository` |

Удаление используемых справочников проверяется репозиториями
(`DeleteResult.InUse` с причиной) и дублируется внешними ключами
`RESTRICT` в схеме: историю поступлений и заказов не осиротить.

Полное удаление данных (ФТ-7.4) — `EfDataResetRepository`
(`IDataResetRepository.ResetAll`): одной транзакцией очищает все таблицы
в порядке зависимостей (`order_stock_uses` → `orders` → `bouquet_items` →
`bouquets` → `batch_write_offs` → `flower_batches` → `packaging` →
`flowers` → `suppliers` → `clients` → `settings`) запросами EF Core;
схема и журнал миграций остаются, база сразу пригодна для работы.
