using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт ShelfPolicy шага 5: константы и дефолты, терпимое чтение
/// строк настроек с независимым откатом полей, границы диапазонов,
/// чтение ключей из EfSettingsRepository на временной базе.
/// </summary>
public class ShelfPolicyContractTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void Default_ConstantsAndPolicy_MatchContract()
    {
        Assert.Equal(3, ShelfPolicy.DefaultWarningDays);
        Assert.Equal(2, ShelfPolicy.DefaultDiscountDays);
        Assert.Equal(20, ShelfPolicy.DefaultDiscountPercent);
        Assert.Equal(60, ShelfPolicy.MaxDays);
        Assert.Equal(90, ShelfPolicy.MaxDiscountPercent);
        Assert.Equal(new ShelfPolicy(3, 2, 20), ShelfPolicy.Default);
        Assert.Equal(ShelfPolicy.Default, ShelfPolicy.From(null, null, null));
    }

    [Theory]
    [InlineData("5", "3", "15", 5, 3, 15)]
    [InlineData("0", "0", "0", 0, 0, 0)]
    [InlineData("60", "60", "90", 60, 60, 90)]
    [InlineData("60", "0", "90", 60, 0, 90)]
    [InlineData("1", "2", "3", 1, 2, 3)]
    public void From_ValidValues_ReturnsAllFields(
        string warning, string discount, string percent,
        int expectedWarning, int expectedDiscount, int expectedPercent)
    {
        ShelfPolicy policy = ShelfPolicy.From(warning, discount, percent);

        Assert.Equal(expectedWarning, policy.WarningDays);
        Assert.Equal(expectedDiscount, policy.DiscountDays);
        Assert.Equal(expectedPercent, policy.DiscountPercent);
    }

    [Theory]
    [InlineData(null, "4", "15", 3, 4, 15)]
    [InlineData("", "4", "15", 3, 4, 15)]
    [InlineData("   ", "4", "15", 3, 4, 15)]
    [InlineData("abc", "4", "15", 3, 4, 15)]
    [InlineData("5.0", "4", "15", 3, 4, 15)]
    [InlineData("5,0", "4", "15", 3, 4, 15)]
    [InlineData("-1", "4", "15", 3, 4, 15)]
    [InlineData("61", "4", "15", 3, 4, 15)]
    [InlineData("7", null, "15", 7, 2, 15)]
    [InlineData("7", "", "15", 7, 2, 15)]
    [InlineData("7", "abc", "15", 7, 2, 15)]
    [InlineData("7", "-1", "15", 7, 2, 15)]
    [InlineData("7", "61", "15", 7, 2, 15)]
    [InlineData("7", "4", null, 7, 4, 20)]
    [InlineData("7", "4", "", 7, 4, 20)]
    [InlineData("7", "4", "abc", 7, 4, 20)]
    [InlineData("7", "4", "-1", 7, 4, 20)]
    [InlineData("7", "4", "91", 7, 4, 20)]
    [InlineData("abc", "x", "", 3, 2, 20)]
    public void From_InvalidOrMissingField_FallsBackOnlyThatField(
        string? warning, string? discount, string? percent,
        int expectedWarning, int expectedDiscount, int expectedPercent)
    {
        ShelfPolicy policy = ShelfPolicy.From(warning, discount, percent);

        Assert.Equal(expectedWarning, policy.WarningDays);
        Assert.Equal(expectedDiscount, policy.DiscountDays);
        Assert.Equal(expectedPercent, policy.DiscountPercent);
    }

    [Fact]
    public void From_NullSettingsRepository_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ShelfPolicy.From(null!));
    }

    [Fact]
    public void FromSettings_EmptyDatabase_ReturnsDefault()
    {
        var settings = new EfSettingsRepository(_fixture.Factory);

        Assert.Equal(ShelfPolicy.Default, ShelfPolicy.From(settings));
    }

    [Fact]
    public void FromSettings_AfterSet_ReadsKeys()
    {
        var settings = new EfSettingsRepository(_fixture.Factory);
        settings.Set(SettingsKeys.WarningDays, "7");
        settings.Set(SettingsKeys.DiscountDays, "4");
        settings.Set(SettingsKeys.DiscountPercent, "25");

        Assert.Equal(new ShelfPolicy(7, 4, 25), ShelfPolicy.From(settings));
    }

    [Fact]
    public void FromSettings_GarbageField_FallsBackOnlyThatField()
    {
        var settings = new EfSettingsRepository(_fixture.Factory);
        settings.Set(SettingsKeys.WarningDays, "10");
        settings.Set(SettingsKeys.DiscountDays, "abc");
        settings.Set(SettingsKeys.DiscountPercent, "90");

        Assert.Equal(new ShelfPolicy(10, 2, 90), ShelfPolicy.From(settings));
    }
}
