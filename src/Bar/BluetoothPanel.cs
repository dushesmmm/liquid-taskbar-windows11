using Windows.Devices.Radios;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Устройства Bluetooth: подключить, отключить, добавить новое, забыть.</summary>
sealed class BluetoothPanel : ListPanel
{
    readonly Dictionary<ulong, string> notes = []; // что происходит с устройством
    BluetoothDevices devices;
    (ulong Address, TaskCompletionSource<bool> Answer)? asking;
    readonly BarWindow bar;
    readonly BarItem from;
    bool radioOn = true, queued;

    public static void Open(BarWindow bar, BarItem from, GlassPopup instead) => new BluetoothPanel(bar, from, instead).Open();

    BluetoothPanel(BarWindow bar, BarItem from, GlassPopup instead) : base("Bluetooth", "Настройки Bluetooth", bar.AnchorOf(from) with { Instead = instead })
    {
        (this.bar, this.from) = (bar, from);
        devices = new(Changed);
        CheckRadio();
        Fill();
    }

    // Рядом бывает десяток устройств, перемены идут пачками.
    void Changed()
    {
        if (queued) return;
        queued = true;
        Task.Delay(150).ContinueWith(_ => Post(() => { queued = false; Fill(); }));
    }

    protected override void Back() => QuickPanel.Open(bar, from, this);

    protected override void Refresh()
    {
        devices.Dispose();
        notes.Clear();
        devices = new(Changed);
        CheckRadio();
    }

    void CheckRadio() => Later(Task.Run(() => Radios.IsOn(RadioKind.Bluetooth)), on => { radioOn = on == true; Fill(); });

    protected override void More()
    {
        Shell.Open("ms-settings:bluetooth");
        Close(false);
    }

    void Fill()
    {
        if (!radioOn)
        {
            Show([new("\uE702", T("Bluetooth выключен"), T("Нажми, чтобы включить"), Do: () =>
                Later(Task.Run(() => Radios.Set(RadioKind.Bluetooth, true).ContinueWith(_ => true)), _ => Refresh()))]);
            return;
        }
        var list = devices.List();
        var rows = list.Where(d => d.Paired).Select(d => new ListRow("\uE702", d.Name,
            notes.GetValueOrDefault(d.Address) ?? (d.Connected ? T("Подключено") : T("Не подключено")), d.Connected, () => Pick(d), at => Menu(d, at))).ToList();
        rows.Add(new("", T("Рядом"), T("Включи на нём режим сопряжения")));
        rows.AddRange(list.Where(d => !d.Paired).Select(d => new ListRow("\uE710", d.Name, notes.GetValueOrDefault(d.Address) ?? "", Do: () => Add(d))));
        Show(rows);
    }

    void Say(ulong address, string? text)
    {
        if (text == null) notes.Remove(address); else notes[address] = text;
        Fill();
    }

    void Pick(BluetoothItem d)
    {
        if (d.Connected) { OpenMenu(d.Name); return; }
        Say(d.Address, T("Подключаюсь…"));
        Later(Task.Run(() => BluetoothAudio.Connect(d.Address)), async void (audio) =>
        {
            if (!audio) { Say(d.Address, T("Включи его, подключится само")); return; }
            await Task.Delay(6000).ConfigureAwait(false);
            Post(() => Say(d.Address, devices.List().Exists(x => x.Address == d.Address && x.Connected) ? null : T("Не отвечает, оно включено?")));
        });
    }

    void Menu(BluetoothItem d, Anchor at)
    {
        var items = new List<MenuItem>();
        if (!d.Connected) items.Add(new(T("Подключить"), () => Pick(d)));
        else if (!d.LowEnergy) items.Add(new(T("Отключить"), () => Task.Run(() => BluetoothDevices.Disconnect(d.Address))));
        items.Add(new(T("Забыть устройство"), () => Later(Task.Run(() => BluetoothDevices.Forget(d).ContinueWith(_ => true)), _ => Fill())));
        GlassMenu.Open(items, at);
    }

    void Add(BluetoothItem d)
    {
        if (asking is { } a)
        {
            if (a.Address == d.Address) { asking = null; Say(d.Address, T("Подключаюсь…")); a.Answer.TrySetResult(true); }
            return;
        }
        if (notes.ContainsKey(d.Address) && notes[d.Address].EndsWith('…')) return;
        Say(d.Address, T("Подключаюсь…"));
        Later(Task.Run(() => BluetoothDevices.Pair(d, pin =>
        {
            var answer = new TaskCompletionSource<bool>();
            Post(() => { asking = (d.Address, answer); Say(d.Address, T("На устройстве код {0}? Нажми, если да", pin)); });
            return answer.Task;
        }, pin => Post(() => Say(d.Address, T("Набери на устройстве {0}", pin))))), ok =>
        {
            if (asking?.Address == d.Address) asking = null;
            Say(d.Address, ok ? null : T("Не вышло, попробуй ещё раз"));
        });
    }

    public override void Dispose()
    {
        asking?.Answer.TrySetResult(false);
        devices.Dispose();
        base.Dispose();
    }
}
