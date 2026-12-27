using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Search;

namespace WindowsBar.Bar;

/// <summary>Что открывает кнопка «Работа». Клик включает и выключает строку, три точки двигают, меняют и удаляют.
/// Плюс открывает поиск: печатаешь, а он на ходу предлагает вкладку, программу или папку.</summary>
sealed class WorkPanel : ListPanel
{
    enum Ask { None, New, Change, Folder, Name }
    const int MaxFound = 5;

    readonly BarWindow bar;
    readonly BarItem from;
    readonly List<WorkItem> items = WorkSet.Items;
    InputRow input = new("");
    List<FoundFile> files = [];
    Ask ask;
    int asked; // какую строку меняем
    bool wrong, reading;

    Engine Search => bar.Services.Search;
    /// <summary>Ищем, что открыть. Остальной список на это время уходит.</summary>
    bool Finding => ask is Ask.New or Ask.Change;

    public static void Open(BarWindow bar, BarItem from, GlassPopup instead) => new WorkPanel(bar, from, instead).Open();

    WorkPanel(BarWindow bar, BarItem from, GlassPopup instead)
        : base("Работа", "Открыть всё сейчас", bar.AnchorOf(from) with { Instead = instead }, "\uE710")
    {
        (this.bar, this.from) = (bar, from);
        Search.Refresh(() => Post(Refresh)); // программы могли ещё не прочитаться
        if (items.Count == 0) Begin(Ask.New, 0);
        else Refresh();
    }

    protected override void Back()
    {
        if (ask == Ask.None || items.Count == 0) QuickPanel.Open(bar, from, this);
        else Escape();
    }

    protected override void RightButton(Anchor at) => Begin(Ask.New, items.Count);

    protected override void More()
    {
        WorkSet.Start(Search.Apps);
        Close(false);
    }

    protected override void Refresh()
    {
        if (Finding) { Show([new("", "", Input: true), .. Offers()]); return; }
        var rows = new List<ListRow>();
        for (var i = 0; i < items.Count; i++)
        {
            var (n, item) = (i, items[i]);
            if (ask == Ask.Name && asked == n) { rows.Add(new("", "", Input: true)); continue; }
            var icon = item.App(Search.Apps) is { } app ? IconOf(app) : null;
            rows.Add(new(icon != null ? "" : item.IsSite ? "\uE774" : item.IsPath ? "\uE8B7" : "\uECAA", item.Title, item.Note, item.On,
                () => { items[n] = item with { On = !item.On }; Save(); }, at => Menu(n, at), Icon: icon, Dots: true));
            if (ask != Ask.Folder || asked != n) continue;
            rows.Add(new("", "", Input: true));
            if (wrong) rows.Add(new("\uE7BA", T("Такой папки нет"), T("Скопируй путь из проводника и вставь сюда")));
        }
        if (ask == Ask.None) rows.Add(new("\uE710", T("Добавить"), T("Вкладку, программу или папку"), Do: () => Begin(Ask.New, items.Count)));
        Show(rows);
        if (ask != Ask.None) Reveal(asked + 1);
    }

    /// <summary>Что можно добавить по тому, что напечатано. Пусто - подсказываем, что сюда писать.</summary>
    List<ListRow> Offers()
    {
        var text = input.Text.Trim().Trim('"');
        if (text.Length == 0) return
        [
            new("\uE774", T("Вкладка в браузере"), T("Вставь ссылку или напиши github.com")),
            new("\uECAA", T("Программа"), T("Начни писать название: фотошоп")),
            new("\uE8B7", T("Папка или файл"), T("Напиши название или вставь путь")),
        ];
        var rows = new List<ListRow>();
        void Add(string glyph, string title, string note, WorkItem item, CompositionBrush? icon = null) =>
            rows.Add(new(icon != null ? "" : glyph, title, note, Do: () => Choose(item), Icon: icon));

        if (text.Length > 2 && text[1] == ':')
        {
            if (Path.Exists(text)) Add("\uE8B7", text, Directory.Exists(text) ? T("Папка") : T("Файл"), new(text, null, true));
        }
        else if (WorkSet.Address(text) is { } address) Add("\uE774", WorkItem.Short(address), T("Открыть новую вкладку"), new(address, null, true));
        foreach (var r in Search.Quick(text).Where(r => r.Kind is Kind.App or Kind.Web).Take(MaxFound))
            if (r.App is { } app) Add("\uECAA", app.Name, T("Программа"), new(WorkSet.NameOf(app), null, true), IconOf(app));
            else Add("\uE774", r.Title, T("Открыть новую вкладку") + ": " + r.Note, new(r.Launch, null, true, r.Title));
        foreach (var f in files) Add(f.IsFolder ? "\uE8B7" : "\uE8A5", Path.GetFileName(f.Path), (f.IsFolder ? T("Папка") : T("Файл")) + ": " + Path.GetDirectoryName(f.Path), new(f.Path, null, true));
        if (rows.Count == 0) rows.Add(new("\uE721", T("Ничего не нашлось"), T("Для сайта вставь ссылку целиком")));
        return rows;
    }

    // Значки читаются с диска, поэтому по одному и между нажатиями клавиш.
    CompositionBrush? IconOf(Pin app)
    {
        if (Icons.Cached(app, Look, Scale) is { } ready) return ready;
        if (reading) return null;
        reading = true;
        Post(() => { Icons.Get(app, Look, Scale); reading = false; Refresh(); });
        return null;
    }

    void Choose(WorkItem item)
    {
        if (ask == Ask.New) items.Add(item);
        else items[asked] = item with { On = items[asked].On, Name = items[asked].Name ?? item.Name };
        Save();
        Reveal(ask == Ask.New ? items.Count : asked);
    }

    void Menu(int n, Anchor at)
    {
        var item = items[n];
        List<MenuItem> menu = [];
        if (n > 0) menu.Add(new(T("Выше"), () => Move(n, n - 1)));
        if (n < items.Count - 1) menu.Add(new(T("Ниже"), () => Move(n, n + 1)));
        menu.Add(new(T("Назвать по-своему"), () => Begin(Ask.Name, n, item.Name ?? "")));
        if (!item.IsSite && !item.IsPath) menu.Add(new(T("Папка проекта"), () => Begin(Ask.Folder, n, item.Folder ?? "")));
        menu.Add(new(T("Изменить"), () => Begin(Ask.Change, n, item.Target)));
        menu.Add(new(T("Удалить"), () => { items.RemoveAt(n); Save(); }));
        GlassMenu.Open(menu, at);
    }

    void Move(int a, int b)
    {
        (items[a], items[b]) = (items[b], items[a]);
        Save();
    }

    void Save()
    {
        (ask, wrong) = (Ask.None, false);
        WorkSet.Items = items;
        Refresh();
    }

    void Begin(Ask what, int row, string text = "")
    {
        (ask, asked, wrong, files) = (what, row, false, []);
        input = new(what switch { Ask.Folder => T("Папка, например C:\\Projects\\site"), Ask.Name => items[row].Title, _ => T("Что открывать?") },
            text: text, glyph: Finding ? "\uE721" : "\uE72A");
        if (Finding) ScrollTo(0);
        Edited();
    }

    /// <summary>Текст изменился: первое предложение сразу выбрано, хватит Enter.</summary>
    void Edited()
    {
        wrong = false;
        if (!Finding) { Refresh(); return; }
        var text = input.Text;
        files = [];
        Refresh();
        Select(1);
        Search.FindFiles(text, f => Post(() =>
        {
            if (!Finding || input.Text != text || f.Count == 0) return;
            files = f;
            var first = input.Text.Trim().Length > 0;
            Refresh();
            if (first) Select(1);
        }));
    }

    void Enter()
    {
        var text = input.Text.Trim().Trim('"');
        if (ask == Ask.Folder)
        {
            if (text.Length > 0 && !Path.Exists(text)) { wrong = true; Refresh(); return; }
            items[asked] = items[asked] with { Folder = text.Length == 0 ? null : text };
        }
        else items[asked] = items[asked] with { Name = text.Length == 0 ? null : text.Replace('|', ' ') };
        Save();
    }

    protected override void DrawInput(ContainerVisual row) => input.Draw(row, new(RowWidth, Row), Look, Scale);

    protected override void ClickInput(float x)
    {
        if (input.Click(x, RowWidth) && !Finding) Enter();
    }

    protected override void Char(char c)
    {
        if (ask != Ask.None && input.Char(c, Hwnd)) Edited();
    }

    protected override void Key(nint key)
    {
        if (ask == Ask.None || Finding && key is 0x0D or 0x26 or 0x28) base.Key(key);
        else if (key == 0x0D) Enter();
        else if (key == 0x2E && input.Key(key)) Edited();
        else if (input.Key(key)) Refresh();
    }

    protected override void Escape()
    {
        if (ask == Ask.None || items.Count == 0) { base.Escape(); return; }
        (ask, wrong) = (Ask.None, false);
        Refresh();
    }
}
