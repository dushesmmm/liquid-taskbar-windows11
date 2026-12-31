using System.Diagnostics;
using Vortice.DirectWrite;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Проба на 15 минут из установщика. Время вышло - спрашиваем посреди экрана, оставить бар или удалить.</summary>
sealed class TrialDialog : GlassDialog
{
    static TrialDialog? current;

    /// <summary>Сколько минут осталось, null - бар стоит насовсем.</summary>
    public static int? MinutesLeft => Settings.Current.TrialEnds is { } end ? Math.Max(0, (int)Math.Ceiling((end.ToUniversalTime() - DateTime.UtcNow).TotalMinutes)) : null;

    /// <summary>Зовёт ежесекундный таймер бара.</summary>
    public static void Check(Screen screen)
    {
        if (current == null && Settings.Current.TrialEnds is { } end && end.ToUniversalTime() <= DateTime.UtcNow) current = new(screen);
    }

    public static void Keep()
    {
        var s = Settings.Current;
        if (s.TrialEnds == null) return;
        if (s.TrialAutostart) Autostart.On = true;
        (s.TrialEnds, s.TrialAutostart, s.TrialForget) = (null, false, false);
        s.Save();
        current?.Dispose();
    }

    static void Delete()
    {
        // Программа удаления сама закроет бар и вернёт родную панель.
        var file = Path.Combine(AppContext.BaseDirectory, "Uninstall.exe");
        if (File.Exists(file))
            Process.Start(new ProcessStartInfo(file, Settings.Current.TrialForget ? "/silent /forget" : "/silent") { UseShellExecute = false })?.Dispose();
        Win32.PostQuitMessage(0);
    }

    TrialDialog(Screen screen) : base("Бар: проба", screen, new(420, 196), T("Удалить"), T("Оставить"))
    {
        Write(T("15 минут прошли. Оставить бар?"), 20, FontWeight.SemiBold, Look.Text, Inset, Inset);
        Write(T("Если удалить, вернётся обычная панель задач."), 14, FontWeight.Normal, Look.TextDim, Inset, Inset + 36);
        Appear();
    }

    protected override void Press(int button)
    {
        if (button == 1) Keep(); else Delete();
    }

    public override void Dispose()
    {
        if (current == this) current = null;
        base.Dispose();
    }
}
