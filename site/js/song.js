// Песня и управление ею: открывается наведением на обложку.
import { icons } from './icons.js';
import { t } from './words.js';
import { state, set, on, el, button } from './state.js';
import { cover } from './pictures.js';
import { slider } from './popups.js';
import * as sound from './sound.js';
import { clockText } from './plate.js';

export function songPanel(p) {
  p.classList.add('player'); p.ariaLabel = t('music');
  const head = el('div', 'now', '<i></i><span><b></b><small></small></span>'), keys = el('div', 'pads');
  const play = button('', '', () => sound.toggle());
  const flag = (key, icon) => { const b = button('flag', icon, () => { set({ [key]: !state[key] }); b.setAttribute('aria-pressed', state[key]); }, t(key)); b.setAttribute('aria-pressed', state[key]); return b; };
  keys.append(flag('shuffle', icons.shuffle), button('', icons.prev, () => sound.next(-1), t('prevSong')), play, button('', icons.next, () => sound.next(), t('nextTrack')), flag('repeat', icons.repeat));
  const line = slider(t('seek'), '', 0, 0, 1000, v => { sound.seek(v / 1000 * sound.song().long); }), times = el('div', 'times', '<span></span><span></span>'); line.classList.add('thin');
  const move = () => { if (!p.isConnected) return clearInterval(timer); const at = sound.at(), all = sound.song().long; line.refresh(at / all * 1000); times.firstChild.textContent = clockText(at); times.lastChild.textContent = clockText(all); }, timer = setInterval(move, 500);
  p.append(head, line, times, keys, slider(t('songVolume'), icons.volume, state.songVolume, 0, 100, songVolume => set({ songVolume })));
  p.redraw = () => {
    move();
    const s = sound.song(); head.querySelector('b').textContent = s.title; head.querySelector('small').textContent = s.artist;
    head.querySelector('i').replaceChildren(cover(s.c, 160)); play.innerHTML = sound.isPlaying() ? icons.pause : icons.play; play.ariaLabel = t(sound.isPlaying() ? 'stop' : 'play');
  };
  p.redraw();
}
on('song', () => document.querySelector('.panel.player')?.redraw());
