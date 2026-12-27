// Уведомления: карточки в быстрых настройках за колокольчиком. Клик открывает программу, крестик убирает.
import { apps, icons } from './icons.js';
import { t } from './words.js';
import { el, button, emit } from './state.js';
import { closePanel } from './panels.js';
import { launch } from './bar.js';

let list = [{ app: 'photo', text: 'note1', at: 4 }, { app: 'web', text: 'note2', at: 26 }, { app: 'folder', text: 'note3', at: 71 }], seen = false;
export const fresh = () => !seen && list.length > 0;

export function noticesPanel(p, back) {
  p.ariaLabel = t('notices'); seen = true; emit('did', 'notices');
  const clear = button('ico', icons.trash, () => { list = []; show(); }, t('clearAll')), head = el('header'), body = el('div', 'cards');
  head.append(button('ico', icons.left, back, t('settings')), el('b', '', t('notices')), clear); p.append(head, body);
  function show() {
    clear.hidden = !list.length; body.replaceChildren();
    if (!list.length) body.append(el('p', 'none', t('noNotices')));
    for (const n of list) {
      const d = new Date(Date.now() - n.at * 6e4), time = d.toLocaleTimeString(document.documentElement.lang, { hour: '2-digit', minute: '2-digit', hour12: false }), [title, text] = t(n.text).split('|');
      const c = el('div', 'card'), open = button('', `<small>${apps[n.app]}${t(n.app)}<time>${time}</time></small><b>${title}</b><span>${text}</span>`, () => { list = list.filter(x => x !== n); closePanel(); launch(n.app); });
      c.append(open, button('ico', icons.cross, () => { list = list.filter(x => x !== n); show(); }, t('dismiss'))); body.append(c);
    }
    emit('dirty');
  }
  show();
}
