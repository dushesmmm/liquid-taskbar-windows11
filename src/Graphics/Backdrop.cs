using System.Numerics;
using Windows.UI.Composition;
using WindowsBar.Native;

namespace WindowsBar.Graphics;

/// <summary>Живая чёткая картинка всего, что лежит под баром: рабочий стол и окна в их порядке.</summary>
sealed class Backdrop : IDisposable
{
    sealed class Item(DwmThumbnail thumb, nint hwnd, Rect size)
    {
        public DwmThumbnail Thumb = thumb;
        public readonly nint Hwnd = hwnd;
        public Rect Size = size; // с какими границами сделана картинка
    }

    readonly nint owner;
    readonly Rect area;
    readonly ContainerVisual layers;
    readonly List<Item> items = []; // снизу вверх

    /// <summary>Поверх окон, но под линзой: сюда кладём окно, которое летит в стекло. Пиксели экрана.</summary>
    public ContainerVisual Flying { get; } = Gfx.Compositor.CreateContainerVisual();
    public CompositionVisualSurface Surface { get; }
    /// <summary>Левый верхний угол снимаемой полосы внутри окна, в пикселях.</summary>
    public Vector2 Origin { get; private set; }
    Rect view; // она же на экране

    Backdrop(nint owner, Rect area)
    {
        (this.owner, this.area) = (owner, area);
        var size = new Vector2(area.Width, area.Height);
        layers = Gfx.Compositor.CreateContainerVisual();
        layers.Size = size;
        Flying.Offset = new(-area.Left, -area.Top, 0);
        layers.Children.InsertAtTop(Flying);
        Surface = Gfx.Compositor.CreateVisualSurface();
        Surface.SourceVisual = layers;
        SetView(0, area.Width, 0, area.Height);
    }

    /// <summary>Снимать только то, что видно сквозь стекло. Всё лишнее DWM перерисовывает на каждый кадр любого окна рядом.</summary>
    public void SetView(float left, float width, float top, float height)
    {
        int x = (int)MathF.Floor(left), y = (int)MathF.Floor(top), right = (int)MathF.Ceiling(left + width) + 1, bottom = (int)MathF.Ceiling(top + height);
        view = new() { Left = area.Left + x, Top = area.Top + y, Right = area.Left + right, Bottom = area.Top + bottom };
        Origin = new(x, y);
        Surface.SourceOffset = Origin;
        Surface.SourceSize = new(right - x, bottom - y);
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
        r.Left < view.Right && r.Right > view.Left && r.Top < view.Bottom && r.Bottom > view.Top;

    public bool Has(nint hwnd) => items.Exists(i => i.Hwnd == hwnd);

    void Move(Item i, Rect r)
    {
        // Подросшее окно старая картинка обрезает по прежнему размеру, а менять его на ходу DWM не даёт.
        if ((r.Width != i.Size.Width || r.Height != i.Size.Height) && DwmThumbnail.TryCreate(owner, i.Hwnd, r, Gfx.Device) is { } fresh)
        {
            if (items.Contains(i))
            {
                layers.Children.InsertAbove(fresh.Visual, i.Thumb.Visual);
                layers.Children.Remove(i.Thumb.Visual);
            }
            i.Thumb.Dispose();
            (i.Thumb, i.Size) = (fresh, r);
        }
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
                item = new(t, hwnd, r);
            }
            Move(item, r);
            layers.Children.InsertAtTop(item.Thumb.Visual);
            items.Add(item);
        }
        layers.Children.InsertAtTop(Flying);
        foreach (var i in old.Values) i.Thumb.Dispose();
    }

    List<(nint Hwnd, Rect Bounds)> WindowsBelow()
    {
        var list = new List<(nint Hwnd, Rect Bounds)>();
        var (below, covered) = (false, false);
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
            // Окно закрыло всю полосу: что под ним, всё равно не видно.
            covered = (Win32.GetWindowLongPtrW(h, -20) & 0x80000 /* LAYERED */) == 0 && Covers(r);
            return !covered;
        }, 0);
        if (!covered) AddDesktop(list);
        list.Reverse();
        return list;
    }

    // У развёрнутых окон по краям невидимая рамка, а углы обычных скруглены: берём с запасом.
    bool Covers(Rect r)
    {
        const int edge = 12;
        return r.Left + edge <= view.Left && r.Right - edge >= view.Right && r.Top + edge <= view.Top && r.Bottom - edge >= view.Bottom;
    }

    static void AddDesktop(List<(nint Hwnd, Rect Bounds)> list)
    {
        var desktop = Win32.FindWindowW("Progman", null);
        if (desktop != 0 && Win32.GetWindowRect(desktop, out var d)) list.Add((desktop, d));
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
