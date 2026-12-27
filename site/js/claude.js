// Лимит Claude: кольцо на баре и числа по клику. Рисунок и строки из ClaudeItem.cs, числа выдуманные.
import { t } from './words.js';
import { state, set } from './state.js';
import { menuPanel } from './popups.js';

const SPENT = 38, WEEK = 21, RAYS = [7, 6, 7.2, 6.4, 6.7, 5.9, 7.2, 6.2, 6.9, 6, 7];
const star = RAYS.map((r, i) => { const a = Math.PI * 2 * i / RAYS.length - .2, [x, y] = [Math.cos(a), Math.sin(a)]; return `M${(18 + x * 1.2).toFixed(2)} ${(18 + y * 1.2).toFixed(2)}L${(18 + x * r).toFixed(2)} ${(18 + y * r).toFixed(2)}`; }).join('');

/** Без кнопки отдаёт рисунок, с кнопкой обновляет её. */
export function claudeRing(b) {
  if (!b) return `<svg viewBox="0 0 36 36" fill="none" stroke="currentColor" stroke-linecap="round"><circle cx="18" cy="18" r="12.75" stroke-width="2.5" opacity=".24"/><circle class="spent" cx="18" cy="18" r="12.75" stroke-width="2.5" pathLength="100" transform="rotate(-90 18 18)"/><path class="star" d="${star}" stroke-width="1.6"/></svg><span>${SPENT}</span>`;
  b.classList.toggle('empty', !state.limit); b.querySelector('.spent').style.strokeDasharray = `${state.limit ? SPENT : 0} 200`; b.ariaLabel = state.limit ? t('claude') : t('limitNone');
}
export function claudePanel(p, close) {
  p.ariaLabel = t('limitHead');
  const lang = document.documentElement.lang, put = (s, ...v) => v.reduce((r, x, i) => r.replace(`{${i}}`, x), s), clock = d => d.toLocaleTimeString(lang, { hour: '2-digit', minute: '2-digit', hour12: false });
  const soon = new Date(Date.now() + 79e5), later = new Date(Date.now() + 27e7), day = later.toLocaleDateString(lang, { day: 'numeric', month: 'short' }).replace('.', '');
  menuPanel(p, close, [t('limitHead'), ...(state.limit ? [put(t('limitHours'), SPENT + '%', put(t('resetAt'), clock(soon))), put(t('limitWeek'), WEEK + '%', put(t('resetDay'), day, clock(later)))] : [t('limitNone')]), null, put(t('limitToday'), lang === 'ru' ? '412К' : '412K'), null,
    [t(state.limit ? 'limitOff' : 'limitOn'), () => set({ limit: !state.limit })]]);
}
