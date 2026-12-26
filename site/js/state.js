// Общее состояние страницы и простые события.
const saved = (() => { try { return JSON.parse(localStorage.getItem('liquid') ?? '{}'); } catch { return {}; } })();

export const state = {
  lang: 'en', theme: 'dark', scene: 'silk', height: 44, clear: 100, glass: true, color: false,
  volume: 60, bright: 100, wifi: true, bluetooth: true, song: 0, ...saved,
};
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
