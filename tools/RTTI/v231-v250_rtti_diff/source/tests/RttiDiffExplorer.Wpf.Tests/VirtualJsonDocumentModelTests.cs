using System.Text;
using System.IO;
using RttiDiffAnalyzer.SourceEvidence;
using RttiDiffExplorer.Desktop.Wpf.SourceEvidence;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class VirtualJsonDocumentModelTests
{
    [TestMethod]
    public void SixteenMiBDocumentIndexesLinesButMaterializesOnlyTheViewportBudget()
    {
        var line = Encoding.UTF8.GetBytes("{\"name\":\"VehicleComponent\",\"value\":123}\n");
        var bytes = new byte[16 * 1024 * 1024];
        for (var offset = 0; offset < bytes.Length; offset += line.Length)
            Array.Copy(line, 0, bytes, offset, Math.Min(line.Length, bytes.Length - offset));

        var model = new VirtualJsonDocumentModel(bytes, null, viewportLineBudget: 120);
        var viewport = model.GetViewport();

        Assert.IsTrue(model.TotalLines > 100_000);
        Assert.IsTrue(model.IndexedStorageBytes < bytes.Length / 2);
        Assert.IsTrue(viewport.LineNumbers.Count <= 120);
        Assert.IsTrue(Encoding.UTF8.GetByteCount(viewport.Text) < 64 * 1024);
    }

    [TestMethod]
    public void ExactRangeAndWrappedSearchNavigateDeterministically()
    {
        var text = string.Join('\n', Enumerable.Range(1, 500).Select(index =>
            index is 20 or 420 ? $"{{\"needle\":{index}}}" : $"{{\"line\":{index}}}"));
        var model = new VirtualJsonDocumentModel(Encoding.UTF8.GetBytes(text),
            new SourceRange("/needle", 420, 1, 420, 15), viewportLineBudget: 40);

        Assert.AreEqual(420, model.SelectedLine);
        Assert.IsTrue(model.FindNext("needle"));
        Assert.AreEqual(20, model.SelectedLine);
        Assert.IsTrue(model.FindPrevious("needle"));
        Assert.AreEqual(420, model.SelectedLine);
        CollectionAssert.Contains(model.GetViewport().LineNumbers.ToArray(), 420);
    }

    [TestMethod]
    public void InvalidUtf8IsRejectedWithoutPartialMaterialization()
    {
        Assert.ThrowsException<InvalidDataException>(() =>
            new VirtualJsonDocumentModel([0x7B, 0xFF, 0x7D], null, 40));
    }

    [TestMethod]
    public void DocumentLargerThanSixteenMiBIsRejectedBeforeIndexing()
    {
        Assert.ThrowsException<InvalidDataException>(() =>
            new VirtualJsonDocumentModel(new byte[16 * 1024 * 1024 + 1], null, 40));
    }
}
