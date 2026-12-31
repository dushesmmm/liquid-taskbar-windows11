// Настройки бара: те же разделы, что в программе. Всё меняется на ходу.
import { t, setLang } from './words.js';
import { state, set, emit, el, button } from './state.js';
import { slider } from './popups.js';
import { song } from './sound.js';
import { cityNames } from './weather.js';
import { openSettings, openCities, openNews } from './bar.js';
import { icons } from './icons.js';
import { place } from './panels.js';

const REPO = 'https://github.com/dushesmmm/liquid-taskbar-windows11';

export const SCENES = ['silk', 'liquid', 'peaks', 'drops', 'aurora', 'orbit', 'reeded', 'dunes', 'everest', 'waves'];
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

/** idle - на сайте строка ничего не делает, у неё точка. */
const label = (name, note, idle) => `<span${idle ? ' class="idle"' : ''}>${name}${note ? `<small>${note}</small>` : ''}</span>`;
const row = (name, note, ...kids) => { const r = el('div', 'set', label(name, note)); r.append(...kids); return r; };
/** Переключатель. flip - на экране наоборот: «прозрачные значки» против color. */
function toggle(key, name, note, { flip = false, idle = false } = {}) {
  const i = el('input'), r = el('label', 'set', label(name, note, idle));
  Object.assign(i, { type: 'checkbox', checked: state[key] !== flip, role: 'switch', ariaLabel: name });
  i.addEventListener('change', () => set({ [key]: i.checked !== flip })); r.append(i); return r;
}
const idle = { idle: true };
/** Несколько вариантов в ряд, все на виду. options: [значение, подпись]. */
function choice(name, options, now, pick) {
  const box = el('div', 'pick'); box.role = 'group'; box.ariaLabel = name;
  const show = v => [...box.children].forEach((b, i) => b.setAttribute('aria-pressed', options[i][0] === v));
  box.append(...options.map(([v, n]) => button('', n, () => { show(v); pick(v); }))); show(now);
  const r = row(name, '', box); r.classList.add('many'); return r;
}
/** Один вариант между стрелками, по кругу. */
function pickOne(name, options, now, pick) {
  const says = el('span'), box = el('div', 'one'); says.role = 'status'; let at = options.findIndex(o => o[0] === now);
  const go = by => { at = (at + by + options.length) % options.length; says.textContent = options[at][1]; if (by) pick(options[at][0]); };
  box.append(button('ico', icons.chevron, () => go(-1), t('stepBack')), says, button('ico', icons.right, () => go(1), t('stepNext'))); go(0);
  return row(name, '', box);
}
function slide(name, unit, key, min, max) {
  const says = el('output'), show = v => says.textContent = v + unit, s = slider(name, '', state[key], min, max, v => { show(v); set({ [key]: v }); }); show(state[key]);
  const r = row(name, '', s, says); r.classList.add('level'); r.to = v => { s.refresh(v); show(v); }; return r;
}
const link = (name, note, icon, go) => button('set go', label(name, note) + icon, go);
const web = path => () => window.open(REPO + path, '_blank', 'noopener');
const key = k => v => set({ [k]: v });

// Разделы, строки и подписи те же и в том же порядке, что в src/Bar/SettingsPages.cs.
const PAGES = {
  look: [icons.palette, p => {
    const s = [slide(t('height'), ' px', 'height', 40, 72), slide(t('bottom'), ' px', 'bottom', 0, 40), slide(t('clear'), '%', 'clear', 0, 100)];
    p.append(choice(t('theme'), [['system', t('asSystem')], ['dark', t('darkShort')], ['light', t('light')]], state.theme, theme => { set({ theme }); emit('did', 'theme'); }),
      toggle('glass', t('glass'), t('glassNote')), toggle('color', t('clearIcons'), '', { flip: true }), ...s,
      link(t('usual'), '', icons.undo, () => { set(USUAL); s[0].to(USUAL.height); s[1].to(USUAL.bottom); s[2].to(USUAL.clear); }));
  }],
  wallpaper: [icons.picture, p => {
    p.append(toggle('wallpaper', t('live'), t('liveNote')), pickOne(t('scene'), [...SCENES, 'auto'].map(id => [id, t(id)]), state.scene, pickScene),
      choice(t('plateGlass'), [['clean', t('clean')], ['frost', t('frost')], ['thick', t('thick')], ['none', t('none')]], state.plateGlass, key('plateGlass')),
      choice(t('plate'), [['classic', t('classic')], ['cover', t('coverPlate')], ['slim', t('slim')], ['clock', t('clockPlate')]], state.plate, key('plate')),
      choice(t('track'), [['bars', t('bars')], ['time', t('time')], ['wave', t('wave')], ['none', t('nothingHere')]], state.track, key('track')),
      choice(t('motion'), [['smooth', t('smooth')], ['low', t('low')], ['still', t('still')]], state.motion, key('motion')), toggle('idle', t('idle'), t('idleNote')));
    if (innerWidth >= 900) p.append(choice(t('monitors'), [['main', t('main')], ['all', t('all')], ['joined', t('joined')]], state.monitors, key('monitors')),
      choice(t('plateOn'), [['main', t('main')], ['other', t('other')], ['all', t('all')], ['nowhere', t('nowhere')]], state.plateOn, key('plateOn')));
  }],
  blocks: [icons.grid, p => p.append(toggle('showMusic', t('music'), t('musicNote')), toggle('glassCover', t('glassCover')), toggle('findCovers', t('findCovers'), t('findNote'), idle), toggle('showWeather', t('weather')),
    link(t('place'), cityNames()[state.city], icons.right, () => openCities()), toggle('showTongue', t('tongue'), t('tongueNote')), toggle('showClaude', t('claudeBlock')), toggle('showLoad', t('load')), toggle('showGpu', t('gpuBlock')))],
  clockPage: [icons.clock, p => p.append(toggle('seconds', t('seconds')), toggle('weekday', t('weekday')), toggle('date', t('date')))],
  windows: [icons.windows, p => p.append(toggle('dive', t('dive'), t('diveNote')), toggle('allScreens', t('allScreens'), '', idle), toggle('ownCalc', t('ownCalc'), t('calcNote'), idle),
    toggle('over', t('over'), t('overNote')), toggle('nativeBar', t('nativeBar'), t('nativeNote'), idle))],
  keysPage: [icons.keyboard, p => p.append(toggle('altTab', t('altTab'), '', idle), toggle('winTab', t('winTab'), '', idle), toggle('winV', t('winV'), '', idle), toggle('peekPics', t('peekPics'), t('peekNote'), idle), toggle('winKey', t('winKey'), '', idle))],
  system: [icons.laptop, p => p.append(toggle('autostart', t('autostart'), '', idle), toggle('lightGlass', t('lightGlass'), t('lightNote')),
    choice(t('language'), [['ru', 'Русский'], ['en', 'English'], ['zh', '简体中文']], state.lang, lang => { setLang(lang); openSettings('system'); }),
    toggle('daily', t('daily'), t('dailyNote'), idle), link(t('updates'), t('checkNow'), icons.reload, web('/releases')), link(t('news'), '', icons.right, () => openNews()), link(t('about'), t('version').replace('{0}', '2.6.0'), icons.open, web('')))],
};

/** Посреди стола, а с обоями - в правом верхнем углу: посередине плашка, которую настраивают. Так же в программе. */
export function settingsSpot(d, e) {
  if (d.width < 900) return null;
  return e.dataset.page === 'wallpaper' ? { x: d.width - e.offsetWidth - 12, y: 12 } : { x: (d.width - e.offsetWidth) / 2, y: Math.max(12, (d.height - e.offsetHeight) / 2) };
}

export function settingsPanel(p, close, page = 'look') {
  p.ariaLabel = t('barSettings');
  const nav = el('nav'), body = el('div', 'page'), title = el('h2'), side = el('div', 'side', `<b>${t('settings')}</b>`); nav.ariaLabel = t('barSettings'); side.append(nav);
  const top = el('header'); top.append(title, button('ico', icons.cross, close, t('closeIt'))); const main = el('div', 'main'); main.append(top, body); p.append(side, main);
  let slideUntil = 0;
  const follow = () => { emit('dirty'); if (performance.now() < slideUntil) requestAnimationFrame(follow); }; // стекло едет за панелью
  const go = (id, first) => {
    p.dataset.page = id; [...nav.children].forEach(b => b.setAttribute('aria-pressed', b.dataset.page === id));
    title.textContent = t(id); body.replaceChildren(); PAGES[id][1](body); body.scrollTop = 0;
    if (body.querySelector('.idle')) body.append(el('p', 'hint', t('inert')));
    emit('page', id); if (!first) { place(); slideUntil = performance.now() + 400; } follow();
  };
  for (const id of Object.keys(PAGES)) { const b = button('', PAGES[id][0] + `<span>${t(id)}</span>`, () => go(id)); b.dataset.page = id; nav.append(b); }
  go(PAGES[page] ? page : 'look', true);
}
