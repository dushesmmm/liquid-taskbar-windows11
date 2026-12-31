using Vortice.DirectWrite;
using WindowsBar.Graphics;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Язык ввода двумя буквами, слева от времени. Клик включает следующий, правый клик показывает все.</summary>
sealed class LanguageItem : BarItem
{
    readonly TextVisual text;
    nint shown;

    public LanguageItem(Theme theme, float scale)
    {
        text = new(13, FontWeight.SemiBold, theme.Text, scale);
        Face.Children.InsertAtTop(text.Root);
        FitFace(); // ширина постоянная: от смены языка бар не ездит
        Update();
    }

    /// <summary>Показывать ли блок: включён, и языков больше одного.</summary>
    public static bool Wanted => Settings.Current.ShowLanguage && InputLanguage.Several;

    public void Update()
    {
        var now = InputLanguage.Now;
        if (now == shown) return;
        var first = shown == 0;
        shown = now;
        text.Set(InputLanguage.Short(now));
        text.Place((Box.X - text.Size.X) / 2, (Box.Y - text.Size.Y) / 2);
        if (first) return;
        text.Root.StopAnimation("Opacity");
        text.Root.Opacity = 0.2f;
        Motion.Fade(text.Root, 1, 160);
    }

    public override void Click(MouseButton button, BarWindow bar)
    {
        if (button == MouseButton.Left) InputLanguage.Next();
        else if (button == MouseButton.Right) BarMenu.ShowForLanguage(this, bar);
    }
}
