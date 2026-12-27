// Плашка с подписью над кнопкой, как у значков трея в программе.
import { el } from './state.js';
import { t } from './words.js';

let now, timer;
export function tip(at, text, ms) {
  now?.remove(); clearTimeout(timer); if (!at || !text) return;
  const layer = document.querySelector('.layer'), d = layer.getBoundingClientRect(), r = at.getBoundingClientRect();
  now = el('div', 'tip'); now.textContent = text; now.role = 'status'; layer.append(now);
  now.style.left = Math.min(d.width - now.offsetWidth - 8, Math.max(8, r.left + r.width / 2 - d.left - now.offsetWidth / 2)) + 'px'; now.style.top = r.top - d.top - now.offsetHeight - 6 + 'px';
  if (ms) timer = setTimeout(() => now?.remove(), ms);
}
/** Кнопка есть в программе, а браузеру такое нельзя. Так и говорим. */
export const nope = at => tip(at, t('onlyApp'), 1800);
