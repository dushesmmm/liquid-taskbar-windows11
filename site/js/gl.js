// Рисует стол в три слоя: фон, поверх него текст и окна, поверх них стекло, которое гнёт всё нижнее.
import { FULL, QUAD, COPY, WINDOW, GLASS, scene } from './shaders.js';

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

  const copy = program(QUAD, COPY), win = program(QUAD, WINDOW), glass = program(QUAD, GLASS);
  const back = target(), all = target(true);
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

  return {
    gl,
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
    sky({ time, seed, colors, sound }) {
      gl.disable(gl.BLEND); gl.bindFramebuffer(gl.FRAMEBUFFER, back.fb); gl.viewport(0, 0, back.w, back.h);
      sky.use();
      gl.uniform2f(sky.at('uRes'), back.w, back.h); gl.uniform1f(sky.at('uTime'), time); gl.uniform1f(sky.at('uSeed'), seed);
      gl.uniform1f(sky.at('uBass'), sound.bass); gl.uniform1f(sky.at('uMid'), sound.mid); gl.uniform1f(sky.at('uHigh'), sound.high);
      gl.uniform3fv(sky.at('uPal'), colors);
      gl.drawArrays(gl.TRIANGLES, 0, 3);
    },
    frame({ text, windows, panes }) {
      gl.bindFramebuffer(gl.FRAMEBUFFER, all.fb); gl.viewport(0, 0, all.w, all.h); gl.disable(gl.BLEND);
      quad(copy, back.tex, 0, 0, view.w, view.h); gl.uniform1f(copy.at('uFlip'), 1); draw();
      gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
      if (text) { quad(copy, text, 0, 0, view.w, view.h); gl.uniform1f(copy.at('uFlip'), 0); draw(); }
      for (const o of windows) {
        const room = 60 * o.scale, w = o.w * o.scale / 2, h = o.h * o.scale / 2;
        quad(win, o.tex, o.x - w - room, o.y - h - room, 2 * (w + room), 2 * (h + room));
        gl.uniform4f(win.at('uPane'), o.x, o.y, w, h); gl.uniform1f(win.at('uScale'), o.scale); gl.uniform1f(win.at('uAlpha'), o.alpha); gl.uniform1f(win.at('uRound'), o.round ?? 9);
        const c = o.clip; gl.uniform1f(win.at('uSink'), c ? 1 : 0);
        if (c) { gl.uniform4f(win.at('uClip'), c.x, c.y, c.w / 2, c.h / 2); gl.uniform1f(win.at('uClipR'), c.r); }
        draw();
      }
      gl.bindTexture(gl.TEXTURE_2D, all.tex); gl.generateMipmap(gl.TEXTURE_2D);

      gl.bindFramebuffer(gl.FRAMEBUFFER, null); gl.viewport(0, 0, canvas.width, canvas.height); gl.disable(gl.BLEND);
      quad(copy, all.tex, 0, 0, view.w, view.h); gl.uniform1f(copy.at('uFlip'), 1); draw();
      gl.enable(gl.BLEND);
      for (const p of panes) {
        const w = p.w / 2, h = p.h / 2, room = 40;
        quad(glass, all.tex, p.x - w - room, p.y - h - room, p.w + 2 * room, p.h + 2 * room);
        gl.uniform4f(glass.at('uPane'), p.x, p.y, w, h); gl.uniform4f(glass.at('uTint'), ...p.tint);
        gl.uniform1f(glass.at('uRound'), Math.min(p.r, w, h)); gl.uniform1f(glass.at('uBlur'), p.blur);
        gl.uniform1f(glass.at('uAlpha'), p.alpha); gl.uniform1f(glass.at('uShadow'), p.shadow);
        draw();
      }
    },
  };
}
