// Меню правой кнопки: у каждого значка свои строки, как в программе.
import { t } from './words.js';
import { state, set, emit } from './state.js';
import * as sound from './sound.js';
import * as wins from './windows.js';
import { openPanel, closePanel } from './panels.js';
import { menuPanel } from './popups.js';
import { nope } from './tips.js';
import { launch, mute, openSettings, openCities, tongues } from './bar.js';

const flip = (name, key) => [t(name), () => set({ [key]: !state[key] }), state[key]];
const only = (name, at) => [t(name), () => nope(at)]; // в программе работает, браузеру нельзя
const ROWS = {
  clock: at => [flip('seconds', 'seconds'), flip('weekday', 'weekday'), flip('date', 'date'), flip('tongue', 'showTongue'), null, only('timeSet', at)],
  tongue: at => [...tongues().map(([, name], i) => [name, () => set({ tongue: i }), state.tongue === i]), null, [t('hide'), () => set({ showTongue: false })], only('tongueSet', at)],
  volume: at => [[t(state.volume ? 'mute' : 'unmute'), mute], flip('volKeys', 'volumeKeys'), only('mixer', at), only('soundSet', at)],
  wifi: at => [only('netSet', at)],
  music: () => [[t(sound.isPlaying() ? 'stop' : 'play'), () => sound.toggle()], [t('nextTrack'), () => sound.next()], [t('prevSong'), () => sound.next(-1)], null, flip('glassCover', 'glassCover')],
  weather: () => [[t('city'), openCities], [t('weatherNew'), () => { }]],
};
/** Меню самого бара: у «Пуска», загрузки, лимита и на пустом месте. */
const common = bar => [[t('barSettings'), () => openSettings()], [t('tasks'), () => launch('tasks')], null, [t('quit'), () => { bar.hidden = true; emit('dirty'); setTimeout(() => { bar.hidden = false; emit('dirty'); }, 2500); }]];
function appRows(app) {
  const w = wins.of(app), off = state.unpinned.includes(app);
  return [[t(app), () => launch(app)], ...(app === 'tasks' ? [] : [[t(off ? 'pin' : 'unpin'), () => set({ unpinned: off ? state.unpinned.filter(a => a !== app) : [...state.unpinned, app] })]]), ...(w?.open ? [[t('closeApp'), () => wins.close(app)]] : [])];
}

export function showMenu(e, bar) {
  e.preventDefault();
  const x = e.target.closest('[data-app]'), name = Object.keys(ROWS).find(k => e.target.closest(`.isle.${k},.it.${k}`));
  const at = x ?? e.target.closest('.it') ?? bar, rows = x ? appRows(x.dataset.app) : name ? [...ROWS[name](at), null, [t('barSettings'), () => openSettings()]] : common(bar);
  closePanel();
  openPanel('menu', at, (p, close) => menuPanel(p, close, rows));
}
