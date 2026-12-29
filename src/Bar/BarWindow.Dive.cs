using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

// Где на экране островки и значки: нужно окну, которое ныряет в стекло.
sealed partial class BarWindow
{
    public bool Hidden => hidden;

    /// <summary>Бар должен быть виден, но окно спрятали или сняли с него «поверх всех»: вернуть.</summary>
    public void StayUp()
    {
        if (hidden || Win32.IsWindowVisible(Hwnd) && Win32.IsWindowVisible(input.Hwnd) && (Win32.GetWindowLongPtrW(Hwnd, -20) & ExTopmost) != 0) return;
        Log.Note($"Бар был не на месте: видно={Win32.IsWindowVisible(Hwnd)}, мышь={Win32.IsWindowVisible(input.Hwnd)}, стиль {Win32.GetWindowLongPtrW(Hwnd, -20):x}");
        Place(bounds); Show();
        input.Place(bounds); input.Show();
        SyncBackdrop();
    }
    /// <summary>Место под стеклом для летящего окна. null - живой картинки нет.</summary>
    public ContainerVisual? UnderGlass => Backdrop?.Flying;

    /// <summary>Островок и значок программы, которой принадлежит окно.</summary>
    public (IslandGroup Group, BarItem Item)? Find(nint window)
    {
        if (services.Apps.Of(window) is not { } entry) return null;
        if (appItems.TryGetValue(entry, out var item)) return (appGroup, item);
        if (track != null && entry == services.Apps.Spotify && groups.Find(g => g.Items.Contains(track)) is { } music) return (music, track);
        return null;
    }

    public Rect PlaceOf(IslandGroup g)
    {
        int left = bounds.Left + (int)(RestOf(g) * Scale), top = bounds.Top + (int)(Metrics.ShadowRoom * Scale);
        return new() { Left = left, Top = top, Right = left + (int)(g.TargetWidth * Scale), Bottom = top + (int)(Metrics.Height * Scale) };
    }

    public float CenterOf(IslandGroup g, BarItem item) => bounds.Left + (RestOf(g) + item.X + item.Width / 2) * Scale;
}
