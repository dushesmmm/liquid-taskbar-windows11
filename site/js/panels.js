// Стеклянные панели над баром: одна за раз, появляется пружиной. Стекло под ними рисует gl.js по их границам.
import { el, emit, calm } from './state.js';

let layer, desk, now = null, opener = null;
const live = []; // {el, a, v, goal, small}

export function initPanels(element, box) {
  desk = element; layer = box;
  document.addEventListener('pointerdown', e => { if (now && !now.el.contains(e.target) && !now.anchor.contains(e.target)) closePanel(); }, true);
  document.addEventListener('keydown', e => { if (e.key === 'Escape' && now) { closePanel(true); e.stopPropagation(); } });
}
export const current = () => now?.name;

/** build(panel, close) наполняет панель. Повторный вызов с тем же именем закрывает. */
export function openPanel(name, anchor, build, { hover = false, x, spot } = {}) {
  if (now?.name === name && now.anchor === anchor) { if (!hover) closePanel(); return null; }
  closePanel();
  const e = el('div', 'panel ' + name.split(':')[0]); e.role = 'dialog'; layer.append(e);
  const p = now = { name, anchor, el: e, a: 0, v: 0, goal: 1, hover, x, spot };
  if (!hover) opener = document.activeElement;
  build(e, () => closePanel(true)); place(p); live.push(p); emit('dirty'); emit('panel', name);
  return e;
}
export function place(p = now) {
  if (!p) return;
  const d = desk.getBoundingClientRect(), a = p.anchor.getBoundingClientRect(), bar = p.anchor.closest('.bar')?.getBoundingClientRect() ?? a, w = p.el.offsetWidth;
  const at = p.spot?.(d, p.el); // у настроек своё место на столе
  if (at) { Object.assign(p.el.style, { left: Math.round(at.x) + 'px', top: Math.round(at.y) + 'px', bottom: 'auto' }); return; }
  const middle = p.x ?? a.left + a.width / 2 - d.left;
  p.el.style.left = Math.round(Math.min(d.width - w - 12, Math.max(12, middle - w / 2))) + 'px';
  p.el.style.top = ''; p.el.style.bottom = Math.round(d.bottom - bar.top + 10) + 'px';
}
export function closePanel(back) {
  if (!now) return;
  const was = now; was.goal = 0; was.el.inert = true; now = null;
  if (back && opener?.isConnected) opener.focus({ preventScroll: true });
  emit('panel', null); emit('dirty');
}

export function stepPanels(dt) {
  let moving = false;
  for (let i = live.length - 1; i >= 0; i--) {
    const p = live[i];
    if (p.a !== p.goal || p.v) {
      moving = true;
      if (calm.matches) { p.a = p.goal; p.v = 0; }
      for (let left = Math.min(dt, .05); left > 0; left -= .004) { const h = Math.min(left, .004); p.v += ((p.goal - p.a) * 520 - p.v * 38) * h; p.a += p.v * h; }
      if (Math.abs(p.goal - p.a) < .004 && Math.abs(p.v) < .05) { p.a = p.goal; p.v = 0; }
      p.el.style.opacity = Math.min(1, Math.max(0, p.a)); p.el.style.transform = p.a === 1 ? '' : `translateY(${(1 - p.a) * 14}px) scale(${.96 + .04 * p.a})`;
    }
    if (!p.goal && !p.a) { p.el.remove(); live.splice(i, 1); }
  }
  return moving;
}
export const panelList = () => live.map(p => ({ el: p.el, alpha: Math.min(1, Math.max(0, p.a)) }));
