namespace WindowsBar.Wallpaper;

// Где стоит каждая строка. middle - строка, от которой едем, part - какую часть пути до следующей проехали.
sealed partial class LyricSheet
{
    const float Small = 0.62f;       // следующая строка мельче текущей
    const int Before = 3, After = 4; // сколько картинок строк держать вокруг текущей

    readonly record struct Spot(LyricPicture Picture, int Index, float Top, float Scale, float Opacity);
    readonly List<Spot> spots = [];

    void Arrange(WallGpu gpu, int middle, float part)
    {
        switch (look.Layout)
        {
            case LyricLayout.One: One(gpu, middle, part); break;
            case LyricLayout.Column: Column(gpu, middle, part); break;
            default: Pair(gpu, middle, part); break;
        }
    }

    void Add(LyricPicture? p, int index, float top, float scale, float opacity)
    {
        if (p == null) return;
        // Ниже своего места строкам нельзя: там бар.
        var over = top + p.Height * scale - place.Floor;
        spots.Add(new(p, index, top, scale, opacity * Math.Clamp(1 - over / (0.4f * place.Size), 0, 1)));
    }

    // Насколько видна следующая строка в паре.
    float Next => look.Rest switch { LyricRest.Dim => 0.42f, LyricRest.Bright => 1, _ => 0.72f };

    // Едем от a к b: a тает и уходит вверх, b вырастает на её место, d проступает под ней.
    void Pair(WallGpu gpu, int middle, float part)
    {
        // Места считаем от текущей строки: у длинных по две-три ряда, высота разная.
        LyricPicture? a = Take(gpu, middle), b = Take(gpu, middle + 1), d = Take(gpu, middle + 2);
        var gap = place.Size * 0.42f;
        var top = place.At.Y;
        if (place.Hang > 0)
        {
            float Both(LyricPicture? now, LyricPicture? next) => (now?.Height ?? 0) + (next == null ? 0 : gap + next.Height * Small);
            top -= (Both(a, b) + (Both(b, d) - Both(a, b)) * part) * place.Hang;
        }
        Add(a, middle, top - part * ((a?.Height ?? 0) * 0.55f + gap), 1 - 0.06f * part, 1 - Smooth(part * 1.6f));
        Add(b, middle + 1, top + (1 - part) * ((a?.Height ?? 0) + gap), Small + (1 - Small) * part, Next + (1 - Next) * part);
        if (part > 0) Add(d, middle + 2, top + (b?.Height ?? 0) + gap + (1 - part) * place.Size, Small, Next * Smooth(part * 1.4f - 0.4f));
    }

    // Строки сменяют друг друга на одном месте. Сначала гаснет старая, иначе буквы просвечивают друг через друга.
    void One(WallGpu gpu, int middle, float part)
    {
        var slide = place.Size * 0.5f;
        float Top(LyricPicture? p) => place.At.Y - (p?.Height ?? 0) * place.Hang;
        var now = Take(gpu, middle);
        Add(now, middle, Top(now) - part * slide, 1, 1 - Smooth(part * 2));
        if (Take(gpu, middle + 1) is { } next && part > 0) Add(next, middle + 1, Top(next) + (1 - part) * slide, 1, Smooth(part * 2 - 1));
    }

    // Столбец едет целиком: середина текущей строки стоит на месте, у краёв строки тают.
    void Column(WallGpu gpu, int middle, float part)
    {
        var gap = place.Size * 0.55f;
        float High(int i) => Take(gpu, i)?.Height ?? place.Size * 1.16f;
        var step = High(middle) / 2 + gap + High(middle + 1) / 2;
        var first = place.At.Y - part * step - High(middle) / 2; // верх строки middle
        for (var (i, top) = (middle, first); i <= middle + After && top < place.Floor; top += High(i++) + gap) Line(i, top);
        for (var (i, top) = (middle - 1, first - gap); i >= middle - Before && top > place.Ceiling; i--)
        {
            top -= High(i);
            Line(i, top);
            top -= gap;
        }

        void Line(int i, float top)
        {
            if (Take(gpu, i) is not { } p) return;
            var near = Smooth(1 - MathF.Min(1, MathF.Abs(i - middle - part)));
            var scale = 0.86f + 0.14f * near;
            top += p.Height * (1 - scale) / 2;
            var up = Math.Clamp(1 - (place.Ceiling - top) / (0.4f * place.Size), 0, 1);
            // Видно две спетые строки и три будущие. Чем дальше от текущей, тем тусклее.
            var away = i - middle - part;
            var seen = Math.Clamp(away < 0 ? 3 + away : 4 - away, 0, 1);
            var (beside, then) = look.Rest switch { LyricRest.Dim => (0.5f, 0.70f), LyricRest.Bright => (1f, 0.94f), _ => (0.88f, 0.82f) };
            Add(p, i, top, scale, up * seen * (beside + (1 - beside) * near) * MathF.Pow(then, MathF.Max(0, MathF.Abs(away) - 1)));
        }
    }
}
