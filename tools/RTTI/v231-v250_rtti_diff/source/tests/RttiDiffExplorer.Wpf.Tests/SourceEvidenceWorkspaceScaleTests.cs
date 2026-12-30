using System.Windows;
using System.Windows.Controls;
using RttiDiffExplorer.Desktop.Wpf.SourceEvidence;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class SourceEvidenceWorkspaceScaleTests
{
    [TestMethod]
    public void WorkspaceExposesTwoBoundedCodeSurfacesAndStacksAtCompactWidth()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var view = new SourceEvidenceWorkspaceView();
            view.Measure(new Size(900, 700));
            view.Arrange(new Rect(0, 0, 900, 700));
            view.UpdateLayout();

            Assert.AreEqual(SourceWorkspaceLayout.Stacked, view.WorkspaceLayout);
            Assert.IsNotNull(view.FindName("OldDocumentView"));
            Assert.IsNotNull(view.FindName("NewDocumentView"));
            Assert.IsNotNull(view.FindName("SyncScrollingToggle") as CheckBox);
            return true;
        });
    }
}
