using System.IO;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class SettingsViewModelTests
{
    [TestMethod]
    public async Task ManagedRootsStayImmutableWhileAdditionalRootsPersist()
    {
        using var temporary = new TemporarySettings();
        var dialogs = new FolderDialog(Path.Combine(temporary.Root, "extra"));
        var confirmation = new Confirmation { Result = true };
        var viewModel = new SettingsViewModel(
            temporary.Paths,
            new GuiSettingsStore(),
            dialogs,
            confirmation);
        await viewModel.LoadAsync(CancellationToken.None);

        Assert.AreEqual(2, viewModel.Roots.Count);
        Assert.IsTrue(viewModel.Roots.All(root => root.IsManaged));
        viewModel.SelectedRoot = viewModel.Roots[0];
        Assert.IsFalse(viewModel.RemoveRootCommand.CanExecute(null));

        await viewModel.AddRootCommand.ExecuteAsync(null);
        var additional = viewModel.Roots.Single(root => !root.IsManaged);
        viewModel.SelectedRoot = additional;
        await viewModel.RemoveRootCommand.ExecuteAsync(null);

        var loaded = await new GuiSettingsStore().LoadAsync(temporary.Paths.Settings, CancellationToken.None);
        Assert.AreEqual(0, loaded.Settings.AdditionalAllowedRoots.Count);
    }

    [TestMethod]
    public async Task Load_and_successful_mutations_publish_current_settings_once()
    {
        using var temporary = new TemporarySettings();
        var extra = Path.Combine(temporary.Root, "extra");
        var confirmation = new Confirmation { Result = true };
        var viewModel = new SettingsViewModel(
            temporary.Paths,
            new GuiSettingsStore(),
            new FolderDialog(extra),
            confirmation);
        var published = new List<GuiSettings>();
        viewModel.SettingsChanged += (_, settings) => published.Add(settings);

        await viewModel.LoadAsync(CancellationToken.None);
        await viewModel.AddRootCommand.ExecuteAsync(null);
        viewModel.SelectedRoot = viewModel.Roots.Single(root => !root.IsManaged);
        await viewModel.RemoveRootCommand.ExecuteAsync(null);
        await viewModel.AddRootCommand.ExecuteAsync(null);
        await viewModel.ResetCommand.ExecuteAsync(null);

        Assert.AreEqual(5, published.Count);
        Assert.AreEqual(0, published[0].AdditionalAllowedRoots.Count);
        CollectionAssert.AreEqual(new[] { Path.GetFullPath(extra) }, published[1].AdditionalAllowedRoots.ToArray());
        Assert.AreEqual(0, published[2].AdditionalAllowedRoots.Count);
        CollectionAssert.AreEqual(new[] { Path.GetFullPath(extra) }, published[3].AdditionalAllowedRoots.ToArray());
        Assert.AreEqual(0, published[4].AdditionalAllowedRoots.Count);
        Assert.AreSame(published[3], confirmation.Settings);
    }

    [TestMethod]
    public async Task ResetRequiresConfirmationAndNeverRemovesManagedData()
    {
        using var temporary = new TemporarySettings();
        Directory.CreateDirectory(temporary.Paths.Dumps);
        File.WriteAllText(Path.Combine(temporary.Paths.Dumps, "dump.marker"), "keep");
        var confirmation = new Confirmation { Result = false };
        var viewModel = new SettingsViewModel(
            temporary.Paths,
            new GuiSettingsStore(),
            new FolderDialog(null),
            confirmation);
        await viewModel.LoadAsync(CancellationToken.None);

        await viewModel.ResetCommand.ExecuteAsync(null);
        Assert.AreEqual(1, confirmation.Calls);
        Assert.IsFalse(viewModel.Message.Contains("reset to defaults", StringComparison.Ordinal));

        confirmation.Result = true;
        await viewModel.ResetCommand.ExecuteAsync(null);
        StringAssert.Contains(viewModel.Message, "reset to defaults");
        Assert.IsTrue(File.Exists(Path.Combine(temporary.Paths.Dumps, "dump.marker")));
        Assert.AreEqual(2, viewModel.Roots.Count);
    }

    [TestMethod]
    public async Task DumpLibraryCommandsUseEffectiveRootAndPublishEachSuccessfulChangeOnce()
    {
        using var temporary = new TemporarySettings();
        var custom = Path.Combine(temporary.Root, "custom-dumps");
        var dialogs = new FolderDialog(custom);
        var shell = new RecordingShell();
        var viewModel = new SettingsViewModel(
            temporary.Paths,
            new GuiSettingsStore(),
            dialogs,
            new Confirmation { Result = true },
            shell);
        var published = new List<GuiSettings>();
        viewModel.SettingsChanged += (_, settings) => published.Add(settings);
        await viewModel.LoadAsync(CancellationToken.None);

        await viewModel.ChangeDumpsRootCommand.ExecuteAsync(null);
        Assert.AreEqual(Path.GetFullPath(custom), viewModel.EffectiveDumpsRoot);
        Assert.AreEqual(Path.GetFullPath(temporary.Paths.Dumps), dialogs.InitialRoot);
        Assert.AreEqual(2, published.Count);

        await viewModel.OpenDumpsRootCommand.ExecuteAsync(null);
        Assert.AreEqual(Path.GetFullPath(custom), shell.OpenedFolder);

        await viewModel.ResetDumpsRootCommand.ExecuteAsync(null);
        Assert.AreEqual(Path.GetFullPath(temporary.Paths.Dumps), viewModel.EffectiveDumpsRoot);
        Assert.AreEqual(3, published.Count);
    }

    private sealed class FolderDialog(string? path) : IGuiDialogService
    {
        public string? InitialRoot { get; private set; }
        public string? BrowseSource() => null;
        public string? BrowseOutputDirectory() => path;
        public string? BrowseDumpsRoot(string initialDirectory)
        {
            InitialRoot = initialDirectory;
            return path;
        }
    }

    private sealed class RecordingShell : IShellLocationLauncher
    {
        public string? OpenedFolder { get; private set; }
        public void OpenFolder(string path) => OpenedFolder = path;
        public void OpenFile(string path) { }
    }

    private sealed class Confirmation : IConfirmationService
    {
        public bool Result { get; set; }
        public int Calls { get; private set; }
        public GuiSettings? Settings { get; private set; }
        public bool ConfirmReset(GuiSettings settings)
        {
            Calls++;
            Settings = settings;
            return Result;
        }
    }

    private sealed class TemporarySettings : IDisposable
    {
        public TemporarySettings()
        {
            Root = Path.Combine(Path.GetTempPath(), $"rtti-settings-wpf-{Guid.NewGuid():N}");
            Paths = new(
                Root,
                Path.Combine(Root, "Dumps"),
                Path.Combine(Root, "Reports"),
                Path.Combine(Root, "settings.json"),
                Path.Combine(Root, "Logs"));
            Paths.EnsureManagedFolders();
        }

        public string Root { get; }
        public ApplicationPaths Paths { get; }
        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
