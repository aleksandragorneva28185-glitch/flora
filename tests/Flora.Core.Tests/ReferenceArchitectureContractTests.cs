using System.Text.RegularExpressions;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Архитектурный контракт шага 3: Presentation не знает WPF-контролов,
/// WPF-реализация диалогов живёт в корне Flora.App, а XAML-окна
/// справочников привязываются только к существующим свойствам моделей.
/// </summary>
public class ReferenceArchitectureContractTests
{
    private static readonly (string Window, string ViewModelFile)[] ReferenceWindows =
    {
        ("FlowersWindow", "FlowersViewModel.cs"),
        ("SuppliersWindow", "SuppliersViewModel.cs"),
        ("PackagingWindow", "PackagingViewModel.cs"),
        ("ClientsWindow", "ClientsViewModel.cs"),
    };

    [Fact]
    public void PresentationModels_DoNotUseWpfControls_OnlyRelayCommandUsesWindowsInput()
    {
        string directory = Path.Combine(
            FindRepoRoot(), "src", "Flora.App", "Presentation");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);

        string relayPath = Path.GetFullPath(Path.Combine(directory, "RelayCommand.cs"));
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (Match match in Regex.Matches(
                text, @"^\s*using\s+(System\.Windows[^;]*);", RegexOptions.Multiline))
            {
                string ns = match.Groups[1].Value.Trim();
                Assert.True(
                    ns == "System.Windows.Input",
                    $"{Path.GetFileName(file)}: запрещённое пространство имён {ns}");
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

        Assert.Contains("using System.Windows.Input;", File.ReadAllText(relayPath));
    }

    [Fact]
    public void WpfDialogService_LivesInAppRoot_AndNotInPresentation()
    {
        string root = FindRepoRoot();
        string appRootFile = Path.Combine(
            root, "src", "Flora.App", "WpfDialogService.cs");
        string presentationFile = Path.Combine(
            root, "src", "Flora.App", "Presentation", "WpfDialogService.cs");

        Assert.True(File.Exists(appRootFile), "WpfDialogService.cs должен лежать в корне Flora.App");
        Assert.False(
            File.Exists(presentationFile),
            "WpfDialogService.cs не должен лежать в Presentation");

        string source = File.ReadAllText(appRootFile);
        Assert.Contains("class WpfDialogService : IDialogService", source);
        Assert.Contains("using System.Windows;", source);
    }

    [Fact]
    public void ReferenceWindows_AllBindings_ReferToExistingViewModelProperties()
    {
        string appRoot = Path.Combine(FindRepoRoot(), "src", "Flora.App");
        string presentationDir = Path.Combine(appRoot, "Presentation");

        foreach ((string window, string viewModelFile) in ReferenceWindows)
        {
            string xamlPath = Path.Combine(appRoot, $"{window}.xaml");
            Assert.True(File.Exists(xamlPath), $"Не найден {window}.xaml");

            string xaml = File.ReadAllText(xamlPath);
            string vmSource = File.ReadAllText(
                Path.Combine(presentationDir, viewModelFile));
            (HashSet<string> rootProperties, HashSet<string> rowProperties) =
                ExtractPropertyNames(vmSource);

            Match columns = Regex.Match(
                xaml, @"<DataGrid\.Columns>(.*?)</DataGrid\.Columns>", RegexOptions.Singleline);
            string rowXaml = columns.Success ? columns.Groups[1].Value : string.Empty;
            string rootXaml = columns.Success
                ? xaml.Replace(columns.Value, string.Empty, StringComparison.Ordinal)
                : xaml;

            List<string> rootBindings = ExtractBindingPaths(rootXaml).Distinct().ToList();
            List<string> rowBindings = ExtractBindingPaths(rowXaml).Distinct().ToList();

            Assert.NotEmpty(rootBindings);
            Assert.NotEmpty(rowBindings);

            foreach (string binding in rootBindings)
            {
                Assert.True(
                    rootProperties.Contains(binding),
                    $"{window}.xaml: у {viewModelFile} нет свойства «{binding}»");
            }

            foreach (string binding in rowBindings)
            {
                Assert.True(
                    rowProperties.Contains(binding),
                    $"{window}.xaml: у строки {viewModelFile} нет свойства «{binding}»");
            }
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

    private static (HashSet<string> Root, HashSet<string> Row) ExtractPropertyNames(
        string source)
    {
        MatchCollection records = Regex.Matches(
            source, @"public\s+sealed\s+record\s+\w+", RegexOptions.Multiline);

        string rootPart;
        string rowPart;
        if (records.Count == 0)
        {
            rootPart = source;
            rowPart = string.Empty;
        }
        else
        {
            rootPart = source.Substring(0, records[0].Index);
            rowPart = source.Substring(records[records.Count - 1].Index);
        }

        HashSet<string> root = ExtractDeclaredProperties(rootPart);
        HashSet<string> row = ExtractDeclaredProperties(rowPart);

        // Позиционные параметры record-строки компилятор превращает в свойства.
        foreach (Match header in Regex.Matches(
            rowPart,
            @"public\s+sealed\s+record\s+\w+\s*\((.*?)\)",
            RegexOptions.Singleline))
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
                    row.Add(name.Groups[1].Value);
                }
            }
        }

        return (root, row);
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
