using WindowsBar.Graphics;

namespace WindowsBar.Bar;

// Где стоят блоки: порядок пользователь меняет мышью. Где стоит весь бар - BarWindow.Place.cs.
sealed partial class BarWindow
{
    IslandGroup? heldGroup;
    float heldX;

    (float Left, float Width) Span(Func<IslandGroup, float> size)
    {
        var width = groups.Sum(size) + (groups.Count - 1) * Metrics.Gap;
        return (LeftFor(Settings.Current.BarPlace, size, width), width);
    }

    void PlaceGroups()
    {
        var x = Now;
        var at = new List<float>();
        foreach (var g in groups)
        {
            at.Add(g == heldGroup ? heldX : x + g.Slide);
            x += g.Width + Metrics.Gap;
        }
        var goal = Span(g => g.TargetWidth);
        var left = MathF.Min(at.Min(), goal.Left) - 1;
        var right = MathF.Max(groups.Select((g, i) => at[i] + g.Width).Max(), goal.Left + goal.Width) + 1;
        // Линза тянет картинку от середины к краям, поэтому выше и ниже островка ей ничего не нужно.
        if (Traveling) (left, right) = (0, Long);
        float start = left * Scale, length = (right - left) * Scale, top = Metrics.ShadowRoom * Scale - 1, thick = Metrics.Height * Scale + 2;
        if (Edge.Upright) Backdrop?.SetView(top, thick, start, length); else Backdrop?.SetView(start, length, top, thick);
        for (var i = 0; i < groups.Count; i++) groups[i].Place(at[i]);
    }

    /// <summary>Блок, который можно тащить за эту кнопку. «Пуск» стоит на месте, внутри программ таскают сами программы.</summary>
    public IslandGroup? MovableBlock(BarItem item) =>
        groups.Find(g => g != appGroup && g.Name != "start" && g.Items.Contains(item));

    public void HoldBlock(IslandGroup g)
    {
        (heldGroup, heldX) = (g, g.X);
        Group.Children.Remove(g.Island.Root);
        Group.Children.InsertAtTop(g.Island.Root);
    }

    public void DragBlock(float x)
    {
        if (heldGroup is not { } held) return;
        heldX = Math.Clamp(x, 0, Long - held.Width);
        var middle = heldX + held.Width / 2;
        // Встаём после всех, чью середину прошли. Первое место занято «Пуском».
        var index = groups.Count(g => g != held && (g.Name == "start" || g.X - g.Slide + g.Width / 2 < middle));
        if (index != groups.IndexOf(held))
        {
            var before = groups.ToDictionary(g => g, g => g.X);
            groups.Remove(held);
            groups.Insert(index, held);
            var at = Now;
            foreach (var g in groups)
            {
                if (g != held) g.SlideFrom(before[g] - at);
                at += g.Width + Metrics.Gap;
            }
        }
        PlaceGroups();
    }

    public void DropBlock()
    {
        if (heldGroup is not { } held) return;
        var at = Now + groups.TakeWhile(g => g != held).Sum(g => g.Width + Metrics.Gap);
        held.SlideFrom(heldX - at);
        heldGroup = null;
        Layout();
        // Выключенные блоки тоже помнят своё место.
        var names = groups.ConvertAll(g => g.Name);
        foreach (var hiddenBlock in (Settings.Current.Blocks ?? []).Except(names).ToList()) names.Add(hiddenBlock);
        Settings.Current.Blocks = names;
        Settings.Current.Save();
        if (Screen.UseAll) BarHost.RequestRebuild(); // такой же порядок на других мониторах
    }

    /// <summary>Перенести программу на место, над которым её держат.</summary>
    public void DragApp(AppItem item, float x)
    {
        item.DragTo(Math.Clamp(x, Metrics.Pad, Metrics.Pad + (appGroup.Items.Count - 1) * Metrics.AppSlot));
        var index = (int)MathF.Round((item.X - Metrics.Pad) / Metrics.AppSlot);
        if (index != appGroup.Items.IndexOf(item)) services.Apps.Move(item.Entry, index);
    }

    public void Raise(BarItem item)
    {
        var all = appGroup.Island.Content.Children;
        all.Remove(item.Root);
        all.InsertAtTop(item.Root);
    }

    public void DropApp()
    {
        Layout();
        services.Apps.SavePins();
    }

    void SortBlocks()
    {
        if (Settings.Current.Blocks is not { } order) return;
        var sorted = groups.Where(g => order.Contains(g.Name)).OrderBy(g => order.IndexOf(g.Name)).ToList();
        // Блок, которого в сохранённом порядке нет, ставим после его обычного соседа.
        for (var i = 0; i < groups.Count; i++)
            if (!sorted.Contains(groups[i])) sorted.Insert(i == 0 ? 0 : sorted.IndexOf(groups[i - 1]) + 1, groups[i]);
        var start = sorted.Find(g => g.Name == "start")!;
        sorted.Remove(start);
        sorted.Insert(0, start);
        groups.Clear();
        groups.AddRange(sorted);
    }
}
