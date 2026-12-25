using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace WindowsBar.Native;

/// <summary>Браузер по умолчанию.</summary>
static class Browser
{
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int AssocQueryStringW(uint flags, int what, string assoc, string? extra, StringBuilder? result, ref uint length);

    static string? Exe
    {
        get
        {
            var length = 1024u;
            var s = new StringBuilder((int)length);
            return AssocQueryStringW(0, 2 /* EXECUTABLE */, "http", "open", s, ref length) == 0 && File.Exists(s.ToString()) ? s.ToString() : null;
        }
    }

    /// <summary>Вкладки по порядку. Одним запуском: если открывать по одной, они приходят вразнобой.</summary>
    public static void Open(IReadOnlyList<string> addresses)
    {
        if (addresses.Count == 0) return;
        if (Exe is not { } exe) { foreach (var a in addresses) Shell.Open(a); return; }
        var start = new ProcessStartInfo(exe) { UseShellExecute = false };
        foreach (var a in addresses) start.ArgumentList.Add(a);
        Process.Start(start)?.Dispose();
    }
}
