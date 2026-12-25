using Microsoft.Win32;
using Windows.UI;

namespace WindowsBar.Graphics;

enum ThemeMode { System, Dark, Light }

/// <summary>Цвета одной темы. Под текстом на баре подложки нет: сквозь стекло должно быть видно всё. Panel - тело меню, оно ещё и размыто.</summary>
sealed record Theme(Color Body, Color Text, Color TextDim, Color Hover, Color Panel, Color Solid, float Shadow)
{
    static readonly Theme Dark = new(
        Body: Color.FromArgb(18, 255, 255, 255),
        Text: Color.FromArgb(255, 255, 255, 255), TextDim: Color.FromArgb(255, 255, 255, 255),
        Hover: Color.FromArgb(40, 255, 255, 255), Panel: Color.FromArgb(70, 40, 42, 54), Solid: Color.FromArgb(240, 30, 32, 42), Shadow: 0.34f);

    static readonly Theme Light = new(
        Body: Color.FromArgb(30, 255, 255, 255),
        Text: Color.FromArgb(255, 16, 20, 32), TextDim: Color.FromArgb(240, 16, 20, 32),
        Hover: Color.FromArgb(28, 0, 0, 0), Panel: Color.FromArgb(130, 250, 250, 252), Solid: Color.FromArgb(240, 244, 245, 249), Shadow: 0.22f);

    /// <summary>Рисунок на белой заливке: у включённых плиток и ползунков.</summary>
    public Color Ink => Text.R > 128 ? Color.FromArgb(255, 26, 28, 38) : Color.FromArgb(255, 255, 255, 255);

    public static ThemeMode Mode => Override ?? Settings.Current.Theme;
    /// <summary>Тема из командной строки, в настройки не попадает.</summary>
    public static ThemeMode? Override { get; set; }

    public static Theme Current
    {
        get
        {
            var t = Mode switch { ThemeMode.Dark => Dark, ThemeMode.Light => Light, _ => SystemIsLight() ? Light : Dark };
            var k = 1 - Settings.Current.GlassClear / 100f;
            return k == 0 ? t : t with { Body = Mix(t.Body, t.Solid, k), Panel = Mix(t.Panel, t.Solid, k) };
        }
    }

    // С учётом прозрачности, иначе на полпути стекло становится молочным.
    static Color Mix(Color a, Color b, float k)
    {
        float x = a.A * (1 - k), y = b.A * k, sum = x + y;
        byte Part(byte p, byte q) => (byte)((p * x + q * y) / sum);
        return Color.FromArgb((byte)sum, Part(a.R, b.R), Part(a.G, b.G), Part(a.B, b.B));
    }

    static bool SystemIsLight() => Registry.GetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
        "SystemUsesLightTheme", 0) is 1;
}

/// <summary>Единая сетка отступов, в точках при 100%.</summary>
static class Metrics
{
    // Бар: 44 и по 2 сверху и снизу дают 48 родной панели, значки 24, как у неё.
    // До содержимого с краёв островка 12, у обложки 9, у кольца 8.
    public const float Height = 44, BarRadius = 18, Pad = 4, Slot = 36, AppSlot = 40, AppIcon = 24, TextPad = 8;
    public const float Radius = 22, Gap = 10; // панели и меню; зазор
    public const float ShadowRoom = 40;   // запас окна под тень и подпрыгивание
}
