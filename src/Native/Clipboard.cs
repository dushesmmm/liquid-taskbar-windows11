using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Текст в буфере обмена.</summary>
static class Clipboard
{
    const uint UnicodeText = 13;

    [DllImport("user32.dll")] static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern nint GetClipboardData(uint format);
    [DllImport("user32.dll")] static extern nint SetClipboardData(uint format, nint data);
    [DllImport("kernel32.dll")] static extern nint GlobalLock(nint data);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(nint data);

    public static string? Read(nint owner)
    {
        if (!OpenClipboard(owner)) return null;
        try
        {
            var data = GetClipboardData(UnicodeText);
            var p = data == 0 ? 0 : GlobalLock(data);
            if (p == 0) return null;
            var text = Marshal.PtrToStringUni(p);
            GlobalUnlock(data);
            return text;
        }
        finally { CloseClipboard(); }
    }

    public static void Write(nint owner, string text)
    {
        if (!OpenClipboard(owner)) return;
        try
        {
            EmptyClipboard();
            var data = Marshal.StringToHGlobalUni(text);
            if (SetClipboardData(UnicodeText, data) == 0) Marshal.FreeHGlobal(data); // иначе память уже у системы
        }
        finally { CloseClipboard(); }
    }
}
