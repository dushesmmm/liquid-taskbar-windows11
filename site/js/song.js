// Песня и управление ею: открывается наведением на обложку.
import { icons } from './icons.js';
import { t } from './words.js';
import { state, set, on, el, button } from './state.js';
import { cover } from './pictures.js';
import { slider } from './popups.js';
import * as sound from './sound.js';

export function songPanel(p) {
  p.classList.add('player'); p.ariaLabel = t('music');
  const head = el('div', 'now', '<i></i><span><b></b><small></small></span>'), keys = el('div', 'pads');
  const play = button('', '', () => sound.toggle());
  keys.append(button('', icons.next, () => sound.next(-1), t('prevSong')), play, button('', icons.next, () => sound.next(), t('nextTrack'))); keys.firstChild.classList.add('flip');
  p.append(head, keys, slider(t('songVolume'), icons.volume, state.songVolume, 0, 100, songVolume => set({ songVolume })));
  p.redraw = () => {
    const s = sound.song(); head.querySelector('b').textContent = s.title; head.querySelector('small').textContent = s.artist;
    head.querySelector('i').replaceChildren(cover(s.c, 160)); play.innerHTML = sound.isPlaying() ? icons.pause : icons.play; play.ariaLabel = t(sound.isPlaying() ? 'stop' : 'play');
  };
  p.redraw();
}
on('song', () => document.querySelector('.panel.player')?.redraw());
