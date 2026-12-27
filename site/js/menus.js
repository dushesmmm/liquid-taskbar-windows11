// Меню правой кнопки: у каждого значка свои строки, как в программе.
import { t } from './words.js';
import { state, set } from './state.js';
import * as sound from './sound.js';
import * as wins from './windows.js';
import { openPanel, closePanel } from './panels.js';
import { menuPanel } from './popups.js';
import { cityRows } from './weather.js';
import { launch, mute, openSettings } from './bar.js';

const flip = (name, key) => [t(name), () => set({ [key]: !state[key] }), state[key]];
const ROWS = {
  clock: () => [flip('seconds', 'seconds'), flip('weekday', 'weekday'), flip('date', 'date')],
  volume: () => [[t(state.volume ? 'mute' : 'unmute'), mute]],
  music: () => [[t(sound.isPlaying() ? 'stop' : 'play'), () => sound.toggle()], [t('nextTrack'), () => sound.next()], [t('prevSong'), () => sound.next(-1)], null, flip('glassCover', 'glassCover')],
  weather: () => cityRows(),
  load: () => [[t('tasks'), () => launch('tasks')]],
};
function appRows(app) {
  const w = wins.of(app); if (!w?.open) return [[t('open'), () => launch(app)]];
  return [...(wins.shown(w) ? [[t(w.max ? 'restore' : 'maximize'), () => wins.maximize(app)], [t('minimize'), () => wins.lower(app)]] : [[t('open'), () => launch(app)]]), [t('close'), () => wins.close(app)]];
}

export function showMenu(e, bar) {
  e.preventDefault();
  const x = e.target.closest('[data-app]'), name = Object.keys(ROWS).find(k => e.target.closest(`.isle.${k},.it.${k}`));
  const own = x ? appRows(x.dataset.app) : name ? ROWS[name]() : null;
  const rows = [...(own ? [...own, null] : []), [t('barSettings'), () => openSettings()]];
  closePanel();
  openPanel('menu', x ?? e.target.closest('.it') ?? e.target.closest('.isle') ?? bar, (p, close) => menuPanel(p, close, rows));
}
