using System.Reflection;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class NoWinFormsDependencyTests
{
    [TestMethod]
    public void ProductionAssembliesDoNotReferenceWinForms()
    {
        var productionAssemblies = new[]
        {
            Assembly.Load("RTTIDiffExplorer"),
            Assembly.Load("RTTIDiffExplorer.Cli"),
            Assembly.Load("RttiDiffAnalyzer.Application"),
            Assembly.Load("RttiDiffAnalyzer.Core"),
        };

        foreach (var assembly in productionAssemblies)
        {
            var references = assembly.GetReferencedAssemblies()
                .Select(value => value.Name)
                .ToArray();

            CollectionAssert.DoesNotContain(
                references,
                "System.Windows.Forms",
                $"{assembly.GetName().Name} must not reference WinForms after the WPF cutover.");
        }
    }

    [TestMethod]
    public void ProductionSourcesDoNotUseWinForms()
    {
        var repositoryRoot = FindRepositoryRoot();
        var sourceFiles = Directory.EnumerateFiles(
            Path.Combine(repositoryRoot, "src"),
            "*.cs",
            SearchOption.AllDirectories);

        var offenders = sourceFiles
            .Where(path =>
            {
                var source = File.ReadAllText(path);
                return source.Contains("using System.Windows.Forms", StringComparison.Ordinal)
                    || source.Contains("System.Windows.Forms.", StringComparison.Ordinal);
            })
            .Select(path => Path.GetRelativePath(repositoryRoot, path))
            .ToArray();

        Assert.AreEqual(
            0,
            offenders.Length,
            $"WinForms production sources remain:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    private static string FindRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "RTTIDiffAnalyzer.sln")))
                return current.FullName;

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the RTTI Diff Analyzer repository root.");
    }
}
