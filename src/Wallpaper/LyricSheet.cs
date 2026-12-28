using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace WindowsBar.Wallpaper;

/// <param name="At">Верх первой строки: левый край или середина.</param>
/// <param name="Shade">Сила тени под буквами.</param>
readonly record struct LyricPlace(Vector2 At, float Width, float Size, bool Left, float Shade);

/// <summary>Строки песни на одном мониторе: текущая, следующая помельче под ней, прошлая уплывает вверх. Стекло и заливку рисует lyric.hlsl.</summary>
sealed class LyricSheet(float unit) : IDisposable
{
    const float Small = 0.62f; // следующая строка мельче текущей

    [StructLayout(LayoutKind.Sequential)]
    struct LineData { public Vector4 Box, How, Ink, Grid; }

    readonly Dictionary<int, LyricPicture> pictures = [];
    ID3D11Buffer? constants;
    ID3D11PixelShader? shader;
    ID3D11Texture2D? copy;
    ID3D11ShaderResourceView? copied;
    LyricClock? clock;
    LyricPlace place;
    Vector3 ink;
    int version = -1;
    LyricClock? drawn;
    bool shown;

    public void Set(LyricClock clock, LyricPlace place, Vector3 ink, bool shown)
    {
        if (drawn != clock || version != clock.Version || place.Size != this.place.Size || place.Width != this.place.Width || place.Left != this.place.Left) Forget();
        drawn = clock;
        (this.clock, this.place, this.ink, this.shown, version) = (clock, place, ink, shown, clock.Version);
    }

    public void Draw(WallGpu gpu, ID3D11Texture2D back, ID3D11RenderTargetView target, Vector2 screen)
    {
        if (!shown || clock is not { Veil: > 0.003f } c || c.Lines.Length == 0) return;
        var middle = (int)MathF.Floor(c.Focus);
        var part = c.Focus - middle;
        // Места считаем от текущей строки: у длинных по две-три ряда, высота разная.
        LyricPicture? Take(int i) => i >= 0 && i < c.Lines.Length ? pictures.TryGetValue(i, out var p) ? p : pictures[i] = new(gpu, c.Lines[i], place) : null;
        LyricPicture? a = Take(middle), b = Take(middle + 1), d = Take(middle + 2);
        foreach (var old in pictures.Keys.Where(k => k < middle - 1 || k > middle + 3).ToList()) { pictures[old].Dispose(); pictures.Remove(old); }
        var gap = place.Size * 0.42f;

        Prepare(gpu, back);
        gpu.Context.CopyResource(copy!, back);
        gpu.Context.OMSetRenderTargets(target);
        gpu.Context.PSSetConstantBuffer(1, constants);
        gpu.Context.PSSetShaderResource(7, copied!);
        gpu.Context.PSSetShader(shader);
        gpu.Context.OMSetBlendState(gpu.Over);
        var top = place.At.Y;
        // Едем от a к b: a тает и уходит вверх, b вырастает на её место, d проступает под ней.
        if (a != null) Put(a, middle, top - part * (a.Height * 0.55f + gap), 1 - 0.06f * part, 1 - Smooth(part * 1.6f));
        if (b != null) Put(b, middle + 1, top + (1 - part) * ((a?.Height ?? 0) + gap), Small + (1 - Small) * part, 0.72f + 0.28f * part);
        if (d != null && part > 0) Put(d, middle + 2, top + (b?.Height ?? 0) + gap + (1 - part) * place.Size, Small, 0.72f * Smooth(part * 1.4f - 0.4f));
        gpu.Context.OMSetBlendState(null);
        gpu.Context.PSSetShaderResource(6, null!);
        gpu.Context.PSSetShaderResource(7, null!);
        gpu.Context.RSSetViewport(0, 0, screen.X, screen.Y);

        void Put(LyricPicture p, int index, float y, float scale, float opacity)
        {
            opacity *= c.Veil;
            if (opacity < 0.004f) return;
            var size = new Vector2(p.Width, p.Tall) * scale;
            var pad = p.Pad * scale;
            var x = place.Left ? place.At.X - pad : place.At.X - size.X / 2;
            var at = new Vector2(x, y - pad);
            var sung = c.Sung(c.Lines[index]);
            // Видна только часть, что попала на экран: окно рисования за край выходить может, буквы там просто отрежет.
            gpu.Context.UpdateSubresource(new LineData
            {
                Box = new(at, size.X, size.Y), How = new(Math.Clamp(sung * LyricPicture.Span, 0, 1.05f), opacity, unit * scale, 0),
                Ink = new(ink, place.Shade), Grid = new(p.Width, p.Tall, screen.X, screen.Y),
            }, constants!);
            gpu.Context.RSSetViewport(at.X, at.Y, size.X, size.Y);
            gpu.Context.PSSetShaderResource(6, p.View);
            gpu.Context.Draw(3, 0);
        }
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
