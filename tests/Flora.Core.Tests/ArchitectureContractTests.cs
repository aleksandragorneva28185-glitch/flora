using System.Text.RegularExpressions;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Архитектурный контракт шага 2: модели представления не тянут
/// WPF-контролы, а проект тестов App собирается под Windows с
/// разрешённым набором пакетов.
/// </summary>
public class ArchitectureContractTests
{
    [Fact]
    public void PresentationModels_DoNotUseWpfControls_OnlyWindowsInputAllowed()
    {
        string directory = Path.Combine(
            FindRepoRoot(), "src", "Flora.App", "Presentation");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);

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
        }

        string relayCommand = File.ReadAllText(
            Path.Combine(directory, "RelayCommand.cs"));
        Assert.Contains("using System.Windows.Input;", relayCommand);
    }

    [Fact]
    public void AppTestsProject_TargetsWindows_AndUsesOnlyAllowedPackages()
    {
        string csproj = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "tests", "Flora.App.Tests", "Flora.App.Tests.csproj"));

        Assert.Contains("<TargetFramework>net10.0-windows</TargetFramework>", csproj);

        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "Microsoft.EntityFrameworkCore.Sqlite",
            "Microsoft.EntityFrameworkCore.Design",
            "Microsoft.Extensions.DependencyInjection",
            "Microsoft.Extensions.Logging.Debug",
            "Microsoft.NET.Test.Sdk",
            "xunit",
            "xunit.runner.visualstudio",
        };
        MatchCollection packages = Regex.Matches(
            csproj, @"PackageReference\s+Include=""([^""]+)""");
        Assert.NotEmpty(packages);
        foreach (Match match in packages)
        {
            string package = match.Groups[1].Value;
            Assert.True(
                allowed.Contains(package),
                $"Пакет вне разрешённого списка: {package}");
        }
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
