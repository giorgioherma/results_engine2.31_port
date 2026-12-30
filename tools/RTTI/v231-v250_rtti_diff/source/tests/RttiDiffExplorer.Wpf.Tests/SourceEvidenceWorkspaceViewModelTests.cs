using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Cli.Gui.SourceEvidence;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.SourceEvidence;
using RttiDiffExplorer.Desktop.Wpf.SourceEvidence;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class SourceEvidenceWorkspaceViewModelTests
{
    [TestMethod]
    public void IndependentAndSynchronizedScrollingDoNotRecurse()
    {
        var viewModel = new SourceEvidenceWorkspaceViewModel(_ => { }, () => { }, (_, _) => Task.CompletedTask);
        viewModel.LoadVerifiedDocuments(Document(SourceEvidenceSide.Old), Document(SourceEvidenceSide.New));

        viewModel.SynchronizedScrolling = true;
        viewModel.Scroll(SourceEvidenceSide.Old, 180);
        Assert.AreEqual(viewModel.OldDocument!.FirstVisibleLine, viewModel.NewDocument!.FirstVisibleLine);
        viewModel.SynchronizedScrolling = false;
        viewModel.Scroll(SourceEvidenceSide.Old, 20);
        Assert.AreNotEqual(viewModel.OldDocument.FirstVisibleLine, viewModel.NewDocument.FirstVisibleLine);
    }

    [TestMethod]
    public async Task NavigationReturnLocateAndCopyDelegateOnlyVerifiedVisibleText()
    {
        var moves = new List<int>();
        var returned = false;
        var located = new List<SourceEvidenceSide>();
        var copied = new List<string>();
        var viewModel = new SourceEvidenceWorkspaceViewModel(moves.Add, () => returned = true,
            (side, _) => { located.Add(side); return Task.CompletedTask; }, copied.Add);
        viewModel.LoadVerifiedDocuments(Document(SourceEvidenceSide.Old), null);

        await viewModel.PreviousChangeCommand.ExecuteAsync(null);
        await viewModel.NextChangeCommand.ExecuteAsync(null);
        await viewModel.ReturnCommand.ExecuteAsync(null);
        await viewModel.LocateOldCommand.ExecuteAsync(null);
        await viewModel.CopyOldCommand.ExecuteAsync(null);

        CollectionAssert.AreEqual(new[] { -1, 1 }, moves);
        Assert.IsTrue(returned);
        CollectionAssert.AreEqual(new[] { SourceEvidenceSide.Old }, located);
        Assert.AreEqual(viewModel.OldDocument!.GetViewport().Text, copied.Single());
    }

    [TestMethod]
    public void MissingSideAndChangedSourceStayExplicitlyUnavailable()
    {
        var viewModel = new SourceEvidenceWorkspaceViewModel(_ => { }, () => { }, (_, _) => Task.CompletedTask);
        viewModel.ApplyEvidence(null, new SourceEvidenceResult(
            SourceLocationState.SourceChanged, SourceEvidenceSide.New, null, null, null,
            new string('a', 64), new string('b', 64), "Fingerprint changed."));

        Assert.IsNull(viewModel.OldDocument);
        Assert.IsNull(viewModel.NewDocument);
        StringAssert.Contains(viewModel.StatusMessage, "SourceChanged");
    }

    private static SourceEvidenceResult Document(SourceEvidenceSide side)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(string.Join('\n',
            Enumerable.Range(1, 300).Select(index => $"{{\"line\":{index}}}")));
        return new(SourceLocationState.Exact, side, "rtti.json", new SourceRange("/line", 150, 1, 150, 12),
            bytes, new string('a', 64), new string('a', 64), null);
    }
}
