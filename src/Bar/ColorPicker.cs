using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Пипетка: невидимое окно на все мониторы ловит клик, рядом с курсором плашка с цветом. Клик копирует, Esc отменяет.</summary>
sealed class ColorPicker : Window
{
    [DllImport("user32.dll")] static extern nint GetDC(nint h);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint h, nint dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(nint dc, int x, int y);
    [DllImport("user32.dll")] static extern nint SetCursor(nint cursor);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);

    static ColorPicker? current;
    readonly Label label;
    readonly Rect area;
    string hex = "";
    bool closed;

    public static void Start(float scale)
    {
        current?.Dispose();
        current = new(scale);
    }

    ColorPicker(float scale) : base(ExNoRedirect | ExTopmost | ExToolWindow, "Бар: пипетка")
    {
        int x = GetSystemMetrics(76), y = GetSystemMetrics(77);
        area = new() { Left = x, Top = y, Right = x + GetSystemMetrics(78), Bottom = y + GetSystemMetrics(79) };
        Place(area);
        Show();
        label = new(scale);
        Follow();
        Win32.SetForegroundWindow(Hwnd); // чтобы слышать Esc
    }

    void Follow()
    {
        Win32.GetCursorPos(out var p);
        var dc = GetDC(0);
        var c = GetPixel(dc, p.X, p.Y); // 0x00BBGGRR
        ReleaseDC(0, dc);
        if (c == uint.MaxValue) return;
        var color = Windows.UI.Color.FromArgb(255, (byte)c, (byte)(c >> 8), (byte)(c >> 16));
        hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        label.Set(color, hex);
        label.MoveTo(p.X, p.Y, area);
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x20: SetCursor(Win32.LoadCursorW(0, 32515 /* CROSS */)); return 1; // WM_SETCURSOR
            case 0x200: Follow(); return 0;
            case 0x202:
                Follow();
                Clipboard.Write(Hwnd, hex);
                label.Finish(T("Скопировано"));
                Dispose();
                return 0;
            case 0x205:
            case 0x100 when w == 0x1B:
            case 0x06 when (w & 0xFFFF) == 0: // переключились в другое окно
                if (!closed) label.Dispose();
                Dispose();
                return 0;
        }
        return null;
    }

    public override void Dispose()
    {
        if (closed) return;
        closed = true;
        if (current == this) current = null;
        base.Dispose();
    }

    sealed class Label : GlassWindow
    {
        const float Wide = 142, Tall = 44, Dot = 24, Away = 22;
        readonly CompositionColorBrush dot = Gfx.Compositor.CreateColorBrush();
        readonly TextVisual text;

        public Label(float scale) : base(ExNoActivate | ExLayered | ExTransparent, "Бар: цвет", default, scale, lens: false)
        {
            var look = Theme.Current;
            var panel = new Island(Tall, look.Panel, look, scale, null);
            panel.SetRect(new(Metrics.ShadowRoom), new(Wide, Tall));
            var circle = Island.Fill(new(Dot), Dot / 2, dot);
            circle.Offset = new((Tall - Dot) / 2 + 2, (Tall - Dot) / 2, 0);
            text = new(14, FontWeight.SemiBold, look.Text, scale);
            foreach (var v in new Visual[] { circle, text.Root }) panel.Content.Children.InsertAtTop(v);
            Group.Children.InsertAtTop(panel.Shadow);
            Group.Children.InsertAtTop(panel.Root);
            Show();
        }

        public void Set(Windows.UI.Color color, string s)
        {
            dot.Color = color;
            text.Set(s);
            text.Place(Tall, (Tall - text.Size.Y) / 2);
        }

        /// <summary>Справа снизу от курсора, у края экрана - с другой стороны.</summary>
        public void MoveTo(int x, int y, Rect area)
        {
            int room = (int)(Metrics.ShadowRoom * Scale), w = (int)(Wide * Scale), h = (int)(Tall * Scale), away = (int)(Away * Scale);
            var left = x + away + w > area.Right ? x - away - w : x + away;
            var top = y + away + h > area.Bottom ? y - away - h : y + away;
            Place(new() { Left = left - room, Top = top - room, Right = left + w + room, Bottom = top + h + room });
        }

        public void Finish(string s)
        {
            Set(dot.Color, s);
            Win32.SetTimer(Hwnd, 1, 900, 0);
        }

        protected override nint? OnMessage(uint msg, nint w, nint l)
        {
            if (msg != 0x113) return null;
            Dispose();
            return 0;
        }
    }
}
