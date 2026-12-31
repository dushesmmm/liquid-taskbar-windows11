using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Язык ввода на баре и окошко «Что нового» после обновления.</summary>
sealed partial class BarHost
{
    const uint LanguageMessage = 0x800F;

    void WatchLanguage()
    {
        var hwnd = Hwnd;
        InputLanguage.Watch(LanguageItem.Wanted, () => Win32.PostMessageW(hwnd, LanguageMessage, 0, 0));
    }

    /// <summary>Показать язык на баре или убрать. Зовут настройки, меню языка и меню часов.</summary>
    public static void ToggleLanguage()
    {
        Settings.Current.ShowLanguage = !Settings.Current.ShowLanguage;
        Settings.Current.Save();
        RequestRebuild();
    }

    /// <summary>Раз в секунду: не пора ли что-то спросить или рассказать. Поверх игры и видео не лезем.</summary>
    void CheckDialogs()
    {
        TrialDialog.Check(bars[0].Screen);
        if (News.Shows && !bars[0].Hidden) NewsDialog.Check(bars[0].Screen);
    }
}
