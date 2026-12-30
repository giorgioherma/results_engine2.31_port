using System.IO;
using System.Text;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffExplorer.Desktop.Wpf.SourceEvidence;

public sealed record VirtualJsonViewport(int FirstLine, IReadOnlyList<int> LineNumbers, string Text, int? HighlightedLine)
{
    public string LineNumberText => string.Join(Environment.NewLine, LineNumbers);
}

public sealed class VirtualJsonDocumentModel
{
    public const int MaximumDocumentBytes = 16 * 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly byte[] _utf8;
    private readonly int[] _lineStarts;
    private readonly int _budget;
    private int _match = -1;
    private string? _query;

    public VirtualJsonDocumentModel(byte[] utf8, SourceRange? selection, int viewportLineBudget = 120)
    {
        ArgumentNullException.ThrowIfNull(utf8);
        if (utf8.Length > MaximumDocumentBytes)
            throw new InvalidDataException($"Verified source exceeds the {MaximumDocumentBytes}-byte document limit.");
        try { _ = StrictUtf8.GetCharCount(utf8); }
        catch (DecoderFallbackException e) { throw new InvalidDataException("Verified source is not valid UTF-8.", e); }
        _utf8 = utf8;
        _budget = Math.Clamp(viewportLineBudget, 10, 500);
        var starts = new List<int>(Math.Max(1, utf8.Length / 48)) { 0 };
        for (var i = 0; i < utf8.Length; i++) if (utf8[i] == (byte)'\n' && i + 1 < utf8.Length) starts.Add(i + 1);
        _lineStarts = starts.ToArray();
        SelectedLine = selection?.StartLine is > 0 ? Math.Min(selection.StartLine, TotalLines) : 0;
        FirstVisibleLine = SelectedLine > 0 ? Math.Clamp(SelectedLine - _budget / 3, 1, MaximumFirstLine()) : 1;
    }

    public int TotalLines => _lineStarts.Length;
    public int IndexedStorageBytes => _lineStarts.Length * sizeof(int);
    public int FirstVisibleLine { get; private set; }
    public int SelectedLine { get; private set; }
    public void ScrollToLine(int line) => FirstVisibleLine = Math.Clamp(line, 1, MaximumFirstLine());
    public bool FindNext(string query) => Find(query, true);
    public bool FindPrevious(string query) => Find(query, false);

    public VirtualJsonViewport GetViewport()
    {
        var first = Math.Clamp(FirstVisibleLine - 1, 0, TotalLines - 1);
        var last = Math.Min(TotalLines, first + _budget);
        var start = _lineStarts[first];
        var end = last < _lineStarts.Length ? _lineStarts[last] : _utf8.Length;
        var text = end <= start ? "" : StrictUtf8.GetString(_utf8, start, end - start).TrimEnd('\r', '\n');
        return new(first + 1, Enumerable.Range(first + 1, last - first).ToArray(), text,
            SelectedLine >= first + 1 && SelectedLine <= last ? SelectedLine : null);
    }

    private bool Find(string query, bool forward)
    {
        if (string.IsNullOrEmpty(query) || _utf8.Length == 0) return false;
        var needle = StrictUtf8.GetBytes(query);
        var same = string.Equals(query, _query, StringComparison.Ordinal);
        var start = forward ? same ? _match + 1 : 0 : same && _match > 0 ? _match - 1 : _utf8.Length - needle.Length;
        var offset = forward ? FindForward(needle, start) : FindBackward(needle, start);
        if (offset < 0) offset = forward ? FindForward(needle, 0) : FindBackward(needle, _utf8.Length - needle.Length);
        if (offset < 0) return false;
        _query = query; _match = offset; SelectedLine = LineForOffset(offset);
        FirstVisibleLine = Math.Clamp(SelectedLine - _budget / 3, 1, MaximumFirstLine());
        return true;
    }

    private int FindForward(byte[] needle, int start)
    { for (var i = Math.Max(0, start); i <= _utf8.Length - needle.Length; i++) if (_utf8.AsSpan(i, needle.Length).SequenceEqual(needle)) return i; return -1; }
    private int FindBackward(byte[] needle, int start)
    { for (var i = Math.Min(start, _utf8.Length - needle.Length); i >= 0; i--) if (_utf8.AsSpan(i, needle.Length).SequenceEqual(needle)) return i; return -1; }
    private int LineForOffset(int offset) { var i = Array.BinarySearch(_lineStarts, offset); return i >= 0 ? i + 1 : ~i; }
    private int MaximumFirstLine() => Math.Max(1, TotalLines - _budget + 1);
}
