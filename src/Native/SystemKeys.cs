using System.Runtime.InteropServices;

namespace WindowsBar.Native;

enum KeyCommand { Next = 1, Back, Left, Right, Up, Down, Choose, Cancel, Look, StopLook }

/// <summary>Alt+Tab, Win+Tab, Win+V, одиночный Win и пробел в списке файлов проводника. Первые четыре Windows держит за собой, поэтому ловим раньше неё. Остальные клавиши пропускаем не глядя, ничего не запоминаем.</summary>
static class SystemKeys
{
    delegate nint HookProc(int code, nint w, nint l);
    [DllImport("user32.dll")] static extern nint SetWindowsHookExW(int kind, HookProc proc, nint module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] static extern nint CallNextHookEx(nint hook, int code, nint w, nint l);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nint extra);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32.dll")] static extern bool PostThreadMessageW(uint thread, uint msg, nint w, nint l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

    const int Tab = 0x09, Esc = 0x1B, V = 0x56, Space = 0x20, LeftWin = 0x5B, RightWin = 0x5C;
    // Ничейная клавиша. Без неё Windows решит, что нажали один Win, и откроет «Пуск».
    // На неё же вешаем горячую клавишу: кто её получил, тому Windows разрешает вывести окно вперёд.
    const byte Nobody = 0xE8;
    const byte NobodyStart = 0x97, NobodyView = 0x98; // такие же ничейные, для «Пуска» и Win+Tab
    public const int ClipboardKey = 11, StartKey = 14, ViewKey = 15;

    static readonly HookProc Proc = OnKey; // держим, иначе сборщик мусора уберёт
    static nint target;
    static uint thread;
    static uint message;
    static bool switchOn, pasteOn, lookOn, startOn, viewOn, spaceDown;
    static bool winHeld, winAlone; // Win держат, и пока ничего больше не нажали
    static volatile bool switching;
    static bool swallowV, swallowTab;
    // Файл в проводнике ищут, набирая имя, а в имени бывает пробел. Помним только время последней буквы.
    const int TypingMs = 1000;
    static long typed = -TypingMs;

    /// <summary>Картинка открыта, Esc её закроет.</summary>
    public static volatile bool Looking;

    /// <summary>Включить или выключить по настройкам.</summary>
    public static void Sync(nint hwnd, uint keyMessage)
    {
        (target, message, switchOn, pasteOn, lookOn) = (hwnd, keyMessage, Settings.Current.AltTab, Settings.Current.WinV, Settings.Current.PicturePeek);
        viewOn = Settings.Current.WinTab;
        UnregisterHotKey(hwnd, ViewKey);
        if (viewOn) RegisterHotKey(hwnd, ViewKey, 8, NobodyView);
        startOn = Program.CanReplace && Settings.Current.WinKey;
        UnregisterHotKey(hwnd, StartKey);
        if (startOn) RegisterHotKey(hwnd, StartKey, 8, NobodyStart);
        foreach (var (id, mods) in new[] { (ClipboardKey, 8u), (12, 1u), (13, 5u) }) // Win, Alt, Alt+Shift
        {
            UnregisterHotKey(hwnd, id);
            if (id == ClipboardKey ? pasteOn : switchOn) RegisterHotKey(hwnd, id, mods, Nobody);
        }
        if (switchOn || pasteOn || lookOn || startOn || viewOn)
        {
            if (thread != 0) return;
            using var started = new ManualResetEventSlim();
            new Thread(() => Listen(started)) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Клавиши" }.Start();
            started.Wait();
        }
        else if (thread != 0)
        {
            PostThreadMessageW(thread, 0x12 /* WM_QUIT */, 0, 0);
            thread = 0;
        }
    }

    /// <summary>Окно выбрали мышью, Alt ещё держат.</summary>
    public static void Release() => switching = false;

    public static bool ShiftHeld => GetAsyncKeyState(0x10) < 0;
    public static bool AltHeld => GetAsyncKeyState(0x12) < 0;

    public static void Paste()
    {
        foreach (var (key, up) in new (byte, uint)[] { (0x11, 0), (V, 0), (V, 2), (0x11, 2) }) keybd_event(key, 0, up, 0);
    }

    // Свой поток: клавиатура всей системы не должна ждать, пока бар рисует.
    static void Listen(ManualResetEventSlim started)
    {
        thread = GetCurrentThreadId();
        var hook = SetWindowsHookExW(13 /* KEYBOARD_LL */, Proc, Win32.GetModuleHandleW(0), 0);
        started.Set();
        while (Win32.GetMessageW(out _, 0, 0, 0) > 0) { }
        UnhookWindowsHookEx(hook);
    }

    static nint OnKey(int code, nint w, nint l) => code >= 0 && Take(Marshal.ReadInt32(l), Marshal.ReadInt32(l + 8)) ? 1 : CallNextHookEx(0, code, w, l);

    static bool Take(int key, int flags)
    {
        var (up, alt) = ((flags & 0x80) != 0, (flags & 0x20) != 0);
        if (key is LeftWin or RightWin) return TakeWin((byte)key, up);
        winAlone = false;
        if (switching)
        {
            if (key is 0x12 or 0xA4 or 0xA5 && up)
            {
                switching = false;
                Send(KeyCommand.Choose);
                return false;
            }
            KeyCommand? command = key switch
            {
                Tab => GetAsyncKeyState(0x10) < 0 ? KeyCommand.Back : KeyCommand.Next,
                0x25 => KeyCommand.Left, 0x26 => KeyCommand.Up, 0x27 => KeyCommand.Right, 0x28 => KeyCommand.Down,
                0x0D => KeyCommand.Choose, Esc => KeyCommand.Cancel, _ => null,
            };
            if (command is not { } c) return false;
            if (up) return true;
            if (c is KeyCommand.Choose or KeyCommand.Cancel) switching = false;
            Send(c);
            return true;
        }
        if (switchOn && key == Tab && alt && !up && GetAsyncKeyState(0x11) >= 0)
        {
            switching = true;
            Tap();
            Send(GetAsyncKeyState(0x10) < 0 ? KeyCommand.Back : KeyCommand.Next);
            return true;
        }
        if (key == Tab && (swallowTab || viewOn && !up && !alt && WinHeld && GetAsyncKeyState(0x10) >= 0 && GetAsyncKeyState(0x11) >= 0))
        {
            if (!up && !swallowTab) Tap(NobodyView);
            swallowTab = !up;
            return true;
        }
        if (key == Space && lookOn)
        {
            if (up || spaceDown) { var ours = spaceDown; spaceDown &= !up; return ours; }
            if (alt || AnyModifier() || Environment.TickCount64 - typed < TypingMs || !ExplorerFiles.HasKeys()) return false;
            Send(KeyCommand.Look);
            return spaceDown = true; // проводнику не отдаём: он выбрал бы первый файл
        }
        if (!up && key is >= 0x30 and <= 0x5A or >= 0xBA and <= 0xE2) typed = Environment.TickCount64;
        if (key == Esc && Looking && !up) Send(KeyCommand.StopLook);
        if (key != V) return false;
        if (up) { var ours = swallowV; swallowV = false; return ours; }
        if (!pasteOn || alt || !WinHeld || GetAsyncKeyState(0x10) < 0 || GetAsyncKeyState(0x11) < 0) return false;
        if (!swallowV) Tap(); // повторы от удержания не считаем
        return swallowV = true;
    }

    // Win пропускаем как есть, чтобы работали Win+E, Win+стрелки и остальные. Отпустили, ничего больше не нажав, -
    // вставляем перед отпусканием ничейную клавишу: Windows свой «Пуск» уже не откроет, а мы получим горячую клавишу.
    static bool TakeWin(byte key, bool up)
    {
        if (!up)
        {
            if (!winHeld) winAlone = GetAsyncKeyState(0x10) >= 0 && GetAsyncKeyState(0x11) >= 0 && GetAsyncKeyState(0x12) >= 0;
            winHeld = true;
            return false;
        }
        var alone = winAlone;
        winHeld = winAlone = false;
        if (!startOn || !alone || switching) return false;
        Tap(NobodyStart);
        keybd_event(key, 0, 3 /* EXTENDED | UP */, 0);
        return true;
    }

    static bool WinHeld => GetAsyncKeyState(LeftWin) < 0 || GetAsyncKeyState(RightWin) < 0;
    static bool AnyModifier() => GetAsyncKeyState(0x10) < 0 || GetAsyncKeyState(0x11) < 0 || WinHeld;

    static void Tap(byte key = Nobody)
    {
        keybd_event(key, 0, 0, 0);
        keybd_event(key, 0, 2, 0);
    }

    static void Send(KeyCommand c) => Win32.PostMessageW(target, message, (nint)c, 0);
}
