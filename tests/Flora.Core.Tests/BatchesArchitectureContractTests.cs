using System.Text.RegularExpressions;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Архитектурный контракт шага 4: движки Core не читают часы напрямую,
/// Presentation не знает WPF, а привязки BatchesWindow указывают на
/// существующие свойства BatchesViewModel и её строк.
/// </summary>
public class BatchesArchitectureContractTests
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
    public void Presentation_DoesNotUseWpfControls_AndWpfDialogServiceLivesInAppRoot()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string presentationDir = Path.Combine(appRoot, "Presentation");
        string relayPath = Path.GetFullPath(Path.Combine(presentationDir, "RelayCommand.cs"));

        foreach (string file in Directory.GetFiles(presentationDir, "*.cs"))
        {
            string text = File.ReadAllText(file);
            foreach (Match match in Regex.Matches(
                text, @"^\s*using\s+(System\.Windows[^;]*);", RegexOptions.Multiline))
            {
                Assert.True(
                    match.Groups[1].Value.Trim() == "System.Windows.Input",
                    $"{Path.GetFileName(file)}: запрещённое пространство имён");
            }

            Assert.DoesNotContain("System.Windows.Controls", text);
            Assert.DoesNotContain("System.Windows.Window", text);
            Assert.DoesNotContain("System.Windows.Application", text);
            if (!string.Equals(
                Path.GetFullPath(file), relayPath, StringComparison.OrdinalIgnoreCase))
            {
                Assert.DoesNotContain("System.Windows.Input", text);
            }
        }

        string dialogPath = Path.Combine(appRoot, "WpfDialogService.cs");
        Assert.True(File.Exists(dialogPath), "WpfDialogService.cs должен лежать в корне Flora.App");
        Assert.False(
            File.Exists(Path.Combine(presentationDir, "WpfDialogService.cs")),
            "WpfDialogService.cs не должен лежать в Presentation");

        string dialogSource = File.ReadAllText(dialogPath);
        Assert.Contains("class WpfDialogService : IDialogService", dialogSource);
        Assert.Contains("public void ShowBatches()", dialogSource);
        Assert.Contains(
            "void ShowBatches();",
            File.ReadAllText(Path.Combine(presentationDir, "IDialogService.cs")));
    }

    [Fact]
    public void BatchesWindow_AllBindings_ReferToExistingViewModelProperties()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string xamlPath = Path.Combine(appRoot, "BatchesWindow.xaml");
        string viewModelPath = Path.Combine(
            appRoot, "Presentation", "BatchesViewModel.cs");
        Assert.True(File.Exists(xamlPath), "Не найден BatchesWindow.xaml");

        string xaml = File.ReadAllText(xamlPath);
        string source = File.ReadAllText(viewModelPath);

        HashSet<string> rootProperties = ExtractRootProperties(source);
        HashSet<string> batchProperties =
            ExtractRecordProperties(source, "BatchItemViewModel");
        HashSet<string> writeOffProperties =
            ExtractRecordProperties(source, "WriteOffItemViewModel");

        MatchCollection columnBlocks = Regex.Matches(
            xaml, @"<DataGrid\.Columns>(.*?)</DataGrid\.Columns>", RegexOptions.Singleline);
        Assert.Equal(2, columnBlocks.Count);

        string rootXaml = xaml;
        for (int i = columnBlocks.Count - 1; i >= 0; i--)
        {
            rootXaml = rootXaml.Remove(columnBlocks[i].Index, columnBlocks[i].Length);
        }

        List<string> rootBindings = ExtractBindingPaths(rootXaml).Distinct().ToList();
        List<string> batchBindings = ExtractBindingPaths(
            columnBlocks[0].Groups[1].Value).Distinct().ToList();
        List<string> writeOffBindings = ExtractBindingPaths(
            columnBlocks[1].Groups[1].Value).Distinct().ToList();

        Assert.NotEmpty(rootBindings);
        Assert.NotEmpty(batchBindings);
        Assert.NotEmpty(writeOffBindings);

        foreach (string binding in rootBindings)
        {
            Assert.True(
                rootProperties.Contains(binding),
                $"BatchesWindow.xaml: у BatchesViewModel нет свойства «{binding}»");
        }

        foreach (string binding in batchBindings)
        {
            Assert.True(
                batchProperties.Contains(binding),
                $"BatchesWindow.xaml: у BatchItemViewModel нет свойства «{binding}»");
        }

        foreach (string binding in writeOffBindings)
        {
            Assert.True(
                writeOffProperties.Contains(binding),
                $"BatchesWindow.xaml: у WriteOffItemViewModel нет свойства «{binding}»");
        }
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
