// Счёт для поиска и калькулятора: + - * / ^ скобки и проценты (200+10% = 220).
export function solve(text) {
  const s = text.replace(/[×х]/g, '*').replace(/÷/g, '/').replace(/−/g, '-').replace(/,/g, '.').replace(/\s+/g, '');
  if (!/^[\d.+\-*/^()%]+$/.test(s) || !/\d/.test(s)) return null;
  let i = 0;
  const atom = () => {
    if (s[i] === '-') { i++; return { v: -atom().v }; }
    if (s[i] === '(') { i++; const v = sum(); if (s[i] === ')') i++; return tail(v); }
    const m = /^\d*\.?\d+|^\d+\.?/.exec(s.slice(i)); if (!m) throw 0; i += m[0].length; return tail(+m[0]);
  };
  const tail = v => { if (s[i] !== '%') return { v }; i++; return { v: v / 100, percent: true }; };
  const power = () => { const a = atom(); if (s[i] !== '^') return a; i++; return { v: a.v ** power().v }; };
  const product = () => { let a = power(); while (s[i] === '*' || s[i] === '/') { const o = s[i++], b = power(); a = { v: o === '*' ? a.v * b.v : a.v / b.v }; } return a; };
  const sum = () => { let v = product().v; while (s[i] === '+' || s[i] === '-') { const o = s[i++], b = product(), d = b.percent ? v * b.v : b.v; v = o === '+' ? v + d : v - d; } return v; };
  try { const v = sum(); return i === s.length && isFinite(v) ? +v.toPrecision(12) : null; } catch { return null; }
}
export const pretty = v => v.toLocaleString(document.documentElement.lang || 'en', { maximumFractionDigits: 10 });
