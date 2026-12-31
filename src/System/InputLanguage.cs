using System.Globalization;
using System.Runtime.InteropServices;
using WindowsBar.Native;

namespace WindowsBar.Sys;

/// <summary>На каком языке сейчас печатают и как его сменить. Нажатий не видит: спрашивает у Windows раскладку окна, которое впереди.</summary>
static unsafe class InputLanguage
{
    struct ThreadInfo { public int Size, Flags; public nint Active, Focus, Capture, Menu, MoveSize, Caret; public Rect CaretRect; }

    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref ThreadInfo info);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, nint pid);
    [DllImport("user32.dll")] static extern nint GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int count, nint[]? list);
    [DllImport("imm32.dll")] static extern nint ImmGetDefaultIMEWnd(nint h);

    // О смене языка чужому процессу Windows не сообщает, остаётся спрашивать. Один вопрос - доли микросекунды.
    const int AskMs = 150;
    static Timer? timer;
    static nint now;

    /// <summary>Раскладка, которой печатают.</summary>
    public static nint Now => now != 0 ? now : now = Ask();

    /// <summary>Все раскладки пользователя.</summary>
    public static nint[] All
    {
        get
        {
            var list = new nint[GetKeyboardLayoutList(0, null)];
            return list[..Math.Clamp(GetKeyboardLayoutList(list.Length, list), 0, list.Length)];
        }
    }

    /// <summary>Язык один - показывать нечего.</summary>
    public static bool Several => All.Length > 1;

    /// <summary>Две буквы для бара: RU, EN.</summary>
    public static string Short(nint layout) => Of(layout)?.TwoLetterISOLanguageName.ToUpperInvariant() ?? "?";

    /// <summary>Название на самом языке. Страну пишем, только если таких языков несколько: English (US) и English (UK).</summary>
    public static string Name(nint layout)
    {
        if (Of(layout) is not { } c) return "?";
        var name = All.Count(l => Short(l) == Short(layout)) > 1 || c.IsNeutralCulture ? c.NativeName : c.Parent.NativeName;
        return name.Length == 0 ? Short(layout) : char.ToUpper(name[0], c) + name[1..];
    }

    static CultureInfo? Of(nint layout)
    {
        try { return CultureInfo.GetCultureInfo((int)(layout & 0xFFFF)); }
        catch (Exception e) when (e is CultureNotFoundException or ArgumentException) { return null; }
    }

    /// <summary>Следить за языком. changed зовётся из чужого потока и только когда он сменился.</summary>
    public static void Watch(bool on, Action changed)
    {
        timer?.Dispose();
        timer = null;
        if (!on) return;
        timer = new(_ =>
        {
            var next = Ask();
            if (next == 0 || next == now) return;
            now = next;
            changed();
        }, null, 0, AskMs);
    }

    /// <summary>Поле, в котором печатают. Запоминать до того, как откроется меню: оно забирает фокус.</summary>
    public static nint Target
    {
        get
        {
            var front = Win32.GetForegroundWindow();
            var info = new ThreadInfo { Size = sizeof(ThreadInfo) };
            return front != 0 && GetGUIThreadInfo(GetWindowThreadProcessId(front, 0), ref info) && info.Focus != 0 ? info.Focus : front;
        }
    }

    static nint Ask()
    {
        var at = Target;
        if (at == 0) return 0;
        // У старой консоли раскладку знает только её окно ввода.
        if (Win32.ClassOf(at) == "ConsoleWindowClass" && ImmGetDefaultIMEWnd(at) is not 0 and var ime) at = ime;
        return GetKeyboardLayout(GetWindowThreadProcessId(at, 0));
    }

    public static void Switch(nint target, nint layout) => Win32.PostMessageW(target, 0x50 /* INPUTLANGCHANGEREQUEST */, 0, layout);

    public static void Next()
    {
        var all = All;
        if (all.Length > 1) Switch(Target, all[(Array.IndexOf(all, Ask()) + 1) % all.Length]);
    }
}
