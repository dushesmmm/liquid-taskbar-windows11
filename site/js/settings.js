// Настройки бара: обои и вид. Всё меняется на ходу.
import { t } from './words.js';
import { state, set, emit, el, button } from './state.js';
import { slider } from './popups.js';

export const SCENES = ['silk', 'liquid', 'peaks', 'drops', 'aurora', 'orbit', 'reeded', 'dunes', 'everest'];

export function pickScene(id) { set({ scene: id }); emit('did', 'wall'); }
/** Картинки фонов: и в настройках, и в разделе ниже на странице. */
export function sceneGrid(box) {
  box.replaceChildren(...SCENES.map(id => {
    const b = button('scene', `<img src="img/scene-${id}.webp" width="480" height="270" alt="" loading="lazy"><span>${t(id)}</span>`, () => pickScene(id)); b.dataset.scene = id; return b;
  })); mark();
}
export function mark() { for (const b of document.querySelectorAll('[data-scene]')) b.setAttribute('aria-pressed', b.dataset.scene === state.scene); }

export function settingsPanel(p) {
  p.ariaLabel = t('settings');
  const grid = el('div', 'scenes'); p.append(el('h2', '', t('wallpaper')), grid, el('h2', '', t('look'))); sceneGrid(grid);
  const row = (name, ...kids) => { const r = el('div', 'set', `<span>${name}</span>`); r.append(...kids); return r; };
  const check = (key, name) => { const i = el('input'); Object.assign(i, { type: 'checkbox', checked: state[key], role: 'switch', ariaLabel: name }); i.addEventListener('change', () => set({ [key]: i.checked })); const r = el('label', 'set', `<span>${name}</span>`); r.append(i); return r; };
  const h = slider(t('height'), '', state.height, 40, 72, height => set({ height })), c = slider(t('clear'), '', state.clear, 0, 100, clear => set({ clear }));
  p.append(row(t('height'), h), row(t('clear'), c), check('glass', t('glass')), check('color', t('color')),
    button('reset', t('reset'), () => { set({ height: 44, clear: 100, glass: true, color: false }); h.refresh(44); c.refresh(100); p.querySelectorAll('input[type=checkbox]').forEach((i, k) => i.checked = k === 0); }));
}
