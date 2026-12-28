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
    readonly nint parent;
    readonly DesktopWindowTarget target;
    readonly Func<uint, nint, bool> heard;
    readonly Canvas canvas;
    readonly float unit;
    readonly Scenery scenery;
    WallScene scene;
    Rect? all;

    public Rect Area { get; }
    public bool Main => Area is { Left: 0, Top: 0 };
    public Plate Plate { get; }
    public LyricSheet Lyrics { get; }
    /// <summary>Лежит ли тут плашка с часами и песней.</summary>
    public bool HasPlate { get; private set; }
    /// <summary>Монитор закрыт окном, рисовать незачем.</summary>
    public bool Covered { get; private set; }
    /// <summary>Пропустил кадры, пока был закрыт.</summary>
    public bool Stale { get; private set; }
    /// <summary>Фон под стеклом, у одинаковых мониторов один на всех.</summary>
    public Scenery Scenery => scenery;
    /// <summary>Тут продолжение комнаты: стена и слова.</summary>
    public bool Aside => scenery.Side.X != 0;
    public bool HasGlass => canvas.HasGlass;

    /// <param name="heard">Сообщения этого окна. true - разобрано.</param>
    public WallScreen(nint parent, Rect place, WallGpu gpu, Scenery scenery, Func<uint, nint, bool> heard) : base(ExNoRedirect | ExNoActivate, "WindowsBar.Wallpaper", parent)
    {
        (Area, this.scenery, this.heard) = (place, scenery, heard);
        // На мониторе, поставленном боком, плашка меряется шириной, иначе не влезет.
        unit = MathF.Min(place.Height / 1080f, place.Width / 800f);
        this.parent = parent;
        Settle();

        var c = Gfx.Compositor;
        c.Interop<ICompositorDesktopInterop>().CreateDesktopWindowTarget(Hwnd, false, out var raw);
        target = DesktopWindowTarget.FromAbi(raw);
        Marshal.Release(raw);
        var root = c.CreateContainerVisual();
        target.Root = root;
        var size = new Vector2(place.Width, place.Height);
        canvas = new(gpu, place.Width, place.Height);
        var sheet = c.CreateSpriteVisual();
        (sheet.Brush, sheet.Size) = (canvas.Brush, size);
        Plate = new(size, unit);
        Lyrics = new(unit);
        root.Children.InsertAtTop(sheet);
        root.Children.InsertAtTop(Plate.Root);
    }

    /// <param name="all">Границы общей картины, null - у монитора своя.</param>
    public void Use(WallScene scene, WallGlass glass, float detail, bool plate, Rect? all, Vector2 side = default)
    {
        HasPlate = plate;
        (this.scene, this.all) = (scene, all);
        Plate.Root.IsVisible = plate;
        canvas.Use(plate ? glass : WallGlass.None);
        scenery.Use(scene, detail, all is { } a ? Part(Area, a, WallCost.Reach(scene)) : new(0, 0, 1, Area.Width / (2f * Area.Height)));
        // Отсчёт на соседнем мониторе - от стыка: там стена главного отражается.
        if (side.X != 0) scenery.Use(scene, detail, new(side.X * Area.Width / (2f * Area.Height), 0, 1, side.Y));
        scenery.Side = side;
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

    /// <summary>Этот кадр пропускаем: монитор закрыт.</summary>
    public void Skip() => Stale = true;

    /// <param name="alone">Фон нужен только этому монитору.</param>
    /// <param name="ready">Фон на этот кадр уже нарисован соседом.</param>
    public void Draw(FrameData frame, Vector2 plate, float round, bool alone, bool ready, bool mips)
    {
        Stale = false;
        frame = frame with
        {
            Unit = unit,
            Plate = new(MathF.Round(Area.Width / 2f), MathF.Round(Area.Height / 2f), plate.X / 2, plate.Y / 2), Round = MathF.Min(round, plate.Y / 2),
        };
        if (alone && !HasGlass && scenery.Full) canvas.DrawBare(frame, scenery);
        else
        {
            if (!ready) scenery.Draw(frame, mips);
            canvas.Draw(frame, scenery);
        }
        canvas.Over(Lyrics);
    }

    /// <summary>Где на этом мониторе место для строк: левый верхний угол или середина верха, ширина, кегль.</summary>
    /// <param name="plate">Высота плашки в точках.</param>
    public LyricPlace Room(float plate)
    {
        float w = Area.Width, h = Area.Height;
        if (!Wallpaper.Room.Is(scene))
        {
            var top = HasPlate ? h / 2 + (plate / 2 + 44) * unit : h * 0.40f;
            return new(new(w / 2, top), MathF.Min(w * 0.8f, 1180 * unit), (HasPlate ? 46 : 64) * unit, false, 0.5f);
        }
        // Соседний монитор отдан словам целиком.
        if (Aside) return new(new(w / 2, h * 0.37f), w * 0.80f, MathF.Min(h * 0.098f, w * 0.06f), false, 0.5f);
        // Комната: место на самой стене, в долях высоты картины от её середины. Вторая половина картины - на соседнем мониторе.
        var v = scenery.View;
        var (at, wide, size, left) = scene == WallScene.Vinyl ? (new Vector2(-0.788f, -0.085f), 0.425f, 0.043f, true) : (new Vector2(0, -0.165f), 1.24f, 0.066f, false);
        var fine = h / v.Z;
        return new(new(w / 2 + (at.X - v.X) * fine, h / 2 - (at.Y - v.Y) * fine), wide * fine, size * fine, left, scene == WallScene.Vinyl ? 0.42f : 0.55f);
    }

    public bool Present() => canvas.Present();

    /// <summary>Встать на свой монитор. Мониторы переставили - проводник двигает рабочий стол позже, чем сообщает о новых местах, и обои съезжают вместе с ним.</summary>
    public void Settle()
    {
        Win32.GetWindowRect(parent, out var p);
        var (x, y) = (p.Left, p.Top);
        // Окно выдуманных мониторов стоит где угодно, его угол - угол всей раскладки.
        if (Sys.Demo.Screens is { } fake) (x, y) = (fake.Min(r => r.Left), fake.Min(r => r.Top));
        Win32.GetWindowRect(Hwnd, out var now);
        if (now.Left - p.Left == Area.Left - x && now.Top - p.Top == Area.Top - y && now.Width == Area.Width && now.Height == Area.Height) return;
        Win32.SetWindowPos(Hwnd, 0, Area.Left - x, Area.Top - y, Area.Width, Area.Height, 0x0010 /* NOACTIVATE */);
    }

    public void Look() => Covered = !Sys.Demo.On && Cover.Hides(Area);

    protected override nint? OnMessage(uint msg, nint w, nint l) => heard(msg, w) ? 0 : null;

    public override void Dispose()
    {
        target.Dispose();
        Lyrics.Dispose();
        canvas.Dispose();
        base.Dispose();
    }
}
