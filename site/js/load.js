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
export const speed = v => v.toFixed(v < 10 ? 1 : 0) + ' MB/s';

/** Скорость сети за минуту: появляется, когда мышь на значке Wi-Fi. */
export function netPanel(p) {
  p.ariaLabel = t('network');
  const c = el('canvas'), g = c.getContext('2d'), note = el('div', 'flow'); c.width = 560; c.height = 200;
  p.append(el('header', '', `<b>${state.wifi ? 'Wi-Fi' : t('off')}</b><small>${t('minute')}</small>`), c, note);
  p.redraw = () => {
    const ink = getComputedStyle(p).color; g.setTransform(2, 0, 0, 2, 0, 0); g.clearRect(0, 0, 280, 100);
    graph(g, past.down, 0, 4, 280, 94, ink); note.innerHTML = `<span>↓ <b>${speed(load.down)}</b></span><span>↑ <b>${speed(load.up)}</b></span>`;
  };
  p.redraw();
}
