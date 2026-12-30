using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.Pages;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class SettingsPresenterTests
{
    [TestMethod]
    public async Task LoadShowsNormalizedAdditionalRootsAndProtectedManagedRoots()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        var paths = Paths();
        fileSystem.Files[paths.Settings] = """
            {"schemaVersion":2,"additionalAllowedRoots":["extra","EXTRA/"]}
            """;
        var view = new RecordingSettingsView();
        var presenter = new SettingsPresenter(paths, new GuiSettingsStore(fileSystem), view);

        await presenter.LoadAsync(CancellationToken.None);

        CollectionAssert.AreEquivalent(new[] { Path.GetFullPath(paths.Dumps), Path.GetFullPath(paths.Reports), Path.GetFullPath("extra") },
            view.State!.Roots.Select(root => root.Path).ToArray());
        Assert.IsTrue(view.State.Roots.Single(root => root.Path == Path.GetFullPath(paths.Dumps)).IsManaged);
        Assert.IsFalse(view.State.Roots.Single(root => root.Path == Path.GetFullPath("extra")).IsManaged);
        Assert.AreEqual("Built-in folder", view.State.Roots.Single(root => root.Path == Path.GetFullPath(paths.Dumps)).KindLabel);
        Assert.AreEqual("Allowed folder", view.State.Roots.Single(root => root.Path == Path.GetFullPath("extra")).KindLabel);
    }

    [TestMethod]
    public async Task AddRemoveAndResetPersistOnlyAdditionalRoots()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        var paths = Paths();
        var view = new RecordingSettingsView();
        var presenter = new SettingsPresenter(paths, new GuiSettingsStore(fileSystem), view);
        await presenter.LoadAsync(CancellationToken.None);

        Assert.IsTrue(await presenter.AddRootAsync(" extra ", CancellationToken.None));
        Assert.IsFalse(await presenter.RemoveRootAsync(paths.Dumps, CancellationToken.None));
        Assert.IsTrue(await presenter.RemoveRootAsync(Path.GetFullPath("extra"), CancellationToken.None));
        Assert.IsTrue(await presenter.AddRootAsync("other", CancellationToken.None));
        await presenter.ResetAsync(CancellationToken.None);

        Assert.AreEqual(2, view.State!.Roots.Count);
        Assert.IsTrue(view.State.Roots.All(root => root.IsManaged));
        var loaded = await new GuiSettingsStore(fileSystem).LoadAsync(paths.Settings, CancellationToken.None);
        Assert.AreEqual(0, loaded.Settings.AdditionalAllowedRoots.Count);
    }

    [TestMethod]
    public async Task FailedSavesDoNotChangeEffectiveAddRemoveOrResetSettings()
    {
        var paths = Paths();

        var addFileSystem = new RecordingApplicationFileSystem { MoveFailure = new IOException("save failed") };
        var addPresenter = new SettingsPresenter(paths, new GuiSettingsStore(addFileSystem), new RecordingSettingsView());
        await addPresenter.LoadAsync(CancellationToken.None);
        await Assert.ThrowsExceptionAsync<IOException>(() => addPresenter.AddRootAsync("extra", CancellationToken.None));
        Assert.AreEqual(0, addPresenter.CurrentSettings.AdditionalAllowedRoots.Count);

        var initialJson = """
            {"schemaVersion":2,"additionalAllowedRoots":["extra"]}
            """;
        var removeFileSystem = new RecordingApplicationFileSystem { MoveFailure = new IOException("save failed") };
        removeFileSystem.Files[paths.Settings] = initialJson;
        var removePresenter = new SettingsPresenter(paths, new GuiSettingsStore(removeFileSystem), new RecordingSettingsView());
        await removePresenter.LoadAsync(CancellationToken.None);
        await Assert.ThrowsExceptionAsync<IOException>(() => removePresenter.RemoveRootAsync(Path.GetFullPath("extra"), CancellationToken.None));
        CollectionAssert.AreEqual(new[] { Path.GetFullPath("extra") }, removePresenter.CurrentSettings.AdditionalAllowedRoots.ToArray());

        var resetFileSystem = new RecordingApplicationFileSystem { MoveFailure = new IOException("save failed") };
        resetFileSystem.Files[paths.Settings] = initialJson;
        var resetPresenter = new SettingsPresenter(paths, new GuiSettingsStore(resetFileSystem), new RecordingSettingsView());
        await resetPresenter.LoadAsync(CancellationToken.None);
        await Assert.ThrowsExceptionAsync<IOException>(() => resetPresenter.ResetAsync(CancellationToken.None));
        CollectionAssert.AreEqual(new[] { Path.GetFullPath("extra") }, resetPresenter.CurrentSettings.AdditionalAllowedRoots.ToArray());
    }

    [TestMethod]
    public async Task ChangeAndResetDumpRootPersistWithoutFilesystemMutation()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        var paths = Paths();
        var view = new RecordingSettingsView();
        var presenter = new SettingsPresenter(paths, new GuiSettingsStore(fileSystem), view);
        await presenter.LoadAsync(CancellationToken.None);
        var custom = Path.GetFullPath("custom-dumps");

        Assert.IsTrue(await presenter.ChangeDumpsRootAsync(custom, CancellationToken.None));
        Assert.AreEqual(custom, view.State!.EffectiveDumpsRoot);
        Assert.IsFalse(fileSystem.CreatedDirectories.Contains(custom));
        Assert.IsFalse(await presenter.AddRootAsync(custom, CancellationToken.None));

        await presenter.ResetDumpsRootAsync(CancellationToken.None);
        Assert.AreEqual(Path.GetFullPath(paths.Dumps), view.State.EffectiveDumpsRoot);
        Assert.IsNull(presenter.CurrentSettings.CustomDumpsRoot);
    }

    [TestMethod]
    public async Task EmptyDumpRootSelectionDoesNothing()
    {
        var presenter = new SettingsPresenter(Paths(), new GuiSettingsStore(new RecordingApplicationFileSystem()), new RecordingSettingsView());
        await presenter.LoadAsync(CancellationToken.None);

        Assert.IsFalse(await presenter.ChangeDumpsRootAsync(" ", CancellationToken.None));
        Assert.IsNull(presenter.CurrentSettings.CustomDumpsRoot);
    }

    private static ApplicationPaths Paths()
    {
        var root = Path.GetFullPath("managed");
        return new(root, Path.Combine(root, "Dumps"), Path.Combine(root, "Reports"),
            Path.Combine(root, "settings.json"), Path.Combine(root, "Logs"));
    }

    private sealed class RecordingSettingsView : ISettingsView
    {
        public SettingsViewState? State { get; private set; }
        public void Render(SettingsViewState state) => State = state;
    }
}
