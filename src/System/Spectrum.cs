using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Громкость звука по частотам, от низких к высоким. Берёт то, что идёт в колонки, считает в памяти и сразу забывает.</summary>
sealed unsafe class Spectrum(int bands) : IDisposable
{
    const int Size = 2048, CheckMs = 2000;
    const float Low = 45, High = 13000;

    readonly float[] ring = new float[Size], re = new float[Size], im = new float[Size];
    readonly float[] levels = new float[bands];
    int at, rate;
    long nextCheck;
    float loudest = 0.02f;
    string device = "";
    IAudioClient? client;
    IAudioCaptureClient? capture;
    int channels;

    /// <summary>0..1 на каждую полосу.</summary>
    public ReadOnlySpan<float> Levels => levels;

    public void Step()
    {
        if (Demo.On) { Pretend(); return; }
        if (Environment.TickCount64 >= nextCheck)
        {
            nextCheck = Environment.TickCount64 + CheckMs;
            Reopen();
        }
        if (capture == null) { Fall(); return; }
        Read();
        Count();
    }

    // Наушники воткнули - слушаем уже их.
    void Reopen()
    {
        var all = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDevice? now = null;
        try
        {
            if (all.GetDefaultAudioEndpoint(0, 1, out now) < 0 || now == null) { Close(); return; }
            now.GetId(out var id);
            if (capture != null && id == device) return;
            Close();
            if (Open(now)) device = id;
            else Close();
        }
        finally
        {
            if (now != null) Marshal.ReleaseComObject(now);
            Marshal.ReleaseComObject(all);
        }
    }

    bool Open(IMMDevice from)
    {
        if (from.Activate(typeof(IAudioClient).GUID, 23, 0, out var o) < 0) return false;
        client = (IAudioClient)o;
        if (client.GetMixFormat(out var format) < 0) return false;
        try
        {
            channels = *(ushort*)(format + 2);
            rate = *(int*)(format + 4);
            if (*(ushort*)(format + 14) != 32) return false; // общий звук Windows всегда смешивает во float
            if (client.Initialize(0, 0x20000 /* LOOPBACK */, 2_000_000, 0, format, 0) < 0) return false;
        }
        finally { Marshal.FreeCoTaskMem(format); }
        if (client.GetService(typeof(IAudioCaptureClient).GUID, out var s) < 0) return false;
        capture = (IAudioCaptureClient)s;
        return client.Start() >= 0;
    }

    void Read()
    {
        while (true)
        {
            var hr = capture!.GetNextPacketSize(out var waiting);
            if (hr < 0) { Close(); return; } // устройство отключили
            if (waiting == 0) return;
            if (capture.GetBuffer(out var data, out var frames, out var flags, 0, 0) < 0) return;
            var p = (float*)data;
            for (var i = 0; i < frames; i++, p += channels)
            {
                var sum = 0f;
                if ((flags & 2 /* SILENT */) == 0) for (var c = 0; c < channels; c++) sum += p[c];
                ring[at] = sum / channels;
                at = (at + 1) % Size;
            }
            capture.ReleaseBuffer(frames);
        }
    }

    void Count()
    {
        for (var i = 0; i < Size; i++)
        {
            re[i] = ring[(at + i) % Size] * (0.5f - 0.5f * MathF.Cos(2 * MathF.PI * i / Size));
            im[i] = 0;
        }
        Fourier();
        var peak = 0f;
        Span<float> now = stackalloc float[levels.Length];
        for (var b = 0; b < now.Length; b++)
        {
            int from = Bin(b), to = Math.Max(from + 1, Bin(b + 1));
            var top = 0f;
            for (var i = from; i < to; i++) top = MathF.Max(top, MathF.Sqrt(re[i] * re[i] + im[i] * im[i]) / (Size / 4));
            now[b] = top * MathF.Pow(1 + 7f * b / now.Length, 0.9f); // верха тише низов, поднимаем
            peak = MathF.Max(peak, now[b]);
        }
        // Тихая и громкая музыка должны прыгать одинаково: меряем от недавнего максимума.
        loudest = MathF.Max(0.004f, MathF.Max(peak, loudest * 0.996f));
        for (var b = 0; b < now.Length; b++) Follow(b, MathF.Pow(now[b] / loudest, 0.6f));
    }

    int Bin(int band) => Math.Clamp((int)(Low * MathF.Pow(High / Low, (float)band / levels.Length) * Size / rate), 1, Size / 2 - 1);

    // Вверх сразу, вниз плавно.
    void Follow(int b, float to) => levels[b] = to > levels[b] ? levels[b] + (to - levels[b]) * 0.7f : MathF.Max(to, levels[b] * 0.84f - 0.004f);

    /// <summary>Музыка встала: полосы плавно опускаются.</summary>
    public void Fall()
    {
        for (var b = 0; b < levels.Length; b++) Follow(b, 0);
    }

    void Pretend()
    {
        var t = Environment.TickCount64 / 1000f;
        for (var b = 0; b < levels.Length; b++)
        {
            var x = (float)b / levels.Length;
            var wave = 0.5f + 0.5f * MathF.Sin(b * 1.7f + t * (3 + b % 5));
            Follow(b, Demo.Level * (1 - 0.55f * x) * (0.45f + 0.55f * wave));
        }
    }

    void Fourier()
    {
        for (int i = 1, j = 0; i < Size; i++)
        {
            var bit = Size >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (re[i], re[j]) = (re[j], re[i]);
        }
        for (var len = 2; len <= Size; len <<= 1)
        {
            var (s, c) = MathF.SinCos(-2 * MathF.PI / len);
            for (var i = 0; i < Size; i += len)
            {
                float wr = 1, wi = 0;
                for (var k = i; k < i + len / 2; k++)
                {
                    var m = k + len / 2;
                    var (x, y) = (re[m] * wr - im[m] * wi, re[m] * wi + im[m] * wr);
                    (re[m], im[m], re[k], im[k]) = (re[k] - x, im[k] - y, re[k] + x, im[k] + y);
                    (wr, wi) = (wr * c - wi * s, wr * s + wi * c);
                }
            }
        }
    }

    /// <summary>Перестать слушать. Следующий Step откроет заново.</summary>
    public void Close()
    {
        client?.Stop();
        if (capture != null) Marshal.ReleaseComObject(capture);
        if (client != null) Marshal.ReleaseComObject(client);
        (capture, client, device) = (null, null, "");
    }

    public void Dispose() => Close();

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int share, int flags, long duration, long period, nint format, nint session);
        [PreserveSig] int GetBufferSize(out int frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out int frames);
        [PreserveSig] int IsFormatSupported(int share, nint format, out nint closest);
        [PreserveSig] int GetMixFormat(out nint format);
        [PreserveSig] int GetDevicePeriod(out long usual, out long least);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(nint e);
        [PreserveSig] int GetService(in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out nint data, out int frames, out int flags, nint position, nint time);
        [PreserveSig] int ReleaseBuffer(int frames);
        [PreserveSig] int GetNextPacketSize(out int frames);
    }
}
