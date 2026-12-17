# Шаг 2 — приёмка контрактных тестов ассистента, 2026-12-16

## Что принёс ассистент

Четыре новых файла контрактных тестов (29 тестов), существующее не тронуто:

- `MainViewModelContractTests.cs` — 9: пустое состояние, готовый букет
  (состав в порядке строк, упаковка, цена с NBSP), букет в сборке
  (три прочерка), одинаковые наименования цветов не склеиваются,
  партии — только `Remaining > 0`, порядок по `ExpiresOn` и `Id`,
  неизвестный цветок → «—», формат даты, `RefreshCommand`, уведомления
  при изменении данных, молчание `StatusText` при неизменных данных;
- `MoneyTextContractTests.cs` — 10: границы формата (0, 5, 99, 100,
  999,99, 1 000, 1 000 000, −150, `long.MaxValue`, `long.MinValue`);
- `MvvmContractTests.cs` — 8: `SetProperty` (new/same), `RaisePropertyChanged`,
  `RelayCommand` (без параметра, с параметром, предикат, событие);
- `ArchitectureContractTests.cs` — 2: в `Presentation/*.cs` нет
  WPF-контролов/Window/Application (допустим только `System.Windows.Input`),
  `Flora.App.Tests.csproj` — `net10.0-windows` и разрешённые пакеты.

Отчёт: 124 теста (95 + 29), сборка 0/0. Функциональных дефектов нет;
одно замечание — `MoneyText.Format(long.MinValue)` бросает
`OverflowException`.

## Проверка независимая

- Прочитала ключевые тесты: проверяют факты (форматы, порядок строк,
  состав, события), а не реализацию; `ArchitectureContractTests`
  осмысленно ограничивает `Presentation` от WPF-контролов.
- Прогон: сборка 0/0, 124 теста зелёных.
- Сверила XAML со свойствами: все `Binding` главного окна и строк
  (`Name`, `KindText`, `CompositionText`, `PackagingText`, `PriceText`,
  `FlowerName`, `Remaining`, `ExpiresText`, `RefreshCommand`,
  `StatusText`, `NoBouquets`, `NoBatches`, `Bouquets`, `Batches`)
  существуют — битых нет.

## Что исправлено

1. **`MoneyText.Format(long.MinValue)`.** Подтверждено тестом
   ассистента (и воспроизведено: `Math.Abs(long.MinValue)` бросает
   `OverflowException`). Исправлено: модуль считается без переполнения
   через `ulong` — `(ulong)(-(kopecks + 1)) + 1`; `long.MinValue`
   форматируется как «−92 233 720 368 547 758,08 ₽». Тест ассистента
   `Format_LongMinValue_ThrowsOverflowException_KnownGap` переписан
   под новое поведение — `Format_LongMinValue_UsesTypographicMinus_WithoutOverflow`.
2. **Документы:** в плане `readme.md` из шага 2 убрано «навигация»
   (в коде её нет — каталог, панель сроков, `RefreshCommand`); статус
   обновлён до 124 тестов; дневник дополнен разделом о контрактных
   тестах.

## Итог

- Тесты: **124** (79 Core + 45 App), 0 падений.
- Сборка: 0 ошибок, 0 предупреждений.
- Дефектов в `src/` больше нет — единственный найденный исправлен.

Дальше — шаг 3: справочники (цветы, поставщики, упаковка, клиенты).
