// Сборка первого экрана и кадр: пружины, фон, окна, стекло.
import { createRenderer } from './gl.js';
import * as wins from './windows.js';
import * as sound from './sound.js';
import { state, on, emit, calm, set, isDark } from './state.js';
import { pickLang, applyLang, setLang } from './words.js';
import { initPanels, stepPanels, panelList, closePanel, place } from './panels.js';
import { buildBar, islands, icon, stepDips, showPulse, tick, openStart, openSettings, openPreview, refresh } from './bar.js';
import { startTour, tourPane } from './tour.js';
import { paintText } from './paint.js';
import * as wall from './wall.js';
import { sceneGrid, mark, sceneNow } from './settings.js';

const $ = s => document.querySelector(s), desk = $('.desk'), hero = $('.hero'), canvas = $('#glass'), layer = $('.layer');
pickLang(); applyLang();

let R = null, W = 0, H = 0, text = null, dirty = true, seen = true, time = 8, lastSky = 0, last = 0, asked = 0, slow = 0, detail = 1, edge = 0, pace = 12; // pace - не чаще, чем раз в столько миллисекунд
const felt = { bass: 0, mid: 0, high: 0 }; // звук для фона, сглаженный: иначе картинка дрожит
let colors = flat(sound.song().c), goal = colors, painted = false;
function flat(c) { return new Float32Array(c.flatMap(h => [1, 3, 5].map(i => parseInt(h.substr(i, 2), 16) / 255))); }
const wake = () => { dirty = true; if (!asked) { asked = requestAnimationFrame(frame); } };

try { R = createRenderer(canvas); } catch (e) { console.error(e); }
if (R) document.documentElement.classList.add('gl'); else document.documentElement.classList.add('plain');

async function loadScene(id) {
  const m = await import(`../scenes/${id}.js`);
  if (sceneNow() !== id) return;
  try { R.setScene(m.default); painted = true; } catch (e) { console.error(id, e); if (id !== 'liquid') set({ scene: 'liquid' }); }
  lastSky = 0; wake();
}

function size() {
  const r = desk.getBoundingClientRect(); if (!r.width) return;
  const grew = r.width !== W || r.height !== H; [W, H] = [r.width, r.height];
  if (R && grew) { R.resize(W, H); wins.arrange(W, H); lastSky = 0; }
  write(); place(); wake();
}
function write() {
  if (!R || !W) return;
  const r = document.createRange(); r.selectNodeContents($('h1')); edge = r.getBoundingClientRect().right - desk.getBoundingClientRect().left;
  text = R.texture(paintText(hero, desk, W, H, Math.min(devicePixelRatio || 1, 2)), text); wake();
}
/** Ссылки и кнопки под окном не нажимаются. */
function cover() {
  const d = desk.getBoundingClientRect();
  for (const e of hero.querySelectorAll('a,button')) { const r = e.getBoundingClientRect(); e.style.pointerEvents = wins.hit(r.left + r.width / 2 - d.left, r.top + r.height / 2 - d.top) ? 'none' : ''; }
}

function look() {
  const s = document.documentElement;
  s.dataset.theme = isDark() ? 'dark' : 'light'; s.style.setProperty('--h', state.height); s.style.setProperty('--gap', state.bottom);
  s.classList.toggle('color', state.color); s.classList.toggle('faint', state.glassCover);
  $('.dim').style.opacity = (1 - state.bright / 100) * .8;
  sound.song().c.forEach((c, i) => s.style.setProperty('--p' + i, c)); mark();
}

const now = () => isDark() ? 'dark' : 'light';
const TINT = { dark: { body: [1, 1, 1, .07], panel: [.157, .165, .212, .36], solid: [.118, .125, .165, .94], shadow: .34 }, light: { body: [1, 1, 1, .12], panel: [.98, .98, .988, .56], solid: [.957, .961, .976, .94], shadow: .22 } };
function tint(kind) { // прозрачность смешивает с плотным цветом, как Theme.Mix
  const t = TINT[now()], k = 1 - state.clear / 100, a = t[kind], b = t.solid, x = a[3] * (1 - k), y = b[3] * k, sum = x + y;
  return [...[0, 1, 2].map(i => (a[i] * x + b[i] * y) / sum), sum];
}
function panes(o) {
  const at = (e, r, blur, alpha, kind) => { const b = e.getBoundingClientRect(); return { x: b.left - o.left + b.width / 2, y: b.top - o.top + b.height / 2, w: b.width, h: b.height, r, blur, alpha, tint: tint(kind), shadow: TINT[now()].shadow }; };
  return [...(state.glass ? islands().map(e => at(e, state.height * 18 / 44, 0, 1, 'body')) : []), ...panelList().map(p => at(p.el, 22, 22, p.alpha, 'panel')), ...tourPane().map(e => at(e, 22, 22, 1, 'panel'))];
}

function frame(now) { // now - время кадра, не тема
  asked = 0; if (!seen || document.hidden) return;
  const gap = now - last, dt = Math.min(.05, gap / 1000); last = now;
  let busy = stepPanels(dt); if (wall.step(dt, calm.matches)) busy = dirty = true; busy = wins.step(dt) || busy; busy = stepDips(dt) || busy;
  const low = state.motion === 'low', live = state.wallpaper && state.motion !== 'still' && (sound.isPlaying() || !calm.matches && state.idle), beat = sound.pulse(); showPulse(beat);
  for (const k in felt) felt[k] += (beat[k] - felt[k]) * Math.min(1, dt * (beat[k] > felt[k] ? 12 : 4));
  const plays = sound.isPlaying() && state.wallpaper && state.track !== 'none' && state.plateOn !== 'nowhere', o = R && painted && wall.layout(R, W, H, W - 678, edge, R.dpr());
  if (o?.changed) dirty = true;
  if (goal !== colors) {
    let far = 0; colors = colors.map((v, i) => { const d = goal[i] - v; far = Math.max(far, Math.abs(d)); return v + d * (calm.matches ? 1 : Math.min(1, dt * 3)); });
    if (far < .003) colors = goal; busy = true; lastSky = 0;
  }
  if (R && painted && (live && now - lastSky > (low ? 38 : pace) || !lastSky)) {
    if (live && lastSky) time += Math.min(.1, (now - lastSky) / 1000);
    lastSky = now; R.sky({ time, seed: sound.song().seed, colors, live: state.wallpaper, parts: wall.parts(sceneNow(), W / H), sound: calm.matches ? { bass: 0, mid: 0, high: 0 } : felt }, o.side?.[0]); dirty = true;
    // Не успеваем - сначала рисуем фон через кадр, потом мельче.
    if (live && !low && gap < 120) {
      slow = slow * .95 + gap * .05;
      if (slow > 24 && pace < 30) { pace = 30; slow = 17; } else if (slow > 38 && detail > .4) { detail *= .8; slow = 20; R.detail(detail); lastSky = 0; }
    }
  }
  if (R && painted && dirty) { dirty = false; const away = 1 - wall.bareness(); wall.caption(layer, o.side); hero.inert = away < .5;
    R.frame({ text, textAlpha: away, windows: wins.drawList().map(w => ({ ...w, alpha: w.alpha * away })), card: o.main, side: o.side, taps: state.lightGlass ? 9 : 26, panes: panes(desk.getBoundingClientRect()) }); desk.classList.add('ready'); }
  if (busy || live || plays || dirty) asked = requestAnimationFrame(frame);
}

// Подсказки: каждая умеет показать себя сама, и гаснет, когда сделал.
const shows = {
  peek: () => { const app = wins.active()?.app ?? 'photo'; if (!wins.isOpen(app)) wins.raise(app); openPreview(app); setTimeout(() => wins.peek(app), 500); setTimeout(() => { wins.peek(null); closePanel(); }, 2400); },
  dive: () => { if (wins.shown(wins.of('photo'))) { wins.lower('photo'); setTimeout(() => wins.raise('photo'), 1300); } else wins.raise('photo'); },
  music: () => sound.toggle(), search: () => openStart(state.lang === 'ru' ? 'калькьулятор' : 'calcluator'), wall: () => openSettings('wallpaper'),
  max: () => { set({ over: true }); wins.raise('code'); const w = wins.of('code'); if (w.max) wins.maximize('code', false); else setTimeout(() => wins.maximize('code', true), w.u ? 450 : 0); },
  drag: () => { const w = wins.of('photo'); if (w.max) { wins.maximize('photo', false); return setTimeout(shows.drag, 300); } if (!wins.shown(w)) wins.raise('photo'); const y = w.y, to = H - w.h / 2 + 10, t0 = performance.now(); w.moved = true;
    const go = n => { const k = Math.min(1, (n - t0) / 900); w.y = y + (to - y) * (1 - (1 - k) ** 3); wake(); if (k < 1) requestAnimationFrame(go); else emit('did', 'drag'); }; requestAnimationFrame(go); },
};
for (const b of document.querySelectorAll('[data-show]')) b.addEventListener('click', e => { e.stopPropagation(); shows[b.dataset.show](); });
on('did', k => { const b = $(`[data-show=${k}]`); if (b && !b.classList.contains('done')) { b.classList.add('done'); write(); } });

on('dirty', wake); on('page', () => { lastSky = 0; wake(); }); on('windows', () => { cover(); wake(); });
on('state', c => { look(); if ((c.scene || 'song' in c && state.scene === 'auto') && R) loadScene(sceneNow()); if (c.monitors || 'wallpaper' in c) lastSky = 0; if (c.motion && R) { detail = c.motion === 'low' ? .6 : 1; R.detail(detail); lastSky = 0; } if ('height' in c || 'bottom' in c) place(); requestAnimationFrame(wake); });
on('song', () => { goal = flat(sound.song().c); look(); wake(); });
on('lang', () => { closePanel(); buildBar($('.bar')); grid(); size(); });
for (const b of document.querySelectorAll('[data-lang]')) b.addEventListener('click', () => setLang(b.dataset.lang));
const grid = () => { sceneGrid($('#scenes')); for (const b of $('#scenes').children) b.addEventListener('click', () => desk.scrollIntoView({ behavior: calm.matches ? 'auto' : 'smooth' })); };

initPanels(desk, $('.layer')); buildBar($('.bar')); grid(); look();
if (R) {
  wins.initWindows(R, desk, app => {
    const o = desk.getBoundingClientRect(), i = icon(app).getBoundingClientRect(), s = icon(app).closest('.isle').getBoundingClientRect();
    return { x: i.left + i.width / 2 - o.left, y: i.top + i.height / 2 - o.top, island: { left: s.left - o.left, right: s.right - o.left, top: s.top - o.top, w: s.width, h: s.height, r: state.height * 18 / 44 } };
  });
  for (const app of innerWidth < 900 ? ['photo'] : ['code', 'photo']) wins.of(app).open = true;
  if (state.motion === 'low') R.detail(detail = .6);
  loadScene(sceneNow());
  canvas.addEventListener('webglcontextlost', () => { document.documentElement.classList.replace('gl', 'plain'); R = null; });
}
refresh(); size(); cover();
new ResizeObserver(() => { size(); cover(); }).observe(desk); document.fonts.ready.then(write);
new IntersectionObserver(([e]) => { seen = e.isIntersecting; wake(); }).observe(desk);
document.addEventListener('visibilitychange', wake); setInterval(() => { tick(); wake(); }, 1000);
$('.guide').addEventListener('click', startTour);
// Стол во весь экран: остаётся один рабочий стол, как настоящий. Айфон так не умеет, там кнопки нет.
const full = $('.full'); full.hidden = !document.fullscreenEnabled;
full.addEventListener('click', () => (document.fullscreenElement ? document.exitFullscreen() : desk.requestFullscreen()).catch(() => { }));
document.addEventListener('fullscreenchange', () => { full.dataset.t = document.fullscreenElement ? 'unfull' : 'full'; applyLang(); size(); });
write();
for (const n of ['pointerover', 'pointerout', 'focusin', 'transitionend']) desk.addEventListener(n, wake);
