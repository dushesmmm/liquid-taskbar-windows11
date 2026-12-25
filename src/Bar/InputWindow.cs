using System.Numerics;
using System.Runtime.InteropServices;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Невидимое окно по форме островков. Клики между ними и по тени уходят программам снизу.</summary>
sealed class InputWindow(PointerState pointer) : Window(ExNoRedirect | ExTopmost | ExToolWindow | ExNoActivate, "Бар: мышь")
{
    bool tracking;
    int held;

    public void SetShape(IEnumerable<(float X, float Y, float W, float H)> islands, float radius)
    {
        var all = Win32.CreateRectRgn(0, 0, 0, 0);
        foreach (var (x, y, w, h) in islands)
        {
            var one = Win32.CreateRoundRectRgn((int)x, (int)y, (int)(x + w) + 1, (int)(y + h) + 1, (int)(2 * radius), (int)(2 * radius));
            Win32.CombineRgn(all, all, one, 2 /* RGN_OR */);
            Win32.DeleteObject(one);
        }
        Win32.SetWindowRgn(Hwnd, all, false); // регион теперь принадлежит системе
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        var at = new Vector2((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF));
        switch (msg)
        {
            case 0x21: return 3; // WM_MOUSEACTIVATE -> MA_NOACTIVATE
            case 0x200: // WM_MOUSEMOVE
                if (!tracking && !Sys.Demo.On) tracking = Win32.TrackLeave(Hwnd);
                pointer.Move(at);
                return 0;
            case 0x2A3: // WM_MOUSELEAVE
                tracking = false;
                pointer.Leave();
                return 0;
            case 0x201: return Down(at, MouseButton.Left);
            case 0x204: return Down(at, MouseButton.Right);
            case 0x207: return Down(at, MouseButton.Middle);
            case 0x202: return Up(at, MouseButton.Left);
            case 0x205: return Up(at, MouseButton.Right);
            case 0x208: return Up(at, MouseButton.Middle);
            case 0x215: // WM_CAPTURECHANGED
                if (held > 0) { held = 0; pointer.Cancel(); }
                return 0;
            case 0x20A: // WM_MOUSEWHEEL, координаты экранные
                Win32.GetWindowRect(Hwnd, out var r);
                pointer.Wheel(at - new Vector2(r.Left, r.Top), (short)(w >> 16));
                return 0;
        }
        return null;
    }

    nint Down(Vector2 at, MouseButton b)
    {
        if (held++ == 0) Win32.SetCapture(Hwnd);
        pointer.Press(at, b);
        return 0;
    }

    nint Up(Vector2 at, MouseButton b)
    {
        held = Math.Max(0, held - 1);
        if (held == 0) Win32.ReleaseCapture();
        pointer.Release(at, b);
        return 0;
    }
}
