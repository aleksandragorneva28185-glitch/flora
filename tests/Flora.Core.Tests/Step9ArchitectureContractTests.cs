using System.Text.RegularExpressions;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Архитектурный контракт шага 9: Presentation не считает скидки/средний
/// чек/порядок строк само, MessageBox только вне Presentation, окна
/// отчётов и настроек лежат в корне Flora.App, а все привязки XAML
/// указывают на существующие свойства моделей.
/// </summary>
public class Step9ArchitectureContractTests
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

    [Fact]
    public void Presentation_UsesReportEngineAndShelfPolicy_WithoutOwnMathOrOrdering()
    {
        string presentationDir = Path.Combine(
            FindRepoRoot(), "src", "Flora.App", "Presentation");
        string reportsVm = File.ReadAllText(
            Path.Combine(presentationDir, "ReportsViewModel.cs"));

        Assert.Contains("ReportEngine.ShelfReport", reportsVm);
        Assert.Contains("ReportEngine.StockReport", reportsVm);
        Assert.Contains("ReportEngine.SalesReport", reportsVm);
        Assert.Contains("ShelfPolicy.From", reportsVm);
        Assert.DoesNotContain("OrderBy", reportsVm);

        foreach (string file in Directory.GetFiles(presentationDir, "*.cs"))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("Math.Round", text);
            Assert.DoesNotContain("MidpointRounding", text);
        }
    }

    [Fact]
    public void DialogService_DeclaresReportsSettingsConfirm_AndWpfServiceInAppRootUsesMessageBox()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string presentationDir = Path.Combine(appRoot, "Presentation");
        string dialogPath = Path.Combine(appRoot, "WpfDialogService.cs");

        string idialog = File.ReadAllText(
            Path.Combine(presentationDir, "IDialogService.cs"));
        Assert.Contains("void ShowReports();", idialog);
        Assert.Contains("void ShowSettings();", idialog);
        Assert.Contains("bool Confirm(string message);", idialog);

        Assert.True(File.Exists(dialogPath), "WpfDialogService.cs должен лежать в корне Flora.App");
        Assert.False(
            File.Exists(Path.Combine(presentationDir, "WpfDialogService.cs")),
            "WpfDialogService.cs не должен лежать в Presentation");

        string wpfDialog = File.ReadAllText(dialogPath);
        Assert.Contains("class WpfDialogService : IDialogService", wpfDialog);
        Assert.Contains("public void ShowReports()", wpfDialog);
        Assert.Contains("public void ShowSettings()", wpfDialog);
        Assert.Contains("public bool Confirm(string message)", wpfDialog);
        Assert.Contains("MessageBox.Show", wpfDialog);

        foreach (string file in Directory.GetFiles(presentationDir, "*.cs"))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("System.Windows.MessageBox", text);
            Assert.DoesNotContain("MessageBox.Show", text);
        }
    }

    [Fact]
    public void ReportsAndSettingsWindows_AreInAppRoot_WithViewModelDataContext()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string presentationDir = Path.Combine(appRoot, "Presentation");

        string reportsCodeBehind = Path.Combine(appRoot, "ReportsWindow.xaml.cs");
        string settingsCodeBehind = Path.Combine(appRoot, "SettingsWindow.xaml.cs");
        Assert.True(File.Exists(reportsCodeBehind));
        Assert.True(File.Exists(settingsCodeBehind));
        Assert.False(File.Exists(Path.Combine(presentationDir, "ReportsWindow.xaml.cs")));
        Assert.False(File.Exists(Path.Combine(presentationDir, "SettingsWindow.xaml.cs")));

        string reportsText = File.ReadAllText(reportsCodeBehind);
        Assert.Contains("ReportsWindow(ReportsViewModel viewModel)", reportsText);
        Assert.Contains("DataContext = viewModel;", reportsText);

        string settingsText = File.ReadAllText(settingsCodeBehind);
        Assert.Contains("SettingsWindow(SettingsViewModel viewModel)", settingsText);
        Assert.Contains("DataContext = viewModel;", settingsText);
    }

    [Fact]
    public void ReportsSettingsAndMainWindows_AllBindings_ReferToExistingViewModelProperties()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string presentationDir = Path.Combine(appRoot, "Presentation");

        // Окно отчётов: три таблицы — сроки, остатки, продажи.
        string reportsXaml = File.ReadAllText(Path.Combine(appRoot, "ReportsWindow.xaml"));
        string reportsVmSource = File.ReadAllText(
            Path.Combine(presentationDir, "ReportsViewModel.cs"));
        MatchCollection reportBlocks = Regex.Matches(
            reportsXaml, @"<DataGrid\.Columns>(.*?)</DataGrid\.Columns>", RegexOptions.Singleline);
        Assert.Equal(3, reportBlocks.Count);

        List<string> reportsRootBindings =
            ExtractBindingPaths(RemoveMatches(reportsXaml, reportBlocks)).Distinct().ToList();
        List<string> shelfBindings = ExtractBindingPaths(
            reportBlocks[0].Groups[1].Value).Distinct().ToList();
        List<string> stockBindings = ExtractBindingPaths(
            reportBlocks[1].Groups[1].Value).Distinct().ToList();
        List<string> salesBindings = ExtractBindingPaths(
            reportBlocks[2].Groups[1].Value).Distinct().ToList();

        foreach (string expected in new[]
        {
            "ValidationSummary", "ShelfTotalText", "StockTotalText", "SalesSummaryText",
            "SalesFromText", "SalesToText", "BuildSalesCommand",
            "ShelfRows", "StockRows", "SalesRows",
        })
        {
            Assert.Contains(expected, reportsRootBindings);
        }

        foreach (string expected in new[]
        {
            "FlowerName", "ArrivedText", "ExpiresText", "DaysLeft", "StatusText",
            "Remaining", "PriceText", "LineTotalText",
        })
        {
            Assert.Contains(expected, shelfBindings);
        }

        foreach (string expected in new[]
        {
            "FlowerName", "ExpiresText", "Remaining", "PurchasePriceText",
            "SellingPriceText", "PurchaseValueText", "SellingValueText",
        })
        {
            Assert.Contains(expected, stockBindings);
        }

        foreach (string expected in new[]
        {
            "Id", "ClientName", "BouquetName", "CreatedText", "TotalText",
        })
        {
            Assert.Contains(expected, salesBindings);
        }

        AssertBindingsExist(reportsRootBindings, ExtractRootProperties(reportsVmSource),
            "ReportsWindow.xaml", "ReportsViewModel");
        AssertBindingsExist(shelfBindings,
            ExtractRecordProperties(reportsVmSource, "ShelfReportRowViewModel"),
            "ReportsWindow.xaml", "ShelfReportRowViewModel");
        AssertBindingsExist(stockBindings,
            ExtractRecordProperties(reportsVmSource, "StockReportRowViewModel"),
            "ReportsWindow.xaml", "StockReportRowViewModel");
        AssertBindingsExist(salesBindings,
            ExtractRecordProperties(reportsVmSource, "SalesReportRowViewModel"),
            "ReportsWindow.xaml", "SalesReportRowViewModel");

        // Окно настроек.
        string settingsXaml = File.ReadAllText(Path.Combine(appRoot, "SettingsWindow.xaml"));
        string settingsVmSource = File.ReadAllText(
            Path.Combine(presentationDir, "SettingsViewModel.cs"));
        List<string> settingsBindings =
            ExtractBindingPaths(settingsXaml).Distinct().ToList();
        foreach (string expected in new[]
        {
            "WarningDaysText", "DiscountDaysText", "DiscountPercentText",
            "SaveCommand", "DefaultsCommand", "DeleteAllCommand",
            "ValidationSummary", "SuccessMessage",
        })
        {
            Assert.Contains(expected, settingsBindings);
        }

        AssertBindingsExist(settingsBindings,
            ExtractDeclaredProperties(settingsVmSource),
            "SettingsWindow.xaml", "SettingsViewModel");

        // Главное окно: кнопки «Отчёты» и «Настройки» после «Заказов».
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
        Assert.Contains("ShowReportsCommand", mainRootBindings);
        Assert.Contains("ShowSettingsCommand", mainRootBindings);

        AssertBindingsExist(mainRootBindings, ExtractDeclaredProperties(mainVmSource),
            "MainWindow.xaml", "MainViewModel");
        AssertBindingsExist(ExtractBindingPaths(mainBlocks[0].Groups[1].Value),
            ExtractDeclaredProperties(bouquetRowSource),
            "MainWindow.xaml", "BouquetRowViewModel");
        AssertBindingsExist(ExtractBindingPaths(mainBlocks[1].Groups[1].Value),
            ExtractDeclaredProperties(batchRowSource),
            "MainWindow.xaml", "BatchRowViewModel");

        Assert.Matches(
            new Regex(@"Content=""Отчёты""[^>]*Command=""\{Binding ShowReportsCommand\}""",
                RegexOptions.Singleline),
            mainXaml);
        Assert.Matches(
            new Regex(@"Content=""Настройки""[^>]*Command=""\{Binding ShowSettingsCommand\}""",
                RegexOptions.Singleline),
            mainXaml);

        int ordersIndex = mainXaml.IndexOf("Content=\"Заказы\"", StringComparison.Ordinal);
        int reportsIndex = mainXaml.IndexOf("Content=\"Отчёты\"", StringComparison.Ordinal);
        int settingsIndex = mainXaml.IndexOf("Content=\"Настройки\"", StringComparison.Ordinal);
        Assert.True(ordersIndex >= 0);
        Assert.True(reportsIndex > ordersIndex);
        Assert.True(settingsIndex > reportsIndex);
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
}
