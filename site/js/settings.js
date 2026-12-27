// Настройки бара: те же разделы, что в программе. Всё меняется на ходу.
import { t, setLang } from './words.js';
import { state, set, emit, el, button } from './state.js';
import { slider } from './popups.js';
import { song } from './sound.js';
import { cityNames } from './weather.js';
import { openSettings } from './bar.js';

export const SCENES = ['silk', 'liquid', 'peaks', 'drops', 'aurora', 'orbit', 'reeded', 'dunes', 'everest'];
/** Какой фон стоит сейчас: выбранный или тот, что достался песне. */
export const sceneNow = () => state.scene === 'auto' ? SCENES[song().seed % SCENES.length] : state.scene;
export const USUAL = { height: 44, bottom: 8, clear: 100 };

export function pickScene(id) { set({ scene: id }); emit('did', 'wall'); }
/** Картинки фонов: и в настройках, и в разделе ниже на странице. */
export function sceneGrid(box) {
  box.replaceChildren(...SCENES.map(id => {
    const b = button('scene', `<img src="img/scene-${id}.webp" width="480" height="270" alt="" loading="lazy"><span>${t(id)}</span>`, () => pickScene(id)); b.dataset.scene = id; return b;
  })); mark();
}
export function mark() { const now = sceneNow(); for (const b of document.querySelectorAll('[data-scene]')) b.setAttribute('aria-pressed', b.dataset.scene === now); }

const label = (name, note) => `<span>${name}${note ? `<small>${note}</small>` : ''}</span>`;
const row = (name, ...kids) => { const r = el('div', 'set', label(name)); r.append(...kids); return r; };
/** Переключатель. flip - на экране наоборот: «прозрачные значки» против color. */
function toggle(key, name, note, flip = false) {
  const i = el('input'), r = el('label', 'set', label(name, note));
  Object.assign(i, { type: 'checkbox', checked: state[key] !== flip, role: 'switch', ariaLabel: name });
  i.addEventListener('change', () => set({ [key]: i.checked !== flip })); r.append(i); return r;
}
/** Несколько вариантов в ряд. options: [значение, подпись]. */
function choice(name, options, now, pick) {
  const box = el('div', 'pick'); box.role = 'group'; box.ariaLabel = name;
  const show = v => [...box.children].forEach((b, i) => b.setAttribute('aria-pressed', options[i][0] === v));
  box.append(...options.map(([v, n]) => button('', n, () => { show(v); pick(v); }))); show(now);
  const r = row(name, box); r.classList.add('wide'); return r;
}
const key = k => v => set({ [k]: v });

const PAGES = {
  look: p => {
    const s = [slider(t('height'), '', state.height, 40, 72, key('height')), slider(t('bottom'), '', state.bottom, 0, 40, key('bottom')), slider(t('clear'), '', state.clear, 0, 100, key('clear'))];
    p.append(choice(t('theme'), [['system', t('asSystem')], ['dark', t('darkShort')], ['light', t('light')]], state.theme, theme => { set({ theme }); emit('did', 'theme'); }),
      toggle('glass', t('glass'), t('glassNote')), toggle('color', t('clearIcons'), '', true), row(t('height'), s[0]), row(t('bottom'), s[1]), row(t('clear'), s[2]),
      button('reset', t('usual'), () => { set(USUAL); s[0].refresh(USUAL.height); s[1].refresh(USUAL.bottom); s[2].refresh(USUAL.clear); }));
  },
  wallpaper: p => {
    const grid = el('div', 'scenes'); p.append(grid); sceneGrid(grid);
    const auto = toggle('scene', t('auto')), i = auto.querySelector('input'); i.checked = state.scene === 'auto';
    i.addEventListener('change', e => { set({ scene: i.checked ? 'auto' : was }); }); const was = sceneNow(); grid.addEventListener('click', () => i.checked = false);
    p.append(auto, choice(t('motion'), [['smooth', t('smooth')], ['low', t('low')], ['still', t('still')]], state.motion, key('motion')), toggle('idle', t('idle'), t('idleNote')));
  },
  blocks: p => p.append(toggle('showMusic', t('music'), t('musicNote')), toggle('glassCover', t('glassCover')), toggle('showWeather', t('weather')),
    choice(t('place'), cityNames().map((n, i) => [i, n]), state.city, key('city')), toggle('showClaude', t('claudeBlock')), toggle('showLoad', t('load')), toggle('showGpu', t('gpuBlock'))),
  clockPage: p => p.append(toggle('seconds', t('seconds')), toggle('weekday', t('weekday')), toggle('date', t('date'))),
  windows: p => p.append(toggle('dive', t('dive'), t('diveNote')), toggle('over', t('over'), t('overNote'))),
  system: p => p.append(choice(t('language'), [['en', 'English'], ['ru', 'Русский'], ['zh', '中文']], state.lang, lang => { setLang(lang); openSettings('system'); })),
};

export function settingsPanel(p, page = 'look') {
  p.ariaLabel = t('barSettings');
  const nav = el('nav'), body = el('div', 'page'); nav.ariaLabel = t('barSettings'); p.append(nav, body);
  const go = id => {
    [...nav.children].forEach(b => b.setAttribute('aria-pressed', b.dataset.page === id));
    body.replaceChildren(el('h2', '', t(id))); PAGES[id](body); body.scrollTop = 0; emit('dirty');
  };
  for (const id of Object.keys(PAGES)) { const b = button('', t(id), () => go(id)); b.dataset.page = id; nav.append(b); }
  go(page);
}
