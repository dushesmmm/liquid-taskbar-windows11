using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Wallpaper;

/// <summary>Всё, что меняется от кадра к кадру. Раскладка та же, что в common.hlsl.</summary>
[StructLayout(LayoutKind.Sequential, Size = 160)]
struct FrameData
{
    public Vector2 Size;
    public float Time, Bass;
    public float Mid, High, Seed, Unit;
    /// <summary>Середина плашки в пикселях и её половины в точках.</summary>
    public Vector4 Plate;
    public float Round;
    readonly Vector3 pad;
    public Vector4 Colour0, Colour1, Colour2, Colour3, Colour4;
    /// <summary>Место монитора в общей картине, см. WallScreen.Part.</summary>
    public Vector4 View;
}

/// <summary>Экран одного монитора: берёт фон, стекло плашки гнёт его по точкам.</summary>
sealed class Canvas : IDisposable
{
    readonly WallGpu gpu;
    readonly Vector2 size;
    readonly IDXGISwapChain1 chain;
    readonly ID3D11Texture2D back;
    readonly ID3D11RenderTargetView backTarget;
    ID3D11PixelShader? glass;
    WallGlass? glassNow;

    public CompositionSurfaceBrush Brush { get; }
    public bool HasGlass => glassNow != WallGlass.None;

    public Canvas(WallGpu gpu, int width, int height)
    {
        (this.gpu, size) = (gpu, new(width, height));
        using (var dxgi = gpu.Device.QueryInterface<IDXGIDevice1>())
        {
            dxgi.MaximumFrameLatency = 1;
            using var adapter = dxgi.GetAdapter();
            using var factory = adapter.GetParent<IDXGIFactory2>();
            chain = factory.CreateSwapChainForComposition(gpu.Device, new SwapChainDescription1
            {
                Width = (uint)width, Height = (uint)height, Format = Format.B8G8R8A8_UNorm, BufferCount = 2, BufferUsage = Usage.RenderTargetOutput,
                SampleDescription = new(1, 0), SwapEffect = SwapEffect.FlipSequential, Scaling = Scaling.Stretch, AlphaMode = AlphaMode.Ignore,
            });
        }
        back = chain.GetBuffer<ID3D11Texture2D>(0);
        backTarget = gpu.Device.CreateRenderTargetView(back);

        Gfx.Compositor.Interop<ICompositorInterop>().CreateCompositionSurfaceForSwapChain(chain.NativePointer, out var raw);
        var surface = WinRT.MarshalInterface<ICompositionSurface>.FromAbi(raw);
        Marshal.Release(raw);
        Brush = Gfx.Compositor.CreateSurfaceBrush(surface);
        Brush.Stretch = CompositionStretch.Fill;
    }

    public void Use(WallGlass g)
    {
        if (g == glassNow) return;
        glass?.Dispose();
        glass = gpu.Shader(g.ToString().ToLowerInvariant());
        glassNow = g;
    }

    /// <summary>Фон уже нарисован: кладём его на экран через стекло.</summary>
    public void Draw(in FrameData frame, Scenery scenery)
    {
        gpu.Aim(backTarget, frame with { Size = size });
        gpu.Context.PSSetShaderResource(0, scenery.Picture);
        gpu.Fill(glass!);
    }

    /// <summary>Стекла нет, и фон больше никому не нужен: рисуем его прямо на экран.</summary>
    public void DrawBare(in FrameData frame, Scenery scenery)
    {
        scenery.DrawOn(backTarget, frame with { Size = size });
    }

    /// <summary>Нарисованное - на экран.</summary>
    /// <returns>false - видеокарта перезапустилась, всё надо создать заново.</returns>
    public bool Present() => chain.Present(0, PresentFlags.None).Success;

    public void Dispose()
    {
        Brush.Dispose();
        foreach (var o in new IDisposable?[] { glass, backTarget, back, chain }) o?.Dispose();
    }
}
