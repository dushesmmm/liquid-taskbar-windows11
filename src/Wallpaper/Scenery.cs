using System.Numerics;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace WindowsBar.Wallpaper;

/// <summary>Живой фон без стекла и часов. Мониторы одного размера с одинаковой картиной берут его готовым, второй раз он не считается.</summary>
sealed class Scenery(WallGpu gpu, int width, int height) : IDisposable
{
    int wide, tall; // бывает мельче экрана: так видеокарте легче
    ID3D11Texture2D? picture;
    ID3D11RenderTargetView? target;
    ID3D11ShaderResourceView? view;
    ID3D11PixelShader? scene, older;
    WallScene? now;
    float part = 1; // насколько новый фон проступил поверх прежнего

    /// <summary>Место в общей картине, см. WallScreen.Part.</summary>
    public Vector4 View { get; private set; }
    /// <summary>Комната на соседнем мониторе: с какой он стороны от главного половина ширины главного и сдвиг его середины. Ноль - это главный.</summary>
    public Vector3 Side { get; set; }
    public bool Mixing => part < 1;
    /// <summary>Фон в полном размере: монитору без стекла его можно рисовать сразу на экран.</summary>
    public bool Full => wide == width && tall == height;
    public ID3D11ShaderResourceView Picture => view!;
    public bool Fits(int w, int h) => w == width && h == height;

    /// <param name="detail">Во сколько раз фон мельче экрана.</param>
    public void Use(WallScene s, float detail, Vector4 place)
    {
        View = place;
        var (w, h) = ((int)(width * detail), (int)(height * detail));
        if (w != wide || h != tall) { (wide, tall) = (w, h); Drop(); }
        if (s == now) return;
        older?.Dispose();
        older = scene;
        part = older == null ? 1 : 0;
        scene = gpu.Shader(s.ToString().ToLowerInvariant());
        now = s;
    }

    public void Step(float dt)
    {
        part = MathF.Min(1, part + dt / 1.4f);
        if (Mixing || older == null) return;
        older.Dispose();
        older = null;
    }

    /// <param name="mips">Нужны стеклу: там, где оно сжимает картинку, без них край мерцает.</param>
    public void Draw(in FrameData frame, bool mips)
    {
        if (picture == null) Create();
        DrawOn(target!, frame with { Size = new(wide, tall) });
        if (!mips) return;
        gpu.Context.OMSetRenderTargets((ID3D11RenderTargetView)null!);
        gpu.Context.GenerateMips(view!);
    }

    public void DrawOn(ID3D11RenderTargetView where, in FrameData frame)
    {
        gpu.Aim(where, frame with { View = View, Side = new(Side, 0) });
        if (older != null) gpu.Fill(older);
        gpu.Fill(scene!, part * part * (3 - 2 * part));
    }

    void Create()
    {
        picture = gpu.Device.CreateTexture2D(new Texture2DDescription
        {
            Width = (uint)wide, Height = (uint)tall, MipLevels = 0, ArraySize = 1, Format = Format.B8G8R8A8_UNorm, SampleDescription = new(1, 0),
            Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource, MiscFlags = ResourceOptionFlags.GenerateMips,
        });
        target = gpu.Device.CreateRenderTargetView(picture, new RenderTargetViewDescription(RenderTargetViewDimension.Texture2D, Format.B8G8R8A8_UNorm, 0));
        view = gpu.Device.CreateShaderResourceView(picture);
    }

    void Drop()
    {
        view?.Dispose(); target?.Dispose(); picture?.Dispose();
        (view, target, picture) = (null, null, null);
    }

    public void Dispose()
    {
        Drop();
        scene?.Dispose();
        older?.Dispose();
    }
}
