using System.Numerics;
using Windows.UI.Composition;
using WindowsBar.Native;

namespace WindowsBar.Graphics;

/// <summary>Живая чёткая картинка всего, что лежит под баром: рабочий стол и окна в их порядке.</summary>
sealed class Backdrop : IDisposable
{
    sealed record Item(DwmThumbnail Thumb, nint Hwnd);

    readonly nint owner;
    readonly Rect area;
    readonly ContainerVisual layers;
    readonly List<Item> items = []; // снизу вверх

    public CompositionVisualSurface Surface { get; }
    /// <summary>Левый край снимаемой полосы внутри окна, в пикселях.</summary>
    public float Origin { get; private set; }
    int viewLeft, viewRight;

    Backdrop(nint owner, Rect area)
    {
        (this.owner, this.area) = (owner, area);
        var size = new Vector2(area.Width, area.Height);
        layers = Gfx.Compositor.CreateContainerVisual();
        layers.Size = size;
        Surface = Gfx.Compositor.CreateVisualSurface();
        Surface.SourceVisual = layers;
        SetView(0, area.Width);
    }

    /// <summary>Снимать только занятую баром полосу, а не всю ширину экрана.</summary>
    public void SetView(float left, float width)
    {
        Origin = MathF.Floor(left);
        (viewLeft, viewRight) = (area.Left + (int)Origin, area.Left + (int)MathF.Ceiling(left + width));
        Surface.SourceOffset = new(Origin, 0);
        Surface.SourceSize = new(MathF.Ceiling(width) + 1, area.Height);
    }

    /// <summary>null - живых картинок нет, рисуем обычным системным размытием.</summary>
    public static Backdrop? TryCreate(nint owner, Rect area)
    {
        if (Gfx.Device == 0) return null;
        var b = new Backdrop(owner, area);
        b.Sync();
        if (b.items.Count > 0) return b;
        b.Dispose();
        return null;
    }

    public void Sync()
    {
        var wanted = WindowsBelow();
        if (!wanted.Select(w => w.Hwnd).SequenceEqual(items.Select(i => i.Hwnd))) Rebuild(wanted);
        else for (var i = 0; i < items.Count; i++) Move(items[i], wanted[i].Bounds);
    }

    /// <summary>Быстрый путь для окна, которое тащат. false - такого окна под баром нет.</summary>
    public bool Follow(nint hwnd, Rect r)
    {
        var item = items.Find(i => i.Hwnd == hwnd);
        if (item == null || !Overlaps(r)) return false;
        Move(item, r);
        return true;
    }

    public bool Overlaps(Rect r) =>
        r.Left < viewRight && r.Right > viewLeft && r.Top < area.Bottom && r.Bottom > area.Top;

    public bool Has(nint hwnd) => items.Exists(i => i.Hwnd == hwnd);

    void Move(Item i, Rect r)
    {
        i.Thumb.Resize(r);
        i.Thumb.Visual.Offset = new(r.Left - area.Left, r.Top - area.Top, 0);
    }

    void Rebuild(List<(nint Hwnd, Rect Bounds)> wanted)
    {
        var old = items.ToDictionary(i => i.Hwnd);
        items.Clear();
        layers.Children.RemoveAll();
        foreach (var (hwnd, r) in wanted)
        {
            if (!old.Remove(hwnd, out var item))
            {
                if (DwmThumbnail.TryCreate(owner, hwnd, r, Gfx.Device) is not { } t) continue;
                item = new(t, hwnd);
            }
            Move(item, r);
            layers.Children.InsertAtTop(item.Thumb.Visual);
            items.Add(item);
        }
        foreach (var i in old.Values) i.Thumb.Dispose();
    }

    List<(nint Hwnd, Rect Bounds)> WindowsBelow()
    {
        var list = new List<(nint Hwnd, Rect Bounds)>();
        var below = false;
        Win32.EnumWindows((h, _) =>
        {
            if (h == owner) { below = true; return true; }
            if (Peek.Window != 0 && h != Peek.Window) return true; // остальные сейчас спрятаны
            if (!below || !Win32.IsWindowVisible(h) || Win32.IsIconic(h)) return true;
            if (!Win32.GetWindowRect(h, out var r) || !Overlaps(r)) return true;
            if (IsOverlay(Win32.GetWindowLongPtrW(h, -20))) return true;
            if (Win32.DwmGetWindowAttribute(h, 14 /* CLOAKED */, out var cloaked, 4) == 0 && cloaked != 0) return true;
            if (Win32.ClassOf(h) is Window.ClassName or "Progman") return true;
            list.Add((h, r));
            return true;
        }, 0);
        var desktop = Win32.FindWindowW("Progman", null);
        if (desktop != 0 && Win32.GetWindowRect(desktop, out var d)) list.Add((desktop, d));
        list.Reverse();
        return list;
    }

    // Невидимые окна поверх всего (NVIDIA, Discord): на экране прозрачные, а картинка у них чёрная.
    static bool IsOverlay(nint ex)
    {
        const nint clickThrough = 0x20, service = 0x80000 | 0x08000000 | 0x80; // LAYERED, NOACTIVATE, TOOLWINDOW
        return (ex & clickThrough) != 0 || (ex & service) == service;
    }

    public void Dispose()
    {
        layers.Children.RemoveAll();
        items.ForEach(i => i.Thumb.Dispose());
        items.Clear();
        Surface.Dispose();
        layers.Dispose();
    }
}
