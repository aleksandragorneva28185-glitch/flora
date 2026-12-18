# Шаг 5 — приёмка контрактных тестов ассистента, 2026-12-16

## Что принёс ассистент

Пять новых файлов контрактных тестов (89 тестов: 60 Core + 29 App),
существующее не тронуто (включая перевод на .NET 8 и тесты шага 4):

- `ShelfPolicyContractTests.cs` — 29: константы и `Default` (3/2/20,
  60/90), валидные значения и границы 0/60/90, откат только
  испорченного поля (null, пусто, пробелы, «abc», «5.0», «5,0»,
  −1, 61, 91 — независимо по каждому полю), `From(null)` →
  `ArgumentNullException`, чтение из `EfSettingsRepository` на
  временной БД: пустая → `Default`, после `Set` → значения, мусор
  в одном ключе → дефолт только этого поля;
- `DiscountEngineContractTests.cs` — 28: все четыре статуса и границы
  (дней 4 — свежий, 3 — скоро завянет, 2 и 1 — уценка, 0 и −4 — завял),
  `DaysLeft`, флаги `IsExpired` / `IsDiscounted` / `IsExpiringSoon`
  (у уценённой — true), `discount_days > warning_days` (уценка раньше),
  `discount_percent = 0` (уценки нет), нулевые пороги (последний день
  свежий, следующий — завял), нулевая цена, округление половины
  копейки и прочие случаи `PriceWithDiscount`, исключения на
  отрицательной цене и проценте вне 0–90;
- `ShelfArchitectureContractTests.cs` — 3: движки `Flora.Core/Engines`
  без `DateTime.Now/Today`; `Presentation` не считает скидку сама
  (нет `Math.Round` / `MidpointRounding`, использует `ShelfPolicy`,
  `DiscountEngine`, `BatchRowViewModel`); все `{Binding}` в
  `MainWindow.xaml` (корень + две таблицы) и `BatchesWindow.xaml`
  указывают на существующие свойства `MainViewModel`,
  `BouquetRowViewModel`, `BatchRowViewModel`, `BatchesViewModel`,
  `BatchItemViewModel`, `WriteOffItemViewModel`;
- `ShelfUiContractTests.cs` — 17: `ShelfStatusText.For` для всех
  статусов и `null`; `BatchRowViewModel` — все ветки статуса с днями,
  скидкой, подписью и ценой; прочерк цены при неизвестном цветке;
  `null` batch/policy → `ArgumentNullException`; нулевой процент;
  кастомный процент (127,50 ₽); NBSP в крупной цене (2 500 → 2 000,00 ₽);
- `DiscountViewModelContractTests.cs` — 12: `MainViewModel` — все
  четыре статуса с подписями, ценами, сводкой и счётчиками; пустая
  панель; пороги и процент из настроек; смена `IClock` (скоро завянет →
  уценка → завял, сводка); цена от справочника цветов, а не закупочная;
  неизвестный цветок; `discount_days > warning_days`; нулевой процент;
  нулевой остаток скрыт в главном окне; `BatchesViewModel` — все
  статусы, цена в `FlowerOption`, настройки + дата, неизвестный цветок.

Отчёт: 492 теста (403 + 89), сборка 0/0. Дефектов в `src/` нет;
в ходе работы ассистент исправлял только собственные новые тесты
(nullable-параметр в `InlineData`, предположение о вызове `DiscountEngine`
из `MainViewModel`).

## Проверка независимая

- Все пять файлов прочитаны целиком; ожидания сверены с кодом шага 5
  и `docs/specs/finance-rules.md` (формулы, приоритеты, округление,
  тексты статусов).
- Прогон: сборка 0/0, 492 теста зелёных (273 Core + 219 App).
- `git status`: только пять новых файлов; `git diff` по `src/` и
  существующим тестам пуст.

## Что исправлено

- Дефектов нет: контрактные ожидания совпали с реализацией, правок
  в `src/` не потребовалось.
- Замечание (не дефект): проверка «движки без часов» в
  `ShelfArchitectureContractTests` дублирует `BatchesArchitectureContractTests` —
  оставлена как часть контракта шага 5.

## Итог

- Тесты: **492** (273 Core + 219 App), 0 падений.
- Сборка: 0 ошибок, 0 предупреждений, цель — .NET 8.

Дальше — шаг 6: букеты (готовые и в сборке, состав, цена; раздел 6
`finance-rules.md`).
