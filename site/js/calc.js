// Калькулятор: ответ виден сразу, внизу последние подсчёты.
import { icons } from './icons.js';
import { t } from './words.js';
import { el, button } from './state.js';
import { solve, pretty } from './math.js';

const past = [];
let text = '';

export function calcPanel(p) {
  p.ariaLabel = t('calc'); p.tabIndex = -1;
  const live = el('div', 'live'), line = el('div', 'line'), old = el('div', 'old'), keys = el('div', 'keys');
  line.setAttribute('role', 'status');
  const show = () => {
    const v = solve(text); line.textContent = text || '0'; live.textContent = v !== null && /[+−×÷%^]/.test(text.slice(1)) ? '= ' + pretty(v) : ' ';
    line.style.fontSize = text.length > 11 ? '20px' : '';
    old.replaceChildren(...past.slice(0, 2).map(h => button('', `<span>${h.text}</span><b>${pretty(h.v)}</b>`, () => { text = String(h.v); show(); })));
  };
  const press = k => {
    if (k === 'C') text = ''; else if (k === '⌫') text = text.slice(0, -1);
    else if (k === '=') { const v = solve(text); if (v !== null) { if (String(v) !== text) past.unshift({ text, v }); text = String(v).replace('-', '−'); } }
    else if (k === '( )') text += (text.split('(').length > text.split(')').length && /[\d)%]$/.test(text)) ? ')' : '(';
    else if ('+−×÷'.includes(k) && /[+−×÷]$/.test(text)) text = text.slice(0, -1) + k; else if (text.length < 22) text += k;
    show();
  };
  for (const k of ['C', '( )', '%', '÷', '7', '8', '9', '×', '4', '5', '6', '−', '1', '2', '3', '+', '0', '.', '⌫', '='])
    keys.append(button('+−×÷'.includes(k) ? 'op' : k === '=' ? 'eq' : /\d|\./.test(k) ? '' : 'fn', k === '⌫' ? icons.back : k, () => press(k), k === '⌫' ? 'Backspace' : k));
  p.append(old, live, line, keys); show();
  p.addEventListener('keydown', e => {
    const k = { '*': '×', '/': '÷', '-': '−', Enter: '=', Backspace: '⌫', Delete: 'C', ',': '.' }[e.key] ?? e.key;
    if (/^[\d.+−×÷%=⌫C]$/.test(k)) { e.preventDefault(); press(k); } else if (k === '(' || k === ')') press('( )');
  });
  requestAnimationFrame(() => p.focus({ preventScroll: true }));
}
