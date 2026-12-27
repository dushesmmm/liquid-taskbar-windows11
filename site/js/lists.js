// Списки на месте быстрых настроек: сети Wi-Fi и устройства Bluetooth. Вид из ListPanel.cs: шапка 56, строки 50, внизу ссылка.
import { icons } from './icons.js';
import { t } from './words.js';
import { state, set, el, button } from './state.js';
import { nope } from './tips.js';

/** Шапка с «назад» и кнопкой справа, место под строки и ссылка внизу. */
export function frame(p, back, title, right, link, follow) {
  p.ariaLabel = title;
  const head = el('header'), body = el('div', 'lines'), end = button('link', '', () => follow(end)); end.textContent = link;
  head.append(button('ico', icons.left, back, t('stepBack')), el('b', '', title), right); p.append(head, body, end); return body;
}
export function line({ icon, title, note = '', on, run, menu }) {
  const row = el('div', 'line2'), b = button('', `${icon}<span><b></b><small></small></span>${on ? icons.check : ''}`, run);
  b.querySelector('b').textContent = title; b.querySelector('small').textContent = note; b.classList.toggle('on', !!on); b.disabled = !run; row.append(b);
  if (menu) { const d = button('ico', icons.dots, () => menu(d), t('moreOf')); row.append(d); row.addEventListener('contextmenu', e => { e.preventDefault(); e.stopPropagation(); menu(d); }); }
  return row;
}

export function listPanel(p, back, kind) {
  const wifi = kind === 'wifi', again = button('ico', icons.reload, () => show(), t('moreOf'));
  const body = frame(p, back, wifi ? 'Wi-Fi' : 'Bluetooth', again, t(wifi ? 'netSet' : 'btSet'), nope);
  function show() {
    body.replaceChildren();
    if (!state[kind]) return body.append(line({ icon: icons[kind], title: `${wifi ? 'Wi-Fi' : 'Bluetooth'}: ${t('off')}`, run: () => { set({ [kind]: true }); show(); } }));
    const names = wifi ? ['net1', 'net2', 'net3', 'net4', 'net5'] : ['phones', 'mic'], now = state[kind + 'At'];
    names.forEach((n, i) => body.append(line({ icon: icons[wifi ? 'wifi' : n], title: t(n), on: i === now, note: i === now ? t('connected') : i < 2 ? t('savedNet') : '', run: () => { set({ [kind + 'At']: i }); show(); } })));
  }
  show();
}
