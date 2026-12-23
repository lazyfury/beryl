using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Engine.Architecture.Tests;

public partial class DependencyRulesTests
{
    private static readonly string Root = FindRepositoryRoot();
    private static readonly Dictionary<string, ProjectInfo> Projects = LoadProjects();

    private static readonly Dictionary<string, HashSet<string>> AllowedEngineReferences = new(StringComparer.Ordinal)
    {
        ["Engine.Mathematics"] = [],
        ["Engine.Core"] = ["Engine.Mathematics"],
        ["Engine.Platform"] = ["Engine.Core", "Engine.Input", "Engine.Mathematics"],
        ["Engine.Graphics"] = ["Engine.Core", "Engine.Mathematics"],
        ["Engine.Graphics.OpenGL"] = ["Engine.Graphics", "Engine.Platform"],
        ["Engine.Rendering"] = ["Engine.Graphics", "Engine.Mathematics", "Engine.Scene"],
        ["Engine.Runtime"] = ["Engine.Core", "Engine.Graphics", "Engine.Input", "Engine.Platform"],
        ["Engine.Scene"] = [],
        ["Engine.Input"] = [],
        ["Engine.Assets"] = ["Engine.Graphics"],
        ["Engine.Animation"] = ["Engine.Graphics", "Engine.Rendering", "Engine.Scene"],
        ["Engine.Physics"] = ["Engine.Scene"],
        ["Engine.Audio"] = ["Engine.Assets"],
        ["Engine.Audio.OpenAL"] = ["Engine.Audio"],
        ["Engine.Text"] = ["Engine.Assets", "Engine.Core", "Engine.Graphics", "Engine.Mathematics", "Engine.Rendering", "Engine.Scene"],
        ["Engine.UI"] = ["Engine.Core", "Engine.Graphics", "Engine.Input", "Engine.Mathematics", "Engine.Rendering", "Engine.Text"],
        ["Engine.Procedural"] = ["Engine.Assets", "Engine.Graphics", "Engine.Mathematics", "Engine.Rendering", "Engine.Scene"],
        ["Engine.Models"] = ["Engine.Assets", "Engine.Graphics", "Engine.Mathematics", "Engine.Rendering"],
    };

    private static readonly Dictionary<string, HashSet<string>> AllowedPackages = new(StringComparer.Ordinal)
    {
        ["Engine.Platform"] = ["Silk.NET.Input", "Silk.NET.Windowing"],
        ["Engine.Graphics.OpenGL"] = ["Silk.NET.OpenGL"],
        ["Engine.Assets"] = ["StbImageSharp"],
        ["Engine.Physics"] = ["Aether.Physics2D"],
        ["Engine.Audio.OpenAL"] = ["Silk.NET.OpenAL"],
        ["Engine.Text"] = ["StbTrueTypeSharp"],
    };

    private static readonly HashSet<string> TestToolingPackages =
    [
        "coverlet.collector",
        "Microsoft.NET.Test.Sdk",
        "xunit",
        "xunit.runner.visualstudio",
    ];

    [Fact]
    public void AllCsprojFiles_AreIncludedInSolution()
    {
        var solutionPath = Path.Combine(Root, "Beryl.sln");
        var solutionText = File.ReadAllText(solutionPath);
        var matches = SolutionProjectRegex().Matches(solutionText);
        var solutionProjects = matches
            .Select(match => Path.GetFileNameWithoutExtension(match.Groups[2].Value.Replace('\\', '/')))
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(solutionProjects.OrderBy(name => name), Projects.Keys.OrderBy(name => name));
    }

    [Fact]
    public void EngineProjects_OnlyReferenceAllowedProjects()
    {
        foreach (var (name, allowed) in AllowedEngineReferences)
        {
            Assert.True(Projects.ContainsKey(name), $"Expected engine project '{name}' to exist.");
            var actual = Projects[name].References;
            Assert.True(
                allowed.SetEquals(actual),
                $"Project '{name}' references [{string.Join(", ", actual.OrderBy(x => x))}], " +
                $"expected [{string.Join(", ", allowed.OrderBy(x => x))}].");
        }
    }

    [Fact]
    public void Sandbox_IsCompositionRoot_AndTestsOnlyReferenceEngineProjects()
    {
        foreach (var project in Projects.Values)
        {
            if (project.Kind == ProjectKind.Sandbox)
            {
                Assert.All(project.References, reference => Assert.StartsWith("Engine.", reference));
            }
            else if (project.Kind == ProjectKind.Tests)
            {
                Assert.All(project.References, reference => Assert.StartsWith("Engine.", reference));
            }
            else
            {
                Assert.DoesNotContain(project.References, reference =>
                    reference.StartsWith("Sandbox.", StringComparison.Ordinal) ||
                    reference.EndsWith(".Tests", StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void ProjectReferenceGraph_HasNoCycles()
    {
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);

        bool Visit(string name)
        {
            if (!visited.Add(name))
            {
                return true;
            }

            if (!visiting.Add(name))
            {
                return false;
            }

            if (Projects.TryGetValue(name, out var project))
            {
                foreach (var reference in project.References)
                {
                    if (!Visit(reference))
                    {
                        return false;
                    }
                }
            }

            visiting.Remove(name);
            return true;
        }

        foreach (var name in Projects.Keys)
        {
            Assert.True(Visit(name), $"Cycle detected involving '{name}'.");
        }
    }

    [Fact]
    public void Packages_AreRestrictedToOwningProjects()
    {
        foreach (var project in Projects.Values)
        {
            foreach (var reference in project.References)
            {
                Assert.True(
                    Projects.ContainsKey(reference),
                    $"Project '{project.Name}' references missing project '{reference}'.");
            }

            if (project.Kind == ProjectKind.Engine)
            {
                var allowed = AllowedPackages.GetValueOrDefault(project.Name) ?? [];
                Assert.True(
                    allowed.SetEquals(project.Packages),
                    $"Project '{project.Name}' references packages [{string.Join(", ", project.Packages.OrderBy(x => x))}], " +
                    $"expected [{string.Join(", ", allowed.OrderBy(x => x))}].");
            }
            else if (project.Kind == ProjectKind.Tests)
            {
                Assert.True(
                    project.Packages.IsSubsetOf(TestToolingPackages),
                    $"Test project '{project.Name}' has non-test packages [{string.Join(", ", project.Packages.Except(TestToolingPackages))}].");
            }
            else
            {
                Assert.Empty(project.Packages);
            }
        }
    }

    [Fact]
    public void EngineRuntime_DoesNotReferenceRendering()
    {
        Assert.DoesNotContain("Engine.Rendering", Projects["Engine.Runtime"].References);
    }

    private static Dictionary<string, ProjectInfo> LoadProjects()
    {
        var result = new Dictionary<string, ProjectInfo>(StringComparer.Ordinal);

        foreach (var path in Directory.EnumerateFiles(Root, "*.csproj", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            var segments = relative.Split('/');
            if (segments.Any(segment => segment is "bin" or "obj"))
            {
                continue;
            }

            var name = Path.GetFileNameWithoutExtension(path);
            var document = XDocument.Load(path);
            var references = document
                .Descendants("ProjectReference")
                .Select(element => Path.GetFileNameWithoutExtension(
                    element.Attribute("Include")!.Value.Replace('\\', '/')))
                .ToHashSet(StringComparer.Ordinal);
            var packages = document
                .Descendants("PackageReference")
                .Select(element => element.Attribute("Include")!.Value)
                .ToHashSet(StringComparer.Ordinal);

            var kind = segments[0] switch
            {
                "Engine" => ProjectKind.Engine,
                "Sandbox" => ProjectKind.Sandbox,
                "Tests" => ProjectKind.Tests,
                _ => ProjectKind.Other,
            };

            result[name] = new ProjectInfo(name, relative, kind, references, packages);
        }

        return result;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Beryl.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root (Beryl.sln).");
    }

    [GeneratedRegex("^Project\\(\"\\{[^}]+\\}\"\\) = \"([^\"]+)\", \"([^\"]+\\.csproj)\"", RegexOptions.Multiline)]
    private static partial Regex SolutionProjectRegex();

    private enum ProjectKind
    {
        Engine,
        Sandbox,
        Tests,
        Other,
    }

    private sealed record ProjectInfo(
        string Name,
        string RelativePath,
        ProjectKind Kind,
        HashSet<string> References,
        HashSet<string> Packages);
}
