using System.Numerics;
using System.Runtime.InteropServices;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WindowsBar.Bar;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Wallpaper;

/// <summary>Обои одного монитора: окно под значками, холст и плашка. Время, цвета и музыка общие, ими ведает Wall.</summary>
sealed class WallScreen : Window
{
    readonly DesktopWindowTarget target;
    readonly Func<uint, nint, bool> heard;
    readonly Canvas canvas;
    readonly float unit;

    public Rect Area { get; }
    public bool Main => Area is { Left: 0, Top: 0 };
    public Plate Plate { get; }
    /// <summary>Лежит ли тут плашка с часами и песней.</summary>
    public bool HasPlate { get; private set; }
    /// <summary>Монитор закрыт окном, рисовать незачем.</summary>
    public bool Covered { get; private set; }
    /// <summary>Пропустил кадры, пока был закрыт.</summary>
    public bool Stale { get; private set; }
    public bool Mixing => canvas.Mixing;
    /// <summary>Место в общей картине: сдвиг середины, масштаб, половина ширины всей картины.</summary>
    Vector4 view;

    /// <param name="heard">Сообщения этого окна. true - разобрано.</param>
    public WallScreen(nint parent, Rect place, Func<uint, nint, bool> heard) : base(ExNoRedirect | ExNoActivate, "WindowsBar.Wallpaper", parent)
    {
        (Area, this.heard) = (place, heard);
        // На мониторе, поставленном боком, плашка меряется шириной, иначе не влезет.
        unit = MathF.Min(place.Height / 1080f, place.Width / 800f);
        Win32.GetWindowRect(parent, out var p);
        Win32.SetWindowPos(Hwnd, 0, place.Left - p.Left, place.Top - p.Top, place.Width, place.Height, 0x0010 /* NOACTIVATE */);

        var c = Gfx.Compositor;
        c.Interop<ICompositorDesktopInterop>().CreateDesktopWindowTarget(Hwnd, false, out var raw);
        target = DesktopWindowTarget.FromAbi(raw);
        Marshal.Release(raw);
        var root = c.CreateContainerVisual();
        target.Root = root;
        var size = new Vector2(place.Width, place.Height);
        canvas = new(place.Width, place.Height);
        var sheet = c.CreateSpriteVisual();
        (sheet.Brush, sheet.Size) = (canvas.Brush, size);
        Plate = new(size, unit);
        root.Children.InsertAtTop(sheet);
        root.Children.InsertAtTop(Plate.Root);
    }

    /// <param name="all">Границы общей картины, null - у монитора своя.</param>
    public void Use(WallScene scene, WallGlass glass, float detail, bool plate, Rect? all)
    {
        HasPlate = plate;
        Plate.Root.IsVisible = plate;
        canvas.Use(scene, plate ? glass : WallGlass.None, detail);
        view = all is { } a ? Part(Area, a, WallCost.Reach(scene)) : new(0, 0, 1, Area.Width / (2f * Area.Height));
        Stale = true;
    }

    /// <summary>Какую часть общей картины показывает монитор. Высота картины 1, ноль в её середине, вверх плюс.</summary>
    /// <param name="reach">Половина ширины, на которую хватает рисунка: дальше фон пустеет, поэтому широкую картину приближаем.</param>
    static Vector4 Part(Rect r, Rect all, float reach)
    {
        float high = all.Height, half = all.Width / (2 * high), zoom = MathF.Min(1, reach / half);
        var x = (r.Left + r.Width / 2f - all.Left - all.Width / 2f) / high;
        var y = (all.Top + all.Height / 2f - r.Top - r.Height / 2f) / high;
        return new(x * zoom, y * zoom, r.Height / high * zoom, half * zoom);
    }

    /// <summary>false - видеокарта перезапустилась.</summary>
    public bool Draw(FrameData frame, Vector2 plate, float round, float dt)
    {
        if (Covered) { Stale = true; return true; }
        Stale = false;
        return canvas.Draw(frame with
        {
            Size = new(Area.Width, Area.Height), Unit = unit, View = view,
            Plate = new(MathF.Round(Area.Width / 2f), MathF.Round(Area.Height / 2f), plate.X / 2, plate.Y / 2), Round = MathF.Min(round, plate.Y / 2),
        }, dt);
    }

    public void Look()
    {
        Covered = false;
        if (Sys.Demo.On) return;
        Win32.EnumWindows((h, _) =>
        {
            if (!Win32.IsWindowVisible(h) || Win32.IsIconic(h) || (Win32.GetWindowLongPtrW(h, -20) & (nint)(ExTransparent | ExLayered)) != 0) return true;
            if (!Win32.GetWindowRect(h, out var r) || Win32.ClassOf(h) is ClassName or "Progman") return true;
            const int bar = 90; // развёрнутое окно может не доставать до низа, там бар
            if (r.Left > Area.Left || r.Top > Area.Top || r.Right < Area.Right || r.Bottom < Area.Bottom - bar) return true;
            if (Win32.DwmGetWindowAttribute(h, 14 /* CLOAKED */, out var cloaked, 4) == 0 && cloaked != 0) return true;
            Covered = true;
            return false;
        }, 0);
    }

    protected override nint? OnMessage(uint msg, nint w, nint l) => heard(msg, w) ? 0 : null;

    public override void Dispose()
    {
        target.Dispose();
        canvas.Dispose();
        base.Dispose();
    }
}
