// Рисует стол в три слоя: фон, поверх него текст и окна, поверх них стекло, которое гнёт всё нижнее.
import { FULL, QUAD, COPY, SPOT, WINDOW, GLASS, PLAIN, scene } from './shaders.js';
import { CARD_GLASS } from './card-glass.js';

export function createRenderer(canvas) {
  const gl = canvas.getContext('webgl2', { antialias: false, alpha: false, powerPreference: 'low-power' });
  if (!gl) return null;

  function program(vert, frag) {
    const p = gl.createProgram(), names = {};
    for (const [type, src] of [[gl.VERTEX_SHADER, vert], [gl.FRAGMENT_SHADER, frag]]) {
      const s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s); gl.attachShader(p, s);
      if (!gl.getShaderParameter(s, gl.COMPILE_STATUS) && !gl.isContextLost()) throw new Error(gl.getShaderInfoLog(s));
    }
    gl.linkProgram(p);
    return { use: () => gl.useProgram(p), at: n => names[n] ??= gl.getUniformLocation(p, n) };
  }

  const copy = program(QUAD, COPY), win = program(QUAD, WINDOW), glass = program(QUAD, GLASS), spot = program(QUAD, SPOT), cardGlass = program(QUAD, CARD_GLASS), plain = program(FULL, scene(PLAIN));
  const back = target(true), all = target(true), other = target(true), minis = [target(true), target(true)]; // other - фон второго монитора, minis - оба монитора целиком, для схемы
  let view = { w: 1, h: 1, dpr: 1 }, detail = 1, sky = null;
  gl.bindVertexArray(gl.createVertexArray());

  function target(mips) { return { tex: null, fb: gl.createFramebuffer(), w: 0, h: 0, mips }; }
  function fit(t, w, h) {
    if (t.w === w && t.h === h) return;
    gl.deleteTexture(t.tex); Object.assign(t, { tex: gl.createTexture(), w, h });
    gl.bindTexture(gl.TEXTURE_2D, t.tex);
    gl.texStorage2D(gl.TEXTURE_2D, t.mips ? 1 + Math.floor(Math.log2(Math.max(w, h))) : 1, gl.RGBA8, w, h);
    smooth(t.mips);
    gl.bindFramebuffer(gl.FRAMEBUFFER, t.fb);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t.tex, 0);
  }
  function smooth(mips) {
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, mips ? gl.LINEAR_MIPMAP_LINEAR : gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
  }
  function quad(p, tex, x, y, w, h) {
    p.use(); gl.bindTexture(gl.TEXTURE_2D, tex);
    gl.uniform4f(p.at('uBox'), x, y, w, h); gl.uniform2f(p.at('uView'), view.w, view.h); gl.uniform1f(p.at('uDpr'), view.dpr);
  }
  const draw = () => gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
  function paint(t, { time, seed, colors, sound, live }, part) {
    const p = live && sky ? sky : plain;
    gl.disable(gl.BLEND); gl.bindFramebuffer(gl.FRAMEBUFFER, t.fb); gl.viewport(0, 0, t.w, t.h); p.use();
    gl.uniform2f(p.at('uRes'), t.w, t.h); gl.uniform1f(p.at('uTime'), time); gl.uniform1f(p.at('uSeed'), seed); gl.uniform3f(p.at('uPart'), ...part);
    gl.uniform1f(p.at('uBass'), sound.bass); gl.uniform1f(p.at('uMid'), sound.mid); gl.uniform1f(p.at('uHigh'), sound.high);
    gl.uniform3fv(p.at('uPal'), colors); gl.drawArrays(gl.TRIANGLES, 0, 3);
    gl.bindTexture(gl.TEXTURE_2D, t.tex); gl.generateMipmap(gl.TEXTURE_2D);
  }
  /** Фон и плашка на нём: так же для второго монитора. */
  function wall(from, c) {
    gl.disable(gl.BLEND); quad(copy, from.tex, 0, 0, view.w, view.h); gl.uniform1f(copy.at('uFlip'), 1); gl.uniform1f(copy.at('uAlpha'), 1); draw();
    if (!c) return;
    const w = c.w * c.unit, h = c.h * c.unit, room = 110 * c.unit;
    if (c.kind < 3) {
      quad(cardGlass, from.tex, c.x - w / 2 - room, c.y - h / 2 - room, w + 2 * room, h + 2 * room);
      gl.uniform4f(cardGlass.at('uPlate'), c.x, c.y, c.w / 2, c.h / 2); gl.uniform1f(cardGlass.at('uRound'), c.r); gl.uniform1i(cardGlass.at('uKind'), c.kind); gl.uniform1f(cardGlass.at('uAlpha'), c.alpha);
      gl.uniform1f(cardGlass.at('uUnit'), c.unit); gl.uniform1f(cardGlass.at('uTexel'), c.unit * from.h / view.h); gl.uniform1f(cardGlass.at('uEdge'), c.unit * view.dpr); draw();
    }
    gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
    quad(spot, c.tex, c.x - w / 2, c.y - h / 2, w, h); gl.uniform4f(spot.at('uSpot'), c.x - w / 2, c.y - h / 2, w, h); gl.uniform1f(spot.at('uAlpha'), c.alpha); draw();
  }

  return {
    gl, dpr: () => view.dpr,
    resize(w, h) {
      // На 4K хватает и полутора точек: больше пяти миллионов пикселей слабая видеокарта не тянет.
      const dpr = Math.min(devicePixelRatio || 1, 2, Math.sqrt(5e6 / (w * h)));
      view = { w, h, dpr };
      canvas.width = Math.round(w * dpr); canvas.height = Math.round(h * dpr);
      fit(all, canvas.width, canvas.height); this.detail(detail);
    },
    detail(k) {
      detail = k;
      const s = Math.min(1, 1700 / canvas.width) * k;
      fit(back, Math.max(2, Math.round(canvas.width * s)), Math.max(2, Math.round(canvas.height * s)));
    },
    setScene(glsl) { sky = program(FULL, scene(glsl)); },
    texture(source, old) {
      const t = old ?? gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, t);
      gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, true);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, source);
      gl.generateMipmap(gl.TEXTURE_2D); smooth(true);
      return t;
    },
    /** Фон главного монитора и, если его видно, второго. */
    sky(o, second) {
      paint(back, o, o.parts.main);
      if (second) { fit(other, Math.round(360 * second.aspect), 360); paint(other, { ...o, live: second.live }, second.joined ? o.parts.side : [0, 0, 1]); }
    },
    frame({ text, textAlpha, windows, panes, card, side, taps }) {
      side?.forEach((m, i) => { // мониторы схемы считаем в точках, высота 1080
        const t = minis[i], main = view; fit(t, Math.round(432 * m.aspect), 432); view = { w: 1080 * m.aspect, h: 1080, dpr: .4 };
        gl.bindFramebuffer(gl.FRAMEBUFFER, t.fb); gl.viewport(0, 0, t.w, t.h); wall(i || m.live && !m.joined ? back : other, m.card); view = main;
        gl.bindTexture(gl.TEXTURE_2D, t.tex); gl.generateMipmap(gl.TEXTURE_2D);
      });
      gl.bindFramebuffer(gl.FRAMEBUFFER, all.fb); gl.viewport(0, 0, all.w, all.h); wall(back, card);
      gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
      if (text && textAlpha > 0) { quad(copy, text, 0, 0, view.w, view.h); gl.uniform1f(copy.at('uFlip'), 0); gl.uniform1f(copy.at('uAlpha'), textAlpha); draw(); }
      for (const o of side ? [...windows, ...side.map((m, i) => ({ ...m, tex: minis[i].tex, scale: 1, flip: 1, round: 5 }))] : windows) {
        const room = 60 * o.scale, w = o.w * o.scale / 2, h = o.h * o.scale / 2;
        quad(win, o.tex, o.x - w - room, o.y - h - room, 2 * (w + room), 2 * (h + room));
        gl.uniform4f(win.at('uPane'), o.x, o.y, w, h); gl.uniform1f(win.at('uScale'), o.scale); gl.uniform1f(win.at('uAlpha'), o.alpha); gl.uniform1f(win.at('uRound'), o.round ?? 9);
        gl.uniform1f(win.at('uFlip'), o.flip ?? 0);
        const c = o.clip; gl.uniform1f(win.at('uSink'), c ? 1 : 0);
        if (c) { gl.uniform4f(win.at('uClip'), c.x, c.y, c.w / 2, c.h / 2); gl.uniform1f(win.at('uClipR'), c.r); }
        draw();
      }
      gl.bindTexture(gl.TEXTURE_2D, all.tex); gl.generateMipmap(gl.TEXTURE_2D);

      gl.bindFramebuffer(gl.FRAMEBUFFER, null); gl.viewport(0, 0, canvas.width, canvas.height); gl.disable(gl.BLEND);
      quad(copy, all.tex, 0, 0, view.w, view.h); gl.uniform1f(copy.at('uFlip'), 1); gl.uniform1f(copy.at('uAlpha'), 1); draw();
      gl.enable(gl.BLEND);
      for (const p of panes) {
        const w = p.w / 2, h = p.h / 2, room = 40;
        quad(glass, all.tex, p.x - w - room, p.y - h - room, p.w + 2 * room, p.h + 2 * room);
        gl.uniform4f(glass.at('uPane'), p.x, p.y, w, h); gl.uniform4f(glass.at('uTint'), ...p.tint);
        gl.uniform1f(glass.at('uRound'), Math.min(p.r, w, h)); gl.uniform1f(glass.at('uBlur'), p.blur);
        gl.uniform1f(glass.at('uAlpha'), p.alpha); gl.uniform1f(glass.at('uShadow'), p.shadow); gl.uniform1i(glass.at('uTaps'), taps);
        draw();
      }
    },
  };
}
