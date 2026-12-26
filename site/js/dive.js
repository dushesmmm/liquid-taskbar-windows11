// Путь окна в стекло, перенос src/Bar/DivePath.cs. u: 0 - окно на месте, 1 - стало значком.
export const DOWN = .62, UP = .42, START = .9, HIT = .44, OUT = .66, EDGE = .4;
const AT = [0, EDGE, .7, .87, 1], clamp = (v, a, b) => Math.min(b, Math.max(a, v));

/** win: {x, y, w, h}, x и y - середина. island: {left, top, right, w, h}. */
export function divePath(win, island, ix, iy) {
  const { x: cx, y: cy, w, h } = win, bar = island.h;
  const entry = Math.min(.5, .8 * island.w / w, 6 * bar / h);
  const s = [1, entry, .56 * entry, .3 * entry, .12 * entry], room = w * entry / 2 + bar / 2;
  const enter = clamp(cx + (ix - cx) * .6, Math.min(ix, island.left + room), Math.max(ix, island.right - room));
  const x = [cx, enter, enter + (ix - enter) * .7, enter + (ix - enter) * .95, ix];
  const y = [cy, island.top - h * s[1] / 2 - 4, island.top + h * s[2] / 2 + 3, Math.min(island.top + h * s[3] / 2 + 3, iy + bar / 2), iy];
  return u => ({ x: along(x, u), y: along(y, u), scale: Math.max(.01, along(s, u)), alpha: clamp(along([1, 1, 1, .85, 0], u), 0, 1) });
}

// Плавная кривая через все точки, без перелёта мимо них.
function along(v, u) {
  let i = 0; while (i < AT.length - 2 && u > AT[i + 1]) i++;
  const step = AT[i + 1] - AT[i], t = clamp((u - AT[i]) / step, 0, 1), t2 = t * t, t3 = t2 * t;
  const rate = k => (v[k + 1] - v[k]) / (AT[k + 1] - AT[k]);
  const slope = k => {
    if (k === 0) return rate(0);
    if (k === AT.length - 1) return rate(k - 1);
    const a = rate(k - 1), b = rate(k); return a * b <= 0 ? 0 : 2 * a * b / (a + b);
  };
  return (2 * t3 - 3 * t2 + 1) * v[i] + (t3 - 2 * t2 + t) * step * slope(i) + (3 * t2 - 2 * t3) * v[i + 1] + (t3 - t2) * step * slope(i + 1);
}

export const ease = (p, down) => down ? bezier(p, .42, 0, .5, 1) : 1 - bezier(p, .3, .1, .3, 1);

/** Доля времени, на которой окно было бы в точке u: чтобы развернуться на ходу без скачка. */
export function find(u, down) {
  let a = 0, b = 1;
  for (let i = 0; i < 20; i++) { const p = (a + b) / 2; if (ease(p, down) < u === down) a = p; else b = p; }
  return (a + b) / 2;
}

function bezier(x, x1, y1, x2, y2) {
  if (x <= 0) return 0; if (x >= 1) return 1;
  const of = (t, p, q) => 3 * (1 - t) ** 2 * t * p + 3 * (1 - t) * t * t * q + t ** 3;
  let a = 0, b = 1, t = x;
  for (let i = 0; i < 18; i++) { t = (a + b) / 2; if (of(t, x1, x2) < x) a = t; else b = t; }
  return of(t, y1, y2);
}
