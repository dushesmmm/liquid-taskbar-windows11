using System.Numerics;
using System.Text.RegularExpressions;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Win+V: буфер обмена, закреплённое всегда сверху. Клик или Enter вставляет туда, где печатал.</summary>
sealed class ClipboardPanel : ListPanel
{
    static ClipboardPanel? open;
    bool filled, hurry; // hurry - Enter нажали раньше, чем прочитали журнал

    public static void Toggle()
    {
        if (open != null) { CloseCurrent(); return; }
        var screens = Screen.All();
        var front = Screen.FrontMonitor;
        var s = screens.Find(x => x.Handle == front) ?? screens[0];
        var o = Settings.Current;
        var at = new Anchor(s, (s.Bounds.Left + s.Bounds.Right) / 2f, s.Floor - (o.BarHeight + o.BarGap + Metrics.Gap) * s.Scale, null);
        new ClipboardPanel(at).Open();
        open!.Refresh(); // только теперь окно впереди
    }

    ClipboardPanel(Anchor at) : base("Буфер обмена", "Настройки буфера", at, "\uE74D", back: false) => open = this;

    protected override void Refresh() => Later(Task.Run(() => Read((int)(ListRow.PictureWide * Scale))), Fill);

    static async Task<(List<Clip> Pinned, List<Clip>? History, bool Enabled)> Read(int box)
    {
        var enabled = ClipboardHistory.Enabled;
        return (await ClipboardHistory.Pinned(box), enabled ? await ClipboardHistory.Read(box) : null, enabled);
    }

    void Fill((List<Clip> Pinned, List<Clip>? History, bool Enabled) now)
    {
        var rows = now.Pinned.Select(Line).ToList();
        if (!now.Enabled) rows.Add(new("\uE77F", T("Журнал выключен"), T("Нажми, чтобы включить в «Параметрах»"), Do: More));
        else if (now.History == null) rows.Add(new("\uE77F", T("Windows не отдала журнал"), T("Нажми ещё раз"), Do: Refresh));
        else rows.AddRange(now.History.Where(c => !ClipboardPins.Has(c.Image == null ? c.Text : null, c.Item?.Id ?? "")).Select(Line));
        if (rows.Count == 0) rows.Add(new("\uE77F", T("Пока пусто"), T("Скопируй что-нибудь")));
        Show(rows);
        if (filled) return;
        filled = true;
        SelectFirst();
        if (hurry) base.Key(0x0D);
    }

    ListRow Line(Clip c)
    {
        MenuItem pin = new(c.Pin != null ? T("Открепить") : T("Закрепить"), () => TogglePin(c));
        List<MenuItem> menu = [new(T("Вставить"), () => Use(c)), pin];
        if (c.Pin == null) menu.Add(new(T("Удалить"), () => { ClipboardHistory.Delete(c); Refresh(); }));
        return new(c.Image == null ? "\uE8C8" : "\uE91B", Regex.Replace(c.Text.Trim(), @"\s+", " "),
            Do: () => Use(c), Menu: at => GlassMenu.Open(menu, at), Picture: Brush(c), Pin: () => TogglePin(c), Pinned: c.Pin != null);
    }

    void TogglePin(Clip c)
    {
        if (c.Pin is { } pinned) { ClipboardPins.Remove(pinned); Refresh(); }
        else Later(ClipboardPins.Make(c.Item!), p =>
        {
            ClipboardPins.Add(p);
            ScrollTo(0); // видно, куда она встала
            Refresh();
        });
    }

    protected override void Key(nint key)
    {
        if (key == 0x0D && !filled) hurry = true;
        else base.Key(key);
    }

    static (CompositionBrush, Vector2)? Brush(Clip c)
    {
        if (c.Image is not var (pixels, w, h)) return null;
        return (Gfx.Compositor.CreateSurfaceBrush(Gfx.FromPixels(pixels, w, h)), new(w, h));
    }

    void Use(Clip c)
    {
        var target = Previous;
        if (!ClipboardHistory.Take(c)) { Refresh(); return; }
        CloseCurrent();
        // Фокус возвращается не мгновенно. Не вернулся - не вставляем, чтобы текст не улетел в чужое окно.
        Task.Run(async () =>
        {
            for (var i = 0; i < 20 && Win32.GetForegroundWindow() != target; i++) await Task.Delay(20);
            await Task.Delay(40);
            if (Win32.GetForegroundWindow() == target) SystemKeys.Paste();
        });
    }

    protected override void RightButton(Anchor at) =>
        GlassMenu.Open([new(ClipboardPins.All.Count > 0 ? T("Очистить всё, кроме закреплённого") : T("Очистить весь журнал"), () => { ClipboardHistory.Clear(); Refresh(); })], at);

    protected override void More()
    {
        Shell.Open("ms-settings:clipboard");
        Close(false);
    }

    public override void Dispose()
    {
        if (open == this) open = null;
        base.Dispose();
    }
}
