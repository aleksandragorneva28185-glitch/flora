using System.Text.RegularExpressions;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Архитектурные проверки: требования к разделению проектов,
/// заявленные в шаге 0, фиксируются тестом, а не только словами.
/// </summary>
public class ArchitectureTests
{
    [Fact]
    public void Core_TargetFramework_IsPortableNet()
    {
        string csproj = ReadCsproj("src", "Flora.Core", "Flora.Core.csproj");

        Assert.Contains("<TargetFramework>net10.0</TargetFramework>", csproj);
        Assert.DoesNotContain("net10.0-windows", csproj);
        Assert.DoesNotContain("UseWPF", csproj);
    }

    [Fact]
    public void App_TargetFramework_IsWindowsWpf()
    {
        string csproj = ReadCsproj("src", "Flora.App", "Flora.App.csproj");

        Assert.Contains("net10.0-windows", csproj);
        Assert.Contains("UseWPF", csproj);
    }

    [Fact]
    public void AllProjects_UseOnlyAllowedPackages()
    {
        // Пакетная дисциплина проекта: EF Core (по требованию задания),
        // Microsoft.Extensions и xunit. Проверяется по всем csproj сразу.
        string root = FindRepoRoot();
        string[] csprojs =
        {
            Path.Combine(root, "src", "Flora.Core", "Flora.Core.csproj"),
            Path.Combine(root, "src", "Flora.App", "Flora.App.csproj"),
            Path.Combine(root, "tests", "Flora.Core.Tests", "Flora.Core.Tests.csproj"),
            Path.Combine(root, "tests", "Flora.App.Tests", "Flora.App.Tests.csproj"),
        };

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

        foreach (string csproj in csprojs)
        {
            Assert.True(File.Exists(csproj), $"Файл не найден: {csproj}");
            foreach (Match match in Regex.Matches(File.ReadAllText(csproj), @"PackageReference\s+Include=""([^""]+)"""))
            {
                string package = match.Groups[1].Value;
                Assert.True(allowed.Contains(package),
                    $"Пакет вне разрешённого списка: {package} ({Path.GetFileName(csproj)})");
            }
        }
    }

    private static string ReadCsproj(params string[] relativeParts)
    {
        string path = Path.Combine(new[] { FindRepoRoot() }.Concat(relativeParts).ToArray());
        Assert.True(File.Exists(path), $"Файл не найден: {path}");
        return File.ReadAllText(path);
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
