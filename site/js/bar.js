// Бар: островки, значки, клики, колесо. Стекла тут нет, только содержимое; границы островков читает main.js.
import { icons, apps } from './icons.js';
import { t } from './words.js';
import { state, set, on, emit, el, button } from './state.js';
import { cover } from './pictures.js';
import * as sound from './sound.js';
import * as wins from './windows.js';
import { openPanel, closePanel, current, place } from './panels.js';
import { startPanel } from './start.js';
import { calcPanel } from './calc.js';
import { quickPanel, weatherPanel, calendarPanel, previewPanel, menuPanel } from './popups.js';
import { settingsPanel } from './settings.js';
import { dragIcons } from './reorder.js';

export let bar;
const parts = {}, dips = new Map(); // островок -> {y, v}
let bars = [], still = false;

export function buildBar(root) {
  bar = root; bar.innerHTML = '';
  const isle = (name, ...kids) => { const e = el('div', 'isle ' + name); e.append(...kids); bar.append(e); return parts[name] = e; };
  const b = (name, html, click) => { const x = button('it ' + name, html, click, t(name)); parts[name + 'B'] = x; return x; };

  isle('start', b('startB', icons.start, () => openStart()));
  parts.startB = parts.start.firstChild; parts.startB.ariaLabel = t('start');

  parts.song = button('it song', '<i></i><span><b></b><small></small></span>', () => { sound.next(); }, t('nextSong'));
  parts.pulse = button('it pulse', '<i></i>'.repeat(5), () => sound.toggle(), t('pause'));
  isle('music', parts.song, parts.pulse); bars = [...parts.pulse.children];

  const list = ['folder', 'web', 'code', 'photo', 'calc'].map(app => {
    const x = button('it appb', apps[app] + '<u></u>', () => { clearTimeout(hoverTimer); clickApp(app, x); }, t(app)); x.dataset.app = app;
    x.addEventListener('pointerenter', e => e.pointerType === 'mouse' && hover(app, x)); x.addEventListener('pointerleave', unhover);
    return x;
  });
  isle('apps', ...list); dragIcons(parts.apps, () => { clearTimeout(hoverTimer); if (current()?.startsWith('preview')) closePanel(); });

  const ring = el('div', 'it ring', `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="12" cy="12" r="9.5" opacity=".3"/><path d="M12 2.5a9.5 9.5 0 0 1 6.5 16.4"/></svg>${icons.claude}`);
  ring.title = t('claude'); isle('claude', ring);

  const status = [b('wifi', icons.wifi, () => quick()), b('volume', icons.volume, () => quick()),
    b('weather', icons.cloud + '<span>6°</span>', () => openPanel('weather', parts.weatherB, weatherPanel)),
    b('clock', '<span><b></b><small></small></span>', () => openPanel('calendar', parts.clockB, calendarPanel))];
  isle('status', ...status);
  parts.volumeB.addEventListener('wheel', e => { e.preventDefault(); set({ volume: Math.min(100, Math.max(0, state.volume - Math.sign(e.deltaY) * 4)) }); tip(parts.volumeB, state.volume + '%'); }, { passive: false });

  bar.addEventListener('contextmenu', menu);
  refresh(); tick();
}

const quick = () => openPanel('quick', parts.status, quickPanel);
export const openStart = text => openPanel('startmenu', parts.startB, (p, close) => startPanel(p, close, text));
export const openSettings = () => { closePanel(); return openPanel('settings', bar, settingsPanel, { x: bar.closest('.desk').clientWidth / 2 }); };
export const openPreview = app => openPanel('preview:' + app, icon(app), p => previewPanel(p, app), { hover: true });
export const icon = app => parts.apps.querySelector(`[data-app=${app}]`);
export const islands = () => bar ? [...bar.querySelectorAll('.isle')].filter(e => e.offsetWidth) : [];

/** Запустить программу по имени: из «Пуска», поиска и меню. */
export function launch(app) { if (app === 'calc') { closePanel(); openPanel('calc', icon('calc'), calcPanel); } else wins.raise(app); }
function clickApp(app, x) {
  if (app === 'calc') return void openPanel('calc', x, calcPanel);
  if (current()?.startsWith('preview')) closePanel();
  wins.toggle(app);
}

let hoverTimer, leaveTimer;
function hover(app, x) {
  clearTimeout(leaveTimer); clearTimeout(hoverTimer);
  if (!wins.isOpen(app)) { if (current()?.startsWith('preview')) leaveTimer = setTimeout(closePanel, 120); return; }
  const now = current(); if (now && !now.startsWith('preview')) return;
  hoverTimer = setTimeout(() => openPanel('preview:' + app, x, p => {
    previewPanel(p, app); p.addEventListener('pointerenter', () => clearTimeout(leaveTimer)); p.addEventListener('pointerleave', unhover);
  }, { hover: true }), now ? 60 : 320);
}
function unhover() { clearTimeout(hoverTimer); clearTimeout(leaveTimer); leaveTimer = setTimeout(() => { if (current()?.startsWith('preview')) closePanel(); }, 260); }

function menu(e) {
  e.preventDefault(); clearTimeout(hoverTimer);
  const x = e.target.closest('[data-app]'), app = x?.dataset.app;
  const rows = [[t('barSettings'), openSettings]];
  if (app) {
    const w = wins.of(app); rows.unshift(null);
    if (w?.open) rows.unshift([t('close'), () => wins.close(app)]);
    rows.unshift(w && wins.shown(w) ? [t('minimize'), () => wins.lower(app)] : [t('open'), () => launch(app)]);
  }
  closePanel();
  openPanel('menu', x ?? e.target.closest('.isle') ?? bar, (p, close) => menuPanel(p, close, rows), app ? {} : { x: e.clientX ? e.clientX - bar.closest('.desk').getBoundingClientRect().left : undefined });
}

let tipTimer;
function tip(anchor, text) {
  parts.tip ??= el('div', 'tip'); bar.append(parts.tip); parts.tip.textContent = text;
  parts.tip.style.left = anchor.getBoundingClientRect().left + anchor.offsetWidth / 2 - bar.getBoundingClientRect().left + 'px';
  parts.tip.classList.add('on'); clearTimeout(tipTimer); tipTimer = setTimeout(() => parts.tip.classList.remove('on'), 900);
}

/** Переписать всё, что зависит от состояния. */
export function refresh() {
  if (!bar) return;
  const s = sound.song();
  parts.song.querySelector('b').textContent = s.title; parts.song.querySelector('small').textContent = s.artist;
  parts.song.ariaLabel = `${s.title} ${s.artist}. ${t('nextSong')}`; parts.weatherB.ariaLabel = '6° ' + t('weather');
  parts.song.querySelector('i').replaceChildren(cover(s.c, 96));
  parts.volumeB.querySelector('svg').outerHTML = state.volume ? icons.volume : icons.mute;
  parts.wifiB.style.opacity = state.wifi ? '' : .45;
  const front = wins.active();
  for (const x of parts.apps.children) { const w = wins.of(x.dataset.app); x.classList.toggle('open', !!w?.open); x.classList.toggle('front', !!w && w === front); }
}
export function tick() {
  if (!bar) return;
  const d = new Date(), lang = document.documentElement.lang || 'en';
  parts.clockB.querySelector('b').textContent = d.toLocaleTimeString(lang, { hour: '2-digit', minute: '2-digit', hour12: false });
  parts.clockB.querySelector('small').textContent = d.toLocaleDateString(lang, { weekday: 'short', day: 'numeric' });
  parts.clockB.ariaLabel = [...parts.clockB.querySelectorAll('b,small')].map(e => e.textContent).join(' ') + ' ' + t('clock');
}
export function showPulse(p) {
  const quiet = !sound.isPlaying(); if (quiet && still) return; still = quiet;
  bars.forEach((x, i) => x.style.transform = `scaleY(${(.2 + .8 * Math.min(1, p.bars[i])).toFixed(2)})`);
}

on('splash', app => { const i = icon(app)?.closest('.isle'); if (i) dips.set(i, { y: 0, v: 90 }); });
/** Островок проседает, когда в него входит окно. */
export function stepDips(dt) {
  for (const [e, d] of dips) {
    for (let left = Math.min(dt, .05); left > 0; left -= .004) { const h = Math.min(left, .004); d.v += (-d.y * 520 - d.v * 24) * h; d.y += d.v * h; }
    if (Math.abs(d.y) < .05 && Math.abs(d.v) < 1) { e.style.transform = ''; dips.delete(e); } else e.style.transform = `translateY(${d.y.toFixed(2)}px)`;
  }
  return dips.size > 0;
}
on('state', () => { refresh(); requestAnimationFrame(() => place()); }); on('windows', refresh); on('song', refresh);
