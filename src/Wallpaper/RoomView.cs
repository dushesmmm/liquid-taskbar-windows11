using System.Numerics;

namespace WindowsBar.Wallpaper;

/// <summary>Откуда смотрим на комнату: на узком мониторе камера сдвигается и отъезжает, чтобы вещи влезли целиком.</summary>
static class RoomView
{
    /// <param name="half">Половина ширины монитора в его высотах.</param>
    /// <returns>Как Scenery.View: сдвиг середины, масштаб, половина ширины.</returns>
    public static Vector4 Of(WallScene scene, float half)
    {
        if (scene == WallScene.Beosound) return Fit(0, MathF.Max(1, 0.80f / half));
        if (scene != WallScene.Vinyl) return Fit(0, 1);
        // Конверт слева и вертушка: от -0,84 до 0,60. Стопка сыгранных справа на узком не видна, она и на обычном выглядывает краем.
        const float left = 0.84f, needed = 0.72f;
        return half >= needed ? Fit(MathF.Min(0, half - left), 1) : Fit(needed - left, needed / half);

        Vector4 Fit(float x, float zoom) => new(x, 0, zoom, half * zoom);
    }

    /// <summary>Видно ли стену дальше основной картины, она 2,37 на 1. Соседний монитор показывает её отражение от стыка.</summary>
    public static bool Beyond(Vector4 view, Vector3 side) =>
        view.Z > 1.005f || (side.X == 0 ? MathF.Abs(view.X) + view.W : 2 * MathF.Abs(view.X) - side.Y) > 1.10f;
}
