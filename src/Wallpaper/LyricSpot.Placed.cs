using System.Numerics;

namespace WindowsBar.Wallpaper;

// Место, которое выбрал пользователь: углы и края экрана, и как в нём прижаты строки.
static partial class LyricSpot
{
    static int Across(LyricWhere w) => w switch { LyricWhere.TopLeft or LyricWhere.Left or LyricWhere.BottomLeft => -1, LyricWhere.TopRight or LyricWhere.Right or LyricWhere.BottomRight => 1, _ => 0 };
    static int Down(LyricWhere w) => w switch { LyricWhere.TopLeft or LyricWhere.Top or LyricWhere.TopRight => -1, LyricWhere.Left or LyricWhere.Right => 0, _ => 1 };

    /// <summary>Словам отдан соседний монитор, техники и плашки там нет.</summary>
    static bool OwnScreen => Settings.Current.WallScreens == WallScreens.Joined && WindowsBar.Bar.Screen.All().Count > 1;

    /// <summary>Какие места есть у выбранного фона. У «Винила» свободно одно, у «Шести дисков» только полоса под корпусом.</summary>
    public static LyricWhere[] Choices => !Room.Is(Settings.Current.WallScene) || OwnScreen ? Enum.GetValues<LyricWhere>()
        : Settings.Current.WallScene == WallScene.Beosound ? [LyricWhere.Auto, LyricWhere.BottomLeft, LyricWhere.BottomRight] : [LyricWhere.Auto];

    /// <summary>Стоят ли строки по центру. Пока сам не выбрал, решает место: у края они прижаты к краю.</summary>
    public static bool Centered
    {
        get
        {
            var s = Settings.Current;
            if (s.WallLyricCenter is { } chosen) return chosen;
            var room = Room.Is(s.WallScene) && !OwnScreen;
            if (room && s.WallScene == WallScene.Vinyl || Across(s.WallLyricWhere) != 0) return false;
            return room || s.WallLyricWhere != LyricWhere.Auto || s.WallLyricLayout != LyricLayout.Column || s.WallPlateOn == WallPlateOn.None || Room.Is(s.WallScene);
        }
    }

    /// <param name="edge">Левый край плашки: строки под ней равняются по нему.</param>
    static LyricPlace Aligned(LyricPlace p, Vector2 screen, float edge)
    {
        if (Settings.Current.WallLyricCenter is not { } center || center == (p.Align == 0.5f)) return p;
        if (center) return p with { At = p.At with { X = p.At.X + p.Width * (0.5f - p.Align) }, Align = 0.5f };
        float left = MathF.Max(edge, p.At.X - p.Width / 2), right = p.At.X + p.Width / 2;
        return p with { At = p.At with { X = left }, Width = MathF.Min(right, screen.X) - left, Align = 0 };
    }

    static LyricPlace Placed(Vector2 screen, float unit, float floor, bool aside, Vector2? plate, LyricLayout layout, LyricWhere where)
    {
        var (across, down) = (Across(where), Down(where));
        float w = screen.X, h = screen.Y, side = aside ? w * 0.06f : Margin(unit), top = aside ? h * 0.08f : 64 * unit;
        var width = across == 0 ? w * 0.8f : w * 0.6f;
        var wall = MathF.Min(h * 0.098f, w * 0.06f);
        var size = aside ? wall * layout switch { LyricLayout.One => 1.2f, LyricLayout.Column => 0.68f, _ => 0.85f }
            : unit * (plate == null ? layout switch { LyricLayout.One => 90, LyricLayout.Column => 50, _ => 60 } : layout switch { LyricLayout.One => 60, LyricLayout.Column => 36, _ => 44 });
        if (plate is { } p && !aside)
        {
            var beside = (w - p.X * unit) / 2 - 2 * side;
            if (across != 0 && beside > 320 * unit) width = beside;
            else
            {
                // Сбоку не влезть: остаётся полоса над плашкой или под ней.
                var half = (p.Y / 2 + 44) * unit;
                if (down < 0) floor = h / 2 - half; else top = h / 2 + half;
                width = MathF.Min(w - 2 * side, 1180 * unit);
            }
        }
        var (align, hang, free) = ((across + 1) / 2f, (down + 1) / 2f, floor - top);
        var x = across < 0 ? side : across > 0 ? w - side : w / 2;
        if (layout == LyricLayout.Column)
        {
            // Над текущей строкой две спетые, под ней три будущие.
            var (step, middle) = (size * Factor * 1.71f, top + free / 2);
            var y = down < 0 ? MathF.Min(middle, top + 2.6f * step) : down > 0 ? MathF.Max(middle, floor - 3.6f * step) : middle;
            return Column(new(x, y), width, size, align, 0.8f, top, floor);
        }
        return new(new(x, top + free * hang), width, size, align, 0.5f, layout == LyricLayout.One ? free : free * 0.55f, 0, floor + 1, hang);
    }
}
