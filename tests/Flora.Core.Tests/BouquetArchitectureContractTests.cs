using System.Text.RegularExpressions;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Архитектурный контракт шага 6: движки Core без часов, Presentation
/// использует BouquetPriceEngine/DiscountEngine и не считает цены само,
/// диалог букетов объявлен в IDialogService и реализован в корне Flora.App,
/// привязки BouquetsWindow и MainWindow указывают на существующие свойства.
/// </summary>
public class BouquetArchitectureContractTests
{
    [Fact]
    public void CoreEngines_DoNotUseDateTimeNowOrToday()
    {
        string directory = Path.Combine(
            FindRepoRoot(), "src", "Flora.Core", "Engines");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotMatch(
                new Regex(@"\bDateTime(?:Offset)?\.(?:Now|UtcNow|Today)\b"),
                text);
        }
    }

    [Fact]
    public void Presentation_UsesCorePricingEngines_AndDoesNotComputePricesManually()
    {
        string presentationDir = Path.Combine(
            FindRepoRoot(), "src", "Flora.App", "Presentation");
        string bouquetsVm = File.ReadAllText(
            Path.Combine(presentationDir, "BouquetsViewModel.cs"));
        string mainVm = File.ReadAllText(
            Path.Combine(presentationDir, "MainViewModel.cs"));

        Assert.Contains("BouquetPriceEngine.CompositionPriceKopecks", bouquetsVm);
        Assert.Contains("BouquetPriceEngine.CustomPriceKopecks", bouquetsVm);
        Assert.Contains("BouquetPriceEngine.BuildOffers", bouquetsVm);
        Assert.Contains("ShelfPolicy.From", bouquetsVm);
        Assert.Contains("BouquetPriceEngine.BuildOffers", mainVm);
        Assert.Contains("BouquetPriceEngine.CustomPriceKopecks", mainVm);
        Assert.Contains("ShelfPolicy.From", mainVm);

        foreach (string file in Directory.GetFiles(presentationDir, "*.cs"))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("Math.Round", text);
            Assert.DoesNotContain("MidpointRounding", text);
        }
    }

    [Fact]
    public void DialogService_DeclaresAndImplementsShowBouquets_AndWpfServiceIsInAppRoot()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string presentationDir = Path.Combine(appRoot, "Presentation");
        string dialogPath = Path.Combine(appRoot, "WpfDialogService.cs");

        Assert.Contains(
            "void ShowBouquets();",
            File.ReadAllText(Path.Combine(presentationDir, "IDialogService.cs")));
        Assert.True(File.Exists(dialogPath), "WpfDialogService.cs должен лежать в корне Flora.App");
        Assert.False(
            File.Exists(Path.Combine(presentationDir, "WpfDialogService.cs")),
            "WpfDialogService.cs не должен лежать в Presentation");

        string wpfDialog = File.ReadAllText(dialogPath);
        Assert.Contains("class WpfDialogService : IDialogService", wpfDialog);
        Assert.Contains("public void ShowBouquets()", wpfDialog);
        Assert.Contains("new BouquetsViewModel(", wpfDialog);
    }

    [Fact]
    public void BouquetsWindowAndMainWindow_AllBindings_ReferToExistingViewModelProperties()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string presentationDir = Path.Combine(appRoot, "Presentation");

        // Главное окно: корень — MainViewModel, таблицы — букеты и партии.
        string mainXaml = File.ReadAllText(Path.Combine(appRoot, "MainWindow.xaml"));
        string mainVmSource = File.ReadAllText(
            Path.Combine(presentationDir, "MainViewModel.cs"));
        string bouquetRowSource = File.ReadAllText(
            Path.Combine(presentationDir, "BouquetRowViewModel.cs"));
        string batchRowSource = File.ReadAllText(
            Path.Combine(presentationDir, "BatchRowViewModel.cs"));

        MatchCollection mainBlocks = Regex.Matches(
            mainXaml, @"<DataGrid\.Columns>(.*?)</DataGrid\.Columns>", RegexOptions.Singleline);
        Assert.Equal(2, mainBlocks.Count);

        List<string> mainRootBindings =
            ExtractBindingPaths(RemoveMatches(mainXaml, mainBlocks)).Distinct().ToList();
        List<string> bouquetRowBindings = ExtractBindingPaths(
            mainBlocks[0].Groups[1].Value).Distinct().ToList();
        List<string> batchRowBindings = ExtractBindingPaths(
            mainBlocks[1].Groups[1].Value).Distinct().ToList();

        Assert.Contains("ShowBouquetsCommand", mainRootBindings);
        AssertBindingsExist(mainRootBindings, ExtractDeclaredProperties(mainVmSource),
            "MainWindow.xaml", "MainViewModel");
        AssertBindingsExist(bouquetRowBindings, ExtractDeclaredProperties(bouquetRowSource),
            "MainWindow.xaml", "BouquetRowViewModel");
        AssertBindingsExist(batchRowBindings, ExtractDeclaredProperties(batchRowSource),
            "MainWindow.xaml", "BatchRowViewModel");

        // Окно букетов: корень — BouquetsViewModel, таблицы — состав и букеты.
        string bouquetsXaml = File.ReadAllText(Path.Combine(appRoot, "BouquetsWindow.xaml"));
        string bouquetsVmSource = File.ReadAllText(
            Path.Combine(presentationDir, "BouquetsViewModel.cs"));

        MatchCollection bouquetBlocks = Regex.Matches(
            bouquetsXaml, @"<DataGrid\.Columns>(.*?)</DataGrid\.Columns>", RegexOptions.Singleline);
        Assert.Equal(2, bouquetBlocks.Count);

        List<string> bouquetsRootBindings =
            ExtractBindingPaths(RemoveMatches(bouquetsXaml, bouquetBlocks)).Distinct().ToList();
        List<string> compositionBindings = ExtractBindingPaths(
            bouquetBlocks[0].Groups[1].Value).Distinct().ToList();
        List<string> catalogBindings = ExtractBindingPaths(
            bouquetBlocks[1].Groups[1].Value).Distinct().ToList();

        Assert.Contains("EditKind", bouquetsRootBindings);
        Assert.Contains("IsPriceEditable", bouquetsRootBindings);
        Assert.Contains("PriceHint", bouquetsRootBindings);
        Assert.Contains("CompositionText", catalogBindings);
        Assert.Contains("PriceText", catalogBindings);
        Assert.Contains("NoteText", catalogBindings);

        AssertBindingsExist(bouquetsRootBindings, ExtractRootProperties(bouquetsVmSource),
            "BouquetsWindow.xaml", "BouquetsViewModel");
        AssertBindingsExist(compositionBindings,
            ExtractRecordProperties(bouquetsVmSource, "CompositionLineViewModel"),
            "BouquetsWindow.xaml", "CompositionLineViewModel");
        AssertBindingsExist(catalogBindings,
            ExtractRecordProperties(bouquetsVmSource, "BouquetItemViewModel"),
            "BouquetsWindow.xaml", "BouquetItemViewModel");
    }

    private static void AssertBindingsExist(
        IEnumerable<string> bindings, HashSet<string> properties,
        string xamlName, string typeName)
    {
        foreach (string binding in bindings)
        {
            Assert.True(
                properties.Contains(binding),
                $"{xamlName}: у {typeName} нет свойства «{binding}»");
        }
    }

    private static string RemoveMatches(string xaml, MatchCollection matches)
    {
        string result = xaml;
        for (int i = matches.Count - 1; i >= 0; i--)
        {
            result = result.Remove(matches[i].Index, matches[i].Length);
        }

        return result;
    }

    private static IEnumerable<string> ExtractBindingPaths(string xaml)
    {
        foreach (Match match in Regex.Matches(xaml, @"\{Binding\s+([^}]+)\}"))
        {
            string expression = match.Groups[1].Value.Trim();
            string path = expression.StartsWith("Path=", StringComparison.Ordinal)
                ? expression.Substring("Path=".Length).Split(',')[0].Trim()
                : expression.Split(',')[0].Trim();
            if (path.Length > 0)
            {
                yield return path;
            }
        }
    }

    private static HashSet<string> ExtractRootProperties(string source)
    {
        Match firstRecord = Regex.Match(
            source, @"public\s+sealed\s+record\s+\w+", RegexOptions.Multiline);
        string rootPart = firstRecord.Success
            ? source.Substring(0, firstRecord.Index)
            : source;
        return ExtractDeclaredProperties(rootPart);
    }

    private static HashSet<string> ExtractRecordProperties(string source, string recordName)
    {
        Match declaration = Regex.Match(
            source,
            $@"public\s+sealed\s+record\s+{Regex.Escape(recordName)}\s*\(");
        Assert.True(declaration.Success, $"Не найдена запись {recordName}");

        int start = declaration.Index;
        Match nextRecord = Regex.Match(
            source.Substring(start + declaration.Length),
            @"public\s+sealed\s+record\s+\w+");
        int end = nextRecord.Success
            ? start + declaration.Length + nextRecord.Index
            : source.Length;
        string segment = source.Substring(start, end - start);

        HashSet<string> properties = ExtractDeclaredProperties(segment);
        Match header = Regex.Match(
            segment,
            @"public\s+sealed\s+record\s+\w+\s*\((.*?)\)",
            RegexOptions.Singleline);
        if (header.Success)
        {
            foreach (string parameter in header.Groups[1].Value.Split(','))
            {
                string cleaned = parameter.Trim();
                int defaultValue = cleaned.IndexOf('=');
                if (defaultValue >= 0)
                {
                    cleaned = cleaned.Substring(0, defaultValue).Trim();
                }

                Match name = Regex.Match(cleaned, @"(\w+)\s*$");
                if (name.Success)
                {
                    properties.Add(name.Groups[1].Value);
                }
            }
        }

        return properties;
    }

    private static HashSet<string> ExtractDeclaredProperties(string part)
    {
        var properties = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in Regex.Matches(
            part,
            @"public\s+(?:sealed\s+)?[A-Za-z0-9_<>,\?\[\]\.]+\s+(\w+)\s*(?=\{|=>)"))
        {
            properties.Add(match.Groups[1].Value);
        }

        return properties;
    }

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
}
