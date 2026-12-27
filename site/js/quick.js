// Быстрые настройки: сетка и размеры из QuickPanel.cs. Плюс то, что открывается из них: трей, списки сетей и устройств.
import { icons } from './icons.js';
import { t } from './words.js';
import { state, set, el, button, isDark, emit } from './state.js';
import { closePanel, openPanel, openChild } from './panels.js';
import { launch, mute } from './bar.js';
import { fresh, noticesPanel } from './notices.js';
import { menuPanel, slider } from './popups.js';
import { listPanel } from './lists.js';
import { startWork, workPanel } from './work.js';
import { tip, nope } from './tips.js';

export function quickPanel(p, at) {
  p.ariaLabel = t('settings');
  const home = () => openPanel('quick', at, q => quickPanel(q, at)), go = (name, build) => openPanel(name, at, q => build(q, home));
  const tile = (icon, name, isOn, note, change, more) => {
    const b = el('div', 'sw'), main = button('', `<i>${icon()}</i><span><b></b><small></small></span>`, () => { change(); show(); }), side = button('more', icons.right, () => more(side), `${name()}: ${t('moreOf')}`);
    const show = () => { main.setAttribute('aria-pressed', isOn()); main.querySelector('i').innerHTML = icon(); main.querySelector('b').textContent = name(); main.querySelector('small').textContent = note(); };
    b.append(main, side); show(); return b;
  };
  const pick = names => side => openChild(side.closest('.sw'), 'menu', (q, close) => menuPanel(q, close, [...names.map((n, i) => [t(n), () => { }, i === 0]), null, [t('soundSet'), () => nope(side)]]), true);
  const grid = el('div', 'tiles');
  grid.append(
    tile(() => icons.wifi, () => 'Wi-Fi', () => state.wifi, () => t(state.wifi ? 'home' : 'off'), () => set({ wifi: !state.wifi }), () => go('list', (q, back) => listPanel(q, back, 'wifi'))),
    tile(() => icons.bluetooth, () => 'Bluetooth', () => state.bluetooth, () => t(state.bluetooth ? 'btOn' : 'off'), () => set({ bluetooth: !state.bluetooth }), () => go('list', (q, back) => listPanel(q, back, 'bluetooth'))),
    tile(() => state.volume ? icons.volume : icons.mute, () => t(state.volume ? 'sound' : 'mute'), () => state.volume > 0, () => t('columns'), () => { mute(); level.refresh(state.volume); }, pick(['columns', 'phones'])),
    tile(() => icons.mic, () => t('mic'), () => state.mic, () => t(state.mic ? 'builtin' : 'off'), () => set({ mic: !state.mic }), pick(['builtin'])));
  const level = slider(t('volume'), icons.volume, state.volume, 0, 100, volume => set({ volume })), lights = el('div', 'tiles');
  // По ползунку на монитор, стоят так же, как сами мониторы: второй слева.
  lights.append(slider(t('bright2'), icons.sun, state.bright2, 20, 100, bright2 => set({ bright2 })), slider(t('brightness'), icons.sun, state.bright, 20, 100, bright => set({ bright })));
  const small = el('div', 'smalls'), act = (icon, name, run) => { const b = button('', `${icon}<span>${t(name)}</span>`, () => run(b)); small.append(b); return b; };
  act(icons.pipette, 'pipette', b => { if (!window.EyeDropper) return nope(b); closePanel(); new EyeDropper().open().then(c => navigator.clipboard?.writeText(c.sRGBHex)).catch(() => { }); });
  act(icons.snip, 'snip', nope); act(icons.camera, 'record', nope);
  const dark = act(icons.moon, 'darkOne', b => { set({ theme: isDark() ? 'light' : 'dark' }); b.setAttribute('aria-pressed', isDark()); emit('did', 'theme'); }); dark.setAttribute('aria-pressed', isDark());
  act(icons.screen, 'displays', nope); act(icons.cast, 'cast', nope);
  act(icons.pulseBox, 'manager', () => { closePanel(); launch('tasks'); });
  const work = act(icons.work, 'work', () => state.work.some(w => w.on) ? startWork() : go('list', workPanel)); work.addEventListener('contextmenu', e => { e.preventDefault(); e.stopPropagation(); go('list', workPanel); });
  const foot = el('div', 'foot'), tray = button('ico', icons.up, () => openChild(tray, 'traybox', trayPanel), t('trayIcons'));
  const power = button('ico', icons.power, () => openChild(power, 'menu', (q, close) => menuPanel(q, close, [[t('sleep'), () => nope(power)], [t('powerOff'), () => nope(power)]])), t('power'));
  const lock = button('ico', icons.lock, () => nope(lock), t('lock')), gear = button('ico', icons.gear, () => nope(gear), t('settings'));
  foot.append(tray, button('ico bell' + (fresh() ? ' new' : ''), icons.bell, () => go('notices', noticesPanel), t('notices')), el('span'), lock, gear, power);
  p.append(grid, lights, level, small, foot);
  p.addEventListener('wheel', e => { e.preventDefault(); set({ volume: Math.min(100, Math.max(0, state.volume - Math.sign(e.deltaY) * 2)) }); level.refresh(state.volume); }, { passive: false });
}

/** Трей: под курсором подпись. В программе клик уходит самой программе. */
function trayPanel(p) {
  p.ariaLabel = t('trayIcons');
  ['cloud', 'shield', 'phones', 'keyboard', 'reload'].forEach((n, i) => {
    const b = button('', icons[n], () => nope(b), t('tray' + (i + 1)));
    b.addEventListener('pointerenter', () => tip(b, t('tray' + (i + 1)))); b.addEventListener('pointerleave', () => tip()); p.append(b);
  });
}
