namespace WindowsBar.Search;

/// <summary>Словарь сокращений. Имена - без издателя и версии, маленькими буквами, варианты через «|». Слова - без пробелов внутри.</summary>
static class NicknameList
{
    public static readonly (string Names, string Words)[] Apps =
    [
        // Общение
        ("discord|discord canary|discord ptb", "ds dc дс дис диск диско дискорд"),
        ("telegram|ayugram|64gram|unigram", "tg tgm тг тгшка телега телеграм телеграмм"),
        ("whatsapp|whatsapp beta", "wa ва вотсап ватсап вацап вотс"), ("viber", "вб вайбер"), ("skype", "скайп"), ("signal", "сигнал"),
        ("slack", "слак"), ("zoom|zoom workplace", "зум"), ("teams|teams classic", "тимс тимз"), ("teamspeak|teamspeak client", "ts тс тимспик"),
        ("vk messenger|vk мессенджер|вконтакте", "vk вк контакт"), ("max", "макс"),
        ("outlook|outlook classic|почта|mail", "mail почта аутлук"), ("thunderbird|mozilla thunderbird", "tb тб"),
        // Браузеры
        ("google chrome", "gc ch chr хр хром гугл google браузер browser"), ("edge", "ms эдж эдге edge"), ("firefox|mozilla firefox", "ff фф лиса файрфокс мозилла"),
        ("opera|opera gx|браузер opera|opera gx browser", "op gx оп опера гх"), ("yandex|яндекс браузер|yandex browser|яндекс.браузер", "yb ya яб яндекс"),
        ("brave", "брейв"), ("vivaldi", "вивальди"), ("tor browser", "tor тор"), ("arc", "арк"), ("dolphin anty", "da долфин дельфин антик"),
        // Разработка
        ("visual studio code|visual studio code - insiders", "vsc vscode code вск вскод"), ("visual studio", "vs вс студия"),
        ("webstorm", "ws вс вш вебшторм шторм"), ("pycharm", "pc пч пайчарм"), ("intellij idea", "ij idea идея иде"), ("phpstorm", "ps пхпшторм"),
        ("rider", "райдер"), ("goland", "gl голанд"), ("clion", "си"), ("datagrip", "dg дг датагрип"), ("android studio", "as ас андроидстудио"), ("cursor", "курсор"),
        ("windsurf", "виндсерф"), ("sublime text", "st сублайм"), ("notepad++", "npp np++ нпп"), ("postman", "pm пм постман"), ("insomnia", "инсомния"),
        ("docker", "dk докер"), ("github", "gh гх гитхаб"), ("git bash", "gb bash баш гит git"), ("gitkraken", "gk кракен"), ("fork", "форк"),
        ("dbeaver", "db бобер дбивер"), ("unity|unity hub", "юнити"), ("unreal engine", "ue анрил"), ("godot|godot engine", "годот"), ("python", "py пайтон питон"),
        ("node.js", "node нода"), ("figma", "fg фг фигма"), ("claude", "cl кл клод клауд"), ("chatgpt", "gpt cgpt гпт чатгпт чат"), ("filezilla", "fz фз файлзилла"),
        ("putty", "путти"), ("winscp", "scp"), ("virtualbox|oracle virtualbox|oracle vm virtualbox", "vb vbox вб вбокс"), ("vmware workstation pro|vmware workstation", "vm вм"),
        // Графика, видео, звук
        ("photoshop", "ps psd пс фш фотошоп"), ("illustrator", "ai аи илл иллюстратор"), ("after effects", "ae ае афтер"),
        ("premiere pro|premiere", "pr пр премьер премьера"), ("indesign", "id индизайн"), ("lightroom|lightroom classic", "lr лр лайтрум"),
        ("audition", "au ау аудишн"), ("media encoder", "me ame энкодер"), ("acrobat|acrobat reader", "pdf пдф акробат"), ("davinci resolve|davinci resolve studio", "dr др давинчи"),
        ("capcut", "cc кк капкат кепкат"), ("obs studio|obs", "obs обс"), ("blender", "bl блендер"), ("cinema 4d|cinema", "c4d ц4д синема"), ("3ds max", "3d max макс тридмакс"),
        ("autocad", "ac акад автокад"), ("fl studio", "fl фл"), ("ableton live|ableton", "аблетон"), ("audacity", "аудасити"),
        ("coreldraw", "корел"), ("krita", "крита"), ("vegas pro|vegas", "вегас"), ("vlc media player|vlc", "vlc влц"),
        ("spotify", "sp spot сп спот спотик спотифай музыка"), ("яндекс музыка|yandex music", "ym ям ямузыка"), ("itunes", "айтюнс тюнс"), ("icloud", "айклауд"),
        // Игры и магазины
        ("steam", "st ст стим"), ("epic games launcher|epic games", "eg egs ег егс эпик эпики"), ("battle.net|blizzard battle.net", "bn бн батлнет близзард"),
        ("ea|ea app|origin", "еа ориджин"), ("rockstar games launcher", "rg рокстар"), ("ubisoft connect|uplay", "uc убисофт юплей"), ("gog galaxy", "gog гог"),
        ("xbox", "хбокс иксбокс"), ("riot client", "rc риот"), ("faceit|faceit ac|faceit anti-cheat", "фейсит"), ("geforce now", "gfn гфн"),
        ("dota", "dota2 д2 дота дотка"), ("counter-strike|counter-strike: global offensive", "cs cs2 csgo кс кс2 ксго контра"), ("league of legends", "lol лол"),
        ("valorant", "val вал валорант"), ("world of warcraft", "wow вов"), ("world of tanks|мир танков", "wot вот танки"), ("overwatch", "ow ов овер"),
        ("apex legends", "al апекс"), ("fortnite", "fn фн форт фортнайт"), ("minecraft|minecraft launcher|tlauncher", "mc мк майн майнкрафт"), ("roblox|roblox player", "rb рб роблокс"),
        ("pubg|pubg: battlegrounds", "пабг пубг"), ("rust", "раст"), ("genshin impact", "gi геншин"), ("hearthstone", "hs хс хертстоун"),
        ("hearthstone deck tracker", "hdt хдт трекер"), ("cyberpunk", "cp cp77 кп кибер киберпанк"), ("escape from tarkov", "eft тарков"), ("rocket league", "rl рл"),
        ("grand theft auto v|gta v|grand theft auto v legacy|grand theft auto v enhanced", "gta gta5 gtav гта гта5"), ("red dead redemption", "rdr rdr2 рдр рдр2"),
        ("the witcher 3: wild hunt|the witcher", "tw3 ведьмак"), ("elden ring", "er элден"), ("baldur's gate", "bg3 бг3"),
        // Железо и сервис
        ("logitech g hub", "gh lgh ghub гхаб логитек"), ("nvidia app|geforce experience|nvidia geforce experience", "nv нв нвидиа geforce"), ("nvidia control panel|панель управления nvidia", "nvcp nv нвидиа"),
        ("msi afterburner", "ab аб афтербернер"), ("amneziavpn", "av впн vpn амнезия"), ("v2raytun", "v2 v2ray в2 в2рей впн vpn"), ("happ", "хап впн vpn"), ("outline", "аутлайн впн vpn"),
        ("anydesk", "ad ад энидеск"), ("teamviewer", "tv тв тимвьювер"), ("qbittorrent", "qb кб кубит торрент torrent"), ("utorrent web|utorrentclient|utorrent", "ut мюторрент торрент torrent"),
        ("winrar", "wr rar рар винрар"), ("7-zip file manager|7-zip", "7z зип zip"), ("wallpaper engine|wallpaper engine: движок обоев", "we обои"), ("sharex", "sx шарикс"),
        ("steam desktop authenticator|tradeonsda", "sda сда"), ("translucenttb", "ttb"), ("dualsensex", "dsx дуалсенс"), ("samsung magician", "sm магишн"),
        // Офис и заметки
        ("word", "wd ворд док doc"), ("excel", "xl xls ex эксель ексель таблицы"), ("powerpoint", "pp ppt пп ппт презентация"), ("onenote", "on ваннот"), ("access", "аксес"),
        ("onedrive", "od од вандрайв"), ("notion", "nt ноушен ноушн"), ("obsidian", "ob обс обсидиан"), ("anki", "анки"), ("evernote", "эвернот"), ("trello", "трелло"), ("to do", "todo туду задачи"),
        // Windows
        ("проводник|file explorer", "exp explorer пров файлы files мойкомпьютер"), ("командная строка|command prompt", "cmd кмд цмд консоль"),
        ("терминал|terminal|windows terminal", "wt term терм консоль console"), ("windows powershell|powershell", "pwsh posh пш повершелл"),
        ("диспетчер задач|task manager", "tm taskmgr дз таск таскменеджер"), ("редактор реестра|registry editor", "regedit reg реестр регедит"),
        ("панель управления|control panel", "cp control пу контрольпанель"), ("конфигурация системы|system configuration", "msconfig"), ("просмотр событий|event viewer", "eventvwr логи журнал"),
        ("монитор ресурсов|resource monitor", "resmon"), ("системный монитор|performance monitor", "perfmon"), ("сведения о системе|system information", "msinfo msinfo32"),
        ("очистка диска|disk cleanup", "cleanmgr"), ("оптимизация дисков", "dfrgui defrag дефраг дефрагментация"), ("управление компьютером|computer management", "compmgmt"),
        ("планировщик задач|task scheduler", "taskschd шедулер"), ("службы|services", "services сервисы"), ("средство проверки памяти windows", "mdsched memtest"),
        ("подключение к удаленному рабочему столу|remote desktop connection", "rdp mstsc рдп удаленка"), ("выполнить|run", "run ран"),
        ("калькулятор|calculator", "calc кальк калк"), ("блокнот|notepad", "np note notepad нотпад"), ("paint", "mspaint пэйнт паинт пеинт"), ("ножницы|snipping tool", "snip скрин скриншот снип screenshot"),
        ("настройки|параметры|settings", "settings параметры"), ("экранная клавиатура", "osk"), ("экранная лупа", "magnify зум"), ("таблица символов", "charmap"),
        ("фотографии|photos", "photos фото"), ("камера|camera", "cam веб вебка webcam"), ("звукозапись|voice recorder|sound recorder", "диктофон recorder"), ("часы|clock", "таймер будильник clock"),
        ("store|microsoft store", "магазин стор msstore"), ("безопасность windows|windows security", "defender дефендер защитник антивирус"), ("связь с телефоном|phone link", "телефон phone"),
        ("погода|weather", "weather"), ("календарь|calendar", "calendar"), ("карты|maps", "maps"),
    ];

    /// <summary>Сайты: открываем в браузере, если такой программы нет.</summary>
    public static readonly (string Title, string Address, string Words)[] Sites =
    [
        ("YouTube", "https://www.youtube.com", "yt ют ютуб ютюб youtube"), ("ВКонтакте", "https://vk.com", "vk вк вконтакте"),
        ("Telegram", "https://web.telegram.org", "tg тг"), ("Discord", "https://discord.com/app", "ds дс"), ("WhatsApp", "https://web.whatsapp.com", "wa ватсап вотсап"),
        ("GitHub", "https://github.com", "gh гх гитхаб github"), ("GitLab", "https://gitlab.com", "gl гитлаб gitlab"), ("Stack Overflow", "https://stackoverflow.com", "so стаковерфлоу стак"),
        ("MDN", "https://developer.mozilla.org", "mdn мдн"), ("npm", "https://www.npmjs.com", "npm нпм"), ("Can I use", "https://caniuse.com", "ciu caniuse"),
        ("Figma", "https://www.figma.com", "figma фигма"), ("ChatGPT", "https://chatgpt.com", "gpt chatgpt гпт чатгпт"), ("Claude", "https://claude.ai", "claude клод"), ("Notion", "https://www.notion.so", "notion ноушен"),
        ("Gmail", "https://mail.google.com", "gmail gm гмейл гмаил джимейл"), ("Google Диск", "https://drive.google.com", "gdrive гдиск гуглдиск"), ("Google Документы", "https://docs.google.com", "gdocs гдок гуглдок"),
        ("Google Таблицы", "https://sheets.google.com", "gsheets гтаблицы"), ("Google Переводчик", "https://translate.google.com", "gt переводчик translate"), ("Google Карты", "https://maps.google.com", "gmaps гкарты"),
        ("Яндекс Карты", "https://yandex.ru/maps", "якарты"), ("Яндекс Музыка", "https://music.yandex.ru", "ям ym"), ("Яндекс Почта", "https://mail.yandex.ru", "япочта"),
        ("Twitch", "https://www.twitch.tv", "твич twitch"), ("TikTok", "https://www.tiktok.com", "tt тт тикток tiktok"), ("Instagram", "https://www.instagram.com", "ig insta инст инста instagram"),
        ("X", "https://x.com", "тви твиттер twitter"), ("Reddit", "https://www.reddit.com", "реддит reddit"), ("Pinterest", "https://www.pinterest.com", "пин пинтерест pinterest"), ("LinkedIn", "https://www.linkedin.com", "линкедин linkedin"),
        ("Хабр", "https://habr.com", "хабр habr"), ("Википедия", "https://ru.wikipedia.org", "wiki вики википедия"), ("HeadHunter", "https://hh.ru", "hh хх"), ("Кинопоиск", "https://www.kinopoisk.ru", "кп кинопоиск"),
        ("Авито", "https://www.avito.ru", "авито avito"), ("Ozon", "https://www.ozon.ru", "озон ozon"), ("Wildberries", "https://www.wildberries.ru", "wb вб вайлдберриз"), ("Госуслуги", "https://www.gosuslugi.ru", "гу госуслуги"),
    ];
}
