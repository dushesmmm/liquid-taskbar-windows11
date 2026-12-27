// Значки программ и сами блоки переставляются мышью, соседи отъезжают.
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

/** Блоки берутся за любую кнопку, кроме программ. «Пуск» всегда первый (BarWindow.Blocks.cs). */
export function dragBlocks(bar, started, done) {
  let held = null, from, base, moved = false;
  const slide = () => { const t0 = performance.now(), go = n => { emit('dirty'); if (n - t0 < 280) requestAnimationFrame(go); }; requestAnimationFrame(go); };
  const glide = (o, by) => calm.matches || !by || o.animate([{ transform: `translateX(${by}px)` }, { transform: 'none' }], { duration: 240, easing: 'cubic-bezier(.2,.8,.2,1)' });
  bar.onpointerdown = e => { const g = e.target.closest('.isle'); held = e.button || !g || g.matches('.start,.apps') ? null : g; if (held) { from = e.clientX; base = held.offsetLeft; moved = false; } };
  dragBlocks.move = e => {
    if (!held) return; const by = e.clientX - from;
    if (!moved) { if (Math.abs(by) < 6) return; moved = true; started(); held.classList.add('held'); }
    const all = [...bar.children].filter(o => o.offsetWidth), x = Math.min(bar.offsetWidth - held.offsetWidth, Math.max(0, base + by)), mid = x + held.offsetWidth / 2;
    const index = all.filter(o => o !== held && (o.matches('.start') || o.offsetLeft + o.offsetWidth / 2 < mid)).length;
    if (index !== all.indexOf(held)) {
      const was = new Map(all.map(o => [o, o.offsetLeft])), rest = all.filter(o => o !== held);
      if (rest[index]) rest[index].before(held); else rest.at(-1).after(held);
      for (const o of rest) glide(o, was.get(o) - o.offsetLeft); slide();
    }
    held.style.transform = `translateX(${x - held.offsetLeft}px)`; emit('dirty');
  };
  dragBlocks.end = () => {
    if (held && moved) {
      const o = held, by = parseFloat(o.style.transform.slice(11)) || 0; o.classList.remove('held'); o.style.transform = ''; glide(o, by); slide(); done();
      const stop = e => { e.stopPropagation(); e.preventDefault(); }; bar.addEventListener('click', stop, { capture: true, once: true }); setTimeout(() => bar.removeEventListener('click', stop, true), 50);
    }
    held = null;
  };
}
addEventListener('pointermove', e => dragBlocks.move?.(e));
for (const n of ['pointerup', 'pointercancel']) addEventListener(n, () => dragBlocks.end?.());
