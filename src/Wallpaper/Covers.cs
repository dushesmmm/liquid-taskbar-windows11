namespace WindowsBar.Wallpaper;

static class Covers
{
    static byte[]? mixed;

    /// <summary>Одна ли это обложка. С диска, из плеера и из сети она сжата по-разному, байты не совпадают: сверяем точки сеткой 32 на 32 на глаз.</summary>
    public static bool Same(byte[]? a, byte[] b)
    {
        if (a == null || a.Length != b.Length) return false;
        if (ReferenceEquals(a, b)) return true;
        var side = (int)MathF.Sqrt(a.Length / 4);
        var step = Math.Max(1, side / 32);
        long off = 0, points = 0;
        for (var y = step / 2; y < side; y += step)
            for (var x = step / 2; x < side; x += step, points += 3)
                for (var i = 0; i < 3; i++) off += Math.Abs(a[(y * side + x) * 4 + i] - b[(y * side + x) * 4 + i]);
        return off < points * 9;
    }

    /// <summary>Перетекание одной обложки в другую.</summary>
    /// <returns>Один и тот же массив каждый раз: кадр нарисовали, он больше не нужен.</returns>
    public static byte[] Mix(byte[] a, byte[] b, float t)
    {
        var k = (int)(t * 256);
        var o = mixed?.Length == b.Length ? mixed : mixed = new byte[b.Length];
        for (var i = 0; i < o.Length; i++) o[i] = (byte)(a[i] + ((b[i] - a[i]) * k >> 8));
        return o;
    }
}
