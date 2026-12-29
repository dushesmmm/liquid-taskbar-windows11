using System.Numerics;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>У какого края экрана стоит бар. Номера лежат в настройках, новые - только в конец.</summary>
enum BarEdge { Bottom, Left, Right }

/// <summary>Бар у бокового края стоит столбиком. Раскладка считает «вдоль бара» и «поперёк», здесь это переводится в X и Y.</summary>
static class Edge
{
    public static BarEdge Now => Settings.Current.BarEdge;
    public static bool Upright => Now != BarEdge.Bottom;

    /// <summary>Вдоль и поперёк - в X и Y, и обратно тем же способом.</summary>
    public static Vector2 Turn(Vector2 p) => Upright ? new(p.Y, p.X) : p;
    public static Vector2 Turn(float along, float across) => Turn(new Vector2(along, across));

    /// <summary>Куда от бара ближе всего край экрана.</summary>
    public static Vector2 Out => To(Now);
    public static Vector2 To(BarEdge edge) => edge switch { BarEdge.Left => new(-1, 0), BarEdge.Right => new(1, 0), _ => new(0, 1) };

    /// <summary>Место внутри бара. inner - расстояние от той стороны, что смотрит в середину экрана.</summary>
    /// <param name="size">Размер уже в X и Y.</param>
    public static Vector2 Inside(float along, float inner, Vector2 size) => Now switch
    {
        BarEdge.Left => new(Metrics.Height - inner - size.X, along),
        BarEdge.Right => new(inner, along),
        _ => new(along, inner),
    };
}
