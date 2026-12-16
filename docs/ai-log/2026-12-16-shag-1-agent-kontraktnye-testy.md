# Шаг 1 — приёмка контрактных тестов ассистента, 2026-12-16

## Что принёс ассистент

Три новых файла контрактных тестов (42 теста), существующее не тронуто:

- `SchemaContractTests.cs` — 16: все девять таблиц и журнал миграций,
  CHECK-и (цена, срок, количество партии и состава, доставка),
  уникальность имён (цветок, поставщик, упаковка), FK RESTRICT
  по пяти связям, каскад состава букета, строковые `kind`/`status`
  сырым SQL;
- `RepositoryContractTests.cs` — 21: удаление свободных и повторный
  `NotFound`, отказы `InUse` с причиной по всем связям, замена состава
  букета целиком, пустой состав, букет без состава, `Order.Update`
  (статус, адрес, доставка), настройки (перезапись, удаление строки
  напрямую), порядок `FlowerBatch.ListAll` и `ListByFlower`;
- `BoundaryContractTests.cs` — 5: границы CHECK-ов (цена 0, срок 1,
  количество 1, отрицательный остаток) и один пробел —
  `remaining > quantity` схема пропускала.

Отчёт: 75 тестов (33 + 42), сборка 0/0. Дефектов, ломающих контракт,
не найдено; два замечания — пробел схемы и риск `Order.Update`.

## Проверка независимая

- Прочитала файлы агента: тесты на собственной временной базе,
  проверяют факты (DDL, FK, строки enum сырым SQL), а не реализацию.
- Прогон: сборка 0/0, 75 тестов.

## Что исправлено

1. **Пробел схемы `remaining > quantity`.** Подтверждён ловушкой:
   `SchemaTests.FlowerBatch_RemainingGreaterThanQuantity_IsRejectedByDatabase`
   (до фикса — красный). Исправлено: в конфигурацию `FlowerBatch`
   добавлен CHECK `ck_flower_batches_remaining_not_above_quantity`
   (`remaining <= quantity`), создана миграция
   `AddRemainingNotAboveQuantity` (AddCheckConstraint/DropCheckConstraint).
   Тест агента `…IsAllowedBySchema_KnownGap` переписан под новое
   поведение — `…IsRejectedByCheckConstraint`.
2. **`EfOrderRepository.Update`.** Подтверждён ловушкой:
   `CatalogRepositoryTests.Order_Update_DoesNotOverwriteClientAndBouquet`
   (до фикса — красный): `db.Orders.Update(order)` с загруженными
   навигациями Client/Bouquet помечал их изменёнными и откатывал
   чужие правки (переименованного клиента). Исправлено: заказ
   перезагружается по `Id`, скалярные поля переносятся явно —
   как в `Bouquet.Update`.
3. **Документы:**
   - `readme.md`: схема БД приведена к факту (у `bouquets` убраны
     чужие `status, ready_at`; у `orders` — `created_on, ready_on`;
     у `flower_batches` добавлен `note`); строка про
     `finance-rules.md` помечена «появится к шагу 5»;
   - `docs/specs/data-model.md`: добавлены `IX_bouquet_items_bouquet_id`,
     `IX_bouquet_items_flower_id`, `IX_bouquets_packaging_id`,
     `IX_packaging_supplier_id`, имена CHECK-ов и новая миграция;
   - дневники переименованы на фактическую дату (`2026-12-16`):
     миграция `InitialCreate` датирована 16.12.2026, журнал —
     тем же днём.

Добавлены тесты-ловушки: `FlowerBatch_RemainingGreaterThanQuantity_IsRejectedByDatabase`
и `Order_Update_DoesNotOverwriteClientAndBouquet` — остаются в наборе
как регрессии.

## Итог

- Тесты: **77** (33 моих шага 0–1 + 42 контрактных ассистента
  + 2 ловушки на исправленные дефекты), 0 падений.
- Сборка: 0 ошибок, 0 предупреждений.
- Две миграции: `InitialCreate` и `AddRemainingNotAboveQuantity`.

Дальше — шаг 2: каркас МВВМ и главное окно.
