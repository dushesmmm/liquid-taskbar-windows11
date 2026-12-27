// Живые обои на странице: где стоит плашка, что на ней и что показывает второй монитор.
import { state, on, el } from './state.js';
import { t } from './words.js';
import { drawPlate } from './plate.js';
import * as sound from './sound.js';

// Насколько вширь хватает рисунка: дальше общая картина приближается. Числа из Look.cs.
const REACH = { silk: 1.12, drops: 1.3, reeded: 1.3, orbit: 1.45, dunes: 1.6, everest: 1.6 };
const KIND = { clean: 0, frost: 1, thick: 2, none: 3 };
let page = null, bare = 0, label, card = null, sign = '', tex = null;

on('page', id => page = id); on('panel', name => { if (name !== 'settings') page = null; });
/** Открыт раздел обоев: стол освобождается, чтобы их было видно. */
export const watching = () => page === 'wallpaper';
export const bareness = () => bare;
export function step(dt, quick) {
  const goal = watching() ? 1 : 0; if (bare === goal) return false;
  bare = quick || Math.abs(goal - bare) < .004 ? goal : bare + (goal - bare) * Math.min(1, dt * 9); return true;
}

const onMain = () => state.plateOn === 'main' || state.plateOn === 'all';
const onSecond = () => state.plateOn === 'other' || state.plateOn === 'all';
const second = W => W >= 900;

function words() {
  const lang = document.documentElement.lang || 'en', now = new Date();
  const day = now.toLocaleDateString(lang, { weekday: 'long', day: 'numeric', month: 'long' });
  return { date: day[0].toUpperCase() + day.slice(1), time: now.toLocaleTimeString(lang, { hour: '2-digit', minute: '2-digit', hour12: false }) };
}
/** Перерисовать плашку, если на ней что-то сменилось. */
function refresh(R, scale) {
  const d = { kind: state.plate, track: state.track, song: sound.song(), at: sound.at(), levels: state.track === 'bars' ? sound.levels() : [], ...words() };
  const now = [d.kind, d.track, d.song.title, d.date, d.time, scale.toFixed(3), d.track === 'none' ? '' : d.track === 'bars' ? d.levels.map(v => Math.round(v * 40)) : Math.floor(d.at * 2)].join();
  if (now === sign && card) return false;
  sign = now; card = drawPlate(d, scale); tex = R.texture(card.canvas, tex); return true;
}

/** Что рисовать на этом кадре. W, H - стол, room - где начинается окно настроек, text - где кончается текст страницы. */
export function layout(R, W, H, room, text, dpr) {
  const wide = second(W), shown = state.wallpaper && state.plateOn !== 'nowhere' && (wide || bare > 0), mix = (a, b) => a + (b - a) * bare;
  let unit = Math.max(.5, H / 1080), changed = false, main = null, side = null;
  if (shown) {
    const width = card?.w ?? 484; unit = Math.min(unit, (wide ? Math.min(W * .46, room - 40) : W - 32) / width);
    changed = refresh(R, Math.min(2.5, unit * dpr));
    // Середина стола, как в программе. Сдвигаем, только если там текст страницы или окно настроек.
    const half = card.w * unit / 2, x = wide ? mix(Math.max(W / 2, text + half + 24), Math.min(W / 2, room - half - 16)) : W / 2, y = wide ? H / 2 : 64 + card.h * unit / 2;
    if (onMain()) main = { x, y, unit, alpha: wide ? 1 : bare, w: card.w, h: card.h, r: card.r, kind: KIND[state.plateGlass], tex };
  }
  // Схема стола под плашкой: оба монитора рядом, второй слева. Высота - сколько осталось места.
  if (wide && bare > 0) {
    const low = H / 2 + (shown ? card.h * unit / 2 : 0), bar = H - state.height - state.bottom, h = Math.max(96, Math.min(210, bar - low - 84)), aspect = W / H, w = h * aspect, y = bar - 62 - h / 2;
    const one = (x, on, live, joined) => ({ x, y, w, h, aspect, alpha: bare, live, joined, card: live && shown && on ? { x: 540 * aspect, y: 540, unit: 1, alpha: 1, w: card.w, h: card.h, r: card.r, kind: KIND[state.plateGlass], tex } : null });
    side = [one(W / 2 - w / 2 - 8, onSecond(), state.wallpaper && state.monitors !== 'main', state.monitors === 'joined'), one(W / 2 + w / 2 + 8, onMain(), state.wallpaper, false)];
  }
  return { main, side, changed };
}
/** Куски общей картины: главный монитор справа, второй слева, как на столе автора. */
export function parts(scene, aspect) {
  if (state.monitors !== 'joined' || !state.wallpaper || innerWidth < 900) return { main: [0, 0, 1], side: [0, 0, 1] };
  const k = Math.min(1, (REACH[scene] ?? 9) / aspect); // мониторы одинаковые, половина ширины всей картины равна aspect
  return { main: [aspect / 2 * k, 0, k], side: [-aspect / 2 * k, 0, k] };
}

/** Рамки мониторов и подписи: что сейчас на каждом. */
export function caption(layer, side) {
  if (!label) { label = el('div', 'minis', '<div><p></p></div><div><i></i><p></p></div>'); layer.append(label); }
  label.hidden = !side; if (!side) return;
  label.style.opacity = bare;
  side.forEach((m, i) => {
    const e = label.children[i], text = `<b>${t(i ? 'mainOne' : 'second')}</b> ${t(m.live ? m.card ? 'withClock' : 'liveOnly' : 'usualWall')}`, p = e.querySelector('p');
    e.style.cssText = `left:${m.x - m.w / 2}px;top:${m.y - m.h / 2}px;width:${m.w}px;height:${m.h}px${i ? '' : `;background:rgb(0 0 0/${(.85 - .0085 * state.bright2).toFixed(2)})`}`; if (p.dataset.is !== text) { p.dataset.is = text; p.innerHTML = text; }
  });
}
