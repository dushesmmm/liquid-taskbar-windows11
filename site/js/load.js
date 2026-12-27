// Загрузка процессора, памяти, видеокарты и сети. Числа выдуманы: браузер настоящих не отдаёт. Но растут честно: от музыки, окон и живого фона.
import { emit, state, el } from './state.js';
import { t } from './words.js';
import { all } from './windows.js';
import { isPlaying } from './sound.js';

const LONG = 60, near = (v, to, k, noise) => v + (to - v) * k + (Math.random() - .5) * noise;
export const load = { cpu: 7, memory: 41, gpu: 5, down: .4, up: .1 };
export const past = Object.fromEntries(Object.keys(load).map(k => [k, []]));
let push = 0, opened = 0;

function step(open = all().filter(w => w.open).length) {
  if (open > opened) push = 34; opened = open; push *= .55; // программа запускается - процессор занят
  const quiet = state.motion === 'still' ? 0 : state.motion === 'low' ? 3 : 7;
  load.cpu = near(load.cpu, 5 + open * 1.5 + (isPlaying() ? 6 : 0) + push, .5, 5);
  load.memory = near(load.memory, 38 + open * 3, .3, .6);
  load.gpu = near(load.gpu, 2 + quiet + (state.glass ? 2 : 0) + (isPlaying() ? 2 : 0), .4, 3);
  const busy = state.wifi ? Math.random() < .12 ? 9 : isPlaying() ? 1.6 : .4 : 0;
  load.down = state.wifi ? near(load.down, busy, .45, .4) : 0; load.up = state.wifi ? near(load.up, busy * .14, .4, .1) : 0;
  for (const k in load) { load[k] = Math.min(99, Math.max(state.wifi || k.length > 4 || k === 'cpu' || k === 'gpu' ? .1 : 0, load[k])); past[k].push(load[k]); if (past[k].length > LONG) past[k].shift(); }
}
for (let i = 0; i < LONG; i++) step(2); // окна ещё не созданы
setInterval(() => { if (!document.hidden) { step(); emit('load'); } }, 1000);

/** Линия с заливкой в прямоугольнике. top - сколько стоит верх, без него по самому большому. */
export function graph(g, list, x, y, w, h, color, top) {
  const max = top ?? Math.max(1, ...list) * 1.15, at = i => [x + w * i / (LONG - 1), y + h - h * list[i] / max];
  g.beginPath(); list.forEach((_, i) => g[i ? 'lineTo' : 'moveTo'](...at(i)));
  g.strokeStyle = color; g.lineWidth = 1.8; g.lineJoin = 'round'; g.stroke();
  g.lineTo(x + w, y + h); g.lineTo(x, y + h); g.globalAlpha = .18; g.fillStyle = color; g.fill(); g.globalAlpha = 1;
}
export const speed = v => v >= 1 ? t('mbs').replace('{0}', v.toFixed(1).replace('.', document.documentElement.lang === 'ru' ? ',' : '.')) : t('kbs').replace('{0}', Math.round(v * 1024));

/** Плавная кривая, как Chart.cs: яркая с заливкой или бледная. */
function curve(g, list, w, h, top, color, pale) {
  const at = i => [w * i / (LONG - 1), h - 2 - (h - 4) * Math.min(1, list[i] / top)]; let [px, py] = at(0);
  g.beginPath(); g.moveTo(px, py); for (let i = 1; i < list.length; i++) { const [x, y] = at(i), m = (px + x) / 2; g.bezierCurveTo(m, py, m, y, x, y); [px, py] = [x, y]; }
  g.strokeStyle = g.fillStyle = color; g.globalAlpha = pale ? .45 : .95; g.lineWidth = pale ? 1.6 : 1.8; g.stroke();
  if (!pale) { g.lineTo(w, h); g.lineTo(0, h); g.globalAlpha = .12; g.fill(); } g.globalAlpha = 1;
}

/** Скорость сети за минуту: появляется, когда мышь на значке Wi-Fi. Разметка из NetworkPopup.cs. */
export function netPanel(p) {
  p.classList.add('net'); p.ariaLabel = t('network');
  p.innerHTML = `<header><b>${state.wifi ? 'Wi-Fi' : t('noInternet')}</b><small>${state.wifi ? t('home') : ''}</small></header><div class="plot"><small></small><canvas width="560" height="172"></canvas></div><div class="flow"><div><small><i></i>${t('down')}</small><b></b></div><div><small><i class="pale"></i>${t('up')}</small><b></b></div></div>`;
  const g = p.querySelector('canvas').getContext('2d'), [down, up] = p.querySelectorAll('.flow b'), peak = p.querySelector('.plot small');
  p.redraw = () => {
    const ink = getComputedStyle(p).color, top = Math.max(...past.down, ...past.up); g.setTransform(2, 0, 0, 2, 0, 0); g.clearRect(0, 0, 280, 86);
    curve(g, past.down, 280, 86, Math.max(top, .01), ink); curve(g, past.up, 280, 86, Math.max(top, .01), ink, true);
    peak.textContent = speed(top); down.textContent = speed(load.down); up.textContent = speed(load.up);
  };
  p.redraw();
}
