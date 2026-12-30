using System.Runtime.InteropServices;
using System.Text.Json;
using System.IO;
using System.Windows;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

public sealed record WindowPlacementState(Rect Bounds, bool Maximized);

public interface IMonitorWorkAreaProvider
{
    IReadOnlyList<Rect> GetWorkAreas();
}

public sealed class WindowsWindowStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path;
    private readonly IMonitorWorkAreaProvider _workAreas;

    public WindowsWindowStateStore(string path, IMonitorWorkAreaProvider? workAreas = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
        _workAreas = workAreas ?? new NativeMonitorWorkAreaProvider();
    }

    public WindowPlacementState Load(Size minimumSize)
    {
        WindowPlacementState? saved = null;
        try
        {
            if (File.Exists(_path))
            {
                var dto = JsonSerializer.Deserialize<WindowPlacementDto>(File.ReadAllText(_path), JsonOptions);
                if (dto is not null)
                {
                    saved = new(new Rect(dto.Left, dto.Top, dto.Width, dto.Height), dto.Maximized);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            saved = null;
        }

        return Recover(saved, _workAreas.GetWorkAreas(), minimumSize);
    }

    public void Save(WindowPlacementState placement)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var dto = new WindowPlacementDto(
            placement.Bounds.Left,
            placement.Bounds.Top,
            placement.Bounds.Width,
            placement.Bounds.Height,
            placement.Maximized);
        var temporary = $"{_path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(dto, JsonOptions));
            File.Move(temporary, _path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public static WindowPlacementState Recover(
        WindowPlacementState? saved,
        IReadOnlyList<Rect> workAreas,
        Size minimumSize)
    {
        ArgumentNullException.ThrowIfNull(workAreas);
        var usableAreas = workAreas.Where(IsUsable).ToArray();
        var area = usableAreas.FirstOrDefault();
        if (!IsUsable(area))
        {
            area = new Rect(0, 0, Math.Max(1280, minimumSize.Width), Math.Max(720, minimumSize.Height));
        }

        if (saved is null || !IsUsable(saved.Bounds))
        {
            return new(DefaultBounds(area, minimumSize), saved?.Maximized ?? false);
        }

        var intersectingArea = usableAreas
            .Select(candidate => new { Area = candidate, Intersection = Rect.Intersect(candidate, saved.Bounds) })
            .Where(value => !value.Intersection.IsEmpty && value.Intersection.Width >= 64 && value.Intersection.Height >= 48)
            .OrderByDescending(value => value.Intersection.Width * value.Intersection.Height)
            .Select(value => value.Area)
            .FirstOrDefault();

        if (!IsUsable(intersectingArea))
        {
            return new(DefaultBounds(area, minimumSize), saved.Maximized);
        }

        var width = Math.Min(intersectingArea.Width, Math.Max(minimumSize.Width, saved.Bounds.Width));
        var height = Math.Min(intersectingArea.Height, Math.Max(minimumSize.Height, saved.Bounds.Height));
        var left = Math.Clamp(saved.Bounds.Left, intersectingArea.Left, intersectingArea.Right - width);
        var top = Math.Clamp(saved.Bounds.Top, intersectingArea.Top, intersectingArea.Bottom - height);
        return new(new Rect(left, top, width, height), saved.Maximized);
    }

    private static Rect DefaultBounds(Rect area, Size minimumSize)
    {
        var width = Math.Min(area.Width, Math.Max(minimumSize.Width, Math.Min(1280, area.Width * 0.82)));
        var height = Math.Min(area.Height, Math.Max(minimumSize.Height, Math.Min(800, area.Height * 0.82)));
        return new Rect(
            area.Left + ((area.Width - width) / 2),
            area.Top + ((area.Height - height) / 2),
            width,
            height);
    }

    private static bool IsUsable(Rect rect) =>
        !rect.IsEmpty &&
        double.IsFinite(rect.Left) &&
        double.IsFinite(rect.Top) &&
        double.IsFinite(rect.Width) &&
        double.IsFinite(rect.Height) &&
        rect.Width > 0 &&
        rect.Height > 0;

    private sealed record WindowPlacementDto(double Left, double Top, double Width, double Height, bool Maximized);
}

public sealed class NativeMonitorWorkAreaProvider : IMonitorWorkAreaProvider
{
    private const uint MonitorDefaultToNearest = 2;

    public IReadOnlyList<Rect> GetWorkAreas()
    {
        var areas = new List<Rect>();
        MonitorEnumProc callback = (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(monitor, ref info))
            {
                areas.Add(ToRect(info.Work));
            }

            return true;
        };

        if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero) || areas.Count == 0)
        {
            var nearest = MonitorFromPoint(new NativePoint(), MonitorDefaultToNearest);
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (nearest != IntPtr.Zero && GetMonitorInfo(nearest, ref info))
            {
                areas.Add(ToRect(info.Work));
            }
        }

        return areas.Count == 0 ? [SystemParameters.WorkArea] : areas;
    }

    private static Rect ToRect(NativeRect value) =>
        new(value.Left, value.Top, value.Right - value.Left, value.Bottom - value.Top);

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, IntPtr clipRect, IntPtr data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(
        IntPtr hdc,
        IntPtr clipRect,
        MonitorEnumProc callback,
        IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }
}
