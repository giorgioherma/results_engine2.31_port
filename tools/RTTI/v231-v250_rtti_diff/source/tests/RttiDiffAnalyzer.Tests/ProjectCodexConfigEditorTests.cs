using RttiDiffAnalyzer.Cli.Integration.Codex;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ProjectCodexConfigEditorTests
{
    [TestMethod]
    public async Task AddsOneManagedBlockPreservesTomlAndBacksUpBeforeAtomicWrite()
    {
        using var fixture = new ConfigFixture();
        var config = fixture.ConfigPath;
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);
        await File.WriteAllTextAsync(config, "model = \"gpt-test\"\n");
        var editor = fixture.Editor();
        var executable = "C:\\Tools\\RTTI \"Diff\" Explorer.exe";

        var result = await editor.ConnectAsync(fixture.Project, fixture.Root, executable, CancellationToken.None);

        Assert.IsTrue(result.Changed);
        var text = await File.ReadAllTextAsync(config);
        StringAssert.StartsWith(text, "model = \"gpt-test\"");
        Assert.AreEqual(1, Count(text, ProjectCodexConfigEditor.ManagedBlockStart));
        StringAssert.Contains(text, "[mcp_servers.rttiDiffExplorer]");
        StringAssert.Contains(text, "args = [\"mcp\", \"--stdio\"]");
        StringAssert.Contains(text, "command = \"C:\\\\Tools\\\\RTTI \\\"Diff\\\" Explorer.exe\"");
        var backups = Directory.GetFiles(Path.GetDirectoryName(config)!, "config.toml.backup-*");
        Assert.AreEqual(1, backups.Length);
        Assert.AreEqual("model = \"gpt-test\"\n", await File.ReadAllTextAsync(backups[0]));

        var repeated = await editor.ConnectAsync(fixture.Project, fixture.Root, executable, CancellationToken.None);
        Assert.IsFalse(repeated.Changed);
        Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(config)!, "config.toml.backup-*").Length);
    }

    [TestMethod]
    public async Task RefusesUnmanagedDuplicateAndProjectOutsideTrustedRoot()
    {
        using var fixture = new ConfigFixture();
        Directory.CreateDirectory(Path.GetDirectoryName(fixture.ConfigPath)!);
        await File.WriteAllTextAsync(fixture.ConfigPath, "[mcp_servers.rttiDiffExplorer]\ncommand=\"other\"\n");

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => fixture.Editor().ConnectAsync(
            fixture.Project, fixture.Root, @"C:\Explorer.exe", CancellationToken.None));
        using var outside = new ConfigFixture();
        await Assert.ThrowsExceptionAsync<UnauthorizedAccessException>(() => fixture.Editor().ConnectAsync(
            outside.Project, fixture.Root, @"C:\Explorer.exe", CancellationToken.None));
    }

    [TestMethod]
    public async Task DisconnectRemovesOnlyManagedBlockAndPreservesUnrelatedToml()
    {
        using var fixture = new ConfigFixture();
        var editor = fixture.Editor();
        await editor.ConnectAsync(fixture.Project, fixture.Root, @"C:\Explorer.exe", CancellationToken.None);
        await File.AppendAllTextAsync(fixture.ConfigPath, "\n[features]\nexample = true\n");

        var removed = await editor.DisconnectAsync(fixture.Project, fixture.Root, CancellationToken.None);

        Assert.IsTrue(removed.Changed);
        var text = await File.ReadAllTextAsync(fixture.ConfigPath);
        Assert.IsFalse(text.Contains(ProjectCodexConfigEditor.ManagedBlockStart, StringComparison.Ordinal));
        StringAssert.Contains(text, "[features]");
        StringAssert.Contains(text, "example = true");
    }

    [TestMethod]
    public async Task RapidConsecutiveEditsCreateDistinctBackups()
    {
        using var fixture = new ConfigFixture();
        Directory.CreateDirectory(Path.GetDirectoryName(fixture.ConfigPath)!);
        await File.WriteAllTextAsync(fixture.ConfigPath, "model = \"gpt-test\"\n");
        var editor = fixture.Editor();

        await editor.ConnectAsync(fixture.Project, fixture.Root, @"C:\Explorer.exe", CancellationToken.None);
        await editor.DisconnectAsync(fixture.Project, fixture.Root, CancellationToken.None);

        Assert.AreEqual(2, Directory.GetFiles(
            Path.GetDirectoryName(fixture.ConfigPath)!, "config.toml.backup-*").Length);
    }

    private static int Count(string text, string value) =>
        (text.Length - text.Replace(value, string.Empty, StringComparison.Ordinal).Length) / value.Length;

    private sealed class ConfigFixture : IDisposable
    {
        public ConfigFixture()
        {
            Root = Path.Combine(Path.GetTempPath(), $"rtti-codex-config-{Guid.NewGuid():N}");
            Project = Path.Combine(Root, "project");
            Directory.CreateDirectory(Project);
            ConfigPath = Path.Combine(Project, ".codex", "config.toml");
        }

        public string Root { get; }
        public string Project { get; }
        public string ConfigPath { get; }
        public ProjectCodexConfigEditor Editor() => new(() => new DateTimeOffset(2026, 10, 28, 12, 34, 56, TimeSpan.Zero));
        public void Dispose() { if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true); }
    }
}
