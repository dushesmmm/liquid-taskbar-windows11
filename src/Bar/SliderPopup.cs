using System.Numerics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Панель с ползунками: схватил, потянул, отпустил.</summary>
abstract class SliderPopup(Vector2 size, Anchor at, string title) : GlassPopup(size, at, title)
{
    protected List<Slider> Sliders { get; } = [];
    protected Slider? Held { get; private set; }

    protected virtual void Grabbed(Slider s) { }
    protected virtual void Released() { }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x201 when Sliders.Find(s => s.Has(PointOf(l))) is { } s:
                Held = s;
                Win32.SetCapture(Hwnd);
                Grabbed(s);
                s.SetAt(PointOf(l).X);
                return 0;
            case 0x200 when Held != null:
                Held.SetAt(PointOf(l).X);
                return 0;
            case 0x202 when Held != null:
                Held = null;
                Win32.ReleaseCapture();
                Released();
                return 0;
            case 0x215: // мышь отобрали
                Held = null;
                return 0;
        }
        return base.OnMessage(msg, w, l);
    }
}
