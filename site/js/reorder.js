// Значки программ переставляются мышью, соседи отъезжают.
import { emit, calm } from './state.js';

export function dragIcons(isle, started) {
  let held, from, moved, base;
  isle.addEventListener('pointerdown', e => { held = e.button ? null : e.target.closest('[data-app]'); if (held) { from = e.clientX; moved = false; base = held.offsetLeft; } });
  addEventListener('pointermove', e => {
    if (!held) return;
    if (!moved) { if (Math.abs(e.clientX - from) < 6) return; moved = true; started(); held.classList.add('held'); }
    const all = [...isle.children], i = all.indexOf(held), x = base + e.clientX - from, mid = x + held.offsetWidth / 2;
    const other = all.find((o, k) => o !== held && (k < i ? mid < o.offsetLeft + o.offsetWidth / 2 : mid > o.offsetLeft + o.offsetWidth / 2));
    if (other) {
      const was = new Map(all.map(o => [o, o.offsetLeft]));
      if (all.indexOf(other) < i) other.before(held); else other.after(held);
      if (!calm.matches) for (const o of all) if (o !== held && was.get(o) !== o.offsetLeft) o.animate([{ transform: `translateX(${was.get(o) - o.offsetLeft}px)` }, { transform: 'none' }], { duration: 220, easing: 'cubic-bezier(.2,.8,.2,1)' });
    }
    held.style.transform = `translateX(${x - held.offsetLeft}px)`; emit('dirty');
  });
  for (const n of ['pointerup', 'pointercancel']) addEventListener(n, () => {
    if (held && moved) { held.classList.remove('held'); held.style.transform = ''; isle.addEventListener('click', e => { e.stopPropagation(); e.preventDefault(); }, { capture: true, once: true }); setTimeout(() => isle.dispatchEvent(new MouseEvent('click')), 0); }
    held = null;
  });
}
