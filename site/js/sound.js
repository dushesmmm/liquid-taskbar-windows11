// Песни сочиняются на ходу: бочка, тарелка, бас и аккорды. Файлов нет, звук только после клика.
import { state, on, set, emit } from './state.js';

// c - пять цветов обложки, от тёмного к яркому. chords - ноты в полутонах от ля.
export const songs = [
  { title: 'Slow Ember', artist: 'Paper Coast', seed: 1, long: 192, bpm: 112, wave: 'sawtooth', c: ['#2a0a1e', '#8c1d3f', '#e2483d', '#ff9a3c', '#ffd9a0'], chords: [[0, 3, 7, 10], [-4, 0, 3, 7], [-7, -4, 0, 3], [-2, 2, 5, 8]] },
  { title: 'Night Ferry', artist: 'Low Harbour', seed: 3, long: 221, bpm: 98, wave: 'triangle', c: ['#04122b', '#0a3d8f', '#1f7bff', '#5cc8ff', '#d6f3ff'], chords: [[-5, -1, 2, 6], [-3, 0, 4, 7], [-8, -5, -1, 2], [-10, -6, -3, 0]] },
  { title: 'Greenhouse', artist: 'Fern Index', seed: 5, long: 174, bpm: 120, wave: 'square', c: ['#03201f', '#0b5f57', '#19b394', '#8fe8b0', '#f0ffd8'], chords: [[-7, -3, 0, 4], [-5, -1, 2, 5], [-3, 0, 4, 7], [-10, -7, -3, 0]] },
];
export const song = () => songs[state.song % songs.length];

let ctx, master, meter, data, timer, beat = 0, when = 0, playing = false;
const quiet = { bass: 0, mid: 0, high: 0, bars: [0, 0, 0, 0, 0] };
export const isPlaying = () => playing;
const beatLong = () => 15 / song().bpm;
/** Какая секунда песни играет. */
export const at = () => Math.min(song().long, Math.max(0, beat * beatLong() - (playing ? Math.max(0, when - ctx.currentTime) : 0)));
export function seek(second) { beat = Math.round(second / beatLong()); if (playing) when = ctx.currentTime + .05; emit('song'); }
export const next = (by = 1) => { set({ song: (state.song + by + songs.length) % songs.length }); beat = 0; emit('song'); };

export function toggle() {
  if (!ctx) start();
  playing = !playing;
  if (playing) { ctx.resume(); when = ctx.currentTime + .06; timer = setInterval(plan, 60); plan(); emit('did', 'music'); }
  else { clearInterval(timer); ctx.suspend(); }
  emit('song'); emit('dirty');
}

function start() {
  ctx = new AudioContext(); master = ctx.createGain(); meter = ctx.createAnalyser();
  meter.fftSize = 512; meter.smoothingTimeConstant = .72; data = new Uint8Array(meter.frequencyBinCount);
  const press = ctx.createDynamicsCompressor(); press.connect(meter); press.connect(master); master.connect(ctx.destination);
  start.bus = press; loud(); on('state', loud);
}
const loud = () => { if (master) master.gain.setTargetAtTime((state.volume * state.songVolume / 1e4) ** 2 * .75, ctx.currentTime, .03); };

function plan() {
  const s = song(), step = 60 / s.bpm / 4;
  if (when < ctx.currentTime - .5) when = ctx.currentTime + .05; // вкладка спала
  if (beat * step >= s.long) { if (state.repeat) { beat = 0; emit('song'); } else next(state.shuffle ? 1 + Math.floor(Math.random() * (songs.length - 1)) : 1); return; }
  while (when < ctx.currentTime + .2) { play(s, beat++, when, step); when += step; }
}
function play(s, n, at, step) {
  const i = n % 16, chord = s.chords[Math.floor(n / 16) % s.chords.length], hz = k => 220 * 2 ** (k / 12);
  if (i % 4 === 0) kick(at);
  if (i % 4 === 2) hiss(at, .05, .16); else if (i % 2) hiss(at, .025, .06);
  if (i === 4 || i === 12) hiss(at, .16, .22, 1800);
  if ([0, 3, 6, 8, 11, 14].includes(i)) note(hz(chord[0] - 24), at, step * 1.6, .34, 'sawtooth', 420);
  if (i === 0) for (const k of chord) note(hz(k), at, step * 15, .06, s.wave, 1300, .09);
  if ([2, 5, 8, 10, 13].includes(i)) note(hz(chord[(i * 3 + Math.floor(n / 16)) % 4] + 12), at, step * 2.5, .07, 'triangle', 3800);
}
function fade(level, at, long, soft = .005) {
  const g = ctx.createGain(); g.gain.setValueAtTime(0, at); g.gain.linearRampToValueAtTime(level, at + soft);
  g.gain.exponentialRampToValueAtTime(.0008, at + long); g.connect(start.bus); return g;
}
function note(hz, at, long, level, type, cut, soft) {
  const o = ctx.createOscillator(), f = ctx.createBiquadFilter();
  o.type = type; o.frequency.value = hz; f.type = 'lowpass'; f.frequency.value = cut; o.connect(f).connect(fade(level, at, long, soft)); o.start(at); o.stop(at + long);
}
function kick(at) {
  const o = ctx.createOscillator(); o.frequency.setValueAtTime(140, at); o.frequency.exponentialRampToValueAtTime(42, at + .11);
  o.connect(fade(.9, at, .3)); o.start(at); o.stop(at + .3);
}
let grain;
function hiss(at, long, level, cut = 7000) {
  if (!grain) { grain = ctx.createBuffer(1, ctx.sampleRate * .3, ctx.sampleRate); const d = grain.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1; }
  const b = ctx.createBufferSource(), f = ctx.createBiquadFilter(); b.buffer = grain; f.type = 'highpass'; f.frequency.value = cut;
  b.connect(f).connect(fade(level, at, long, .001)); b.start(at); b.stop(at + long);
}

/** Полосы от низких к высоким: столбики на плашке. */
const still = Array(24).fill(0);
export function levels() {
  if (!playing || !ctx) return still;
  meter.getByteFrequencyData(data);
  return still.map((_, i) => { const a = Math.floor(1.28 ** i / 2.2) + 1, b = Math.min(data.length, Math.floor(1.28 ** (i + 1) / 2.2) + 2); let s = 0; for (let k = a; k < b; k++) s += data[k]; return b > a ? Math.min(1, (s / (b - a) / 255) ** 3.4 * (.75 + i / 9)) : 0; });
}

/** Что сейчас слышно: для столбиков на баре и для фона. */
export function pulse() {
  if (!playing || !ctx) return quiet;
  meter.getByteFrequencyData(data);
  const part = (a, b) => { let s = 0; for (let i = a; i < b; i++) s += data[i]; return s / (b - a) / 255; };
  const bass = part(0, 3), mid = part(5, 24), high = part(40, 140);
  return { bass: Math.max(0, bass * 1.7 - .7), mid, high: Math.min(1, high * 2), bars: [part(5, 9), part(1, 3) ** 2, bass ** 3, part(9, 18), Math.min(1, high * 2.2)] };
}
