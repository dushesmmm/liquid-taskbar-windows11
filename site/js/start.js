// «Пуск» и поиск: сетка программ, опечатки, сокращения, чужая раскладка, счёт.
import { apps, icons } from './icons.js';
import { t, everywhere } from './words.js';
import { state, set, emit, el, button, isDark } from './state.js';
import { solve, pretty } from './math.js';
import { launch, openSettings } from './bar.js';
import * as sound from './sound.js';
import { place } from './panels.js';
import { nope } from './tips.js';

const things = () => [
  ...['folder', 'web', 'code', 'photo', 'calc'].map(a => ({ key: a, icon: apps[a], run: () => launch(a) })),
  { key: 'wallpaper', icon: icons.picture, run: () => openSettings('wallpaper') }, { key: 'settings', icon: icons.gear, run: () => openSettings() },
  { key: 'tasks', icon: apps.tasks, run: () => launch('tasks') },
  { key: 'dark', icon: icons.moon, run: () => set({ theme: isDark() ? 'light' : 'dark' }) },
  { key: 'bluetooth', icon: icons.bluetooth, run: () => set({ bluetooth: !state.bluetooth }) },
  { key: 'wifi', icon: icons.wifi, run: () => set({ wifi: !state.wifi }) },
  { key: 'music', icon: icons.play, run: () => sound.toggle() },
];
const SHORT = { tasks: 'taskmgr cpu процессор память диспетчер', calc: 'calc кальк 1+1', folder: 'explorer files fe проводник', web: 'chrome хром browser gh', code: 'code vs код', photo: 'pics фотки', bluetooth: 'блютус блютуз bt', wifi: 'вайфай', music: 'spotify спотифай', wallpaper: 'wall обои background фон' };
const EN = "qwertyuiop[]asdfghjkl;'zxcvbnm,.", RU = 'йцукенгшщзхъфывапролджэячсмитьбю';
const swap = s => [...s].map(c => { const a = EN.indexOf(c), b = RU.indexOf(c); return a >= 0 ? RU[a] : b >= 0 ? EN[b] : c; }).join('');

/** Сколько правок между словами; перестановка соседних букв - одна. */
function edits(a, b) {
  const d = Array.from({ length: a.length + 1 }, (_, i) => [i, ...Array(b.length).fill(0)]); for (let j = 1; j <= b.length; j++) d[0][j] = j;
  for (let i = 1; i <= a.length; i++) for (let j = 1; j <= b.length; j++) {
    d[i][j] = Math.min(d[i - 1][j] + 1, d[i][j - 1] + 1, d[i - 1][j - 1] + (a[i - 1] !== b[j - 1]));
    if (i > 1 && j > 1 && a[i - 1] === b[j - 2] && a[i - 2] === b[j - 1]) d[i][j] = Math.min(d[i][j], d[i - 2][j - 2] + 1);
  }
  return d[a.length][b.length];
}
function score(item, q) {
  let best = 0;
  for (const name of [...everywhere(item.key), ...(SHORT[item.key] ?? '').split(' ')]) for (const w of [name.toLowerCase(), ...name.toLowerCase().split(/[\s-]+/)]) {
    if (!w) continue;
    if (w === q) best = Math.max(best, 100); else if (w.startsWith(q)) best = Math.max(best, 90 - w.length + q.length);
    else if (q.length > 2 && w.includes(q)) best = Math.max(best, 50);
    else if (q.length > 3) { const e = Math.min(edits(q, w), edits(q, w.slice(0, q.length))); if (e <= (q.length > 6 ? 2 : 1)) best = Math.max(best, 45 - e * 8); }
  }
  return best;
}
export function search(text) {
  const q = text.trim().toLowerCase(); if (!q) return [];
  return things().map(i => ({ ...i, score: Math.max(score(i, q), score(i, swap(q)) - 5) })).filter(i => i.score > 0).sort((a, b) => b.score - a.score).slice(0, 5);
}

export function startPanel(p, close, typed) {
  const input = el('input'); Object.assign(input, { type: 'text', placeholder: t('searchWord'), ariaLabel: t('find'), autocomplete: 'off', spellcheck: false });
  const head = el('label', 'find', icons.search); head.append(input);
  const top = el('div', 'top'), off = button('ico', icons.power, () => nope(off), t('power')), again = button('ico', icons.reload, () => nope(again), t('restartPc')); top.append(head, off, again);
  const body = el('div', 'found'); p.append(top, body); p.ariaLabel = t('start');
  let rows = [], at = 0;
  const pick = i => { at = i; [...body.children].forEach((e, k) => e.classList.toggle('sel', k === i)); };
  const go = i => { const r = rows[i]; if (!r) return; close(); r.run(); };

  function show() {
    const q = input.value; body.className = 'found' + (q.trim() ? '' : ' grid'); body.replaceChildren();
    if (!q.trim()) {
      rows = things(); body.append(...rows.map((r, i) => button('tile', r.icon + `<span>${t(r.key)}</span>`, () => go(i)))); at = -1; place(); return;
    }
    const sum = /[+\-*/^%×÷]/.test(q.trim().slice(1)) ? solve(q) : null; rows = search(q);
    if (rows[0]?.key === 'calc' && q.length > 4) emit('did', 'search');
    body.append(...rows.map((r, i) => button('row', r.icon + `<span>${t(r.key)}</span>`, () => go(i))));
    if (sum !== null) {
      const b = button('row sum', `${icons.back}<span><b></b><small>${t('copyResult')}</small></span>`, () => run()), run = () => navigator.clipboard?.writeText(String(sum)).then(() => b.querySelector('small').textContent = t('copied'), () => { });
      b.querySelector('svg').outerHTML = apps.calc; b.querySelector('b').textContent = '= ' + pretty(sum); rows = [{ run, stay: true }, ...rows]; body.prepend(b);
    }
    const web = () => window.open('https://www.google.com/search?q=' + encodeURIComponent(q.trim()), '_blank', 'noopener'); rows.push({ run: web });
    body.append(button('row web', icons.globe + '<span></span>', () => go(rows.length - 1))); body.lastChild.querySelector('span').textContent = t('google').replace('{0}', q.trim()); pick(0); place();
  }
  input.addEventListener('input', show);
  input.addEventListener('keydown', e => {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); if (rows.length) pick((at + (e.key === 'ArrowDown' ? 1 : -1) + rows.length) % rows.length); }
    if (e.key === 'Enter') { e.preventDefault(); if (rows[at]?.stay) rows[at].run(); else go(at); }
  });
  show(); requestAnimationFrame(() => input.focus({ preventScroll: true }));
  if (typed) [...typed].forEach((c, i) => setTimeout(() => { if (input.isConnected) { input.value += c; show(); } }, 350 + i * 85));
}
