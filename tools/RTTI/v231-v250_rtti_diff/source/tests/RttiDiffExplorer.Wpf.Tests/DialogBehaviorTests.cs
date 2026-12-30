using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffExplorer.Desktop.Wpf.Dialogs;
using RttiDiffExplorer.Desktop.Wpf.Platform;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class DialogBehaviorTests
{
    [TestMethod]
    public void ReportRemovalDialog_is_owned_centered_movable_themed_and_not_in_taskbar()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var owner = new Window();
            owner.Show();
            var dialog = new ReportRemovalConfirmationWindow(CreateRemovalCandidate()) { Owner = owner };

            Assert.AreSame(owner, dialog.Owner);
            Assert.AreEqual(WindowStartupLocation.CenterOwner, dialog.WindowStartupLocation);
            Assert.IsFalse(dialog.ShowInTaskbar);
            Assert.IsTrue(dialog.MinWidth >= 520 && dialog.MinHeight >= 320);
            Assert.IsTrue(dialog.MaxWidth <= 860 && dialog.MaxHeight <= 620);
            Assert.IsTrue(dialog.CanMoveFromTitleBar);
            Assert.IsNotNull(dialog.Style);
            Assert.IsNotNull(dialog.FindName("TitleBar"));

            dialog.Cancel();
            owner.Close();
            return true;
        });
    }

    [TestMethod]
    public void ReportRemovalDialog_shows_exact_name_and_path_with_wrapping_and_selection()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var candidate = CreateRemovalCandidate();
            var dialog = new ReportRemovalConfirmationWindow(candidate);
            var name = (TextBlock)dialog.FindName("ReportNameText");
            var path = (TextBox)dialog.FindName("ReportPathTextBox");
            var cancel = (Button)dialog.FindName("CancelButton");
            var confirm = (Button)dialog.FindName("ConfirmButton");

            Assert.AreEqual(candidate.DisplayName, name.Text);
            Assert.AreEqual(candidate.DirectoryPath, path.Text);
            Assert.IsTrue(path.IsReadOnly);
            Assert.IsTrue(path.IsEnabled);
            Assert.AreEqual(TextWrapping.Wrap, path.TextWrapping);
            Assert.AreEqual(ScrollBarVisibility.Disabled, path.HorizontalScrollBarVisibility);
            Assert.AreEqual("Cancel", cancel.Content);
            Assert.AreEqual("Move to Recycle Bin", confirm.Content);
            Assert.IsFalse(confirm.IsDefault);
            return true;
        });
    }

    [TestMethod]
    public void ReportRemovalDialog_cancel_escape_and_close_are_safe()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var dialog = new ReportRemovalConfirmationWindow(CreateRemovalCandidate());

            Assert.IsFalse(dialog.Confirmed);
            dialog.Cancel();
            Assert.IsFalse(dialog.Confirmed);
            Assert.IsTrue(dialog.InputBindings.OfType<KeyBinding>().Any(binding =>
                binding.Key == Key.Escape && binding.Command == ApplicationCommands.Close));
            Assert.IsTrue(dialog.CommandBindings.OfType<CommandBinding>().Any(binding =>
                binding.Command == ApplicationCommands.Close));
            return true;
        });
    }

    [TestMethod]
    public void ReportRemovalDialog_confirm_is_the_only_affirmative_path()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var cancelled = new ReportRemovalConfirmationWindow(CreateRemovalCandidate());
            cancelled.Cancel();
            Assert.IsFalse(cancelled.Confirmed);

            var confirmed = new ReportRemovalConfirmationWindow(CreateRemovalCandidate());
            confirmed.Confirm();
            Assert.IsTrue(confirmed.Confirmed);
            return true;
        });
    }

    [TestMethod]
    public void ReportRemovalConfirmationService_returns_factory_decision_for_exact_candidate()
    {
        WpfTestHost.Run(() =>
        {
            var owner = new Window();
            var candidate = CreateRemovalCandidate();
            var factory = new RecordingReportRemovalDialogFactory(true);
            var service = new WpfReportRemovalConfirmationService(owner, factory);

            Assert.IsTrue(service.ConfirmRemoval(candidate));
            Assert.AreSame(owner, factory.Owner);
            Assert.AreSame(candidate, factory.Candidate);

            var declinedFactory = new RecordingReportRemovalDialogFactory(false);
            Assert.IsFalse(new WpfReportRemovalConfirmationService(owner, declinedFactory).ConfirmRemoval(candidate));
            return true;
        });
    }

    [TestMethod]
    public void SourcePickerIsOwnedMovableBoundedAndCancelSafe()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var owner = new Window();
            owner.Show();
            var dialog = new SourcePickerWindow { Owner = owner };

            Assert.AreSame(owner, dialog.Owner);
            Assert.AreEqual(WindowStartupLocation.CenterOwner, dialog.WindowStartupLocation);
            Assert.IsFalse(dialog.ShowInTaskbar);
            Assert.IsTrue(dialog.MinWidth >= 520 && dialog.MinHeight >= 300);
            Assert.IsTrue(dialog.CanMoveFromTitleBar);
            dialog.Cancel();
            Assert.AreEqual(SourcePickerChoice.Cancelled, dialog.Choice);
            owner.Close();
            return true;
        });
    }

    [TestMethod]
    public void ApplicationIconIsEmbeddedAndContainsMultipleImageSizes()
    {
        WpfTestHost.Run(() =>
        {
            var resource = Application.GetResourceStream(new Uri(
                "pack://application:,,,/RTTIDiffExplorer;component/Assets/RTTIDiffExplorer.ico",
                UriKind.Absolute));
            Assert.IsNotNull(resource);
            using var reader = new BinaryReader(resource.Stream);
            Assert.AreEqual((ushort)0, reader.ReadUInt16());
            Assert.AreEqual((ushort)1, reader.ReadUInt16());
            Assert.IsTrue(reader.ReadUInt16() >= 4);
            return true;
        });
    }

    [TestMethod]
    public void ShortcutServiceRejectsNonExecutableTargetsBeforeWriting()
    {
        using var temporary = new TemporaryDirectory();
        var service = new WindowsShortcutService();
        Assert.ThrowsException<FileNotFoundException>(() =>
            service.CreateShortcut(Path.Combine(temporary.Path, "missing.exe"), Path.Combine(temporary.Path, "Explorer.lnk")));
        Assert.AreEqual(0, Directory.GetFiles(temporary.Path).Length);
    }

    [TestMethod]
    public void SourceSelectionInvokesOnlyTheChosenNativePickerAndCancelInvokesNone()
    {
        var zipCalls = 0;
        var directoryCalls = 0;
        var coordinator = new SourceSelectionCoordinator(
            () => { zipCalls++; return "dump.zip"; },
            () => { directoryCalls++; return "dump"; });

        Assert.AreEqual("dump.zip", coordinator.Select(SourcePickerChoice.Zip));
        Assert.AreEqual(1, zipCalls);
        Assert.AreEqual(0, directoryCalls);

        Assert.IsNull(coordinator.Select(SourcePickerChoice.Cancelled));
        Assert.AreEqual(1, zipCalls);
        Assert.AreEqual(0, directoryCalls);
    }

    [TestMethod]
    public void ExploreReportPickerUsesManagedReportsRootInsteadOfLastWindowsFolder()
    {
        WpfTestHost.Run(() =>
        {
            using var temporary = new TemporaryDirectory();
            var owner = new Window();
            var service = new WpfExploreInteractionService(owner, temporary.Path);

            Assert.AreEqual(Path.GetFullPath(temporary.Path), service.ReportsRoot);
            return true;
        });
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory() { Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-shortcut-{Guid.NewGuid():N}"); Directory.CreateDirectory(Path); }
        public string Path { get; }
        public void Dispose() => Directory.Delete(Path, true);
    }

    private static ReportRemovalCandidate CreateRemovalCandidate() => new(
        @"C:\Users\Test User\Reports\comparison 2.31 - 2.5",
        "comparison 2.31 - 2.5");

    private sealed class RecordingReportRemovalDialogFactory(bool result) : IReportRemovalDialogFactory
    {
        public Window? Owner { get; private set; }
        public ReportRemovalCandidate? Candidate { get; private set; }

        public bool Show(Window owner, ReportRemovalCandidate candidate)
        {
            Owner = owner;
            Candidate = candidate;
            return result;
        }
    }
}
