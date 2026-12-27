// Обучение: проходит по бару, показывает место и ждёт, пока сделаешь сам. Сделал - загорается «Дальше».
import { el, button, emit, on, set } from './state.js';
import { t } from './words.js';
import { icons } from './icons.js';
import { steps } from './tour-words.js';
import { part, icon, bar } from './bar.js';
import { closePanel } from './panels.js';
import * as wins from './windows.js';

const panel = name => (kind, v) => kind === 'panel' && v === name, did = what => (kind, v) => kind === 'did' && v === what;
const PATH = [
  { id: 'start', at: () => part('start'), done: panel('startmenu') },
  { id: 'song', at: () => part('song'), done: panel('preview:song') },
  { id: 'pulse', at: () => part('pulse'), done: did('music') },
  { id: 'peek', at: () => icon('photo'), before: () => wins.raise('photo'), done: did('peek') },
  { id: 'dive', at: () => icon('photo'), before: () => wins.raise('photo'), done: did('dive') },
  { id: 'over', at: () => bar, before: () => { set({ over: true }); wins.raise('code'); }, done: did('max') },
  { id: 'load', at: () => part('load'), before: () => wins.maximize('code', false), done: kind => kind === 'windows' && wins.isOpen('tasks') },
  { id: 'claude', at: () => part('claude'), before: () => wins.close('tasks'), done: panel('menu:claude') },
  { id: 'net', at: () => part('wifi'), done: panel('preview:net') },
  { id: 'volume', at: () => part('volume'), done: did('volume') },
  { id: 'quick', at: () => part('wifi'), done: panel('notices') },
  { id: 'weather', at: () => part('weather'), done: panel('weather') },
  { id: 'clock', at: () => part('clock'), done: panel('calendar') },
  { id: 'menu', at: () => bar, done: panel('settings') },
];
let card = null, ring, path = [], at = 0;

export const tourPane = () => card ? [card] : [];

export function startTour() {
  if (card) return stop();
  path = PATH.filter(s => s.at()?.offsetWidth); at = 0;
  card = el('div', 'panel tour'); card.role = 'region'; card.ariaLabel = t('tour'); card.style.opacity = 1; ring = el('div', 'ring-here');
  bar.closest('.desk').querySelector('.layer').append(ring, card); show();
}
function stop() { card?.remove(); ring?.remove(); card = null; emit('dirty'); }
function go(by) { at += by; if (at > path.length) return stop(); show(); }

function show() {
  closePanel(); const last = at === path.length, s = path[at]; if (s?.before) s.before();
  const [title, text] = steps()[last ? 'end' : s.id];
  const head = el('header', '', `<b>${title}</b><small>${last ? '' : `${at + 1} / ${path.length}`}</small>`); head.append(button('ico', icons.cross, stop, t('stopTour')));
  const foot = el('div', 'turn'); if (at) foot.append(button('', t('stepBack'), () => go(-1)));
  foot.append(button('main', t(last ? 'finish' : s.done ? 'skip' : 'stepNext'), () => go(1)));
  const words = el('p', '', text); words.role = 'status'; card.classList.remove('ok'); card.replaceChildren(head, words, foot);
  point();
}
function point() {
  if (!card) return;
  const e = path[at]?.at(); ring.hidden = !e?.offsetWidth; emit('dirty'); if (ring.hidden) return;
  const d = bar.closest('.desk').getBoundingClientRect(), r = e.getBoundingClientRect();
  Object.assign(ring.style, { left: r.left - d.left - 5 + 'px', top: r.top - d.top - 5 + 'px', width: r.width + 10 + 'px', height: r.height + 10 + 'px' });
}
function check(kind, v) {
  if (!card || at >= path.length || card.classList.contains('ok') || !path[at].done?.(kind, v)) return;
  card.classList.add('ok'); card.querySelector('.main').textContent = t('stepNext');
}
on('panel', v => v && check('panel', v)); on('did', v => check('did', v));
on('windows', () => { check('windows'); requestAnimationFrame(point); }); on('state', () => requestAnimationFrame(point));
on('lang', () => { if (card) { stop(); } }); addEventListener('resize', point);
