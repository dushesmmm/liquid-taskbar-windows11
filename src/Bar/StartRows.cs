using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Search;

namespace WindowsBar.Bar;

/// <summary>Программа в сетке «Пуска»: значок и имя под ним.</summary>
sealed class StartTile
{
    public const float Height = 100, Icon = 44, MaxWidth = 104;
    readonly SpriteVisual icon = Gfx.Compositor.CreateSpriteVisual();

    public Pin Pin { get; }
    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();
    public CompositionBrush? Brush { get => icon.Brush; set => icon.Brush = value; }

    public StartTile(Pin pin, float width, Theme look, float scale)
    {
        Pin = pin;
        icon.Size = new(Icon);
        icon.Offset = new((width - Icon) / 2, 12, 0);
        var name = new TextVisual(12, FontWeight.Normal, look.Text, scale);
        name.Set(pin.Name, width - 10);
        name.Place((width - name.Size.X) / 2, 66);
        Root.Children.InsertAtTop(icon);
        Root.Children.InsertAtTop(name.Root);
    }
}

/// <summary>Строка результата. Живёт всё время, меняется только содержимое.</summary>
sealed class StartRow
{
    public const float Height = 44;
    const float Icon = 28, TextX = 52, NoteWidth = 200;
    readonly SpriteVisual icon = Gfx.Compositor.CreateSpriteVisual();
    readonly TextVisual glyph, title, note;
    readonly float width;

    public Result? Shown { get; private set; }
    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();
    public CompositionBrush? Brush { get => icon.Brush; set => icon.Brush = value; }

    public StartRow(float width, Theme look, float scale)
    {
        this.width = width;
        icon.Size = new(Icon);
        icon.Offset = new(12, (Height - Icon) / 2, 0);
        glyph = new(20, FontWeight.Normal, look.Text, scale, icon: true);
        title = new(15, FontWeight.Normal, look.Text, scale);
        note = new(12, FontWeight.Normal, look.Text, scale);
        note.Root.Opacity = 0.6f;
        foreach (var v in new Visual[] { icon, glyph.Root, title.Root, note.Root }) Root.Children.InsertAtTop(v);
    }

    public void Set(Result? r)
    {
        Root.IsVisible = r != null;
        if (r == null || r == Shown) { Shown = r; return; }
        if (r.Launch != Shown?.Launch) Brush = null;
        Shown = r;
        glyph.Root.IsVisible = r.App == null;
        if (r.App == null)
        {
            glyph.Set(r.Kind switch { Kind.Page => "\uE713", Kind.Folder => "\uE8B7", Kind.File => "\uE8A5", Kind.Answer => "\uE8EF", _ => "\uE774" });
            glyph.Place(12 + (Icon - glyph.Size.X) / 2, (Height - glyph.Size.Y) / 2);
        }
        note.Set(Tail(r.Note), NoteWidth);
        note.Place(width - 14 - note.Size.X, (Height - note.Size.Y) / 2);
        title.Set(r.Title, width - TextX - 28 - (r.Note.Length > 0 ? note.Size.X : 0));
        title.Place(TextX, (Height - title.Size.Y) / 2);
    }

    // У пути важнее конец.
    static string Tail(string s) => s.Length <= 32 ? s : "…" + s[^31..];
}

/// <summary>Маленькая кнопка справа от строки ввода.</summary>
sealed class StartButton
{
    public const float Size = 36;
    readonly ShapeVisual mark;
    readonly Vector2 at;

    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();
    public Vector2 Middle => at + new Vector2(Size / 2);

    public StartButton(string glyph, Vector2 at, Theme look, float scale)
    {
        this.at = at;
        Root.Offset = new(at, 0);
        mark = GlassPopup.Mark(new(Size), 12);
        var g = new TextVisual(16, FontWeight.Normal, look.Text, scale, icon: true);
        g.Set(glyph);
        g.Place((Size - g.Size.X) / 2, (Size - g.Size.Y) / 2);
        Root.Children.InsertAtTop(mark);
        Root.Children.InsertAtTop(g.Root);
    }

    ShapeVisual? dot;

    /// <summary>Точка на значке: там что-то новое.</summary>
    public void Dot(bool on, Theme look)
    {
        const float size = 7;
        if (dot == null)
        {
            if (!on) return;
            dot = Island.Fill(new(size), size / 2, Gfx.Compositor.CreateColorBrush(look.Text));
            dot.Offset = new(Size / 2 + 3, Size / 2 - 11, 0);
            Root.Children.InsertAtTop(dot);
        }
        dot.Opacity = on ? 1 : 0;
    }

    public bool Has(Vector2 p) => p.X >= at.X && p.X < at.X + Size && p.Y >= at.Y && p.Y < at.Y + Size;
    public void Light(bool on) => mark.Opacity = on ? 1 : 0;
}
