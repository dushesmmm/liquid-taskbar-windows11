using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace WindowsBar.Wallpaper;

/// <summary>Строки песни на одном мониторе: где какая стоит, решает LyricSheet.Layouts. Стекло и заливку рисует lyric.hlsl.</summary>
sealed partial class LyricSheet(float unit) : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct LineData { public Vector4 Box, How, Ink, Grid, Look; }

    readonly Dictionary<int, LyricPicture> pictures = [];
    ID3D11Buffer? constants;
    ID3D11PixelShader? shader;
    ID3D11Texture2D? copy;
    ID3D11ShaderResourceView? copied;
    LyricClock? clock;
    LyricPlace place;
    LyricLook look;
    Vector3 ink;
    int version = -1;
    LyricClock? drawn;
    bool shown;

    public void Set(LyricClock clock, LyricPlace place, LyricLook look, Vector3 ink, bool shown)
    {
        if (drawn != clock || version != clock.Version || place.Size != this.place.Size || place.Width != this.place.Width || place.Left != this.place.Left || place.Tall != this.place.Tall || (look.Fill == LyricFill.Word) != (this.look.Fill == LyricFill.Word)) Forget();
        drawn = clock;
        (this.clock, this.place, this.look, this.ink, this.shown, version) = (clock, place, look, ink, shown, clock.Version);
    }

    LyricPicture? Take(WallGpu gpu, int i) =>
        clock is { } c && i >= 0 && i < c.Lines.Length ? pictures.TryGetValue(i, out var p) ? p : pictures[i] = new(gpu, c.Lines[i], place, look.Fill) : null;

    public void Draw(WallGpu gpu, ID3D11Texture2D back, ID3D11RenderTargetView target, Vector2 screen)
    {
        if (!shown || clock is not { Veil: > 0.003f } c || c.Lines.Length == 0) return;
        var middle = (int)MathF.Floor(c.Focus);
        foreach (var old in pictures.Keys.Where(k => k < middle - Before || k > middle + After).ToList()) { pictures[old].Dispose(); pictures.Remove(old); }
        spots.Clear();
        Arrange(gpu, middle, c.Focus - middle);

        Prepare(gpu, back);
        gpu.Context.CopyResource(copy!, back);
        gpu.Context.OMSetRenderTargets(target);
        gpu.Context.PSSetConstantBuffer(1, constants);
        gpu.Context.PSSetShaderResource(7, copied!);
        gpu.Context.PSSetShader(shader);
        gpu.Context.OMSetBlendState(gpu.Over);
        foreach (var s in spots) Put(gpu, c, s, screen);
        gpu.Context.OMSetBlendState(null);
        gpu.Context.PSSetShaderResource(6, null!);
        gpu.Context.PSSetShaderResource(7, null!);
        gpu.Context.RSSetViewport(0, 0, screen.X, screen.Y);
    }

    void Put(WallGpu gpu, LyricClock c, Spot s, Vector2 screen)
    {
        var opacity = s.Opacity * c.Veil;
        if (opacity < 0.004f) return;
        var p = s.Picture;
        var size = new Vector2(p.Width, p.Tall) * s.Scale;
        var pad = p.Pad * s.Scale;
        var at = new Vector2(place.Left ? place.At.X - pad : place.At.X - size.X / 2, s.Top - pad);
        var sung = c.Sung(c.Lines[s.Index]);
        // Строка целиком загорается, пока едет на своё место.
        var whole = look.Fill != LyricFill.Line ? -1 : c.Titled ? 1 : Smooth(c.Focus - s.Index + 1);
        // Видна только часть, что попала на экран: окно рисования за край выходить может, буквы там просто отрежет.
        gpu.Context.UpdateSubresource(new LineData
        {
            Box = new(at, size.X, size.Y), How = new(Math.Clamp(sung * LyricPicture.Span, 0, 1.05f), opacity, unit * s.Scale, 0),
            Ink = new(ink, place.Shade), Grid = new(p.Width, p.Tall, screen.X, screen.Y), Look = new(look.Glass ? 0 : 1, whole, (look.Layout == LyricLayout.Column ? 0.18f : 0) + (look.Rest == LyricRest.Bright ? 0.25f : 0), 0),
        }, constants!);
        gpu.Context.RSSetViewport(at.X, at.Y, size.X, size.Y);
        gpu.Context.PSSetShaderResource(6, p.View);
        gpu.Context.Draw(3, 0);
    }

    static float Smooth(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    void Prepare(WallGpu gpu, ID3D11Texture2D back)
    {
        if (copy != null) return;
        shader = gpu.Shader("lyric");
        constants = gpu.Device.CreateBuffer(new BufferDescription((uint)Marshal.SizeOf<LineData>(), BindFlags.ConstantBuffer));
        copy = gpu.Device.CreateTexture2D(back.Description with { BindFlags = BindFlags.ShaderResource, MiscFlags = ResourceOptionFlags.None, Usage = ResourceUsage.Default, CPUAccessFlags = CpuAccessFlags.None });
        copied = gpu.Device.CreateShaderResourceView(copy);
    }

    void Forget()
    {
        foreach (var p in pictures.Values) p.Dispose();
        pictures.Clear();
    }

    public void Dispose()
    {
        Forget();
        foreach (var o in new IDisposable?[] { constants, shader, copied, copy }) o?.Dispose();
    }
}
