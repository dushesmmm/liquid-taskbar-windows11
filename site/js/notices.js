// Уведомления за колокольчиком. Клик открывает программу; крестик, корзина и смахивание в любую сторону убирают.
import { apps, icons } from './icons.js';
import { t } from './words.js';
import { el, button, emit, calm } from './state.js';
import { closePanel } from './panels.js';
import { launch } from './bar.js';
import { frame } from './lists.js';
import { nope } from './tips.js';

const START = 6, FAR = 90, FAST = .6; // как в NoticeSwipe.cs
let list = [{ app: 'photo', text: 'note1', at: 4 }, { app: 'web', text: 'note2', at: 26 }, { app: 'folder', text: 'note3', at: 71 }], seen = false;
export const fresh = () => !seen && list.length > 0;

export function noticesPanel(p, back) {
  seen = true; emit('did', 'notices');
  const clear = button('ico', icons.trash, () => { list = []; show(); }, t('clearAll')), body = frame(p, back, t('notices'), clear, t('noticeSet'), nope); body.classList.add('cards');
  function show() {
    clear.hidden = !list.length; const was = new Map([...body.children].map(c => [c.of, c.offsetTop])); body.replaceChildren();
    if (!list.length) body.append(el('p', 'none', t('noNotices')));
    for (const n of list) {
      const d = new Date(Date.now() - n.at * 6e4), time = d.toLocaleTimeString(document.documentElement.lang, { hour: '2-digit', minute: '2-digit', hour12: false }), [title, text] = t(n.text).split('|');
      const c = el('div', 'card'), open = button('', `<small>${apps[n.app]}${t(n.app)}<time>${time}</time></small><b>${title}</b><span>${text}</span>`, () => { list = list.filter(x => x !== n); closePanel(); launch(n.app); });
      c.of = n; c.append(open, button('ico', icons.cross, () => away(c, 1), t('dismiss'))); swipe(c, away); body.append(c);
      const from = was.get(n); if (from !== undefined && from !== c.offsetTop && !calm.matches) c.animate([{ transform: `translateY(${from - c.offsetTop}px)` }, { transform: 'none' }], { duration: 180, easing: 'cubic-bezier(.1,.7,.3,1)' });
    }
    emit('dirty');
  }
  function away(c, side) {
    const done = () => { list = list.filter(x => x !== c.of); show(); }; if (calm.matches) return done(); if (c.gone) return; c.gone = true;
    c.animate([{}, { transform: `translateX(${side * 340}px)`, opacity: 0 }], { duration: 150, easing: 'ease-out', fill: 'forwards' }).onfinish = done;
  }
  show();
}

/** Карточка едет за мышью, пальцем или двумя пальцами по тачпаду. Далеко или быстро - уходит, иначе возвращается. */
function swipe(c, away) {
  let from = null, x = 0, speed = 0, at = 0, moved = false, timer;
  const put = to => { const now = performance.now(); if (now > at) speed = .5 * speed + .5 * (to - x) / (now - at); x = to; at = now; c.style.transform = `translateX(${x}px)`; c.style.opacity = 1 - .7 * Math.min(1, Math.abs(x) / 324); };
  const drop = () => {
    if (performance.now() - at > 80) speed = 0;
    if (Math.abs(x) > FAR || Math.abs(speed) > FAST && speed * x > 0) return away(c, Math.sign(x));
    if (!calm.matches) c.animate([{ transform: `translateX(${x}px)`, opacity: c.style.opacity }, { transform: 'none', opacity: 1 }], { duration: 220, easing: 'cubic-bezier(.3,1.4,.5,1)' }); x = 0; c.style.transform = c.style.opacity = '';
  };
  c.addEventListener('pointerdown', e => { if (!e.button && !c.gone) { from = e.clientX; moved = false; speed = 0; at = performance.now(); } });
  c.addEventListener('pointermove', e => { if (from === null) return; const to = e.clientX - from; if (!moved && Math.abs(to) < START) return; if (!moved) c.setPointerCapture(e.pointerId); moved = true; put(to); });
  for (const n of ['pointerup', 'pointercancel']) c.addEventListener(n, () => { if (from === null) return; from = null; if (moved) drop(); });
  c.addEventListener('click', e => { if (moved) { e.stopPropagation(); e.preventDefault(); moved = false; } }, true);
  c.addEventListener('wheel', e => { if (Math.abs(e.deltaX) <= Math.abs(e.deltaY) || c.gone) return; e.preventDefault(); put(x - e.deltaX); speed = 0; clearTimeout(timer); if (Math.abs(x) > 2 * FAR) drop(); else timer = setTimeout(() => { speed = 0; drop(); }, 140); }, { passive: false });
}
