// Содержимое окон. Рисуем сами вдвое крупнее, чтобы на плотных экранах не мылилось.
import { t } from './words.js';

const S = 2, FONT = "'Segoe UI Variable Text','Segoe UI',system-ui,sans-serif", MONO = "Consolas,'Cascadia Mono',ui-monospace,monospace";

function frame(w, h, title, body, back = '#1b1d27') {
  const c = document.createElement('canvas'); c.width = w * S; c.height = h * S;
  const g = c.getContext('2d'); g.scale(S, S);
  g.fillStyle = back; g.fillRect(0, 0, w, h); body(g, w, h);
  g.fillStyle = '#14151d'; g.fillRect(0, 0, w, 40);
  text(g, title, 16, 25, 13, '#dfe2ee', 600);
  g.strokeStyle = '#dfe2ee'; g.lineWidth = 1.2; g.beginPath();
  g.moveTo(w - 74, 20.5); g.lineTo(w - 64, 20.5);
  g.moveTo(w - 29, 15.5); g.lineTo(w - 19, 25.5); g.moveTo(w - 19, 15.5); g.lineTo(w - 29, 25.5); g.stroke();
  return c;
}
function text(g, s, x, y, size, color, weight = 400, font = FONT) { g.font = `${weight} ${size}px ${font}`; g.fillStyle = color; g.fillText(s, x, y); return g.measureText(s).width; }
function round(g, x, y, w, h, r, color) { g.fillStyle = color; g.beginPath(); g.roundRect(x, y, w, h, r); g.fill(); }

/** Горы: небо, солнце и три хребта. Те же, что в роликах README. */
function mountains(g, x, y, w, h, look = 0) {
  g.save(); g.beginPath(); g.rect(x, y, w, h); g.clip(); g.translate(x, y); g.scale(w / 760, h / 480);
  const skies = [['#fabe6e', '#a06edc'], ['#ffd9a0', '#e2483d'], ['#2c3f7c', '#b07ac9'], ['#ffe7c2', '#8fb7dc'], ['#c9d3dd', '#8f9db0'], ['#8cc7d9', '#f2c6a0']];
  const sky = g.createLinearGradient(0, 0, 0, 480); sky.addColorStop(0, skies[look][0]); sky.addColorStop(1, skies[look][1]);
  g.fillStyle = sky; g.fillRect(0, 0, 760, 480);
  g.fillStyle = '#ffecbe'; g.beginPath(); g.arc(526 - look * 70, 150 + look * 12, 55, 0, 7); g.fill();
  ['#785496', '#543e7a', '#2c2652'].forEach((c, k) => {
    g.fillStyle = c; g.beginPath(); g.moveTo(0, 480);
    for (let i = 0; i <= 768; i += 8) g.lineTo(i, 260 + k * 70 + 60 * Math.sin((i + look * 90) / (90 - k * 14) + k * 2) + 22 * Math.sin(i / 31 + k));
    g.lineTo(760, 480); g.fill();
  });
  g.restore();
}

const CODE = [
  [['p', 'import'], ['t', ' { glass } '], ['p', 'from'], ['g', " './liquid'"]], [],
  [['c', '//']], [['p', 'export function'], ['b', ' Bar'], ['t', '({ items }) {']],
  [['p', '  const'], ['t', ' lens = '], ['b', 'glass'], ['t', '({ edge: '], ['y', '16'], ['t', ', power: '], ['y', '22'], ['t', ' })']],
  [['p', '  return'], ['t', ' items.'], ['b', 'map'], ['t', '(item => (']],
  [['t', '    <'], ['b', 'Island'], ['t', ' key={item.id} style={lens}>']], [['t', '      {item.icon}']],
  [['t', '    </'], ['b', 'Island'], ['t', '>']], [['t', '  ))']], [['t', '}']]];
const INK = { p: '#c692ff', b: '#7abeff', g: '#96dc96', y: '#f0c878', t: '#dce0ee', c: '#7c84a4' };

export const pictures = {
  photo: { size: { w: 620, h: 430 }, draw: () => frame(620, 430, t('photoTitle'), (g, w, h) => mountains(g, 0, 40, w, h - 40)) },
  code: { size: { w: 640, h: 390 }, draw: () => frame(640, 390, t('codeTitle'), (g, w, h) => {
    g.fillStyle = '#171922'; g.fillRect(0, 40, 140, h);
    ['src', '  bar.jsx', '  glass.js', '  spring.js', 'package.json'].forEach((n, i) => text(g, n.trim(), n[0] === ' ' ? 30 : 16, 70 + i * 27, 13, i === 1 ? '#fff' : '#99a0bb'));
    CODE.forEach((line, i) => {
      text(g, String(i + 1), 156, 72 + i * 28, 14, '#5d647e', 400, MONO); let x = 192;
      for (const [k, s] of line) x += text(g, k === 'c' ? '// ' + t('codeNote') : s, x, 72 + i * 28, 14, INK[k], 400, MONO);
    });
  }) },
  web: { size: { w: 700, h: 470 }, draw: () => frame(700, 470, t('webTitle'), (g, w) => {
    round(g, 16, 50, w - 32, 32, 16, '#282b3a'); text(g, 'example.com/plants', 34, 71, 13, '#a8aec8');
    text(g, t('plants'), 34, 126, 26, '#eaf5ee', 600);
    for (let i = 0; i < 6; i++) {
      const x = 34 + i % 3 * 214, y = 146 + Math.floor(i / 3) * 158; round(g, x, y, 200, 144, 14, '#223e38');
      g.lineWidth = 7; g.lineCap = 'round';
      for (let a = -60 + i * 3; a <= 60; a += 24 - i) {
        const r = (a - 90) * Math.PI / 180; g.strokeStyle = `rgb(${52 + i * 9},${146 + a * .7},${92 + i * 6})`;
        g.beginPath(); g.moveTo(x + 100, y + 98); g.quadraticCurveTo(x + 100 + 20 * Math.cos(r), y + 60, x + 100 + 52 * Math.cos(r), y + 98 + 72 * Math.sin(r)); g.stroke();
      }
      round(g, x + 80, y + 92, 40, 34, 6, i % 2 ? '#c9d0c4' : '#d68058');
    }
  }) },
  folder: { size: { w: 680, h: 410 }, draw: () => frame(680, 410, t('folderTitle'), (g, w, h) => {
    g.fillStyle = '#171922'; g.fillRect(0, 40, 130, h);
    t('folders').split('|').forEach((n, i) => text(g, n, 18, 72 + i * 30, 13, i === 1 ? '#fff' : '#99a0bb', i === 1 ? 600 : 400));
    t('photos').split('|').forEach((n, i) => {
      const x = 152 + i % 3 * 174, y = 60 + Math.floor(i / 3) * 170;
      g.save(); g.beginPath(); g.roundRect(x, y, 160, 118, 8); g.clip(); mountains(g, x, y, 160, 118, i); g.restore();
      text(g, n + '.jpg', x + 2, y + 138, 13, '#d6daea');
    });
  }) },
};

/** Обложка песни: диски друг на друге, от тёмного к яркому. */
export function cover(colors, size = 160) {
  const c = document.createElement('canvas'), n = c.width = c.height = size, g = c.getContext('2d');
  const grad = (x, y, X, Y, a, b) => { const q = g.createLinearGradient(x * n, y * n, X * n, Y * n); q.addColorStop(0, a); q.addColorStop(1, b); return q; };
  g.fillStyle = grad(0, 0, 1, 1, colors[1], colors[0]); g.fillRect(0, 0, n, n);
  g.shadowColor = 'rgba(0,0,0,.38)'; g.shadowBlur = n * .09;
  for (const [x, y, r, a, b] of [[.6, .66, .66, 2, 0], [.66, .74, .5, 3, 1], [.71, .81, .345, 4, 2], [.75, .87, .2, 4, 3]]) {
    g.fillStyle = grad(x - r * .7, y - r * .75, x + r * .5, y + r * .8, colors[a], colors[b]);
    g.beginPath(); g.arc(x * n, y * n, r * n, 0, 7); g.fill();
  }
  return c;
}
