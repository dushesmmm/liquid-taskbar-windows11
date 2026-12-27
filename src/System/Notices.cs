using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace WindowsBar.Sys;

/// <param name="AppId">По нему программу можно открыть. Пусто - Windows его не сказала.</param>
sealed record Notice(uint Id, string AppId, string App, string Title, string Text, DateTime At);

/// <summary>Уведомления из центра Windows. Только читаем и убираем, никуда не пишем. Обычной программе Windows о новых не сообщает (0x80070490),
/// поэтому раз в секунду смотрим, менялся ли её файл с уведомлениями, и только тогда спрашиваем сам список.</summary>
sealed class Notices : IDisposable
{
    const int EveryMs = 1000, AnywayTicks = 30; // файл мог и переехать: раз в полминуты спрашиваем в любом случае
    static readonly string Store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications\wpndatabase.db-wal");

    readonly Action changed; // зовётся из чужого потока
    readonly System.Threading.Timer timer;
    volatile List<Notice> all = [];
    volatile bool allowed = true;
    DateTime touched, seen = DateTime.Now;
    int ticks, asking;

    /// <summary>Сначала новые.</summary>
    public List<Notice> All => all;
    /// <summary>Пользователь не запретил читать уведомления.</summary>
    public bool Allowed => allowed;
    /// <summary>Есть такие, которых ещё не видели.</summary>
    public bool Fresh => all.Exists(n => n.At > seen);

    public Notices(Action changed)
    {
        this.changed = changed;
        timer = new(_ => Tick(), null, 0, EveryMs);
    }

    public void See() { seen = DateTime.Now; changed(); }

    void Tick()
    {
        var now = File.GetLastWriteTimeUtc(Store); // файла нет - получим 1601 год, не ошибку
        if (now == touched && ticks++ % AnywayTicks != 0) return;
        touched = now;
        Ask();
    }

    async void Ask()
    {
        if (Interlocked.Exchange(ref asking, 1) == 1) return;
        try
        {
            var (next, may) = Demo.On ? (Demo.Notices, true) : await Read();
            var same = may == allowed && next.SequenceEqual(all);
            (all, allowed) = (next, may);
            if (!same) changed();
        }
        catch (Exception e) { Log.Error(e); }
        finally { asking = 0; }
    }

    static async Task<(List<Notice>, bool)> Read()
    {
        var center = UserNotificationListener.Current;
        if (center.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed) return ([], false);
        var list = new List<Notice>();
        foreach (var n in await center.GetNotificationsAsync(NotificationKinds.Toast))
            try
            {
                var lines = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(t => t.Text.Trim()).Where(t => t.Length > 0).ToList() ?? [];
                var (id, name) = ("", "");
                try { (id, name) = (n.AppInfo.AppUserModelId, n.AppInfo.DisplayInfo.DisplayName); }
                catch (Exception) { } // программу уже удалили, а уведомление осталось
                if (lines.Count > 0) list.Add(new(n.Id, id, name, lines[0], string.Join("\n", lines.Skip(1)), n.CreationTime.LocalDateTime));
            }
            catch (Exception e) { Log.Error(e); } // одно кривое не должно прятать остальные
        return (list.OrderByDescending(n => n.At).ToList(), true);
    }

    /// <summary>Спросить разрешение. Зовётся из потока окна.</summary>
    public async Task<bool> Request()
    {
        var may = await UserNotificationListener.Current.RequestAccessAsync() == UserNotificationListenerAccessStatus.Allowed;
        Ask();
        return may;
    }

    public void Remove(Notice n)
    {
        all = all.Where(x => x.Id != n.Id).ToList();
        changed();
        if (!Demo.On) Try(() => UserNotificationListener.Current.RemoveNotification(n.Id));
    }

    public void Clear()
    {
        all = [];
        changed();
        if (!Demo.On) Try(UserNotificationListener.Current.ClearNotifications);
    }

    static void Try(Action act) { try { act(); } catch (Exception e) { Log.Error(e); } } // его могли убрать раньше нас

    public void Dispose() => timer.Dispose();
}
