using System.Numerics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Путь окна в стекло. Всё зависит от одного числа u: 0 - окно на месте, 1 - стало значком, поэтому развернуть можно с любой точки. Пиксели экрана.</summary>
sealed class DivePath
{
    public const float DownSeconds = 0.62f, UpSeconds = 0.42f;
    /// <summary>Отсюда начинаем подъём: глубже окно почти прозрачное, и клик казался бы запоздалым.</summary>
    public const float Start = 0.9f;
    /// <summary>Окно коснулось стекла, окно показалось из него.</summary>
    public const float Hit = 0.44f, Out = 0.66f;
    /// <summary>Здесь окно целиком висит над кромкой: до этой точки оно летит под баром, после - тонет в островке.</summary>
    public const float Brink = 0.4f;
    static readonly float[] At = [0, Brink, 0.7f, 0.87f, 1];

    readonly BarEdge side;
    readonly float[] x, y, scale, opacity = [1, 1, 1, 0.85f, 0];

    /// <summary>Масштаб, с которым окно входит в стекло.</summary>
    public float Entry => scale[1];

    /// <param name="island">Островок со значком: шире него окно в стекло не войдёт.</param>
    /// <param name="side">Путь считаем так, будто бар снизу: для бокового края поворачиваем вход и выход.</param>
    public DivePath(Rect window, Rect island, Vector2 icon, BarEdge side)
    {
        this.side = side;
        (window, island) = (Turn(window), Turn(island));
        var (iconX, iconY) = side switch { BarEdge.Left => (icon.Y, -icon.X), BarEdge.Right => (icon.Y, icon.X), _ => (icon.X, icon.Y) };
        float w = window.Width, h = window.Height, cx = window.Left + w / 2, cy = window.Top + h / 2, bar = island.Height;
        var entry = MathF.Min(0.5f, MathF.Min(0.8f * island.Width / w, 6 * bar / h));
        scale = [1, entry, 0.56f * entry, 0.3f * entry, 0.12f * entry];
        // К кромке окно подходит уже целиком над островком, иначе край попадёт в щель между блоками.
        var room = w * entry / 2 + bar / 2;
        var enter = Math.Clamp(cx + (iconX - cx) * 0.6f, MathF.Min(iconX, island.Left + room), MathF.Max(iconX, island.Right - room));
        x = [cx, enter, enter + (iconX - enter) * 0.7f, enter + (iconX - enter) * 0.95f, iconX];
        y = [cy, island.Top - h * scale[1] / 2 - 4, island.Top + h * scale[2] / 2 + 3, MathF.Min(island.Top + h * scale[3] / 2 + 3, iconY + bar / 2), iconY];
    }

    Rect Turn(Rect r) => side switch
    {
        BarEdge.Left => new() { Left = r.Top, Top = -r.Right, Right = r.Bottom, Bottom = -r.Left },
        BarEdge.Right => new() { Left = r.Top, Top = r.Left, Right = r.Bottom, Bottom = r.Right },
        _ => r,
    };

    (float, float) Back(float along, float toBar) => side switch { BarEdge.Left => (-toBar, along), BarEdge.Right => (toBar, along), _ => (along, toBar) };

    public (float X, float Y, float Scale, float Opacity) this[float u] => Back(Along(x, u), Along(y, u)) is var (px, py) ? (px, py, MathF.Max(0.01f, Along(scale, u)), Math.Clamp(Along(opacity, u), 0, 1)) : default;

    // Плавная кривая через все точки.
    static float Along(float[] v, float u)
    {
        var i = 0;
        while (i < At.Length - 2 && u > At[i + 1]) i++;
        float step = At[i + 1] - At[i], t = Math.Clamp((u - At[i]) / step, 0, 1), t2 = t * t, t3 = t2 * t;
        return (2 * t3 - 3 * t2 + 1) * v[i] + (t3 - 2 * t2 + t) * step * Slope(i) + (3 * t2 - 2 * t3) * v[i + 1] + (t3 - t2) * step * Slope(i + 1);

        float Slope(int k)
        {
            if (k == 0) return (v[1] - v[0]) / (At[1] - At[0]);
            if (k == At.Length - 1) return (v[k] - v[k - 1]) / (At[k] - At[k - 1]);
            float a = (v[k] - v[k - 1]) / (At[k] - At[k - 1]), b = (v[k + 1] - v[k]) / (At[k + 1] - At[k]);
            return a * b <= 0 ? 0 : 2 * a * b / (a + b); // без перелёта мимо точек
        }
    }

    /// <summary>Где окно через долю времени p: вниз разгоняется и тормозит, вверх выныривает и мягко садится.</summary>
    public static float Ease(float p, bool down) => down ? Bezier(p, 0.42f, 0, 0.5f, 1) : 1 - Bezier(p, 0.3f, 0.1f, 0.3f, 1);

    /// <summary>Доля времени, на которой окно было бы в точке u: чтобы развернуться на ходу без скачка.</summary>
    public static float Find(float u, bool down)
    {
        float a = 0, b = 1;
        for (var i = 0; i < 20; i++)
        {
            var p = (a + b) / 2;
            if (Ease(p, down) < u == down) a = p; else b = p;
        }
        return (a + b) / 2;
    }

    static float Bezier(float x, float x1, float y1, float x2, float y2)
    {
        if (x <= 0) return 0;
        if (x >= 1) return 1;
        float a = 0, b = 1, t = x;
        for (var i = 0; i < 18; i++)
        {
            t = (a + b) / 2;
            if (Of(t, x1, x2) < x) a = t; else b = t;
        }
        return Of(t, y1, y2);
        static float Of(float t, float p1, float p2) => 3 * (1 - t) * (1 - t) * t * p1 + 3 * (1 - t) * t * t * p2 + t * t * t;
    }
}
