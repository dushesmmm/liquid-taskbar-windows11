using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Search;

namespace WindowsBar.Bar;

/// <summary>«Пуск» и поиск: строка ввода, под ней сетка программ или результаты.</summary>
sealed class StartPopup : GlassPopup
{
    public const int MaxTiles = Columns * 3;
    const int Columns = 6;
    const float Inset = 16, Head = 60, Wide = 528, TextX = 52, TextRight = 2 * StartButton.Size + 20;
    const float Full = Head + 8 * StartRow.Height + Inset;
    const uint FoundMessage = 0x8010;
    const nint CaretTimer = 11, IconTimer = 12;

    readonly BarWindow bar;
    readonly Engine engine;
    readonly InputLine line = new();
    readonly List<StartTile> tiles = [];
    readonly List<StartRow> rows = [];
    readonly ContainerVisual grid, list;
    readonly SpriteVisual caret, chosen;
    readonly ShapeVisual tileMark, rowMark;
    readonly StartButton power, restart;
    readonly TextVisual text;
    List<Result> quick = [], shown = [];
    List<FoundFile> files = [];
    volatile Tuple<string, List<FoundFile>>? found;
    readonly float gridHeight, shift, tile;
    int selected = -1;
    bool waiting, enterLater;
    Vector2 mouse = new(-1);

    bool Searching => line.Text.Trim().Length > 0;

    public static void Open(BarWindow bar, Anchor at)
    {
        CloseCurrent();
        var pins = Pins(bar.Services).Take(MaxTiles).ToList();
        var grid = Head + Math.Max(1, (pins.Count + Columns - 1) / Columns) * StartTile.Height + 6;
        var s = at.Screen;
        var center = new Vector2(s.Bounds.Left + s.Bounds.Right, s.Bounds.Top + s.Bounds.Bottom) / 2;
        // Бар у края - «Пуск» у своей кнопки, иначе посреди экрана.
        var place = bar.StartAnchor ?? at with { X = center.X, Bottom = center.Y + Full / 2 * s.Scale, Side = BarEdge.Bottom };
        new StartPopup(bar, pins, grid, place).Open();
    }

    public static List<Pin> Pins(Services s) => Settings.Current.StartPins ?? s.Search.Favorites(Settings.Current.Pins ?? [], MaxTiles);

    StartPopup(BarWindow bar, List<Pin> pins, float gridHeight, Anchor at) : base(new(Wide + 2 * Inset, Full), at, "Бар: пуск")
    {
        (this.bar, engine, this.gridHeight) = (bar, bar.Services.Search, gridHeight);
        engine.Refresh(); if (bar.StartAnchor is { Side: BarEdge.Bottom }) Lean = 1; // растёт вверх от бара
        var c = Gfx.Compositor;
        var content = Panel.Content.Children;

        chosen = c.CreateSpriteVisual();
        chosen.Brush = c.CreateColorBrush(Look.Hover);
        text = new(18, FontWeight.Normal, Look.Text, Scale);
        caret = c.CreateSpriteVisual();
        caret.Brush = c.CreateColorBrush(Look.Text);
        caret.Size = new(1.5f, 22);
        var top = (Head - StartButton.Size) / 2;
        restart = new("\uE777", new(Size.X - Inset - StartButton.Size, top), Look, Scale);
        power = new("\uE7E8", new(Size.X - Inset - 2 * StartButton.Size - 4, top), Look, Scale);
        var lens = new TextVisual(18, FontWeight.Normal, Look.Text, Scale, icon: true);
        lens.Set("\uE721");
        lens.Place(Inset + 26 - lens.Size.X / 2, (Head - lens.Size.Y) / 2);
        foreach (var v in new Visual[] { chosen, text.Root, caret, power.Root, restart.Root, lens.Root }) content.InsertAtTop(v);

        grid = c.CreateContainerVisual();
        list = c.CreateContainerVisual();
        grid.Offset = list.Offset = new(Inset, Head, 0);
        content.InsertAtTop(grid);
        content.InsertAtTop(list);
        // Неполный ряд расходится по ширине и стоит по середине.
        var across = Math.Clamp(pins.Count, 1, Columns);
        tile = MathF.Min(Wide / across, StartTile.MaxWidth);
        shift = (Wide - across * tile) / 2;
        tileMark = Mark(new(tile, StartTile.Height), Metrics.Radius - 6);
        rowMark = Mark(new(Wide, StartRow.Height), Metrics.Radius - 8);
        grid.Children.InsertAtTop(tileMark);
        list.Children.InsertAtTop(rowMark);

        foreach (var pin in pins)
        {
            var t = new StartTile(pin, tile, Look, Scale);
            t.Root.Offset = new(shift + tiles.Count % Columns * tile, tiles.Count / Columns * StartTile.Height, 0);
            grid.Children.InsertAtTop(t.Root);
            tiles.Add(t);
        }
        for (var i = 0; i < 8; i++)
        {
            var r = new StartRow(Wide, Look, Scale);
            r.Root.Offset = new(0, i * StartRow.Height, 0);
            list.Children.InsertAtTop(r.Root);
            rows.Add(r);
        }
        Win32.SetTimer(Hwnd, CaretTimer, 530, 0);
        Edited();
    }

    /// <summary>Текст изменился: показать новое.</summary>
    void Edited()
    {
        grid.IsVisible = !Searching;
        list.IsVisible = Searching;
        Resize(Searching ? Full : gridHeight);
        enterLater = false;
        waiting = line.Text.Trim().Length > 1;
        quick = Searching ? engine.Quick(line.Text) : [];
        // Прежние файлы, которые всё ещё подходят, оставляем: иначе строки мигают на каждой букве.
        var m = new Matcher(line.Text);
        files = Searching ? files.Select(f => Files.Rate(m, f.Path, f.IsFolder)).OfType<FoundFile>().ToList() : [];
        var asked = line.Text;
        var hwnd = Hwnd;
        engine.FindFiles(asked, f =>
        {
            found = new(asked, f);
            Win32.PostMessageW(hwnd, FoundMessage, 0, 0);
        });
        if (Searching) ShowResults(keep: false); else Select(-1);
        LoadIcons();
        DrawLine();
    }

    void ShowResults(bool keep)
    {
        var results = engine.Merge(quick, files);
        var old = keep && selected > 0 && selected < shown.Count ? shown[selected].Launch : null;
        shown = [.. results, new(Kind.Web, T("Найти в Google: {0}", line.Text.Trim()), "", "https://www.google.com/search?q=" + Uri.EscapeDataString(line.Text.Trim()), 0)];
        for (var i = 0; i < rows.Count - 1; i++) rows[i].Set(i < results.Count ? results[i] : null);
        rows[^1].Set(shown[^1]); // всегда внизу, поэтому не прыгает
        // Google сам выбирается, только если на компьютере точно ничего не нашлось.
        var same = old == null ? -1 : shown.FindIndex(r => r.Launch == old);
        Select(same >= 0 ? same : results.Count > 0 || !waiting ? 0 : -1);
        LoadIcons();
    }

    void DrawLine()
    {
        var empty = line.Text.Length == 0;
        text.Set(empty ? T("Поиск") : line.Text, Wide - TextX - TextRight);
        text.Root.Opacity = empty ? 0.5f : 1;
        text.Place(Inset + TextX, (Head - text.Size.Y) / 2);
        var x = MathF.Min(TextVisual.Measure(line.Text[..line.Caret], 18), Wide - TextX - TextRight);
        caret.Offset = new(MathF.Round(Inset + TextX + x), (Head - caret.Size.Y) / 2, 0);
        caret.IsVisible = true;
        chosen.Opacity = line.AllSelected ? 1 : 0;
        chosen.Size = new(text.Size.X, 24);
        chosen.Offset = new(Inset + TextX, (Head - 24) / 2, 0);
    }

    // Значки читаются с диска, поэтому по одному за раз: печатать это не мешает.
    void LoadIcons()
    {
        var missing = false;
        foreach (var t in tiles) missing |= t.Brush == null && (t.Brush = Icons.Cached(t.Pin, Look, Scale)) == null;
        if (Searching)
            foreach (var r in rows)
                if (r.Shown?.App is { } app) missing |= r.Brush == null && (r.Brush = Icons.Cached(app, Look, Scale)) == null;
        if (missing) Win32.SetTimer(Hwnd, IconTimer, 10, 0); else Win32.KillTimer(Hwnd, IconTimer);
    }

    void LoadNextIcon()
    {
        var next = rows.Find(r => Searching && r.Shown?.App != null && r.Brush == null)?.Shown!.App ?? tiles.Find(t => t.Brush == null)?.Pin;
        if (next != null) Icons.Get(next, Look, Scale);
        LoadIcons();
    }

    void Select(int i)
    {
        selected = i;
        if (Searching)
        {
            rowMark.Opacity = i >= 0 ? 1 : 0;
            if (i >= 0) rowMark.Offset = rows[i == shown.Count - 1 ? rows.Count - 1 : i].Root.Offset;
        }
        else
        {
            tileMark.Opacity = i >= 0 ? 1 : 0;
            if (i >= 0) tileMark.Offset = tiles[i].Root.Offset;
        }
    }

    int At(Vector2 p)
    {
        var (x, y) = (p.X - Inset - (Searching ? 0 : shift), p.Y - Head);
        if (x < 0 || y < 0 || x >= Wide - (Searching ? 0 : 2 * shift)) return -1;
        if (Searching)
        {
            var row = (int)(y / StartRow.Height);
            return row == rows.Count - 1 ? shown.Count - 1 : row < shown.Count - 1 ? row : -1;
        }
        var i = (int)(y / StartTile.Height) * Columns + (int)(x / tile);
        return i < tiles.Count ? i : -1;
    }

    void Run(int i)
    {
        if (i < 0) { enterLater = waiting; return; } // файлы ещё ищутся: откроем, как найдутся
        if (!Searching) Start(Kind.App, tiles[i].Pin.Launch);
        else if (shown[i].Kind == Kind.Answer) Clipboard.Write(Hwnd, shown[i].Launch);
        else Start(shown[i].Kind, shown[i].Launch);
        Close(Searching && shown[i].Kind == Kind.Answer);
    }

    void Start(Kind kind, string launch)
    {
        var parts = kind == Kind.Page ? launch.Split('|') : [launch];
        if (kind == Kind.App && CalcPanel.Replaces(launch)) CalcPanel.Open(bar);
        else Shell.Open(parts[0], args: parts.ElementAtOrDefault(1));
        if (kind != Kind.Web) engine.Usage.Add(launch);
    }

    protected override void Hover(Vector2 p)
    {
        if (p == mouse) return; // список сменился под неподвижной мышью
        mouse = p;
        power.Light(power.Has(p));
        restart.Light(restart.Has(p));
        var i = At(p);
        if (i >= 0 || !Searching) Select(i);
    }

    protected override void Click(Vector2 p)
    {
        if (power.Has(p)) StartMenu.Power(PointAt(new(power.Middle.X, 0)));
        else if (restart.Has(p)) StartMenu.Restart(PointAt(new(restart.Middle.X, 0)));
        else if (At(p) is >= 0 and var i) Run(i);
    }

    protected override void RightClick(Vector2 p)
    {
        var i = At(p);
        if (i < 0) return;
        if (!Searching) StartMenu.App(tiles[i].Pin, bar, PointAt(p));
        else if (shown[i].App is { } app) StartMenu.App(app, bar, PointAt(p));
        else if (shown[i].Kind is Kind.File or Kind.Folder) StartMenu.File(shown[i].Launch, PointAt(p));
    }

    protected override void Char(char c)
    {
        var before = line.Text;
        switch (c)
        {
            case '\b': line.Backspace(false); break;
            case '\x7F': line.Backspace(true); break;   // Ctrl+Backspace
            case '\x16': line.Insert(Clipboard.Read(Hwnd) ?? ""); break; // Ctrl+V
            case '\x01': line.SelectAll(); break;       // Ctrl+A
            case >= ' ': line.Insert(c.ToString()); break;
            default: return;
        }
        if (line.Text != before) Edited(); else DrawLine();
    }

    protected override void Key(nint key)
    {
        switch (key)
        {
            case 0x0D: Run(selected); return;
            case 0x2E: line.Delete(); Edited(); return;
            case 0x24: line.MoveTo(0); DrawLine(); return;
            case 0x23: line.MoveTo(line.Text.Length); DrawLine(); return;
            case 0x25 or 0x27 when line.Text.Length > 0:
                line.MoveTo(line.Caret + (key == 0x25 ? -1 : 1));
                DrawLine();
                return;
        }
        var count = Searching ? shown.Count : tiles.Count;
        var by = key switch { 0x25 => -1, 0x27 => 1, 0x26 => Searching ? -1 : -Columns, 0x28 => Searching ? 1 : Columns, _ => 0 };
        if (by == 0 || count == 0) return;
        if (selected < 0) Select(by > 0 ? 0 : count - 1);
        else if (Searching) Select((selected + by + count) % count);
        else if (selected + by >= 0 && selected + by < count) Select(selected + by);
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case FoundMessage:
                if (found is not var (asked, fresh) || asked != line.Text || !Searching) return 0;
                waiting = false;
                files = fresh;
                ShowResults(keep: true);
                if (enterLater && selected >= 0) Run(selected);
                return 0;
            case 0x113 when w == CaretTimer: caret.IsVisible = !caret.IsVisible; return 0;
            case 0x113 when w == IconTimer: LoadNextIcon(); return 0;
        }
        return base.OnMessage(msg, w, l);
    }
}
