using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Windows.Graphics.DirectX;
using Windows.UI.Composition;
using WindowsBar.Native;

namespace WindowsBar.Graphics;

/// <summary>Общие на всё приложение композитор и устройство Direct2D.</summary>
static class Gfx
{
    public static Compositor Compositor { get; private set; } = null!;
    public static IDWriteFactory Write { get; private set; } = null!;
    /// <summary>IDCompositionDevice, 0 - живых картинок окон не будет.</summary>
    public static nint Device { get; private set; }
    static bool? weak;
    /// <summary>Рабочий стол рисует встроенная видеокарта: своей памяти у неё почти нет.</summary>
    public static bool Weak => weak ??= FindWeak();
    static CompositionGraphicsDevice device = null!;
    static ID2D1Device d2d = null!; // держим живым, пока живёт device

    /// <summary>Поднять шрифты в своём потоке, пока главный читает настройки и создаёт композитор.</summary>
    public static void WarmFonts() => fonts = Task.Run(() =>
    {
        Write = DWrite.DWriteCreateFactory<IDWriteFactory>();
        TextVisual.Measure("0", 13);
        TextVisual.Measure("\uE701", 13, icon: true);
    });
    static Task fonts = null!;

    /// <param name="plain">Обычное системное размытие вместо линзы.</param>
    public static void Init(bool plain)
    {
        DispatcherQueueInterop.EnsureOnCurrentThread();
        nint dcomp = 0;
        Compositor = (plain ? null : InteropCompositor.TryCreate(out dcomp)) ?? new Compositor();
        Device = dcomp;

        fonts.Wait();
        // WARP: рисуем только редкие мелкие надписи, а драйвер видеокарты в процессе стоит десятки МБ.
        // Стекло и анимации рисует DWM на видеокарте, на них это не влияет.
        D3D11.D3D11CreateDevice(null, DriverType.Warp, DeviceCreationFlags.BgraSupport,
            [Vortice.Direct3D.FeatureLevel.Level_11_0], out ID3D11Device? d3d).CheckError();
        using var dxgi = d3d!.QueryInterface<IDXGIDevice>();
        using var factory = D2D1.D2D1CreateFactory<ID2D1Factory1>();
        d2d = factory.CreateDevice(dxgi);
        Compositor.Interop<ICompositorInterop>().CreateGraphicsDevice(d2d.NativePointer, out var p);
        device = CompositionGraphicsDevice.FromAbi(p);
        Marshal.Release(p);
        d3d.Dispose();
    }

    static bool FindWeak()
    {
        try
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            if (factory.EnumAdapters1(0, out var adapter).Failure) return false;
            using (adapter) return (ulong)adapter.Description1.DedicatedVideoMemory < 1UL << 30;
        }
        catch (Exception e) { Log.Error(e); return false; }
    }

    /// <summary>Показать накопленные изменения. Обычный Compositor делает это сам.</summary>
    public static void Commit()
    {
        if (Device == 0 || InteropCompositor.Commit(Device) is not (< 0 and var hr)) { failing = 0; return; }
        if (failing == 0) { failing = Environment.TickCount64; Log.Error(new COMException("Windows не принимает картинку бара", hr)); }
    }

    static long failing;
    /// <summary>Картинку не принимают уже секунду: бар работает, но его не видно. Поможет только новый процесс.</summary>
    public static bool Lost => failing != 0 && Environment.TickCount64 - failing > 1000;

    public static CompositionDrawingSurface CreateSurface(int width, int height) =>
        device.CreateDrawingSurface(new(width, height),
            DirectXPixelFormat.B8G8R8A8UIntNormalized, DirectXAlphaMode.Premultiplied);

    public static void Draw(CompositionDrawingSurface surface, float scale, Action<ID2D1DeviceContext> paint)
    {
        var interop = surface.Interop<ICompositionDrawingSurfaceInterop>();
        interop.BeginDraw(0, typeof(ID2D1DeviceContext).GUID, out var ptr, out var offset);
        using (var dc = new ID2D1DeviceContext(ptr))
        {
            dc.Transform = Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(offset.X, offset.Y);
            dc.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
            dc.Clear(new Vortice.Mathematics.Color4(0, 0, 0, 0));
            paint(dc);
        }
        interop.EndDraw();
    }

    /// <summary>Картинка из пикселей BGRA с умноженной альфой.</summary>
    public static CompositionDrawingSurface FromPixels(byte[] pixels, int w, int h)
    {
        var surface = CreateSurface(w, h);
        var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            Draw(surface, 1, dc =>
            {
                var format = new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied);
                using var bitmap = dc.CreateBitmap(new Vortice.Mathematics.SizeI(w, h), pinned.AddrOfPinnedObject(), (uint)(w * 4), new BitmapProperties(format));
                dc.DrawBitmap(bitmap);
            });
        }
        finally { pinned.Free(); }
        return surface;
    }
}
