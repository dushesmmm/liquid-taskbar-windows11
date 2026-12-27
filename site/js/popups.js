// Небольшие панели: быстрые настройки, погода, календарь, превью окна, меню.
import { icons } from './icons.js';
import { t } from './words.js';
import { state, set, on, el, button, isDark, emit } from './state.js';
import { of, raise, peek, shown } from './windows.js';
import { closePanel, openPanel } from './panels.js';
import { openSettings, part, mute, launch } from './bar.js';
import { fresh, noticesPanel } from './notices.js';

/** Ползунок во всю строку, как в баре: белая заливка и значок на ней. */
export function slider(label, icon, value, min, max, change) {
  const e = el('label', 'slide', icon), i = el('input'); Object.assign(i, { type: 'range', min, max, value, ariaLabel: label });
  const paint = () => e.style.setProperty('--v', (i.value - min) / (max - min));
  i.addEventListener('input', () => { paint(); change(+i.value); }); paint(); e.append(i); e.refresh = v => { i.value = v; paint(); }; return e;
}

export function quickPanel(p) {
  p.ariaLabel = t('settings');
  const tile = (icon, name, isOn, note, change) => {
    const b = button('sw', `<i>${icon}</i><span><b>${name}</b><small></small></span>`, () => { change(); show(); });
    const show = () => { b.setAttribute('aria-pressed', isOn()); b.querySelector('small').textContent = note(); }; show(); return b;
  };
  const word = v => t(v ? 'on' : 'off'), grid = el('div', 'tiles');
  grid.append(tile(icons.wifi, 'Wi-Fi', () => state.wifi, () => state.wifi ? t('home') : t('off'), () => set({ wifi: !state.wifi })),
    tile(icons.bluetooth, t('bluetooth'), () => state.bluetooth, () => word(state.bluetooth), () => set({ bluetooth: !state.bluetooth })),
    tile(icons.volume, t('sound'), () => state.volume > 0, () => state.volume ? t('speakers') : t('off'), () => { mute(); level.refresh(state.volume); }),
    tile(icons.mic, t('mic'), () => state.mic, () => state.mic ? t('builtin') : t('off'), () => set({ mic: !state.mic })));
  const level = slider(t('volume'), icons.volume, state.volume, 0, 100, volume => set({ volume }));
  const small = el('div', 'smalls'), act = (icon, name, go) => { const b = button('', `${icon}<span>${name}</span>`, go); small.append(b); return b; };
  if (window.EyeDropper) act(icons.pipette, t('pipette'), () => { closePanel(); new EyeDropper().open().then(c => navigator.clipboard?.writeText(c.sRGBHex)).catch(() => { }); });
  act(icons.picture, t('wallpaper'), () => openSettings('wallpaper'));
  const dark = act(icons.moon, t('darkOne'), () => { set({ theme: isDark() ? 'light' : 'dark' }); dark.setAttribute('aria-pressed', isDark()); emit('did', 'theme'); }); dark.setAttribute('aria-pressed', isDark());
  act(icons.pulseBox, t('manager'), () => { closePanel(); launch('tasks'); });
  p.append(grid, slider(t('brightness'), icons.sun, state.bright, 20, 100, bright => set({ bright })), level, small);
  const foot = el('div', 'foot'), bell = button('ico bell' + (fresh() ? ' new' : ''), icons.bell, () => openPanel('notices', part('status'), q => noticesPanel(q, () => openPanel('quick', part('status'), quickPanel))), t('notices'));
  foot.append(bell, button('ico', icons.gear, () => openSettings(), t('barSettings'))); p.append(foot);
}

export function calendarPanel(p) {
  p.ariaLabel = t('clock');
  const lang = document.documentElement.lang, now = new Date(), first = lang === 'ru' ? 1 : lang === 'en' ? 0 : 1; let at = new Date(now.getFullYear(), now.getMonth(), 1);
  const head = el('header'), name = el('b'), grid = el('div', 'month');
  const go = by => { at = new Date(at.getFullYear(), at.getMonth() + by, 1); show(); };
  head.append(name, button('ico', icons.chevron, () => go(-1), t('prev')), button('ico', icons.right, () => go(1), t('nextMonth'))); p.append(head, grid);
  function show() {
    const s = at.toLocaleDateString(lang, { month: 'long', year: 'numeric' }); name.textContent = s[0].toUpperCase() + s.slice(1);
    const lead = (at.getDay() - first + 7) % 7; let h = '';
    for (let i = 0; i < 7; i++) h += `<small>${new Date(2024, 0, 7 + first + i).toLocaleDateString(lang, { weekday: 'short' }).slice(0, 2)}</small>`;
    for (let i = 0; i < 42; i++) { const d = new Date(at.getFullYear(), at.getMonth(), 1 - lead + i); h += `<span class="${d.getMonth() !== at.getMonth() ? 'far' : ''}${d.toDateString() === now.toDateString() ? ' now' : ''}">${d.getDate()}</span>`; }
    grid.innerHTML = h;
  }
  show();
}

export function previewPanel(p, app) {
  p.ariaLabel = t(app); const w = of(app), k = Math.min(230 / w.w, 150 / w.h);
  const c = el('canvas'); c.width = Math.round(w.w * k * 2); c.height = Math.round(w.h * k * 2); c.style.width = c.width / 2 + 'px';
  const g = c.getContext('2d'); g.imageSmoothingQuality = 'high'; g.drawImage(w.canvas, 0, 0, c.width, c.height);
  const b = button('shot', `<span>${t(app + 'Title')}</span>`, () => { peek(null); raise(app); closePanel(); }); b.append(c); p.append(b);
  b.addEventListener('pointerenter', () => shown(w) && peek(app)); b.addEventListener('pointerleave', () => peek(null));
}
on('panel', n => { if (!n?.startsWith('preview')) peek(null); });

export function menuPanel(p, close, rows) {
  p.role = 'menu';
  p.append(...rows.map(r => r ? Object.assign(button('row', '', () => { close(); r[1](); }), { textContent: r[0], role: r.length > 2 ? 'menuitemcheckbox' : 'menuitem', ariaChecked: r.length > 2 ? String(!!r[2]) : null }) : el('hr')));
  p.addEventListener('keydown', e => {
    const all = [...p.querySelectorAll('button')], i = all.indexOf(document.activeElement);
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); all[(i + (e.key === 'ArrowDown' ? 1 : -1) + all.length) % all.length].focus(); }
  });
  requestAnimationFrame(() => p.querySelector('button').focus({ preventScroll: true }));
}
