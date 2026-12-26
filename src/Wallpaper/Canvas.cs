using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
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

/// <summary>Рисует обои видеокартой в два прохода: фон в картинку, потом стекло гнёт её по точкам.</summary>
sealed class Canvas : IDisposable
{
    readonly int width, height;
    int wide, tall; // фон бывает мельче экрана: так видеокарте легче
    readonly ID3D11Device device;
    readonly ID3D11DeviceContext context;
    readonly IDXGISwapChain1 chain;
    readonly ID3D11Texture2D back;
    readonly ID3D11RenderTargetView backTarget;
    ID3D11Texture2D? picture;
    ID3D11RenderTargetView? pictureTarget;
    ID3D11ShaderResourceView? pictureView;
    readonly ID3D11SamplerState smooth;
    readonly ID3D11Buffer constants;
    readonly ID3D11VertexShader full;
    readonly ID3D11BlendState mix;
    ID3D11PixelShader? scene, older, glass;
    float part = 1; // насколько новый фон проступил поверх прежнего
    WallScene? sceneNow;
    WallGlass? glassNow;

    public CompositionSurfaceBrush Brush { get; }
    public bool Mixing => part < 1;

    public Canvas(int width, int height)
    {
        (this.width, this.height) = (width, height);
        D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport, [FeatureLevel.Level_11_0], out ID3D11Device? d3d).CheckError();
        device = d3d!;
        context = device.ImmediateContext;
        using (var dxgi = device.QueryInterface<IDXGIDevice1>())
        {
            dxgi.MaximumFrameLatency = 1;
            using var adapter = dxgi.GetAdapter();
            using var factory = adapter.GetParent<IDXGIFactory2>();
            chain = factory.CreateSwapChainForComposition(device, new SwapChainDescription1
            {
                Width = (uint)width, Height = (uint)height, Format = Format.B8G8R8A8_UNorm, BufferCount = 2, BufferUsage = Usage.RenderTargetOutput,
                SampleDescription = new(1, 0), SwapEffect = SwapEffect.FlipSequential, Scaling = Scaling.Stretch, AlphaMode = AlphaMode.Ignore,
            });
        }
        back = chain.GetBuffer<ID3D11Texture2D>(0);
        backTarget = device.CreateRenderTargetView(back);
        smooth = device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp));
        constants = device.CreateBuffer(new BufferDescription((uint)Marshal.SizeOf<FrameData>(), BindFlags.ConstantBuffer));
        mix = device.CreateBlendState(new BlendDescription(Blend.BlendFactor, Blend.InverseBlendFactor));
        full = device.CreateVertexShader(Code("full"));

        Gfx.Compositor.Interop<ICompositorInterop>().CreateCompositionSurfaceForSwapChain(chain.NativePointer, out var raw);
        var surface = WinRT.MarshalInterface<ICompositionSurface>.FromAbi(raw);
        Marshal.Release(raw);
        Brush = Gfx.Compositor.CreateSurfaceBrush(surface);
        Brush.Stretch = CompositionStretch.Fill;
    }

    // Мипы нужны стеклу: там, где оно сжимает картинку, без них край мерцает.
    void Fit(float detail)
    {
        var (w, h) = ((int)(width * detail), (int)(height * detail));
        if (w == wide && h == tall) return;
        (wide, tall) = (w, h);
        pictureView?.Dispose(); pictureTarget?.Dispose(); picture?.Dispose();
        picture = device.CreateTexture2D(new Texture2DDescription
        {
            Width = (uint)w, Height = (uint)h, MipLevels = 0, ArraySize = 1, Format = Format.B8G8R8A8_UNorm, SampleDescription = new(1, 0),
            Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource, MiscFlags = ResourceOptionFlags.GenerateMips,
        });
        pictureTarget = device.CreateRenderTargetView(picture, new RenderTargetViewDescription(RenderTargetViewDimension.Texture2D, Format.B8G8R8A8_UNorm, 0));
        pictureView = device.CreateShaderResourceView(picture);
    }

    /// <param name="detail">Во сколько раз фон мельче экрана.</param>
    public void Use(WallScene s, WallGlass g, float detail)
    {
        Fit(detail);
        if (s != sceneNow)
        {
            older?.Dispose();
            older = scene;
            part = older == null ? 1 : 0;
            scene = device.CreatePixelShader(Code(s.ToString().ToLowerInvariant()));
            sceneNow = s;
        }
        if (g == glassNow) return;
        glass?.Dispose();
        glass = device.CreatePixelShader(Code(g.ToString().ToLowerInvariant()));
        glassNow = g;
    }

    /// <summary>false - видеокарта перезапустилась, холст надо создать заново.</summary>
    public bool Draw(in FrameData frame, float dt)
    {
        part = MathF.Min(1, part + dt / 1.4f);
        context.UpdateSubresource(frame with { Size = new(wide, tall) }, constants);
        context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        context.VSSetShader(full);
        context.PSSetConstantBuffer(0, constants);
        context.PSSetSampler(0, smooth);
        context.RSSetViewport(0, 0, wide, tall);

        context.PSSetShaderResource(0, null!); // картинку нельзя сразу и читать, и рисовать
        context.OMSetRenderTargets(pictureTarget!);
        if (Mixing)
        {
            context.PSSetShader(older);
            context.Draw(3, 0);
            var k = part * part * (3 - 2 * part);
            context.OMSetBlendState(mix, new Vortice.Mathematics.Color4(k, k, k, k));
        }
        else if (older != null) { older.Dispose(); older = null; }
        context.PSSetShader(scene);
        context.Draw(3, 0);
        context.OMSetBlendState(null);
        context.UpdateSubresource(frame, constants);
        context.RSSetViewport(0, 0, width, height);
        context.OMSetRenderTargets(backTarget);
        context.PSSetShaderResource(0, pictureView!);
        context.GenerateMips(pictureView!);
        context.PSSetShader(glass);
        context.Draw(3, 0);
        return chain.Present(0, PresentFlags.None).Success;
    }

    static byte[] Code(string name)
    {
        using var s = typeof(Canvas).Assembly.GetManifestResourceStream("shader." + name) ?? throw new FileNotFoundException(name);
        var data = new byte[s.Length];
        s.ReadExactly(data);
        return data;
    }

    public void Dispose()
    {
        Brush.Dispose();
        foreach (var o in new IDisposable?[] { scene, older, glass, mix, full, constants, smooth, pictureView, pictureTarget, picture, backTarget, back, chain, context, device }) o?.Dispose();
    }
}
