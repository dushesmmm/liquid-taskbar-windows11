// Текст первого экрана рисуем на столе под окнами: тогда окна его закрывают, а стекло гнёт. Сам HTML остаётся прозрачным, но живым: ссылки, фокус, чтение вслух.
export function paintText(root, desk, W, H, dpr) {
  const c = document.createElement('canvas'); c.width = Math.round(W * dpr); c.height = Math.round(H * dpr);
  const g = c.getContext('2d'), o = desk.getBoundingClientRect(), range = document.createRange();
  g.scale(dpr, dpr);
  // Свет гаснет к краю с текстом, иначе белое на ярком фоне не прочесть.
  const wide = W > 900, dark = wide ? g.createLinearGradient(0, 0, W * .52, 0) : g.createLinearGradient(0, 0, 0, H * .62);
  for (const [k, a] of [[0, .62], [.5, .46], [1, 0]]) dark.addColorStop(k, `rgba(8,5,12,${a})`);
  g.fillStyle = dark; g.fillRect(0, 0, W, H);
  g.translate(-o.left, -o.top); g.textBaseline = 'alphabetic';
  for (const e of root.querySelectorAll('[data-fill]')) {
    const r = e.getBoundingClientRect(); if (!r.width) continue;
    g.fillStyle = e.dataset.fill; g.beginPath(); g.roundRect(r.left, r.top, r.width, r.height, parseFloat(getComputedStyle(e).borderTopLeftRadius) || 0); g.fill();
  }
  const walk = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  while (walk.nextNode()) {
    const node = walk.currentNode, host = node.parentElement, s = getComputedStyle(host);
    if (!node.data.trim() || s.visibility === 'hidden') continue;
    g.font = `${s.fontWeight} ${s.fontSize} ${s.fontFamily}`; g.fillStyle = s.getPropertyValue('--ink') || '#fff';
    g.letterSpacing = s.letterSpacing === 'normal' ? '0px' : s.letterSpacing;
    for (const m of node.data.matchAll(/[\u3000-\u9fff\uff00-\uffef]|[^\s\u3000-\u9fff\uff00-\uffef]+/g)) {
      range.setStart(node, m.index); range.setEnd(node, m.index + m[0].length);
      const r = range.getClientRects()[0]; if (!r?.width) continue;
      const f = g.measureText(m[0]), up = f.fontBoundingBoxAscent, y = r.top + (r.height - up - f.fontBoundingBoxDescent) / 2 + up;
      g.fillText(m[0], r.left, y);
    }
    const rule = { underline: .86, 'line-through': .6 }[s.textDecorationLine];
    if (rule) { range.selectNodeContents(node); for (const r of range.getClientRects()) g.fillRect(r.left, r.top + r.height * rule, r.width, 1); }
  }
  return c;
}
