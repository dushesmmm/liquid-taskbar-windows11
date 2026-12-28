using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Wallpaper;

/// <summary>Всё, что меняется от кадра к кадру. Раскладка та же, что в common.hlsl.</summary>
[StructLayout(LayoutKind.Sequential, Size = 240)]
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
    /// <summary>Комнаты, см. Room.Fill.</summary>
    public Vector4 Deck, Show, Discs, Pile, Side;
}

/// <summary>Экран одного монитора: берёт фон, стекло плашки гнёт его по точкам.</summary>
sealed class Canvas : IDisposable
{
    readonly WallGpu gpu;
    readonly Vector2 size;
    readonly CompositionGraphicsDevice device;
    readonly CompositionDrawingSurface surface;
    readonly ICompositionDrawingSurfaceInterop screen;
    readonly ID3D11Texture2D back;
    readonly ID3D11RenderTargetView backTarget;
    ID3D11PixelShader? glass;
    WallGlass? glassNow;

    public CompositionSurfaceBrush Brush { get; }
    public bool HasGlass => glassNow != WallGlass.None;

    public Canvas(WallGpu gpu, int width, int height)
    {
        (this.gpu, size) = (gpu, new(width, height));
        // Без цепочки кадров и её Present: по нему NVIDIA App принимала обои за игру и показывала «Нажмите Alt+Z».
        Gfx.Compositor.Interop<ICompositorInterop>().CreateGraphicsDevice(gpu.Device.NativePointer, out var raw);
        device = WinRT.MarshalInterface<CompositionGraphicsDevice>.FromAbi(raw);
        Marshal.Release(raw);
        surface = device.CreateDrawingSurface(new(width, height), Windows.Graphics.DirectX.DirectXPixelFormat.B8G8R8A8UIntNormalized, Windows.Graphics.DirectX.DirectXAlphaMode.Ignore);
        screen = surface.Interop<ICompositionDrawingSurfaceInterop>();
        back = gpu.Device.CreateTexture2D(new Texture2DDescription
        {
            Width = (uint)width, Height = (uint)height, MipLevels = 1, ArraySize = 1, Format = Format.B8G8R8A8_UNorm, SampleDescription = new(1, 0),
            Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
        });
        backTarget = gpu.Device.CreateRenderTargetView(back);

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

    /// <summary>Поверх готового кадра: строки песни.</summary>
    public void Over(LyricSheet sheet) => sheet.Draw(gpu, back, backTarget, size);

    /// <summary>Нарисованное - на экран.</summary>
    /// <returns>false - видеокарта перезапустилась, всё надо создать заново.</returns>
    public bool Present()
    {
        try
        {
            screen.BeginDraw(0, typeof(ID3D11Texture2D).GUID, out var raw, out var at);
            using (var place = new ID3D11Texture2D(raw)) gpu.Context.CopySubresourceRegion(place, 0, (uint)at.X, (uint)at.Y, 0, back, 0);
            screen.EndDraw();
            return true;
        }
        catch (COMException) { return false; }
    }

    public void Dispose()
    {
        Brush.Dispose();
        foreach (var o in new IDisposable?[] { glass, backTarget, back, surface, device }) o?.Dispose();
    }
}
