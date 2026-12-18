using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Пороги сроков и уценки: дефолты, чтение из строк настроек с откатом
/// на значение по умолчанию при мусоре и выходе за диапазон, чтение из БД.
/// </summary>
public class ShelfPolicyTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void Default_IsThreeTwoTwenty()
    {
        ShelfPolicy policy = ShelfPolicy.Default;

        Assert.Equal(3, policy.WarningDays);
        Assert.Equal(2, policy.DiscountDays);
        Assert.Equal(20, policy.DiscountPercent);
    }

    [Fact]
    public void From_NullStrings_ReturnsDefault()
    {
        Assert.Equal(ShelfPolicy.Default, ShelfPolicy.From(null, null, null));
    }

    [Fact]
    public void From_ValidStrings_ReturnsValues()
    {
        ShelfPolicy policy = ShelfPolicy.From("5", "3", "15");

        Assert.Equal(new ShelfPolicy(5, 3, 15), policy);
    }

    [Theory]
    [InlineData("abc", "x", "")]
    [InlineData(null, "", "мусор")]
    public void From_Garbage_ReturnsDefaultForEachField(string? warning, string? discount, string? percent)
    {
        Assert.Equal(ShelfPolicy.Default, ShelfPolicy.From(warning, discount, percent));
    }

    [Fact]
    public void From_OutOfRange_ReturnsDefaultForInvalidFields()
    {
        ShelfPolicy policy = ShelfPolicy.From("-1", "-5", "91");

        Assert.Equal(ShelfPolicy.Default, policy);
    }

    [Fact]
    public void From_Boundaries_AreAccepted()
    {
        Assert.Equal(new ShelfPolicy(0, 0, 0), ShelfPolicy.From("0", "0", "0"));
        Assert.Equal(
            new ShelfPolicy(ShelfPolicy.MaxDays, ShelfPolicy.MaxDays, ShelfPolicy.MaxDiscountPercent),
            ShelfPolicy.From("60", "60", "90"));
    }

    [Fact]
    public void From_OneFieldGarbage_OtherFieldsKept()
    {
        ShelfPolicy policy = ShelfPolicy.From("abc", "4", "15");

        Assert.Equal(new ShelfPolicy(3, 4, 15), policy);
    }

    [Fact]
    public void FromSettings_EmptyStorage_ReturnsDefault()
    {
        var settings = new EfSettingsRepository(_fixture.Factory);

        Assert.Equal(ShelfPolicy.Default, ShelfPolicy.From(settings));
    }

    [Fact]
    public void FromSettings_ReadsValuesByKeys()
    {
        var settings = new EfSettingsRepository(_fixture.Factory);
        settings.Set(SettingsKeys.WarningDays, "7");
        settings.Set(SettingsKeys.DiscountDays, "4");
        settings.Set(SettingsKeys.DiscountPercent, "25");

        Assert.Equal(new ShelfPolicy(7, 4, 25), ShelfPolicy.From(settings));
    }
}
