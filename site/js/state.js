// Общее состояние страницы и простые события.
const saved = (() => { try { return JSON.parse(localStorage.getItem('liquid') ?? '{}'); } catch { return {}; } })();

export const state = {
  lang: 'en', theme: 'dark', scene: 'silk', height: 44, clear: 100, glass: true, color: false,
  volume: 60, songVolume: 80, bright: 100, wifi: true, bluetooth: true, song: 0, city: 0, bottom: 8, motion: 'smooth', idle: true, dive: true, over: false,
  showMusic: true, showWeather: true, showTongue: true, tongue: 0, showClaude: true, showLoad: true, showGpu: true, glassCover: false, wallpaper: true, plateGlass: 'clean', plate: 'classic', track: 'time', monitors: 'main', plateOn: 'main', mic: true, shuffle: false, repeat: false,
  bright2: 100, limit: true, wifiAt: 0, bluetoothAt: 0, unpinned: [], volumeKeys: true, blocks: ['music', 'apps', 'load', 'claude', 'status'],
  work: [{ app: 'code', on: true }, { site: 'github.com', on: true }, { app: 'photo', on: false }],
  // Эти строки настроек на сайте только показывают, что они есть.
  findCovers: false, allScreens: false, ownCalc: true, nativeBar: false, altTab: true, winTab: true, winV: true, peekPics: true, winKey: true, autostart: true, lightGlass: false, daily: false, seconds: false, weekday: true, date: true, ...saved,
};
const night = matchMedia('(prefers-color-scheme: dark)');
/** Тема на экране: «как в системе» уже разобрана. */
export const isDark = () => state.theme === 'system' ? night.matches : state.theme === 'dark';
night.addEventListener('change', () => { emit('state', {}); emit('dirty'); });
export const calm = matchMedia('(prefers-reduced-motion: reduce)');

const list = {};
export const on = (name, f) => (list[name] ??= []).push(f);
export const emit = (name, ...a) => list[name]?.forEach(f => f(...a));

export function set(change) {
  Object.assign(state, change);
  try { localStorage.setItem('liquid', JSON.stringify(state)); } catch { }
  emit('state', change); emit('dirty');
}

export const el = (tag, cls = '', html = '') => { const e = document.createElement(tag); if (cls) e.className = cls; if (html) e.innerHTML = html; return e; };
export const button = (cls, html, click, label) => {
  const b = el('button', cls, html); b.type = 'button'; if (label) b.ariaLabel = label; if (click) b.addEventListener('click', click); return b;
};
