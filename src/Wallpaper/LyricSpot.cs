using System.Numerics;

namespace WindowsBar.Wallpaper;

/// <summary>Как загорается спетое. Номера лежат в настройках, новые - только в конец. Smooth - плавно, Word - слово целиком, Line - вся строка сразу.</summary>
enum LyricFill { Smooth, Word, Line }
/// <summary>Pair - текущая строка и следующая под ней, One - одна крупная, Column - прошлые и будущие вокруг текущей, Corner - Pair у левого нижнего угла.</summary>
enum LyricLayout { Pair, One, Column, Corner }
enum LyricSize { Small, Normal, Large }
/// <summary>Насколько видны строки вокруг текущей.</summary>
enum LyricRest { Dim, Normal, Bright }
readonly record struct LyricLook(LyricLayout Layout, LyricFill Fill, bool Glass, LyricRest Rest);

/// <param name="At">По ширине левый край или середина. По высоте верх текущей строки, в столбце её середина, в углу низ всего текста.</param>
/// <param name="Shade">Сила тени под буквами.</param>
/// <param name="Tall">Сколько высоты есть у одной строки: длиннее - мельчает.</param>
/// <param name="Ceiling">Выше строки тают. Нужно столбцу.</param>
/// <param name="Floor">Ниже строки тают.</param>
readonly record struct LyricPlace(Vector2 At, float Width, float Size, bool Left, float Shade, float Tall, float Ceiling, float Floor);

/// <summary>Место для слов на мониторе: не на плашке, не на технике и не под баром.</summary>
static class LyricSpot
{
    /// <param name="unit">Пикселей в точке.</param>
    /// <param name="plate">Размер плашки в точках, null - её тут нет.</param>
    /// <param name="now">Высота плашки в эту минуту.</param>
    /// <param name="view">Какую часть комнаты видно, см. Scenery.View.</param>
    public static LyricPlace Of(Vector2 screen, float unit, WallScene scene, bool aside, Vector2? plate, float now, Vector4 view, LyricLayout layout)
    {
        var place = Usual(screen, unit, scene, aside, plate, now, view, layout);
        return place with { Size = place.Size * Settings.Current.WallLyricSize switch { LyricSize.Small => 0.78f, LyricSize.Large => 1.25f, _ => 1 } };
    }

    static LyricPlace Usual(Vector2 screen, float unit, WallScene scene, bool aside, Vector2? plate, float now, Vector4 view, LyricLayout layout)
    {
        var s = Settings.Current;
        var floor = screen.Y - (MathF.Max(48, s.BarHeight + 2 * s.BarBottom) + 24) * unit;
        if (aside) return Wall(screen, floor, layout);
        return Room.Is(scene) ? InRoom(screen, floor, scene == WallScene.Vinyl, view, layout) : OnScene(screen, unit, floor, plate, now, layout);
    }

    static LyricPlace OnScene(Vector2 screen, float unit, float floor, Vector2? plate, float now, LyricLayout layout)
    {
        float w = screen.X, h = screen.Y, side = 64 * unit;
        // Свободная полоса сбоку от плашки. На узком мониторе её нет.
        var beside = plate is { } p ? (w - p.X * unit) / 2 - 2 * side : 0;
        if (layout == LyricLayout.Column && plate == null)
            return Column(new(w / 2, h * 0.47f), MathF.Min(w * 0.8f, 1180 * unit), 54 * unit, false, 0.8f, h * 0.10f, floor);
        if (layout == LyricLayout.Column && beside > 320 * unit)
            return Column(new(w - side - beside, h / 2), beside, 36 * unit, true, 0.8f, h * 0.16f, h * 0.84f);
        var below = plate is { } q ? h / 2 + (now / 2 + 44) * unit : h * 0.40f;
        var free = plate is { } r ? floor - h / 2 - (r.Y / 2 + 44) * unit : floor - below;
        // Монитор стоит боком: сбоку места нет, зато под плашкой его много.
        if (layout == LyricLayout.Column)
            return Column(new(w / 2, below + free * 0.4f), w - 2 * side, 36 * unit, false, 0.8f, below, floor);
        if (layout == LyricLayout.Corner)
            return new(new(side, floor), beside > 320 * unit ? beside : MathF.Min(w - 2 * side, 1000 * unit), (plate == null ? 60 : 44) * unit, true, 0.5f, (plate == null ? 0.4f * h : free * 0.55f), 0, floor + 1);
        var one = layout == LyricLayout.One;
        return new(new(w / 2, below), MathF.Min(w * (one ? 0.88f : 0.8f), (one ? 1600 : 1180) * unit), (plate != null ? one ? 72 : 46 : one ? 96 : 64) * unit, false, 0.5f, free, 0, floor);
    }

    /// <summary>Соседний монитор отдан словам целиком.</summary>
    static LyricPlace Wall(Vector2 screen, float floor, LyricLayout layout)
    {
        float w = screen.X, h = screen.Y, size = MathF.Min(h * 0.098f, w * 0.06f);
        return layout switch
        {
            LyricLayout.One => new(new(w / 2, h * 0.34f), w * 0.86f, size * 1.4f, false, 0.5f, floor - h * 0.34f, 0, floor),
            LyricLayout.Column => Column(new(w / 2, h * 0.47f), w * 0.80f, size * 0.68f, false, 0.5f, h * 0.08f, floor),
            LyricLayout.Corner => new(new(w * 0.06f, floor), w * 0.80f, size * 0.85f, true, 0.5f, h * 0.5f, 0, floor + 1),
            _ => new(new(w / 2, h * 0.37f), w * 0.80f, size, false, 0.5f, floor - h * 0.37f, 0, floor),
        };
    }

    // Место на самой стене, в долях высоты картины от её середины, вверх плюс. У «Винила» слова под конвертом, у «Шести дисков» под корпусом.
    static LyricPlace InRoom(Vector2 screen, float floor, bool vinyl, Vector4 view, LyricLayout layout)
    {
        var fine = screen.Y / view.Z;
        var edge = screen.X * 0.05f;
        Vector2 On(float x, float y) => new(screen.X / 2 + (x - view.X) * fine, screen.Y / 2 - (y - view.Y) * fine);
        if (vinyl)
        {
            const float left = -0.788f, shade = 0.42f;
            var start = On(left, -0.085f);
            var (wide, middle) = (0.425f * fine, On(left, -0.20f));
            // На узком мониторе конверта не видно, слова уходят под вертушку.
            if (start.X < 0) (start, middle, wide, fine) = (new(edge, On(0, -0.345f).Y), new(edge, On(0, -0.395f).Y), screen.X - 2 * edge, MathF.Min(fine, screen.X));
            return layout switch
            {
                LyricLayout.One => new(start, wide, 0.062f * fine, true, shade, floor - start.Y, 0, floor),
                LyricLayout.Column => Column(middle, wide, 0.032f * fine, true, shade, start.Y - 0.02f * fine, floor),
                LyricLayout.Corner => new(start with { Y = floor }, wide, 0.043f * fine, true, shade, (floor - start.Y) * 0.55f, 0, floor + 1),
                _ => new(start, wide, 0.043f * fine, true, shade, floor - start.Y, 0, floor),
            };
        }
        var (under, deep, roof, corner) = (On(0, -0.165f), On(0, -0.265f), On(0, -0.145f).Y, MathF.Max(edge, On(-0.667f, 0).X));
        fine = MathF.Min(fine, screen.X / 1.4f); // узкий монитор показывает середину картины, буквы меряем по нему
        return layout switch
        {
            LyricLayout.One => new(under, 1.4f * fine, 0.098f * fine, false, 0.55f, floor - under.Y, 0, floor),
            LyricLayout.Column => Column(deep, 1.24f * fine, 0.044f * fine, false, 0.55f, roof, floor),
            LyricLayout.Corner => new(new Vector2(corner, floor), 1.1f * fine, 0.056f * fine, true, 0.55f, (floor - under.Y) * 0.55f, 0, floor + 1),
            _ => new(under, 1.24f * fine, 0.066f * fine, false, 0.55f, floor - under.Y, 0, floor),
        };
    }

    // Текущая строка стоит серединой на своём месте, поэтому высоты у неё вдвое больше меньшего из просветов.
    static LyricPlace Column(Vector2 at, float width, float size, bool left, float shade, float ceiling, float floor) =>
        new(at, width, size, left, shade, 2 * MathF.Min(at.Y - ceiling, floor - at.Y), ceiling, floor);
}
