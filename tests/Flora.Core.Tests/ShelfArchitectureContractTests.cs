using System.Text.RegularExpressions;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Архитектурный контракт шага 5: движки Core не читают часы напрямую,
/// Presentation не считает скидку само (использует DiscountEngine и
/// ShelfPolicy), а привязки MainWindow и BatchesWindow указывают на
/// существующие свойства моделей.
/// </summary>
public class ShelfArchitectureContractTests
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
    public void Presentation_UsesDiscountEngineAndShelfPolicy_WithoutOwnDiscountRounding()
    {
        string presentationDir = Path.Combine(
            FindRepoRoot(), "src", "Flora.App", "Presentation");
        string mainViewModel = File.ReadAllText(
            Path.Combine(presentationDir, "MainViewModel.cs"));
        string batchesViewModel = File.ReadAllText(
            Path.Combine(presentationDir, "BatchesViewModel.cs"));
        string batchRow = File.ReadAllText(
            Path.Combine(presentationDir, "BatchRowViewModel.cs"));

        Assert.Contains("new BatchRowViewModel", mainViewModel);
        Assert.Contains("ShelfPolicy.From", mainViewModel);
        Assert.Contains("DiscountEngine.Evaluate", batchesViewModel);
        Assert.Contains("ShelfPolicy.From", batchesViewModel);
        Assert.Contains("DiscountEngine.Evaluate", batchRow);

        foreach (string file in Directory.GetFiles(presentationDir, "*.cs"))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("MidpointRounding", text);
            Assert.DoesNotContain("Math.Round", text);
        }
    }

    [Fact]
    public void MainWindowAndBatchesWindow_AllBindings_ReferToExistingViewModelProperties()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string presentationDir = Path.Combine(appRoot, "Presentation");

        // Главное окно: корень — MainViewModel, первая таблица — букеты, вторая — партии.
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

        string mainRootXaml = RemoveMatches(mainXaml, mainBlocks);
        List<string> mainRootBindings = ExtractBindingPaths(mainRootXaml).Distinct().ToList();
        List<string> bouquetBindings = ExtractBindingPaths(
            mainBlocks[0].Groups[1].Value).Distinct().ToList();
        List<string> batchBindings = ExtractBindingPaths(
            mainBlocks[1].Groups[1].Value).Distinct().ToList();

        Assert.Contains("ShelfSummary", mainRootBindings);
        Assert.Contains("DaysLeft", batchBindings);
        Assert.Contains("StatusText", batchBindings);
        Assert.Contains("PriceText", batchBindings);

        AssertBindingsExist(mainRootBindings, ExtractDeclaredProperties(mainVmSource),
            "MainWindow.xaml", "MainViewModel");
        AssertBindingsExist(bouquetBindings, ExtractDeclaredProperties(bouquetRowSource),
            "MainWindow.xaml", "BouquetRowViewModel");
        AssertBindingsExist(batchBindings, ExtractDeclaredProperties(batchRowSource),
            "MainWindow.xaml", "BatchRowViewModel");

        // Окно поступлений: корень — BatchesViewModel, строки — партии и списания.
        string batchesXaml = File.ReadAllText(Path.Combine(appRoot, "BatchesWindow.xaml"));
        string batchesVmSource = File.ReadAllText(
            Path.Combine(presentationDir, "BatchesViewModel.cs"));

        MatchCollection batchesBlocks = Regex.Matches(
            batchesXaml, @"<DataGrid\.Columns>(.*?)</DataGrid\.Columns>", RegexOptions.Singleline);
        Assert.Equal(2, batchesBlocks.Count);

        string batchesRootXaml = RemoveMatches(batchesXaml, batchesBlocks);
        List<string> batchesRootBindings =
            ExtractBindingPaths(batchesRootXaml).Distinct().ToList();
        List<string> batchItemBindings = ExtractBindingPaths(
            batchesBlocks[0].Groups[1].Value).Distinct().ToList();
        List<string> writeOffBindings = ExtractBindingPaths(
            batchesBlocks[1].Groups[1].Value).Distinct().ToList();

        Assert.Contains("DaysLeft", batchItemBindings);
        Assert.Contains("StatusText", batchItemBindings);
        Assert.Contains("PriceText", batchItemBindings);

        AssertBindingsExist(batchesRootBindings, ExtractRootProperties(batchesVmSource),
            "BatchesWindow.xaml", "BatchesViewModel");
        AssertBindingsExist(batchItemBindings,
            ExtractRecordProperties(batchesVmSource, "BatchItemViewModel"),
            "BatchesWindow.xaml", "BatchItemViewModel");
        AssertBindingsExist(writeOffBindings,
            ExtractRecordProperties(batchesVmSource, "WriteOffItemViewModel"),
            "BatchesWindow.xaml", "WriteOffItemViewModel");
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
