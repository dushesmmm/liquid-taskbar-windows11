using System.Numerics;
using Vortice.DirectWrite;
using Windows.Devices.Radios;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Быстрые настройки: сеть, Bluetooth, звук, микрофон, яркость, громкость и частые кнопки.</summary>
sealed class QuickPanel : SliderPopup
{
    const float Inset = 14, Wide = 324, Gap = 8, Track = 36;
    const float Tile = (Wide - Gap) / 2, Small = (Wide - 3 * Gap) / 4;
    const float SlidersTop = Inset + 2 * QuickTile.Height + Gap + 12, ButtonsTop = SlidersTop + 2 * Track + Gap + 8;
    const float FootTop = ButtonsTop + 2 * QuickButton.Height + Gap + 12;
    public static readonly Vector2 Sizes = new(Wide + 2 * Inset, FootTop + StartButton.Size + 8);

    static QuickPanel? open;
    readonly BarWindow bar;
    readonly Dictionary<QuickCell, Action<Vector2>> cells = [];
    readonly List<(StartButton Button, Action Do)> foot = [];
    readonly QuickTile network, bluetooth, sound, microphone;
    readonly StartButton tray, bell;
    readonly Slider volume;
    readonly QuickButton work;
    readonly Action setUpWork;
    bool wifiOn, bluetoothOn;
    List<(string Name, string Id, bool Current)> outputs = [], inputs = [];

    /// <param name="instead">Список, из которого вернулись.</param>
    public static void Open(BarWindow bar, BarItem from, GlassPopup? instead = null) =>
        new QuickPanel(bar, from, bar.AnchorOf(from) with { Instead = instead }).Open();

    /// <summary>Значки трея сменились.</summary>
    public static void TrayChanged()
    {
        open?.ShowTray();
        TrayPopup.Refresh();
    }

    /// <summary>Пришло или убрали уведомление.</summary>
    public static void NoticesChanged() => open?.bell.Dot(open.bar.Services.Notices.Fresh, Look);

    void ShowTray() => tray.Root.IsVisible = TrayIcons.Visible.Count > 0;

    /// <summary>Громкость сменили в другом месте.</summary>
    public static void VolumeChanged() => open?.ShowVolume();

    QuickPanel(BarWindow bar, BarItem from, Anchor at) : base(Sizes, at, "Бар: быстрые настройки")
    {
        (this.bar, open) = (bar, this);

        network = TileAt(0, 0, more => { if (more) WifiPanel.Open(bar, from, this); else Switch(RadioKind.WiFi, !wifiOn); });
        bluetooth = TileAt(1, 0, more => { if (more) BluetoothPanel.Open(bar, from, this); else Switch(RadioKind.Bluetooth, !bluetoothOn); });
        sound = TileAt(0, 1, more => { if (more) Pick(outputs, Inset + Tile / 2); else { bar.Services.Volume.ToggleMute(); ShowVolume(); } });
        microphone = TileAt(1, 1, more =>
        {
            if (more) Pick(inputs, Size.X - Inset - Tile / 2);
            else if (Microphone.Muted is { } muted) { Microphone.Mute(!muted); ShowMicrophone(); }
        });

        volume = new(new(Inset, SlidersTop + Track + Gap), Wide, Track, 0, 100, bar.Services.Volume.Level, Look, Scale, bar.Services.Volume.Set);
        Panel.Content.Children.InsertAtTop(volume.Root);
        Sliders.Add(volume);

        Button(0, "\uEF3C", T("Пипетка"), () => { Close(false); ColorPicker.Start(bar.Screen.Scale); });
        Button(1, "\uE8C6", T("Снимок"), () => Leave("ms-screenclip:"));
        Button(2, "\uE714", T("Запись"), () => { Close(false); SystemState.Record(); });
        Toggle(3, "\uE793", T("Тёмная"), SystemState.Dark, SystemState.SetDark);
        Button(4, "\uE7F4", T("Экраны"), PickDisplays);
        Button(5, "\uEC15", T("Трансляция"), () => Leave("ms-settings-connectabledevices:devicediscovery"));
        Button(6, "\uE9D9", T("Диспетчер"), () => { TaskManager.Open(); Close(false); });
        work = Button(7, "\uE821", T("Работа"), () =>
        {
            if (!WorkSet.Items.Exists(w => w.On)) { WorkPanel.Open(bar, from, this); return; } // открывать нечего
            Close(false);
            WorkSet.Start(bar.Services.Search.Apps);
        });
        setUpWork = () => WorkPanel.Open(bar, from, this);

        Foot(2, "\uE72E", () => { Close(false); SystemState.LockWorkStation(); });
        Foot(1, "\uE713", () => Leave("ms-settings:"));
        Foot(0, "\uE7E8", () => StartMenu.Power(PointAt(new(Size.X - Inset - StartButton.Size / 2, FootTop - 4), keep: true)));
        if (SystemState.Battery is { } percent)
        {
            var t = new TextVisual(13, FontWeight.Normal, Look.Text, Scale);
            t.Set(T("Заряд {0}%", percent));
            t.Place(Inset + 2 * StartButton.Size + 12, FootTop + (StartButton.Size - t.Size.Y) / 2);
            Panel.Content.Children.InsertAtTop(t.Root);
        }

        // Стрелка слева, напротив кнопки питания. Окошко встаёт над ней, левым краем по плиткам.
        tray = new("\uE70E", new(Inset, FootTop), Look, Scale);
        Panel.Content.Children.InsertAtTop(tray.Root);
        foot.Add((tray, () => TrayPopup.Toggle(bar.Services.Apps, wide => PointAt(new(Inset + wide / 2, FootTop - 4), keep: true))));
        ShowTray();
        bell = new("\uEA8F", new(Inset + StartButton.Size + 4, FootTop), Look, Scale);
        Panel.Content.Children.InsertAtTop(bell.Root);
        foot.Add((bell, () => NoticesPanel.Open(bar, from, this)));
        bell.Dot(bar.Services.Notices.Fresh, Look);

        ShowNetwork();
        bluetooth.Set("\uE702", "Bluetooth", "…", false);
        ShowVolume();
        ShowMicrophone();
        Load();
    }

    QuickTile TileAt(int x, int y, Action<bool> click)
    {
        var t = new QuickTile(new(Inset + x * (Tile + Gap), Inset + y * (QuickTile.Height + Gap)), Tile, Look, Scale);
        Panel.Content.Children.InsertAtTop(t.Root);
        cells[t] = p => click(t.OnRight(p, QuickTile.Arrow));
        return t;
    }

    QuickButton Button(int i, string glyph, string title, Action click)
    {
        var b = new QuickButton(new(Inset + i % 4 * (Small + Gap), ButtonsTop + i / 4 * (QuickButton.Height + Gap)), Small, Look, Scale);
        b.Set(glyph, title);
        Panel.Content.Children.InsertAtTop(b.Root);
        cells[b] = _ => click();
        return b;
    }

    // Переключается на месте, панель остаётся открытой.
    void Toggle(int i, string glyph, string title, bool on, Action<bool> change)
    {
        QuickButton b = null!;
        b = Button(i, glyph, title, () => { change(on = !on); b.Set(glyph, title, on); });
        b.Set(glyph, title, on);
    }

    void Foot(int fromRight, string glyph, Action click)
    {
        var b = new StartButton(glyph, new(Size.X - Inset - StartButton.Size - fromRight * (StartButton.Size + 4), FootTop), Look, Scale);
        Panel.Content.Children.InsertAtTop(b.Root);
        foot.Add((b, click));
    }

    void Leave(string target)
    {
        Shell.Open(target);
        Close(false);
    }

    void Load()
    {
        Later(Task.Run(() => Radios.IsOn(RadioKind.WiFi)), on => { wifiOn = on == true; ShowNetwork(); });
        Later(Task.Run(() => Radios.IsOn(RadioKind.Bluetooth)), ShowBluetooth);
        LoadSound();
        // По ползунку на монитор, стоят в ряд так же, как сами мониторы.
        var screens = Screen.All();
        var wide = (Wide - (screens.Count - 1) * Gap) / screens.Count;
        for (var i = 0; i < screens.Count; i++)
        {
            var monitor = new Brightness(screens[i].Handle);
            var s = new Slider(new(Inset + i * (wide + Gap), SlidersTop), wide, Track, 0, 100, 50, Look, Scale, monitor.Set, "\uE706");
            s.Root.Opacity = 0.4f; // пока монитор не ответил
            Panel.Content.Children.InsertAtTop(s.Root);
            Later(monitor.Read(), now =>
            {
                if (now is not { } percent) return; // не умеет, ползунок остаётся бледным
                s.Show(percent);
                s.Root.Opacity = 1;
                Sliders.Add(s);
            });
        }
    }

    void LoadSound()
    {
        Later(Task.Run(() => SoundDevices.Read(false)), list => { outputs = list; ShowVolume(); });
        Later(Task.Run(() => SoundDevices.Read(true)), list => { inputs = list; ShowMicrophone(); });
    }

    void Switch(RadioKind kind, bool on) => Later(Task.Run(async () =>
    {
        await Radios.Set(kind, on);
        return await Radios.IsOn(kind);
    }), now =>
    {
        if (kind == RadioKind.Bluetooth) ShowBluetooth(now);
        else { wifiOn = now == true; ShowNetwork(); }
    });

    void ShowBluetooth(bool? on)
    {
        bluetoothOn = on == true;
        bluetooth.Set("\uE702", "Bluetooth", on switch { true => T("Включён"), false => T("Выключен"), _ => T("Нет") }, bluetoothOn);
    }

    void ShowNetwork()
    {
        var (glyph, kind, name) = bar.Services.Network.Now();
        network.Set(glyph, kind, name, name != Network.Nothing);
    }

    void ShowVolume()
    {
        var v = bar.Services.Volume;
        var device = outputs.Find(o => o.Current).Name;
        sound.Set(v.Icon, v.Muted ? T("Без звука") : T("Звук"), device ?? "…", !v.Muted);
        if (Held != volume) volume.Show(v.Level);
        volume.SetIcon(v.Icon);
    }

    void ShowMicrophone()
    {
        var muted = Microphone.Muted;
        microphone.Set(muted == true ? "\uF781" : "\uE720", muted == true ? T("Заглушён") : T("Микрофон"),
            muted == null ? T("Нет") : inputs.Find(o => o.Current).Name ?? "…", muted == false);
    }

    void Pick(List<(string Name, string Id, bool Current)> devices, float x) => GlassMenu.Open(
    [
        .. devices.Select(d => new MenuItem(d.Name, () => { SoundDevices.Use(d.Id); LoadSound(); }, d.Current)),
        MenuItem.Line,
        new(T("Настройки звука"), () => Shell.Open("ms-settings:sound")),
    ], PointAt(new(x, SlidersTop), keep: true));

    void PickDisplays()
    {
        var now = Displays.Now;
        GlassMenu.Open(Displays.All.Select(d => new MenuItem(T(d.Name), () => { if (d.Mode != now) Displays.Use(d.Mode); }, d.Mode == now)).ToList(),
            PointAt(new(Inset + Small, ButtonsTop + QuickButton.Height + Gap), keep: true));
    }

    protected override void Hover(Vector2 p)
    {
        foreach (var c in cells.Keys) c.Light(c.Has(p));
        foreach (var (b, _) in foot) b.Light(b.Has(p));
    }

    protected override void Click(Vector2 p)
    {
        if (cells.Keys.FirstOrDefault(c => c.Has(p)) is { } cell) cells[cell](p);
        else if (foot.Find(f => f.Button.Has(p)).Do is { } act) act();
    }

    protected override void RightClick(Vector2 p)
    {
        if (work.Has(p)) setUpWork();
        else Click(p);
    }

    protected override void Wheel(int steps) => volume.Set(volume.Value + 2 * steps);

    public override void Dispose()
    {
        if (open == this) open = null;
        Settings.Current.Save(); // яркость затемнённых мониторов
        base.Dispose();
    }
}
