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
import { calendarPanel, previewPanel, menuPanel, newsPanel } from './popups.js';
import { quickPanel } from './quick.js';
import { claudeRing, claudePanel } from './claude.js';
import { weatherPanel, weather, degrees, cityRows } from './weather.js';
import { load, netPanel } from './load.js';
import { songPanel } from './song.js';
import { showMenu } from './menus.js';
import { settingsPanel, settingsSpot } from './settings.js';
import { dragIcons, dragBlocks } from './reorder.js';

export let bar;
const parts = {}, dips = new Map(); // островок -> {y, v}
let bars = [], still = false;

export function buildBar(root) {
  bar = root; bar.innerHTML = '';
  const isle = (name, ...kids) => { const e = el('div', 'isle ' + name); e.append(...kids); bar.append(e); return parts[name] = e; };
  const b = (name, html, click) => { const x = button('it ' + name, html, click, t(name)); parts[name + 'B'] = x; return x; };

  isle('start', b('startB', icons.start, () => openStart()));
  parts.startB = parts.start.firstChild; parts.startB.ariaLabel = t('start');

  parts.song = button('it song', '<i></i><span><b></b><small></small></span>', () => songOpen());
  hovering(parts.song, 'preview:song', songPanel);
  parts.pulse = button('it pulse', '<i></i>'.repeat(5), () => sound.toggle(), t('pause'));
  isle('music', parts.song, parts.pulse); bars = [...parts.pulse.children];

  const list = ['folder', 'web', 'code', 'photo', 'calc', 'tasks'].map(app => {
    const x = button('it appb', apps[app] + '<u></u>', () => { clearTimeout(hoverTimer); clickApp(app, x); }, t(app)); x.dataset.app = app;
    x.addEventListener('pointerenter', e => e.pointerType === 'mouse' && hover(app, x)); x.addEventListener('pointerleave', unhover);
    return x;
  });
  isle('apps', ...list); dragIcons(parts.apps, () => { clearTimeout(hoverTimer); if (current()?.startsWith('preview')) closePanel(); });

  // Под курсором звёздочка уходит в точку, на её месте вырастает процент. Клик показывает числа.
  const ring = b('claude', claudeRing(), () => openPanel('menu:claude', parts.claudeB, claudePanel));
  isle('load', ...['cpu', 'memory', 'gpu'].map(k => { const x = b(k, icons[k] + '<span></span>', () => launch('tasks')); x.classList.add('num'); return x; })); isle('claude', ring);

  const status = [b('wifi', icons.wifi, () => quick(parts.wifiB)), b('volume', icons.volume + '<span></span>', () => quick(parts.volumeB)),
    b('weather', icons.cloud + '<span></span>', () => openPanel('weather', parts.weatherB, weatherPanel)),
    b('tongue', '<span></span>', () => set({ tongue: 1 - state.tongue })),
    b('clock', '<span><b></b><small></small></span>', () => openPanel('calendar', parts.clockB, calendarPanel))];
  isle('status', ...status);
  parts.volumeB.addEventListener('wheel', e => { e.preventDefault(); set({ volume: Math.min(100, Math.max(0, state.volume - Math.sign(e.deltaY) * 4)) }); emit('did', 'volume'); }, { passive: false });
  parts.volumeB.addEventListener('auxclick', e => e.button === 1 && mute());
  hovering(parts.wifiB, 'preview:net', netPanel);

  bar.addEventListener('contextmenu', e => { clearTimeout(hoverTimer); showMenu(e, bar); });
  for (const n of state.blocks) if (parts[n]) bar.append(parts[n]);
  dragBlocks(bar, () => { clearTimeout(hoverTimer); closePanel(); }, () => { state.blocks = [...bar.children].map(e => Object.keys(parts).find(k => parts[k] === e)).filter(k => k !== 'start'); set({ blocks: state.blocks }); });
  refresh(); tick(); numbers();
}

const quick = at => openPanel('quick', at, p => quickPanel(p, at));
export const openStart = text => openPanel('startmenu', parts.startB, (p, close) => startPanel(p, close, text), { spot: (d, e) => ({ x: (d.width - e.offsetWidth) / 2, y: Math.max(12, (d.height - e.offsetHeight) / 2) }) });
export const openSettings = page => { closePanel(); return openPanel('settings', bar, (p, close) => settingsPanel(p, close, typeof page === 'string' ? page : undefined), { x: bar.closest('.desk').clientWidth / 2, spot: settingsSpot }); };
/** Языки ввода для показа: английский и язык страницы, у английской страницы второй - русский. */
export const tongues = () => [['EN', 'English'], state.lang === 'zh' ? ['ZH', '中文'] : ['RU', 'Русский']];
/** «Что нового» посреди стола, как в программе после обновления. */
export const openNews = () => { closePanel(); openPanel('news', bar, newsPanel, { spot: (d, e) => ({ x: (d.width - e.offsetWidth) / 2, y: Math.max(12, (d.height - e.offsetHeight) / 2) }) }); };
/** Выбор города: из настроек, как в программе. */
export const openCities = () => { closePanel(); openPanel('menu', parts.weatherB.offsetWidth ? parts.weatherB : bar, (p, close) => menuPanel(p, close, cityRows())); };
export const openPreview = app => openPanel('preview:' + app, icon(app), p => previewPanel(p, app), { hover: true });
export const icon = app => parts.apps.querySelector(`[data-app=${app}]`);
/** Кнопка или островок по имени: нужна обучению. */
export const part = name => parts[name + 'B'] ?? parts[name];
export const mute = () => { if (state.volume) loud = state.volume; set({ volume: state.volume ? 0 : loud }); };
const songOpen = () => { if (current() !== 'preview:song') openPanel('preview:song', parts.song, songPanel); };
let loud = 60;
export const islands = () => bar ? [...bar.querySelectorAll('.isle')].filter(e => e.offsetWidth) : [];

/** Запустить программу по имени: из «Пуска», поиска и меню. */
export function launch(app) { if (app === 'calc') { closePanel(); openPanel('calc', icon('calc').offsetWidth ? icon('calc') : bar, calcPanel); } else wins.raise(app); }
function clickApp(app, x) {
  if (app === 'calc') return void openPanel('calc', x, calcPanel);
  if (current()?.startsWith('preview')) closePanel();
  wins.toggle(app);
}

let hoverTimer, leaveTimer;
function hover(app, x) {
  clearTimeout(leaveTimer); clearTimeout(hoverTimer);
  if (!wins.isOpen(app)) { if (current()?.startsWith('preview')) leaveTimer = setTimeout(closePanel, 120); return; }
  soon(x, 'preview:' + app, p => previewPanel(p, app));
}
/** Панель, которая открывается наведением и уходит вместе с мышью. */
function hovering(x, name, build) {
  x.addEventListener('pointerenter', e => { if (e.pointerType !== 'mouse') return; clearTimeout(leaveTimer); clearTimeout(hoverTimer); soon(x, name, build); });
  x.addEventListener('pointerleave', unhover);
}
function soon(x, name, build) {
  const now = current(); if (now === name || now && !now.startsWith('preview')) return;
  hoverTimer = setTimeout(() => openPanel(name, x, p => {
    build(p); p.addEventListener('pointerenter', () => clearTimeout(leaveTimer)); p.addEventListener('pointerleave', unhover);
  }, { hover: true }), now ? 60 : 320);
}
function unhover() { clearTimeout(hoverTimer); clearTimeout(leaveTimer); leaveTimer = setTimeout(() => { if (current()?.startsWith('preview')) closePanel(); }, 260); }

/** Переписать всё, что зависит от состояния. */
export function refresh() {
  if (!bar) return;
  const s = sound.song();
  parts.song.querySelector('b').textContent = s.title; parts.song.querySelector('small').textContent = s.artist;
  parts.song.ariaLabel = `${s.title}, ${s.artist}`; parts.weatherB.ariaLabel = degrees() + ' ' + t('weather');
  parts.weatherB.querySelector('svg').outerHTML = icons[weather().icon]; parts.weatherB.querySelector('span').textContent = degrees();
  parts.music.hidden = !state.showMusic; parts.weatherB.hidden = !state.showWeather; parts.claude.hidden = !state.showClaude;
  const [code, name] = tongues()[state.tongue]; parts.tongueB.hidden = !state.showTongue; parts.tongueB.querySelector('span').textContent = code; parts.tongueB.ariaLabel = `${t('tongue')}: ${name}`;
  parts.cpuB.hidden = parts.memoryB.hidden = !state.showLoad; parts.gpuB.hidden = !state.showGpu; parts.load.hidden = !state.showLoad && !state.showGpu;
  parts.volumeB.querySelector('span').textContent = state.volume; parts.volumeB.classList.toggle('muted', !state.volume); claudeRing(parts.claudeB);
  parts.song.querySelector('i').replaceChildren(cover(s.c, 96));
  parts.volumeB.querySelector('svg').outerHTML = state.volume ? icons.volume : icons.mute;
  parts.wifiB.style.opacity = state.wifi ? '' : .45;
  const front = wins.active();
  for (const x of parts.apps.children) { const a = x.dataset.app; x.hidden = (a === 'tasks' || state.unpinned.includes(a)) && !wins.isOpen(a); }
  for (const x of parts.apps.children) { const w = wins.of(x.dataset.app); x.classList.toggle('open', !!w?.open); x.classList.toggle('front', !!w && w === front); }
}
export function tick() {
  if (!bar) return;
  const d = new Date(), lang = document.documentElement.lang || 'en';
  parts.clockB.querySelector('b').textContent = d.toLocaleTimeString(lang, { hour: '2-digit', minute: '2-digit', second: state.seconds ? '2-digit' : undefined, hour12: false });
  const { weekday, date } = state, small = parts.clockB.querySelector('small'); small.hidden = !weekday && !date;
  small.textContent = d.toLocaleDateString(lang, weekday && date ? { weekday: 'short' } : weekday ? { weekday: 'long' } : { day: 'numeric', month: 'short' });
  if (weekday && date) small.textContent = small.textContent[0].toUpperCase() + small.textContent.slice(1) + ' ' + d.getDate();
  parts.clockB.ariaLabel = [...parts.clockB.querySelectorAll('b,small')].map(e => e.textContent).join(' ') + ' ' + t('clock');
}
function numbers() {
  if (!bar) return;
  for (const k of ['cpu', 'memory', 'gpu']) { const v = Math.round(load[k]) + '%', x = parts[k + 'B']; x.querySelector('span').textContent = v; x.ariaLabel = `${t(k)} ${v}`; }
  document.querySelector('.panel.net')?.redraw?.(); emit('dirty');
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
on('load', numbers); on('state', () => { refresh(); numbers(); tick(); requestAnimationFrame(() => place()); }); on('windows', refresh); on('song', refresh);
