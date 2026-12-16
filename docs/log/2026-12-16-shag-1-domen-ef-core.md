# Шаг 1 — домен, EF Core, миграция, репозитории

Дата: 2026-12-16.

## Что сделано

- **Домен** (`Flora.Core/Domain`): `Supplier`, `Flower`, `FlowerBatch`,
  `Packaging`, `Client`, `Bouquet` (+ `BouquetKind`), `BouquetItem`,
  `Order` (+ `OrderStatus`), `Setting`, `SettingsKeys`, `DeleteResult`.
- **EF Core**: пакеты `Microsoft.EntityFrameworkCore.Sqlite` и
  `.Design` (10.0.14) в `Flora.Core`; контекст `FloraDbContext`;
  конфигурации в `Data/Configurations` (имена таблиц и колонок,
  уникальные индексы `ix_suppliers_name`, `ix_flowers_name`,
  `ix_packaging_name`, CHECK-и, внешние ключи `RESTRICT`, состав
  букета — каскадом, `kind` и `status` — строками через конвертеры);
  дизайн-тайм фабрика `FloraDbContextFactory`; миграция
  `Data/Migrations/20261216164208_InitialCreate` со всеми девятью
  таблицами.
- **Репозитории**: `ISupplierRepository`/`EfSupplierRepository`,
  `IFlowerRepository`, `IFlowerBatchRepository`, `IPackagingRepository`,
  `IClientRepository`, `IBouquetRepository`, `IOrderRepository`,
  `ISettingsRepository`; короткий контекст на операцию. Удаление
  справочников — с проверкой использования (`DeleteResult.InUse`
  с причиной: «цветок используется в поступлениях или букетах» и т. п.).
  Букет читается и обновляется вместе с составом.
- **Приложение**: `App.OnStartup` включает WAL, применяет миграции
  до показа окна (ошибка — сообщение и выход), регистрирует фабрику
  контекста и все репозитории в DI.
- **Тесты (33 = 11 шага 0 + 22 новых):** `SchemaTests` — 6 (все
  таблицы; CHECK на цену, срок, количество; уникальность имени; FK
  не даёт удалить цветок с историей), `ReferenceRepositoryTests` — 8
  (CRUD, `NotFound`, отказы `InUse` с причиной), `CatalogRepositoryTests`
  — 8 (партии по цветку, обновление остатка, букет с составом,
  замена состава при обновлении, удаление букета с каскадом,
  заказ с клиентом и букетом, настройки).
- **`docs/specs/data-model.md`** — спецификация модели данных.

## Как проверено

- `dotnet build Flora.sln -c Debug` — 0 ошибок, 0 предупреждений.
- `dotnet test Flora.sln -c Debug` — 33 пройдено, 0 упало
  (после контрактных тестов ассистента и исправлений — 77).
- Живой прогон: `Flora.exe` с чистой базой — окно открылось,
  `%LOCALAPPDATA%\Flora\flora.db` создан и мигрирован (126 976 байт).

## Контрактные тесты ассистента и исправления

Ассистент принёс 42 контрактных теста (`SchemaContractTests`,
`RepositoryContractTests`, `BoundaryContractTests`) — 75 всего.
Проверка независимая: тесты осмысленны, прогон 75/75. Найдено
и исправлено:

- **Пробел схемы `remaining > quantity`.** Добавлен CHECK
  `ck_flower_batches_remaining_not_above_quantity` (`remaining <= quantity`)
  и миграция `AddRemainingNotAboveQuantity`; ловушка
  `SchemaTests.FlowerBatch_RemainingGreaterThanQuantity_IsRejectedByDatabase`
  до фикса красная, после — зелёная; тест ассистента о «known gap»
  переписан под новое поведение.
- **`EfOrderRepository.Update` откатывал чужие изменения.** `db.Orders.Update`
  с загруженными Client/Bouquet помечал связанные сущности изменёнными;
  теперь заказ перезагружается по `Id` и переносятся только скалярные
  поля; ловушка `CatalogRepositoryTests.Order_Update_DoesNotOverwriteClientAndBouquet`.
- **Документы:** readme — схема БД по факту, ссылка `finance-rules.md`
  помечена «к шагу 5»; `data-model.md` — недостающие индексы и имена
  CHECK; дневники на дату 16.12.2026.

Подробности — `docs/ai-log/2026-12-16-shag-1-agent-kontraktnye-testy.md`.

## Решения и компромиссы

- **Миграция сразу со всеми таблицами** (как в первом проекте):
  одна `InitialCreate` на всю схему — проще читать DDL и не гонять
  миграции на каждый шаг; схема меняется только при реальной
  необходимости.
- **Срок годности хранится у партии** (`expires_on`), а не считается
  каждый раз из справочника: изменение срока хранения цветка не
  переписывает историю поступлений.
- **Каскад только у состава букета.** Всё остальное — `RESTRICT`:
  история поступлений и заказов неприкосновенна.
- **Проверка использования в репозитории и в схеме.** Репозиторий даёт
  причину для интерфейса, схема страхует от ошибки в коде.

## Что дальше

Шаг 2 — каркас МВВМ: `ViewModelBase`, `RelayCommand`, `IDialogService`,
главное окно — каталог букетов и панель сроков.
