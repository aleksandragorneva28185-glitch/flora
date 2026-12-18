using System.Text.RegularExpressions;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Архитектурный контракт шага 8: движки Core без часов, Presentation
/// не считает скидку сама и использует OrderEngine, ShowOrders объявлен
/// в IDialogService и реализован в корне Flora.App, привязки OrdersWindow,
/// BuilderWindow и MainWindow указывают на существующие свойства.
/// </summary>
public class OrdersArchitectureContractTests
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
    public void Presentation_UsesOrderEngineAndCoreEngines_WithoutOwnDiscountMath()
    {
        string presentationDir = Path.Combine(
            FindRepoRoot(), "src", "Flora.App", "Presentation");
        string ordersVm = File.ReadAllText(
            Path.Combine(presentationDir, "OrdersViewModel.cs"));

        Assert.Contains("OrderEngine.TotalKopecks", ordersVm);
        Assert.Contains("OrderEngine.IsOverdue", ordersVm);
        Assert.Contains("ShelfPolicy.From", ordersVm);
        Assert.Contains("BouquetPriceEngine.BuildOffers", ordersVm);
        Assert.Contains("BouquetPriceEngine.CustomPriceKopecks", ordersVm);

        foreach (string file in Directory.GetFiles(presentationDir, "*.cs"))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("Math.Round", text);
            Assert.DoesNotContain("MidpointRounding", text);
        }
    }

    [Fact]
    public void DialogService_DeclaresAndImplementsShowOrders_AndWpfServiceIsInAppRoot()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string presentationDir = Path.Combine(appRoot, "Presentation");
        string dialogPath = Path.Combine(appRoot, "WpfDialogService.cs");

        Assert.Contains(
            "void ShowOrders();",
            File.ReadAllText(Path.Combine(presentationDir, "IDialogService.cs")));
        Assert.True(File.Exists(dialogPath), "WpfDialogService.cs должен лежать в корне Flora.App");
        Assert.False(
            File.Exists(Path.Combine(presentationDir, "WpfDialogService.cs")),
            "WpfDialogService.cs не должен лежать в Presentation");

        string wpfDialog = File.ReadAllText(dialogPath);
        Assert.Contains("class WpfDialogService : IDialogService", wpfDialog);
        Assert.Contains("public void ShowOrders()", wpfDialog);
        Assert.Contains("new OrdersViewModel(", wpfDialog);
        Assert.Contains("new BuilderViewModel(", wpfDialog);
    }

    [Fact]
    public void OrdersBuilderAndMainWindows_AllBindings_ReferToExistingViewModelProperties()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string presentationDir = Path.Combine(appRoot, "Presentation");

        // Окно заказов.
        string ordersXaml = File.ReadAllText(Path.Combine(appRoot, "OrdersWindow.xaml"));
        string ordersVmSource = File.ReadAllText(
            Path.Combine(presentationDir, "OrdersViewModel.cs"));
        MatchCollection ordersBlocks = Regex.Matches(
            ordersXaml, @"<DataGrid\.Columns>(.*?)</DataGrid\.Columns>", RegexOptions.Singleline);
        Assert.Single(ordersBlocks);

        List<string> ordersRootBindings =
            ExtractBindingPaths(RemoveMatches(ordersXaml, ordersBlocks)).Distinct().ToList();
        List<string> orderItemBindings = ExtractBindingPaths(
            ordersBlocks[0].Groups[1].Value).Distinct().ToList();

        Assert.Contains("ClientOptions", ordersRootBindings);
        Assert.Contains("EditClient", ordersRootBindings);
        Assert.Contains("BouquetOptions", ordersRootBindings);
        Assert.Contains("EditBouquet", ordersRootBindings);
        Assert.Contains("EditDeliveryNeeded", ordersRootBindings);
        Assert.Contains("EditDeliveryCostText", ordersRootBindings);
        Assert.Contains("PriceHint", ordersRootBindings);
        Assert.Contains("SaveChangesCommand", ordersRootBindings);
        Assert.Contains("MarkInProgressCommand", ordersRootBindings);
        Assert.Contains("MarkReadyCommand", ordersRootBindings);
        Assert.Contains("MarkDeliveredCommand", ordersRootBindings);
        Assert.Contains("CancelCommand", ordersRootBindings);
        Assert.Contains("SuccessMessage", ordersRootBindings);
        Assert.Contains("CreatedText", orderItemBindings);
        Assert.Contains("ReadyText", orderItemBindings);
        Assert.Contains("StatusText", orderItemBindings);
        Assert.Contains("DeliveryText", orderItemBindings);
        Assert.Contains("TotalText", orderItemBindings);
        Assert.Contains("OverdueText", orderItemBindings);

        AssertBindingsExist(ordersRootBindings, ExtractRootProperties(ordersVmSource),
            "OrdersWindow.xaml", "OrdersViewModel");
        AssertBindingsExist(orderItemBindings,
            ExtractRecordProperties(ordersVmSource, "OrderItemViewModel"),
            "OrdersWindow.xaml", "OrderItemViewModel");

        // Окно конструктора: новые привязки «Оформить заказ».
        string builderXaml = File.ReadAllText(Path.Combine(appRoot, "BuilderWindow.xaml"));
        string builderVmSource = File.ReadAllText(
            Path.Combine(presentationDir, "BuilderViewModel.cs"));
        MatchCollection builderBlocks = Regex.Matches(
            builderXaml, @"<DataGrid\.Columns>(.*?)</DataGrid\.Columns>", RegexOptions.Singleline);
        Assert.Equal(2, builderBlocks.Count);
        List<string> builderRootBindings =
            ExtractBindingPaths(RemoveMatches(builderXaml, builderBlocks)).Distinct().ToList();

        Assert.Contains("ClientOptions", builderRootBindings);
        Assert.Contains("SelectedClient", builderRootBindings);
        Assert.Contains("OrderReadyOnText", builderRootBindings);
        Assert.Contains("PlaceOrderCommand", builderRootBindings);

        AssertBindingsExist(builderRootBindings, ExtractRootProperties(builderVmSource),
            "BuilderWindow.xaml", "BuilderViewModel");
        AssertBindingsExist(ExtractBindingPaths(builderBlocks[0].Groups[1].Value),
            ExtractRecordProperties(builderVmSource, "StockOfferViewModel"),
            "BuilderWindow.xaml", "StockOfferViewModel");
        AssertBindingsExist(ExtractBindingPaths(builderBlocks[1].Groups[1].Value),
            ExtractRecordProperties(builderVmSource, "CompositionLineViewModel"),
            "BuilderWindow.xaml", "CompositionLineViewModel");

        // Главное окно: кнопка «Заказы» и остальные привязки.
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
        Assert.Contains("ShowOrdersCommand", mainRootBindings);

        AssertBindingsExist(mainRootBindings, ExtractDeclaredProperties(mainVmSource),
            "MainWindow.xaml", "MainViewModel");
        AssertBindingsExist(ExtractBindingPaths(mainBlocks[0].Groups[1].Value),
            ExtractDeclaredProperties(bouquetRowSource),
            "MainWindow.xaml", "BouquetRowViewModel");
        AssertBindingsExist(ExtractBindingPaths(mainBlocks[1].Groups[1].Value),
            ExtractDeclaredProperties(batchRowSource),
            "MainWindow.xaml", "BatchRowViewModel");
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
