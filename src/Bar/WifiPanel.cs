using Windows.Devices.Radios;
using Windows.UI.Composition;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Сети Wi-Fi: подключиться, ввести пароль, забыть. Пароль живёт, пока открыто поле, и никуда не пишется.</summary>
sealed class WifiPanel : ListPanel
{
    const nint ScanTimer = 21, WaitTimer = 22;
    readonly Wlan wlan;
    static InputRow Password => new(T("Пароль"), secret: true);
    InputRow input = Password;
    WifiNetwork? asking;
    List<WifiNetwork>? networks = [];
    string? busy, failed;
    string trouble = "";
    readonly BarWindow bar;
    readonly BarItem from;
    bool radioOn = true;

    public static void Open(BarWindow bar, BarItem from, GlassPopup instead) => new WifiPanel(bar, from, instead).Open();

    WifiPanel(BarWindow bar, BarItem from, GlassPopup instead) : base("Wi-Fi", "Настройки сети", bar.AnchorOf(from) with { Instead = instead })
    {
        (this.bar, this.from) = (bar, from);
        wlan = new((name, ok) => Post(() => Answer(name, ok)));
        Refresh();
        Win32.SetTimer(Hwnd, ScanTimer, 12_000, 0);
    }

    protected override void Back() => QuickPanel.Open(bar, from, this);

    protected override void Refresh()
    {
        Later(Task.Run(async () => (On: await Radios.IsOn(RadioKind.WiFi) == true, List: wlan.List())), r =>
        {
            radioOn = r.On;
            networks = r.List;
            Draw();
        });
        Task.Run(wlan.Scan); // свежий список придёт уведомлением
    }

    protected override void More()
    {
        Shell.Open("ms-settings:network");
        Close(false);
    }

    void Answer(string? name, bool ok)
    {
        if (name != null && name == busy)
        {
            Win32.KillTimer(Hwnd, WaitTimer);
            busy = null;
            if (!ok) Fail(name, T("Не вышло, нажми и введи пароль"));
        }
        Later(Task.Run(wlan.List), l => { networks = l; Draw(); });
    }

    void Fail(string name, string why) => (failed, trouble) = (name, why);

    void Draw()
    {
        if (asking != null && input.Text.Length > 0) return; // пока набирают пароль, список не прыгает
        Fill();
    }

    void Fill()
    {
        if (!wlan.HasCard) { Show([new("\uEB55", T("Нет адаптера Wi-Fi"))]); return; }
        if (!radioOn) { Show([new("\uEB55", T("Wi-Fi выключен"), T("Нажми, чтобы включить"), Do: TurnOn)]); return; }
        if (networks == null)
        {
            Show([new("\uE81D", T("Windows не показывает сети"), T("Нажми и включи доступ к местоположению"), Do: () => { Shell.Open("ms-settings:privacy-location"); Close(false); })]);
            return;
        }
        if (networks.Count == 0) { Show([new("\uE701", T("Ищу сети…"))]); return; }
        var rows = new List<ListRow>();
        foreach (var n in networks)
        {
            var note = n.Name == busy ? T("Подключаюсь…") : n.Connected ? T("Подключено") : n.Name == failed ? trouble
                : n.Known ? T("Сохранена") : n.Free ? T("Без пароля") : n.ByPassword ? "" : T("Нужен логин");
            rows.Add(new(Network.Bars(n.Quality), n.Name, note, n.Connected, () => Pick(n), n.Known ? at => Menu(n, at) : null));
            if (n.Hex == asking?.Hex) rows.Add(new("", "", Input: true));
        }
        Show(rows);
    }

    void TurnOn() => Later(Task.Run(() => Radios.Set(RadioKind.WiFi, true).ContinueWith(_ => true)), _ => Refresh());

    void Pick(WifiNetwork n)
    {
        if (busy != null) return;
        if (n.Connected) { OpenMenu(n.Name); return; }
        if (n.Known && n.Name != failed) { Try(n, () => wlan.Connect(n.Profile)); return; }
        if (n.Free) { Try(n, () => wlan.Join(n, null)); return; }
        if (!n.ByPassword) { Shell.Open("ms-availablenetworks:"); Close(false); return; } // логин и сертификаты умеет только Windows
        (asking, input) = (asking?.Hex == n.Hex ? null : n, Password);
        Fill();
        if (asking != null) Reveal(networks!.FindIndex(x => x.Hex == n.Hex));
    }

    void Try(WifiNetwork n, Func<bool> start)
    {
        (busy, failed, asking, input) = (n.Name, null, null, Password);
        Fill();
        Win32.SetTimer(Hwnd, WaitTimer, 30_000, 0);
        Later(Task.Run(start), ok => { if (!ok) Answer(n.Name, false); });
    }

    void Menu(WifiNetwork n, Anchor at) => GlassMenu.Open(
    [
        n.Connected ? new(T("Отключиться"), () => Task.Run(wlan.Disconnect)) : new(T("Подключиться"), () => Pick(n)),
        new(T("Забыть сеть"), () => Later(Task.Run(() => { wlan.Forget(n.Profile); return true; }), _ => Refresh())),
    ], at);

    void Enter()
    {
        if (asking is not { } n) return;
        if (input.Text.Length is < 8 or > 64) { Fail(n.Name, T("В пароле от 8 символов")); Fill(); return; }
        var password = input.Text;
        Try(n, () => wlan.Join(n, password));
    }

    protected override void DrawInput(ContainerVisual row) => input.Draw(row, new(RowWidth, Row), Look, Scale);

    protected override void ClickInput(float x)
    {
        if (input.Click(x, RowWidth)) Enter();
        else Fill();
    }

    protected override void Char(char c)
    {
        if (asking != null && input.Char(c, Hwnd)) Fill();
    }

    protected override void Key(nint key)
    {
        if (asking == null) base.Key(key);
        else if (key == 0x0D) Enter();
        else if (input.Key(key)) Fill();
    }

    protected override void Escape()
    {
        if (asking == null) { base.Escape(); return; }
        (asking, input) = (null, Password);
        Fill();
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        if (msg == 0x113 && w == ScanTimer) { Task.Run(wlan.Scan); return 0; }
        if (msg == 0x113 && w == WaitTimer)
        {
            Win32.KillTimer(Hwnd, WaitTimer);
            if (busy is { } name) { busy = null; Fail(name, T("Сеть не ответила")); Fill(); }
            return 0;
        }
        return base.OnMessage(msg, w, l);
    }

    public override void Dispose()
    {
        input = Password;
        wlan.Dispose();
        base.Dispose();
    }
}
