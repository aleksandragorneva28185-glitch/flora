using System.Reflection;
using Flora.Core.Data;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Архитектурный контракт шага 10 по исходникам: DemoDataSeeder в Core,
/// без DateTime.Now/Today, считает цены движками; App.xaml.cs
/// распознаёт --demo, берёт дату из IClock, вызывает сидер после DI,
/// ставит пометку «(демо)» в заголовке и обрабатывает ошибку заполнения.
/// </summary>
public class DemoModeArchitectureContractTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Flora.sln")))
        {
            dir = dir.Parent;
        }

        Assert.True(dir is not null, "Корень репозитория (Flora.sln) не найден");
        return dir!.FullName;
    }

    private static string ReadAppSource() => File.ReadAllText(Path.Combine(
        FindRepoRoot(), "src", "Flora.App", "App.xaml.cs"));

    private static string ReadSeederSource() => File.ReadAllText(Path.Combine(
        FindRepoRoot(), "src", "Flora.Core", "Data", "DemoDataSeeder.cs"));

    [Fact]
    public void DemoDataSeeder_SourceFile_ExistsInCoreData()
    {
        Assert.True(File.Exists(Path.Combine(
            FindRepoRoot(), "src", "Flora.Core", "Data", "DemoDataSeeder.cs")));
    }

    [Fact]
    public void DemoDataSeeder_IsStaticClass_WithTwoPublicSeedIfEmptyOverloads()
    {
        Type type = typeof(DemoDataSeeder);

        Assert.True(type.IsAbstract && type.IsSealed);
        Assert.Equal(
            2,
            type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Count(m => m.Name == "SeedIfEmpty"));
        Assert.Contains("public static class DemoDataSeeder", ReadSeederSource());
    }

    [Fact]
    public void DemoDataSeeder_Source_DoesNotUseDateTimeNowOrToday()
    {
        string source = ReadSeederSource();

        Assert.DoesNotContain("DateTime.Now", source);
        Assert.DoesNotContain("DateTime.Today", source);
    }

    [Fact]
    public void DemoDataSeeder_UsesCorePricingEngines_ForCustomPriceAndOrderTotal()
    {
        string source = ReadSeederSource();

        Assert.Contains("BouquetPriceEngine.CustomPriceKopecks", source);
        Assert.Contains("OrderEngine.TotalKopecks", source);
    }

    [Fact]
    public void AppStartup_RecognizesDemoArgument_AndSelectsDemoPaths()
    {
        string source = ReadAppSource();

        Assert.Contains("\"--demo\"", source);
        Assert.Contains("AppPaths.ForDemo()", source);
    }

    [Fact]
    public void AppStartup_CallsDemoSeeder_AfterServiceProviderBuilt()
    {
        string source = ReadAppSource();
        int build = source.IndexOf("BuildServiceProvider()", StringComparison.Ordinal);
        int seed = source.IndexOf("DemoDataSeeder.SeedIfEmpty", StringComparison.Ordinal);

        Assert.True(build >= 0 && seed > build);
    }

    [Fact]
    public void AppStartup_DemoDate_ComesFromIClock_NotSystemDateTime()
    {
        string source = ReadAppSource();

        Assert.Contains("DateOnly.FromDateTime", source);
        Assert.Contains("IClock", source);
        Assert.DoesNotContain("DateTime.Today", source);
        Assert.DoesNotContain("DateTime.Now", source);
    }

    [Fact]
    public void AppStartup_DemoMode_AppendsDemoTitleMark()
    {
        Assert.Contains("window.Title += \" (демо)\"", ReadAppSource());
    }

    [Fact]
    public void AppStartup_DemoSeedFailure_ShowsMessageBoxAndShutsDownWithMinusOne()
    {
        string source = ReadAppSource();

        Assert.Contains("Не удалось подготовить демонстрационные данные", source);
        Assert.Contains("MessageBox.Show", source);
        Assert.Contains("Shutdown(-1)", source);
    }

    [Fact]
    public void MainWindowXaml_Title_IsBaseTitle_WithoutDemoSuffix()
    {
        string xaml = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "Flora.App", "MainWindow.xaml"));

        Assert.Contains("Title=\"Флора — система учёта цветочного магазина\"", xaml);
        Assert.DoesNotContain("(демо)", xaml);
    }
}
