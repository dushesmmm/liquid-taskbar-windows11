using WindowsBar.Apps;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Меню внутри «Пуска»: питание, программа, файл.</summary>
static class StartMenu
{
    /// <summary>Второй клик нужен нарочно: промах мимо кнопки не должен перезагружать комп.</summary>
    public static void Restart(Anchor at) => GlassMenu.Open([new(T("Перезагрузить сейчас"), Native.Power.Restart)], at);

    public static void Power(Anchor at) => GlassMenu.Open(
    [
        new(T("Сон"), Native.Power.Sleep),
        new(T("Выключить"), Native.Power.Off),
    ], at);

    public static void File(string path, Anchor at) => GlassMenu.Open(
    [
        new(T("Открыть"), () => Shell.Open(path)),
        new(T("Показать в папке"), () => Shell.Open("explorer.exe", args: $"/select,\"{path}\"")),
    ], at);

    public static void App(Pin pin, BarWindow bar, Anchor at)
    {
        var id = new AppIdentity(pin.AppId, pin.Exe);
        var pins = StartPopup.Pins(bar.Services);
        var here = pins.Find(p => p.Launch == pin.Launch);
        var items = new List<MenuItem> { new(T("Открыть"), () => Shell.Open(pin.Launch)) };
        if (!id.IsPackaged && !id.IsExplorer) items.Add(new(T("От администратора"), () => Shell.Open(pin.Launch, admin: true)));
        items.Add(MenuItem.Line);
        if (here != null) items.Add(new(T("Убрать из «Пуска»"), () => Save(pins.Where(p => p != here))));
        else if (pins.Count < StartPopup.MaxTiles) items.Add(new(T("Закрепить в «Пуске»"), () => Save(pins.Append(pin))));
        items.Add(new(bar.Services.Apps.IsPinned(id) ? T("Убрать с бара") : T("Закрепить на баре"), () => bar.Services.Apps.TogglePin(pin)));
        GlassMenu.Open(items, at);

        static void Save(IEnumerable<Pin> list)
        {
            Settings.Current.StartPins = list.ToList();
            Settings.Current.Save();
        }
    }
}
