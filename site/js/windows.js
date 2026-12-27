// Окна на столе: порядок, перетаскивание, погружение в стекло и подъём.
import { divePath, ease, find, DOWN, UP, START, HIT, OUT, EDGE } from './dive.js';
import { pictures } from './pictures.js';
import { calm, emit, on, state } from './state.js';

const wins = []; // снизу вверх
let gl, desk, islandOf, peeked = null, view = { W: 0, H: 0 };
export const all = () => wins;
export const of = app => wins.find(w => w.app === app);
export const isOpen = app => !!of(app)?.open;
/** Окно на виду: не свёрнуто и не сворачивается. */
export const shown = w => w.open && !w.down;
export const active = () => wins.findLast(shown);

/** island(app) отдаёт островок со значком и сам значок в точках стола. */
export function initWindows(renderer, element, island) {
  [gl, desk, islandOf] = [renderer, element, island];
  for (const app of ['web', 'folder', 'tasks', 'code', 'photo']) wins.push({ app, ...pictures[app].size, x: 0, y: 0, open: false, down: false, u: 0, p: 0, alpha: 1, max: false, k: 0 });
  repaint(); on('lang', repaint); drag();
  on('load', () => { const w = of('tasks'); if (shown(w) && w.u === 0 && w.k === (w.max ? 1 : 0)) { paint(w); emit('dirty'); } });
  on('state', c => { if ('over' in c || 'height' in c || 'bottom' in c) wins.forEach(w => { if (w.max) grow(w); }); });
}

function paint(w) {
  // Развёрнутое окно рисуем в его размере, а не растягиваем.
  w.canvas = w.max ? pictures[w.app].draw(Math.round(room().w / scale()), Math.round(room().h / scale())) : pictures[w.app].draw();
  w.tex = gl.texture(w.canvas, w.tex);
}
function repaint() { wins.forEach(paint); emit('dirty'); }

/** Во сколько раз окна меньше своего обычного размера. */
const scale = () => { const { W, H } = view; return W < 900 ? Math.min(.62, (W - 32) / 560) : Math.min(1, W / 1500, H / 860); };
/** Место развёрнутого окна: до бара или, если бар поверх окон, до самого низа. */
function room() { const h = state.over ? view.H : view.H - state.height - state.bottom - 8; return { x: view.W / 2, y: h / 2, w: view.W, h }; }

/** Развернуть на весь стол или вернуть размер. */
export function maximize(app, to) {
  const w = of(app); if (!w || (to ?? !w.max) === w.max) return;
  if (!w.max) w.small = { x: w.x, y: w.y, w: w.w, h: w.h };
  w.max = to ?? !w.max; w.from = box(w); w.to = w.max ? room() : w.small; w.t = 0; w.moved = true;
  paint(w); top(w); emit('windows'); if (w.max) emit('did', 'max');
}
const box = w => ({ x: w.x, y: w.y, w: w.w, h: w.h });
function grow(w) { w.from = box(w); w.to = room(); w.t = 0; paint(w); emit('dirty'); }

/** Расставить окна под размер стола. Те, что уже двигали, только не выпускаем за край. */
export function arrange(W, H) {
  view = { W, H };
  const small = W < 900, k = scale();
  const spots = small ? { code: [.5, .7], photo: [.5, .79], web: [.5, .68], folder: [.5, .7], tasks: [.5, .7] }
    : { code: [.665, .29], photo: [.765, .745], web: [.66, .42], folder: [.6, .5], tasks: [.7, .47] };
  for (const w of wins) {
    const s = pictures[w.app].size;
    if (w.max) { Object.assign(w, room(), { t: null, k: 1 }); Object.assign(w.small, { w: s.w * k, h: s.h * k }); paint(w); continue; }
    [w.w, w.h] = [s.w * k, s.h * k];
    if (!w.moved) [w.x, w.y] = [spots[w.app][0] * W, spots[w.app][1] * H];
    w.x = Math.min(W - 40, Math.max(40, w.x)); w.y = Math.min(H + w.h / 2 - 60, Math.max(w.h / 2, w.y));
  }
}

const top = w => { wins.splice(wins.indexOf(w), 1); wins.push(w); };
export function raise(app) {
  const w = of(app); if (!w) return;
  top(w);
  if (!w.open) Object.assign(w, { open: true, down: true, u: 1 });
  if (w.down) { w.down = false; w.u = Math.min(w.u, START); w.p = find(w.u, false); if (calm.matches || !state.dive) w.u = 0; }
  emit('windows');
}
export function lower(app) {
  const w = of(app); if (!w || !shown(w)) return;
  w.down = true; w.p = find(w.u, true); if (calm.matches || !state.dive) w.u = 1;
  emit('windows'); emit('did', 'dive');
}
export function close(app) { const w = of(app); if (!w) return; if (w.max) { Object.assign(w, w.small, { max: false, t: null, k: 0 }); paint(w); } w.open = false; w.u = 0; w.down = false; emit('windows'); }
/** Клик по значку: открыть, поднять или свернуть. */
export function toggle(app) {
  const w = of(app);
  if (!w.open || w.down || active() !== w) raise(app); else lower(app);
}
/** Оставить на виду одно окно, null - вернуть все. */
export function peek(app) { peeked = app; if (app) emit('did', 'peek'); emit('dirty'); }

/** true - ещё что-то движется. */
export function step(dt) {
  let moving = false;
  for (const w of wins) {
    const goal = w.down ? 1 : 0;
    if (w.u !== goal) {
      const was = w.u;
      w.p = Math.min(1, w.p + dt / (w.down ? DOWN : UP));
      w.u = w.p >= 1 ? goal : ease(w.p, w.down);
      if (w.down ? was < HIT && w.u >= HIT : was > OUT && w.u <= OUT) emit('splash', w.app);
      moving = true;
    }
    if (w.t != null) {
      w.t = calm.matches ? 1 : Math.min(1, w.t + dt / .22); const e = 1 - (1 - w.t) ** 3;
      for (const n of 'xywh') w[n] = w.from[n] + (w.to[n] - w.from[n]) * e;
      w.k = w.max ? e : 1 - e; if (w.t === 1) w.t = null; moving = true;
    }
    const alpha = peeked && peeked !== w.app ? .06 : 1;
    if (Math.abs(alpha - w.alpha) > .004) { w.alpha += (alpha - w.alpha) * Math.min(1, dt * 14); moving = true; } else w.alpha = alpha;
  }
  return moving;
}

export function drawList() {
  return wins.filter(w => w.open && w.u < 1).map(w => {
    if (w.u === 0) return { tex: w.tex, x: w.x, y: w.y, w: w.w, h: w.h, scale: 1, alpha: w.alpha, round: 9 * (1 - w.k) };
    const { island, x, y } = islandOf(w.app), at = divePath(w, island, x, y)(w.u);
    return {
      tex: w.tex, w: w.w, h: w.h, round: 9 * (1 - w.k), ...at, alpha: at.alpha * w.alpha,
      clip: w.u > EDGE ? { x: island.left + island.w / 2, y: island.top + island.h / 2, w: island.w, h: island.h, r: island.r } : null,
    };
  });
}

export const hit = (x, y) => wins.findLast(w => shown(w) && Math.abs(x - w.x) < w.w / 2 && Math.abs(y - w.y) < w.h / 2);

function drag() {
  let held = null, from;
  const spot = e => { const r = desk.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; };
  desk.addEventListener('pointerdown', e => {
    if (e.target !== desk || e.button) return;
    const [x, y] = spot(e), w = hit(x, y); if (!w) return;
    const k = scale(), right = w.x + w.w / 2 - x, head = y - (w.y - w.h / 2) < 40 * k;
    if (head && right < 46 * k) return close(w.app);
    if (head && right < 92 * k) return maximize(w.app);
    if (head && right < 138 * k) return lower(w.app);
    if (active() !== w) { top(w); emit('windows'); }
    if (w.max && !head) return;
    held = w; from = [x - w.x, y - w.y, x, y]; desk.setPointerCapture(e.pointerId); e.preventDefault();
  });
  desk.addEventListener('pointermove', e => {
    const [x, y] = spot(e);
    if (!held) { desk.style.cursor = e.target === desk && hit(x, y) ? 'grab' : ''; return; }
    if (held.max) { // потянули за заголовок - окно отрывается и берёт прежний размер
      if (Math.hypot(x - from[2], y - from[3]) < 6) return;
      const part = from[0] / held.w; Object.assign(held, { max: false, t: null, k: 0, w: held.small.w, h: held.small.h }); paint(held); from[0] = part * held.w; from[1] = from[3] - held.h / 2;
    }
    desk.style.cursor = 'grabbing'; held.moved = true;
    held.x = x - from[0]; held.y = Math.max(held.h / 2 - 8, y - from[1]);
    const { island } = islandOf('photo');
    if (held.y + held.h / 2 > island.top + island.h / 2) emit('did', 'drag');
    emit('windows');
  });
  desk.addEventListener('dblclick', e => {
    if (e.target !== desk) return; const [x, y] = spot(e), w = hit(x, y), k = scale();
    if (w && y - (w.y - w.h / 2) < 40 * k && w.x + w.w / 2 - x > 138 * k) maximize(w.app);
  });
  for (const n of ['pointerup', 'pointercancel']) desk.addEventListener(n, () => { held = null; desk.style.cursor = ''; });
}
