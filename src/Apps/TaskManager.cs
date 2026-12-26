using WindowsBar.Native;

namespace WindowsBar.Apps;

/// <summary>Диспетчер задач. Работает от администратора и сам вперёд не выходит, поэтому выводим его мы.</summary>
static class TaskManager
{
    const int WaitMs = 5000, StepMs = 50;

    static nint Window => Win32.FindWindowW("TaskManagerWindow", null) is var h && h != 0 && Win32.IsWindowVisible(h) ? h : 0;

    public static void Open()
    {
        if (Window is not 0 and var open) { AppActions.Activate(open); return; }
        Shell.Open("taskmgr.exe");
        Task.Run(async () =>
        {
            for (var t = 0; t < WaitMs; t += StepMs)
            {
                await Task.Delay(StepMs);
                if (Window is not 0 and var started) { AppActions.Activate(started); return; }
            }
        });
    }
}
