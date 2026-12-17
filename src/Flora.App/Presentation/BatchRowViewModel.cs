using System.Globalization;
using Flora.Core.Domain;

namespace Flora.App.Presentation;

/// <summary>
/// Строка панели сроков: партия с остатком — цветок, остаток, дата
/// годности. Расчёт «дней до завядания» и уценка появятся на шаге 5.
/// </summary>
public sealed class BatchRowViewModel
{
    public BatchRowViewModel(FlowerBatch batch, string flowerName)
    {
        FlowerName = flowerName;
        Remaining = batch.Remaining;
        ExpiresOn = batch.ExpiresOn;
        ExpiresText = batch.ExpiresOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
    }

    public string FlowerName { get; }

    public int Remaining { get; }

    public DateOnly ExpiresOn { get; }

    public string ExpiresText { get; }
}
