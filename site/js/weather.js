// Погода четырёх городов, выдуманная. Настоящую бар берёт с open-meteo.com, сайт никуда не ходит.
import { icons } from './icons.js';
import { t } from './words.js';
import { state, set } from './state.js';

const CITIES = [
  { icon: 'cloud', now: 6, feels: 3, wind: 4, days: [['cloud', 2, 6], ['rain', 3, 7], ['partly', 1, 8], ['sun', -1, 5], ['partly', 0, 6]] },
  { icon: 'sun', now: 2, feels: -3, wind: 6, days: [['sun', -4, 3], ['partly', -2, 5], ['rain', 1, 7], ['cloud', 0, 4], ['sun', -5, 1]] },
  { icon: 'rain', now: 3, feels: -4, wind: 11, days: [['rain', 1, 4], ['rain', 0, 3], ['cloud', -1, 2], ['partly', -3, 1], ['rain', 1, 5]] },
  { icon: 'partly', now: 11, feels: 10, wind: 3, days: [['partly', 4, 12], ['sun', 3, 13], ['sun', 4, 14], ['cloud', 6, 11], ['rain', 7, 10]] },
];
export const cityNames = () => t('cities').split('|');
export const weather = () => CITIES[state.city] ?? CITIES[0];
const deg = v => (v > 0 && state.lang === 'ru' ? '+' : '') + String(v).replace('-', '−') + '°';
export const degrees = () => deg(weather().now);
export const cityRows = () => cityNames().map((n, i) => [n, () => set({ city: i }), i === state.city]);

export function weatherPanel(p) {
  p.ariaLabel = t('weather');
  const lang = document.documentElement.lang, w = weather();
  p.innerHTML = `<header>${icons[w.icon]}<b>${deg(w.now)}</b><span><strong>${cityNames()[state.city]}</strong><small>${t('feelsLike').replace('{0}°', deg(w.feels))}</small><small>${t('windNow').replace('{0}', w.wind)}</small></span></header>` + w.days.map(([i, a, b], k) => {
    const d = new Date(); d.setDate(d.getDate() + k); const n = d.toLocaleDateString(lang, { weekday: 'long' });
    return `<div class="day"><span>${k ? n[0].toUpperCase() + n.slice(1) : t('today')}</span>${icons[i]}<small>${deg(a)}</small><b>${deg(b)}</b></div>`;
  }).join('');
}
