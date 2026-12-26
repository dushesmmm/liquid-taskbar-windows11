using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

enum CalcTone { Digit, Sign, Equals }

/// <summary>Круглая клавиша калькулятора. От нажатия проседает и вспыхивает.</summary>
sealed class CalcKey
{
    public const float Size = 58;

    readonly Vector2 at;
    readonly ShapeVisual light;
    readonly ContainerVisual flash = Gfx.Compositor.CreateContainerVisual();

    public char Code { get; }
    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();

    /// <param name="face">Буквы или значок из шрифта значков.</param>
    public CalcKey(char code, string face, bool icon, CalcTone tone, Vector2 at, Theme look, float scale)
    {
        (Code, this.at) = (code, at);
        Root.Size = new(Size);
        Root.Offset = new(at, 0);
        Root.CenterPoint = new(Size / 2, Size / 2, 0);
        var body = Circle(tone == CalcTone.Equals ? look.Text : look.Hover);
        body.Opacity = tone switch { CalcTone.Digit => 0.6f, CalcTone.Sign => 1, _ => 0.9f };
        Root.Children.InsertAtTop(body);
        if (tone == CalcTone.Sign) Root.Children.InsertAtTop(Dim(Circle(look.Hover), 0.45f)); // знаки чуть светлее цифр
        light = Dim(Circle(tone == CalcTone.Equals ? look.Ink : look.Hover), 0);
        flash.Children.InsertAtTop(Circle(tone == CalcTone.Equals ? look.Ink : look.Text));
        flash.Opacity = 0;
        var text = new TextVisual(icon ? 19 : 23, FontWeight.Normal, tone == CalcTone.Equals ? look.Ink : look.Text, scale, icon);
        text.Set(face, 100);
        var middle = text.Middle;
        text.Place(Size / 2 - middle.X, Size / 2 - (char.IsAsciiDigit(face[0]) || code == '.' ? text.Baseline - 8.2f : middle.Y)); // цифры и запятая стоят на одной линии
        foreach (var v in new Visual[] { light, flash, text.Root }) Root.Children.InsertAtTop(v);

        static ShapeVisual Circle(Windows.UI.Color color) => Island.Fill(new(Size), Size / 2, Gfx.Compositor.CreateColorBrush(color));
        static ShapeVisual Dim(ShapeVisual v, float opacity) { v.Opacity = opacity; return v; }
    }

    public bool Has(Vector2 p) => Vector2.Distance(p, at + new Vector2(Size / 2)) <= Size / 2 + 3;
    public void Light(bool on) => light.Opacity = on ? 0.5f : 0;

    public void Press()
    {
        if (!Motion.Enabled) return;
        Root.StopAnimation("Scale");
        Root.Scale = new(0.88f, 0.88f, 1);
        Motion.Scale(Root, 1f);
        flash.StopAnimation("Opacity");
        flash.Opacity = 0.35f;
        Motion.Fade(flash, 0, 260);
    }
}
