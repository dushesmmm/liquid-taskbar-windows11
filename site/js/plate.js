// Плашка на обоях: дата, часы и песня. Раскладка и числа из src/Wallpaper/Plate.cs и TrackBlocks.cs, точки как на экране 1080p.
import { cover } from './pictures.js';

const CAP = .7, FONT = "'Segoe UI Variable Display','Segoe UI',system-ui,sans-serif";
const WHITE = '#fff', SOFT = 'rgba(255,255,255,.855)', DATE = 'rgba(255,255,255,.856)'; // дату не обрезаем
export const clockText = s => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, '0')}`;

let g, canvas;
const face = (size, weight) => { g.font = `${weight} ${size}px ${FONT}`; };
const wide = (s, size, weight) => { face(size, weight); return g.measureText(s).width; };
/** top - верх заглавных букв. Возвращает ширину. */
function write(s, x, top, room, size, weight, color, align = 0) {
  face(size, weight); g.fillStyle = color;
  if (color !== DATE && g.measureText(s).width > room) { while (s && g.measureText(s + '…').width > room) s = s.slice(0, -1); s = s.trimEnd() + '…'; }
  const w = g.measureText(s).width; g.fillText(s, x + (room - w) * align, top + CAP * size); return w;
}
function clock(time, x, top, room, size, weight, align) {
  const [h, m] = time.split(':'), tight = size * .025, a = wide(h, size, weight), c = wide(':', size, weight), b = wide(m, size, weight);
  g.fillStyle = WHITE; x += (room - (a + c + b - 2 * tight)) * align - (align ? 0 : size * .045);
  g.fillText(h, x, top + CAP * size); g.fillText(':', x += a - tight, top - size * .085 + CAP * size); g.fillText(m, x + c - tight, top + CAP * size);
}
function art(song, x, y, size, r) {
  g.save(); g.beginPath(); g.roundRect(x, y, size, size, r); g.clip(); g.imageSmoothingQuality = 'high'; g.drawImage(cover(song.c, 320), x, y, size, size); g.restore();
}
const pill = (x, y, w, h) => { g.beginPath(); g.roundRect(x, y, w, h, Math.min(w, h) / 2); g.fill(); };

/** Форма песни выдумана, но у каждой своя: куплеты тише припевов. */
const forms = new Map();
function form(name, n) {
  const key = name + n; if (forms.has(key)) return forms.get(key);
  let seed = 7; for (const c of name) seed = (seed * 31 + c.charCodeAt(0)) & 0xffffff;
  const next = () => (seed = (seed * 1103515245 + 12345) & 0x7fffffff) / 0x7fffffff, loud = Array.from({ length: 9 }, (_, i) => i === 0 ? .35 : i === 8 ? .4 : (i % 3 === 2 ? .95 : .6) + next() * .08);
  const f = Array.from({ length: n }, (_, i) => { const p = i / n * 9, a = Math.floor(p), k = Math.min(1, (p - a) * 4); return ((a ? loud[a - 1] : .15) * (1 - k) + loud[a] * k) * (.5 + .5 * next()) * Math.min(1, (n - i) / 5); });
  const top = Math.max(...f); forms.set(key, f.map(v => v / top)); return forms.get(key);
}
/** Полоса под песней. y - её середина. */
function block(d, x, y, room, tall, text = 14, thick = 5, gap = 4) {
  if (d.track === 'none') return;
  if (d.track === 'bars') {
    const step = thick + gap, n = Math.min(48, Math.floor((room + gap) / step)), mid = (n - 1) / 2, last = d.levels.length - 1; x += (room - n * step + gap) / 2; g.fillStyle = 'rgba(255,255,255,.94)';
    for (let i = 0; i < n; i++) {
      const k = Math.abs(i - mid) / mid, j = Math.round(k * last), v = d.levels[j] * .7 + d.levels[Math.max(0, j - 1)] * .15 + d.levels[Math.min(last, j + 1)] * .15;
      const h = thick + (tall - thick) * Math.min(1, v ** .8 * 1.35) * (1 - .4 * k * k); pill(x + i * step, y - h / 2, thick, h);
    }
    return;
  }
  const all = clockText(d.song.long), slot = Math.round(all.length * text * .54 + text * .8), top = y - text * CAP / 2, done = Math.min(1, d.at / d.song.long);
  write(clockText(d.at), x, top, slot, text, 600, 'rgba(255,255,255,.9)'); write(all, x + room - slot, top, slot, text, 600, 'rgba(255,255,255,.9)', 1);
  x += slot; room -= 2 * slot;
  if (d.track === 'time') { g.fillStyle = 'rgba(255,255,255,.32)'; pill(x, y - 3, room, 6); g.fillStyle = WHITE; pill(x, y - 3, Math.max(6, room * done), 6); return; }
  const n = Math.floor((room + 2) / 5), f = form(d.song.title, n);
  for (let i = 0; i < n; i++) { const h = Math.max(3, Math.round(f[i] * tall / 2) * 2); g.fillStyle = `rgba(255,255,255,${i / n < done ? 1 : .36})`; pill(x + i * 5, y - h / 2, 3, h); }
}

const KINDS = {
  classic(d, tall) {
    const pad = 28, inner = 428, row = 188, x = pad + 72, th = tall ? 36 : 10, none = d.track === 'none', h = row + 56 + (none ? 0 : (tall ? 20 : 26) + th) + pad;
    return { w: inner + 2 * pad, h, r: 44, draw() {
      write(d.date, pad, 32, inner, 20, 600, DATE, .5); clock(d.time, pad, 70, inner, 126, 600, .5);
      const room = inner - 72, shift = none ? Math.max(0, Math.round((room - Math.max(wide(d.song.title, 18, 600), wide(d.song.artist, 15, 500))) / 2)) : 0;
      write(d.song.title, x + shift, row + 11, room, 18, 600, WHITE); write(d.song.artist, x + shift, row + 35, room, 15, 500, SOFT);
      art(d.song, pad + shift, row, 56, 16); block(d, pad, h - pad - th / 2, inner, th);
    } };
  },
  cover(d) {
    const pad = 24, side = 184, x = pad + side + 28, inner = 302, [size, above, below, th] = { time: [84, 19, 27, 10], none: [104, 20, 43, 0] }[d.track] ?? [72, 17, 22, 28];
    return { w: x + inner + 32, h: side + 2 * pad, r: 48, draw() {
      let top = pad + 11 + above; write(d.date, x, pad, inner, 16, 600, DATE); clock(d.time, x, top, inner, size, 600, 0); top += size * CAP + below;
      write(d.song.title, x, top, inner, 20, 600, WHITE); write(d.song.artist, x, top + 26, inner, 16, 500, SOFT);
      art(d.song, pad, pad, side, 24); block(d, x, pad + side - th / 2, inner, th);
    } };
  },
  slim(d, tall) {
    const h = 120, side = 84, edge = 18, left = 40, first = 172, x = left + first + 30, none = d.track === 'none', th = tall ? 22 : 10, all = none ? 36 : 36 + (tall ? 13 : 18) + th, top = (h - all) / 2;
    const inner = none ? Math.min(285, Math.max(120, Math.ceil(Math.max(wide(d.song.title, 18, 600), wide(d.song.artist, 15, 500))))) : 285;
    return { w: x + inner + 26 + side + edge, h, r: 60, draw() {
      write(d.date, left, 83, first, 15, 600, DATE); clock(d.time, left, 26, first, 62, 600, 0);
      write(d.song.title, x, top, inner + 1, 18, 600, WHITE); write(d.song.artist, x, top + 25, inner + 1, 15, 500, SOFT);
      art(d.song, x + inner + 26, edge, side, 42); block(d, x, top + all - th / 2, inner, th, 13, 3, 3);
    } };
  },
  clock(d, tall) {
    const w = 580, row = 260, most = 428, none = d.track === 'none', th = tall ? 32 : 10, h = row + 28 + (none ? 0 : (tall ? 20 : 24) + th) + 34;
    return { w, h, r: 56, draw() {
      write(d.date, 0, 38, w, 22, 600, DATE, .5); clock(d.time, 0, 84, w, 204, 300, .5);
      const top = row + 14 - 8 * CAP, a = Math.min(most * .45, wide(d.song.artist, 16, 500)), b = Math.min(most - 50 - a, wide(d.song.title, 16, 600)), x = (w - 50 - a - b) / 2;
      art(d.song, x, row, 28, 8); write(d.song.title, x + 40, top, b + 1, 16, 600, WHITE); write(d.song.artist, x + 50 + b, top, a + 1, 16, 500, SOFT);
      const inner = d.track === 'time' ? 360 : most; block(d, (w - inner) / 2, h - 34 - th / 2, inner, th);
    } };
  },
};

/** d: kind, track, date, time, song, at, levels. scale - пикселей в точке. Возвращает размер в точках и картинку. */
export function drawPlate(d, scale) {
  if (!canvas) { canvas = document.createElement('canvas'); g = canvas.getContext('2d'); }
  const o = KINDS[d.kind](d, d.track === 'bars' || d.track === 'wave');
  const W = Math.ceil(o.w * scale), H = Math.ceil(o.h * scale);
  if (canvas.width !== W || canvas.height !== H) Object.assign(canvas, { width: W, height: H }); else { g.setTransform(1, 0, 0, 1, 0, 0); g.clearRect(0, 0, W, H); }
  g.setTransform(scale, 0, 0, scale, 0, 0); o.draw();
  return { w: o.w, h: o.h, r: o.r, canvas };
}
