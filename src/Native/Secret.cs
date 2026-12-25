using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Шифрование Windows (DPAPI): прочитать может только эта же учётная запись на этом компьютере.</summary>
static unsafe class Secret
{
    [StructLayout(LayoutKind.Sequential)] struct Blob { public int Size; public byte* Data; }
    [DllImport("crypt32.dll")] static extern int CryptProtectData(Blob* source, char* name, Blob* salt, void* reserved, void* prompt, int flags, Blob* result);
    [DllImport("crypt32.dll")] static extern int CryptUnprotectData(Blob* source, char** name, Blob* salt, void* reserved, void* prompt, int flags, Blob* result);
    [DllImport("kernel32.dll")] static extern nint LocalFree(void* p);

    const int NoWindows = 1; // UI_FORBIDDEN

    public static byte[]? Lock(byte[] data) => Run(data, true);
    /// <summary>null - файл чужой или испорчен.</summary>
    public static byte[]? Unlock(byte[] data) => Run(data, false);

    static byte[]? Run(byte[] data, bool hide)
    {
        fixed (byte* p = data)
        {
            Blob source = new() { Size = data.Length, Data = p }, result = default;
            var ok = hide ? CryptProtectData(&source, null, null, null, null, NoWindows, &result) : CryptUnprotectData(&source, null, null, null, null, NoWindows, &result);
            if (ok == 0) return null;
            try { return new ReadOnlySpan<byte>(result.Data, result.Size).ToArray(); }
            finally { LocalFree(result.Data); }
        }
    }
}
