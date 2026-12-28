using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;

namespace WindowsBar.Wallpaper;

/// <summary>Одно подключение к видеокарте на все мониторы и то, что у них общее: собранные шейдеры, буфер констант, выборка.</summary>
sealed class WallGpu : IDisposable
{
    public readonly ID3D11Device Device;
    public readonly ID3D11DeviceContext Context;
    readonly ID3D11SamplerState smooth;
    readonly ID3D11Buffer constants;
    readonly ID3D11VertexShader full;
    readonly ID3D11BlendState mix;
    /// <summary>Поверх кадра, альфа уже умножена.</summary>
    public readonly ID3D11BlendState Over;

    public WallGpu()
    {
        D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport, [FeatureLevel.Level_11_0], out ID3D11Device? d3d).CheckError();
        Device = d3d!;
        using (var dxgi = Device.QueryInterface<Vortice.DXGI.IDXGIDevice>()) dxgi.SetGPUThreadPriority(-7); // сначала экран и чужие окна, потом обои
        Context = Device.ImmediateContext;
        smooth = Device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp));
        constants = Device.CreateBuffer(new BufferDescription((uint)Marshal.SizeOf<FrameData>(), BindFlags.ConstantBuffer));
        mix = Device.CreateBlendState(new BlendDescription(Blend.BlendFactor, Blend.InverseBlendFactor));
        Over = Device.CreateBlendState(new BlendDescription(Blend.One, Blend.InverseSourceAlpha));
        full = Device.CreateVertexShader(Code("full"));
        Context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        Context.VSSetShader(full);
        Context.PSSetConstantBuffer(0, constants);
        Context.PSSetSampler(0, smooth);
    }

    public ID3D11PixelShader Shader(string name) => Device.CreatePixelShader(Code(name));

    /// <summary>Куда рисуем и с какими числами. frame.Size - размер этого места.</summary>
    public void Aim(ID3D11RenderTargetView target, in FrameData frame)
    {
        Context.PSSetShaderResource(0, null!); // картинку нельзя сразу и читать, и рисовать
        Context.OMSetRenderTargets(target);
        Context.RSSetViewport(0, 0, frame.Size.X, frame.Size.Y);
        Context.UpdateSubresource(frame, constants);
    }

    /// <param name="part">Меньше 1 - поверх того, что уже нарисовано.</param>
    public void Fill(ID3D11PixelShader shader, float part = 1)
    {
        if (part < 1) Context.OMSetBlendState(mix, new Vortice.Mathematics.Color4(part, part, part, part));
        Context.PSSetShader(shader);
        Context.Draw(3, 0);
        if (part < 1) Context.OMSetBlendState(null);
    }

    static byte[] Code(string name)
    {
        using var s = typeof(WallGpu).Assembly.GetManifestResourceStream("shader." + name) ?? throw new FileNotFoundException(name);
        var data = new byte[s.Length];
        s.ReadExactly(data);
        return data;
    }

    public void Dispose()
    {
        foreach (var o in new IDisposable[] { mix, Over, full, constants, smooth, Context, Device }) o.Dispose();
    }
}
