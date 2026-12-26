// Все слова страницы. Английский текст разделов лежит и в index.html, чтобы его видели поисковики.
import { state, set, emit } from './state.js';
import { page } from './page-words.js';

const ui = {
  en: {
    start: 'Start', music: 'Music', pause: 'Play or pause', nextSong: 'Next song', wifi: 'Wi-Fi', volume: 'Volume', weather: 'Weather', clock: 'Calendar', claude: 'Claude Code usage: 38%',
    folder: 'Files', web: 'Browser', code: 'Editor', photo: 'Photos', calc: 'Calculator',
    photoTitle: 'Mountains.jpg', codeTitle: 'bar.jsx - editor', webTitle: 'Plants - browser', folderTitle: 'Pictures', codeNote: 'one island, one idea', plants: 'House plants',
    folders: 'Documents|Pictures|Music|Videos', photos: 'Mountains|Sunset|Evening|Dawn|Fog|Ridge',
    find: 'Search apps and settings', nothing: 'Nothing found', copyResult: 'Enter copies the result', copied: 'Copied',
    open: 'Open', minimize: 'Minimize', close: 'Close window', closed: 'Not open', barSettings: 'Bar settings', changeWall: 'Change the wallpaper',
    bluetooth: 'Bluetooth', on: 'On', off: 'Off', home: 'Home', dark: 'Dark theme', brightness: 'Brightness',
    settings: 'Settings', wallpaper: 'Wallpaper', look: 'Look', height: 'Bar height', clear: 'Glass transparency', glass: 'Glass', color: 'Color icons', reset: 'Reset',
    today: 'Today', feels: 'Feels like 3°', wind: 'Wind 4 m/s', city: 'London', prev: 'Previous month', nextMonth: 'Next month', history: 'Last calculations',
    silk: 'Silk', liquid: 'Liquid color', peaks: 'Mountains', drops: 'Drops', aurora: 'Aurora', orbit: 'Orbit', reeded: 'Reeded glass', dunes: 'Dunes', everest: 'Everest',
  },
  ru: {
    start: 'Пуск', music: 'Музыка', pause: 'Играть или пауза', nextSong: 'Следующая песня', wifi: 'Wi-Fi', volume: 'Громкость', weather: 'Погода', clock: 'Календарь', claude: 'Лимит Claude Code: 38%',
    folder: 'Проводник', web: 'Браузер', code: 'Редактор', photo: 'Фото', calc: 'Калькулятор',
    photoTitle: 'Горы.jpg', codeTitle: 'bar.jsx - редактор', webTitle: 'Растения - браузер', folderTitle: 'Картинки', codeNote: 'один островок - одна мысль', plants: 'Растения для дома',
    folders: 'Документы|Картинки|Музыка|Видео', photos: 'Горы|Закат|Вечер|Рассвет|Туман|Хребет',
    find: 'Поиск программ и настроек', nothing: 'Ничего не нашлось', copyResult: 'Enter скопирует ответ', copied: 'Скопировано',
    open: 'Открыть', minimize: 'Свернуть', close: 'Закрыть окно', closed: 'Не открыто', barSettings: 'Настройки бара', changeWall: 'Сменить обои',
    bluetooth: 'Bluetooth', on: 'Вкл', off: 'Выкл', home: 'Дом', dark: 'Тёмная тема', brightness: 'Яркость',
    settings: 'Настройки', wallpaper: 'Обои', look: 'Вид', height: 'Высота бара', clear: 'Прозрачность стекла', glass: 'Стекло', color: 'Цветные значки', reset: 'Сбросить',
    today: 'Сегодня', feels: 'Ощущается как 3°', wind: 'Ветер 4 м/с', city: 'Лондон', prev: 'Прошлый месяц', nextMonth: 'Следующий месяц', history: 'Последние подсчёты',
    silk: 'Шёлк', liquid: 'Жидкий цвет', peaks: 'Горы', drops: 'Капли', aurora: 'Сияние', orbit: 'Орбита', reeded: 'Рифлёное стекло', dunes: 'Дюны', everest: 'Эверест',
  },
  zh: {
    start: '开始', music: '音乐', pause: '播放或暂停', nextSong: '下一首', wifi: 'Wi-Fi', volume: '音量', weather: '天气', clock: '日历', claude: 'Claude Code 用量：38%',
    folder: '文件', web: '浏览器', code: '编辑器', photo: '照片', calc: '计算器',
    photoTitle: '山.jpg', codeTitle: 'bar.jsx - 编辑器', webTitle: '植物 - 浏览器', folderTitle: '图片', codeNote: '一个小岛，一个想法', plants: '家居植物',
    folders: '文档|图片|音乐|视频', photos: '山|日落|傍晚|黎明|雾|山脊',
    find: '搜索应用和设置', nothing: '没有找到', copyResult: '按 Enter 复制结果', copied: '已复制',
    open: '打开', minimize: '最小化', close: '关闭窗口', closed: '未打开', barSettings: '任务栏设置', changeWall: '更换壁纸',
    bluetooth: '蓝牙', on: '已开启', off: '已关闭', home: '家', dark: '深色主题', brightness: '亮度',
    settings: '设置', wallpaper: '壁纸', look: '外观', height: '任务栏高度', clear: '玻璃透明度', glass: '玻璃', color: '彩色图标', reset: '重置',
    today: '今天', feels: '体感 3°', wind: '风速 4 米/秒', city: '伦敦', prev: '上个月', nextMonth: '下个月', history: '最近的计算',
    silk: '丝绸', liquid: '流动色彩', peaks: '群山', drops: '水滴', aurora: '极光', orbit: '轨道', reeded: '棱纹玻璃', dunes: '沙丘', everest: '珠穆朗玛峰',
  },
};

export const t = key => ui[state.lang][key] ?? key;
/** Слово на всех языках сразу: поиск понимает любой. */
export const everywhere = key => Object.values(ui).map(l => l[key]);

export function applyLang() {
  document.documentElement.lang = state.lang === 'zh' ? 'zh-CN' : state.lang;
  for (const e of document.querySelectorAll('[data-t]')) e.innerHTML = page[state.lang][e.dataset.t] ?? e.innerHTML;
  document.title = page[state.lang].title;
  for (const b of document.querySelectorAll('[data-lang]')) b.setAttribute('aria-pressed', b.dataset.lang === state.lang);
}
export function pickLang() {
  const asked = new URLSearchParams(location.search).get('lang') ?? localStorage.getItem('liquid-lang') ?? navigator.language.slice(0, 2);
  state.lang = ui[asked] ? asked : 'en';
}
export function setLang(lang) {
  try { localStorage.setItem('liquid-lang', lang); } catch { }
  set({ lang }); applyLang(); emit('lang');
}
