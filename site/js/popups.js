// Небольшие панели: календарь, превью окна, меню.
import { icons } from './icons.js';
import { t } from './words.js';
import { on, el, button, emit } from './state.js';
import { of, raise, peek, shown, close as shut } from './windows.js';
import { closePanel } from './panels.js';

/** Ползунок во всю строку, как в баре: белая заливка и значок на ней. */
export function slider(label, icon, value, min, max, change) {
  const e = el('label', 'slide', icon), i = el('input'); Object.assign(i, { type: 'range', min, max, value, ariaLabel: label });
  const paint = () => e.style.setProperty('--v', (i.value - min) / (max - min));
  i.addEventListener('input', () => { paint(); change(+i.value); }); paint(); e.append(i); e.refresh = v => { i.value = v; paint(); }; return e;
}

export function calendarPanel(p) {
  p.ariaLabel = t('clock');
  const lang = document.documentElement.lang, now = new Date(), first = lang === 'ru' ? 1 : lang === 'en' ? 0 : 1; let at = new Date(now.getFullYear(), now.getMonth(), 1);
  const head = el('header'), name = button('name', '', () => { at = new Date(now.getFullYear(), now.getMonth(), 1); show(); }), grid = el('div', 'month');
  const go = by => { at = new Date(at.getFullYear(), at.getMonth() + by, 1); show(); };
  head.append(name, button('ico', icons.up, () => go(-1), t('prev')), button('ico', icons.downArrow, () => go(1), t('nextMonth'))); p.append(head, grid); p.addEventListener('wheel', e => { e.preventDefault(); go(Math.sign(e.deltaY)); }, { passive: false });
  function show() {
    const s = at.toLocaleDateString(lang, { month: 'long', year: 'numeric' }); name.textContent = (s[0].toUpperCase() + s.slice(1)).replace(' г.', '');
    const lead = (at.getDay() - first + 7) % 7; let h = '';
    for (let i = 0; i < 7; i++) h += `<small>${new Date(2024, 0, 7 + first + i).toLocaleDateString(lang, { weekday: 'short' }).slice(0, 2)}</small>`;
    for (let i = 0; i < 42; i++) { const d = new Date(at.getFullYear(), at.getMonth(), 1 - lead + i); h += `<span class="${d.getMonth() !== at.getMonth() ? 'far' : ''}${d.toDateString() === now.toDateString() ? ' now' : ''}">${d.getDate()}</span>`; }
    grid.innerHTML = h;
  }
  show();
}

export function previewPanel(p, app) {
  p.ariaLabel = t(app); const w = of(app), k = Math.min(272 / w.w, 160 / w.h);
  const c = el('canvas'); c.width = Math.round(w.w * k * 2); c.height = Math.round(w.h * k * 2); c.style.width = c.width / 2 + 'px';
  const g = c.getContext('2d'); g.imageSmoothingQuality = 'high'; g.drawImage(w.canvas, 0, 0, c.width, c.height);
  const b = button('shot', `<span>${t(app + 'Title')}</span>`, () => { peek(null); raise(app); closePanel(); }); b.append(c); p.append(b, button('ico', icons.cross, () => { peek(null); shut(app); closePanel(); }, t('close')));
  b.addEventListener('pointerenter', () => shown(w) && peek(app)); b.addEventListener('pointerleave', () => peek(null));
}
/** Окошко после обновления: NewsDialog.cs, тексты те же, что в src/News. */
export function newsPanel(p, close) {
  const title = t('newsIn').replace('{0}', '2.6.0'), row = el('div', 'acts'); p.ariaLabel = title; p.append(el('h2', '', title));
  [icons.palette, icons.keyboard, icons.bell].forEach((icon, i) => { const [name, text] = t('news' + (i + 1)).split('|'); p.append(el('div', 'item', `${icon}<div><b>${name}</b><p>${text}</p></div>`)); });
  row.append(button('', t('newsAll'), () => { window.open('https://github.com/dushesmmm/liquid-taskbar-windows11/releases', '_blank', 'noopener'); close(); }), button('', t('newsOk'), close)); p.append(row);
}
on('panel', n => { if (!n?.startsWith('preview')) peek(null); });

export function menuPanel(p, close, rows) {
  p.role = 'menu';
  p.append(...rows.map(r => typeof r === 'string' ? el('div', 'head', r) : r ? Object.assign(button('row', '', () => { close(); r[1](); }), { textContent: r[0], role: r.length > 2 ? 'menuitemcheckbox' : 'menuitem', ariaChecked: r.length > 2 ? String(!!r[2]) : null }) : el('hr')));
  p.addEventListener('keydown', e => {
    const all = [...p.querySelectorAll('button')], i = all.indexOf(document.activeElement);
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); all[(i + (e.key === 'ArrowDown' ? 1 : -1) + all.length) % all.length].focus(); }
  });
  requestAnimationFrame(() => p.querySelector('button')?.focus({ preventScroll: true }));
}
