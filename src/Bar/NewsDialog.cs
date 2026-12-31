using System.Numerics;
using Vortice.DirectWrite;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>«Что нового»: один раз после обновления, потом из настроек.</summary>
sealed class NewsDialog : GlassDialog
{
    const float Wide = 460, Top = 76, Row = 64, TextLeft = Inset + 40;
    static NewsDialog? current;

    /// <summary>Зовёт ежесекундный таймер бара.</summary>
    public static void Check(Screen screen)
    {
        if (current != null || TrialDialog.MinutesLeft != null || News.Seen) return;
        if (News.Unread is { Count: > 0 } fresh) current = new(screen, fresh);
        else News.Read(); // про эту версию рассказать нечего
    }

    public static void Open(Screen screen)
    {
        current?.Dispose();
        if (News.Latest is { Count: > 0 } all) current = new(screen, all);
    }

    NewsDialog(Screen screen, List<NewsLine> lines) : base("Бар: что нового", screen, new(Wide, Top + lines.Count * Row + ButtonTall + Inset + 8), T("Все изменения"), T("Понятно"))
    {
        Write(T("Что нового в {0}", Updates.Own.ToString(3)), 20, FontWeight.SemiBold, Look.Text, Inset, Inset);
        for (var i = 0; i < lines.Count; i++)
        {
            var y = Top + i * Row;
            Write(lines[i].Icon, 20, FontWeight.Normal, Look.Text, Inset, y + 2, icon: true);
            Write(lines[i].Title, 15, FontWeight.SemiBold, Look.Text, TextLeft, y - 2);
            Write(lines[i].Text, 13, FontWeight.Normal, Look.TextDim, TextLeft, y + 19, lines: 2);
        }
        Appear();
    }

    protected override void Press(int button)
    {
        News.Read();
        if (button == 0) Shell.Open(Updates.PageOf(Updates.Own));
        Dispose();
    }

    public override void Dispose()
    {
        if (current == this) current = null;
        base.Dispose();
    }
}
