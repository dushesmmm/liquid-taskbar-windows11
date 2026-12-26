using Windows.UI.Composition;
using WindowsBar.Apps;

namespace WindowsBar.Bar;

/// <summary>Что открывает кнопка «Работа». Клик включает и выключает строку, правый клик двигает, меняет и удаляет.</summary>
sealed class WorkPanel : ListPanel
{
    enum Ask { None, New, Change, Folder }

    readonly BarWindow bar;
    readonly BarItem from;
    readonly List<WorkItem> items = WorkSet.Items;
    InputRow input = new("");
    Ask ask;
    int asked; // к какой строке относится поле
    bool wrong;

    public static void Open(BarWindow bar, BarItem from, GlassPopup instead) => new WorkPanel(bar, from, instead).Open();

    WorkPanel(BarWindow bar, BarItem from, GlassPopup instead)
        : base("Работа", "Открыть всё", bar.AnchorOf(from) with { Instead = instead }, "\uE710")
    {
        (this.bar, this.from) = (bar, from);
        if (items.Count == 0) Begin(Ask.New, 0);
        else Refresh();
    }

    protected override void Back() => QuickPanel.Open(bar, from, this);
    protected override void RightButton(Anchor at) => Begin(Ask.New, items.Count);

    protected override void More()
    {
        WorkSet.Start(bar.Services.Search.Apps);
        Close(false);
    }

    protected override void Refresh()
    {
        var rows = new List<ListRow>();
        for (var i = 0; i < items.Count; i++)
        {
            var (n, item) = (i, items[i]);
            if (ask == Ask.Change && asked == n) { rows.Add(Field); continue; }
            rows.Add(new(item.IsSite ? "\uE774" : item.IsPath ? "\uE8B7" : "\uECAA", item.Title, item.Note, item.On,
                () => { items[n] = item with { On = !item.On }; Save(); }, at => Menu(n, at)));
            if (ask == Ask.Folder && asked == n) rows.Add(Field);
        }
        if (ask == Ask.New) rows.Add(Field);
        if (wrong) rows.Add(new("\uE7BA", T("Не понял"), ask == Ask.Folder ? T("Такой папки нет") : T("Нужен адрес, папка или программа")));
        Show(rows);
        if (ask != Ask.None) Reveal(asked + (wrong ? 1 : 0));
    }

    static ListRow Field => new("", "", Input: true);

    void Menu(int n, Anchor at)
    {
        var item = items[n];
        List<MenuItem> menu = [];
        if (n > 0) menu.Add(new(T("Выше"), () => Move(n, n - 1)));
        if (n < items.Count - 1) menu.Add(new(T("Ниже"), () => Move(n, n + 1)));
        if (!item.IsSite && !item.IsPath) menu.Add(new(T("Папка проекта"), () => Begin(Ask.Folder, n, item.Folder ?? "")));
        else menu.Add(new(T("Изменить"), () => Begin(Ask.Change, n, item.Target)));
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
        (ask, asked, wrong) = (what, row, false);
        input = new(what == Ask.Folder ? T("Папка, например C:\\Projects\\site") : T("Сайт, папка или программа"), text: text);
        Refresh();
    }

    void Enter()
    {
        var text = input.Text.Trim().Trim('"');
        if (ask == Ask.Folder)
        {
            if (text.Length > 0 && !Path.Exists(text)) { wrong = true; Refresh(); return; }
            items[asked] = items[asked] with { Folder = text.Length == 0 ? null : text };
        }
        else
        {
            if (WorkSet.Parse(text, bar.Services.Search) is not { } item) { wrong = true; Refresh(); return; }
            if (ask == Ask.New) items.Add(item);
            else items[asked] = item with { On = items[asked].On };
        }
        Save();
    }

    protected override void DrawInput(ContainerVisual row) => input.Draw(row, new(RowWidth, Row), Look, Scale);

    protected override void ClickInput(float x)
    {
        if (input.Click(x, RowWidth)) Enter();
    }

    protected override void Char(char c)
    {
        if (ask == Ask.None || !input.Char(c, Hwnd)) return;
        wrong = false;
        Refresh();
    }

    protected override void Key(nint key)
    {
        if (ask == Ask.None) base.Key(key);
        else if (key == 0x0D) Enter();
        else if (input.Key(key)) Refresh();
    }

    protected override void Escape()
    {
        if (ask == Ask.None) { base.Escape(); return; }
        (ask, wrong) = (Ask.None, false);
        Refresh();
    }
}
