using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Подглядывание: на экране остаётся одно окно, остальные прячет сама Windows. Функция недокументированная, см. docs/GOTCHAS.md.</summary>
static unsafe class Peek
{
    const int Ordinal = 113; // DwmpActivateLivePreview
    const int Thumbnail = 3; // повод: мышь на миниатюре
    static readonly nint Call = NativeLibrary.TryLoad("dwmapi.dll", out var dll) ? GetProcAddress(dll, Ordinal) : 0;

    [DllImport("kernel32.dll")] static extern nint GetProcAddress(nint module, nint ordinal);

    /// <summary>Какое окно показываем, 0 - никакое.</summary>
    public static nint Window { get; private set; }
    public static event Action? Changed;

    /// <param name="host">Своё окно, которое остаётся поверх.</param>
    public static void Show(nint window, nint host)
    {
        if (Call == 0 || window == Window) return;
        if (Run(1, window, host) < 0) return;
        Window = window;
        Changed?.Invoke();
    }

    public static void Hide()
    {
        if (Window == 0) return;
        Run(0, Window, 0);
        Window = 0;
        Changed?.Invoke();
    }

    /// <summary>Прошлый бар могли убить посреди подглядывания, тогда окна так и спрятаны.</summary>
    public static void Reset()
    {
        if (Call != 0) Run(0, 0, 0);
    }

    static int Run(int on, nint window, nint host) =>
        ((delegate* unmanaged[Stdcall]<int, nint, nint, int, nint, int>)Call)(on, window, host, Thumbnail, 0);
}
