"""Монтаж: камера плавно едет по меткам из cam.txt, сверху подписи. python cut.py <папка> -> blocks/<имя>.mp4 и .webp, demo.webp - короткая нарезка, full.mp4 - всё подряд с музыкой (beat.py).
Каждый блок - отдельный ролик, считаются одновременно."""
import subprocess, sys, os
from concurrent.futures import ProcessPoolExecutor
from PIL import Image, ImageDraw, ImageFont
import imageio_ffmpeg
FF = imageio_ffmpeg.get_ffmpeg_exe()
W, H, FPS, MOVE, FADE = 1600, 900, 60, 1.1, 0.3
SMALL, SLOW, QUALITY = 800, 15, 60 # ролик для README: ширина, кадры, качество

def ease(k):
    k = min(1, max(0, k)); return k * k * k * (k * (6 * k - 15) + 10)

def read(folder):
    cam, say, blocks, best = [], [], [], []
    for line in open(folder + '/cam.txt', encoding='utf-8-sig'):
        line = line.rstrip('\r\n'); word, _, rest = line.partition(' ')
        if word == 'say': t, a, b = rest.split('|', 2); say.append((float(t), a, b))
        elif word == 'block': t, n = rest.split(); blocks.append((float(t), n))
        elif word == 'best': t, s = rest.split(); best.append((float(t), float(s)))
        elif line: t, x, y, z = map(float, line.split()); cam.append((t, x, y, z))
    return cam, say, [(n, t, blocks[i + 1][0]) for i, (t, n) in enumerate(blocks[:-1]) if n != '-'], best # «-» - перестановка, в ролик не идёт

def path(cam):
    """Точка камеры в момент t. Новая метка перехватывает движение с места, где камера сейчас."""
    legs = [(cam[0][0] - 99, cam[0][1:], cam[0][1:])]
    def at(t):
        leg = [l for l in legs if l[0] <= t][-1]; k = ease((t - leg[0]) / MOVE)
        return tuple(a + (b - a) * k for a, b in zip(leg[1], leg[2]))
    for c in cam[1:]: legs.append((c[0], at(c[0]), c[1:]))
    return at

def plate(a, b):
    s = 2; zh = any('\u4e00' <= c <= '\u9fff' for c in a + b); font = lambda n, z: ImageFont.truetype('C:/Windows/Fonts/' + n, z * s)
    big = font('msyhbd.ttc' if zh else 'seguisb.ttf', 30); small = font('msyh.ttc' if zh else 'segoeui.ttf', 18)
    wide = max(big.getlength(a), small.getlength(b) if b else 0); w, h = int(wide + 56 * s), (92 if b else 64) * s
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((s, s, w - s, h - s), 22 * s, fill=(18, 18, 30, 214), outline=(255, 255, 255, 70), width=s)
    d.text((w / 2, 32 * s), a, font=big, fill='white', anchor='mm')
    if b: d.text((w / 2, 66 * s), b, font=small, fill=(255, 255, 255, 200), anchor='mm')
    return im.resize((w // s, h // s), Image.LANCZOS)

def block(job):
    folder, name, begin, end, lead = job
    cam, say, _, _ = read(folder); inside = [c for c in cam if begin - 0.01 <= c[0] < end]
    # Блок без своей первой метки начинается с того вида, где камера стояла.
    if not inside or inside[0][0] > begin + 0.3: inside = [c for c in cam if c[0] < begin][-1:] + inside
    at = path(inside); say = [s for s in say if begin <= s[0] < end]; plates = [plate(a, b) for _, a, b in say]; count = int((end - begin) * FPS)
    src = subprocess.Popen([FF, '-loglevel', 'error', '-ss', str(begin + lead), '-i', folder + '/raw.mp4', '-vf', f'fps={FPS}', '-frames:v', str(count), '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], stdout=subprocess.PIPE)
    out = f'{folder}/blocks/{name}.mp4'
    dst = subprocess.Popen([FF, '-loglevel', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-', '-c:v', 'libx264', '-preset', 'fast', '-threads', '3', '-crf', '20', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', out], stdin=subprocess.PIPE)
    for i in range(count):
        raw = src.stdout.read(1920 * 1080 * 3)
        if len(raw) < 1920 * 1080 * 3: break
        t = begin + i / FPS; x, y, z = at(t); w, h = 1920 / z, 1080 / z
        l = min(max(0, x - w / 2), 1920 - w); u = min(max(0, y - h / 2), 1080 - h)
        im = Image.frombuffer('RGB', (1920, 1080), raw, 'raw', 'RGB', 0, 1).resize((W, H), Image.BICUBIC, box=(l, u, l + w, u + h))
        for k, (s, _, _) in enumerate(say):
            stop = say[k + 1][0] if k + 1 < len(say) else end + 9
            if s <= t < stop + FADE:
                o = min(1 if k == 0 else ease((t - s) / FADE), 1 - ease((t - stop) / FADE)); p = plates[k]
                im.paste(p, ((W - p.width) // 2, 34), p.getchannel('A').point(lambda v: int(v * o)))
        dst.stdin.write(im.tobytes())
    dst.stdin.close(); dst.wait(); src.kill(); webp([out], out[:-3] + 'webp'); return out

def full(files, out, seconds):
    """Все блоки подряд, под ними бит. Блоки сняты одинаково, поэтому картинку не пережимаем."""
    here = os.path.dirname(os.path.abspath(__file__)); subprocess.run([sys.executable, here + '/beat.py', out + '.wav', str(seconds)], check=True)
    with open(out + '.txt', 'w', encoding='utf-8') as f: f.writelines(f"file '{os.path.abspath(p)}'\n".replace('\\', '/') for p in files)
    subprocess.run([FF, '-loglevel', 'error', '-y', '-f', 'concat', '-safe', '0', '-i', out + '.txt', '-i', out + '.wav', '-c:v', 'copy', '-c:a', 'aac', '-b:a', '192k', '-shortest', '-movflags', '+faststart', out], check=True)
    os.remove(out + '.wav'); os.remove(out + '.txt')

def webp(files, out, cuts=None):
    """Без cuts - файлы целиком. cuts - пары (начало, секунд)."""
    args = sum((((['-ss', f'{cuts[i][0]:.3f}', '-t', f'{cuts[i][1]:.3f}'] if cuts else []) + ['-i', f]) for i, f in enumerate(files)), [])
    join = ''.join(f'[{i}:v]' for i in range(len(files))) + f'concat=n={len(files)}:v=1,fps={SLOW},scale={SMALL}:-2:flags=lanczos'
    subprocess.run([FF, '-loglevel', 'error', '-y', *args, '-filter_complex', join, '-c:v', 'libwebp_anim', '-quality', str(QUALITY - 20 * ('wallpaper' in out)), '-compression_level', '5', '-loop', '0', out], check=True)

if __name__ == '__main__':
    folder = sys.argv[1]; end = float(open(folder + '/length.txt').read()); only = sys.argv[2:]
    info = subprocess.run([FF, '-i', folder + '/raw.mp4'], capture_output=True, text=True).stderr
    h, m, s = info.split('Duration: ')[1].split(',')[0].split(':'); lead = int(h) * 3600 + int(m) * 60 + float(s) - end
    _, _, blocks, best = read(folder); os.makedirs(folder + '/blocks', exist_ok=True)
    with ProcessPoolExecutor(6) as pool: list(pool.map(block, [(folder, *b, lead) for b in blocks if not only or b[0] in only]))
    where = [next((n, t - b) for n, b, e in blocks if b <= t < e) for t, _ in best]
    webp([f'{folder}/blocks/{n}.mp4' for n, _ in where], folder + '/demo.webp', [(a, s) for (_, a), (_, s) in zip(where, best)])
    full([f'{folder}/blocks/{n}.mp4' for n, _, _ in blocks], folder + '/full.mp4', sum(int((e - b) * FPS) / FPS for _, b, e in blocks))
    for n, a, b in blocks: print(f'{n}: {b - a:.0f} с, webp {os.path.getsize(f"{folder}/blocks/{n}.webp") / 1e6:.1f} МБ')
    print(f'нарезка {sum(s for _, s in best):.0f} с, {os.path.getsize(folder + "/demo.webp") / 1e6:.1f} МБ')
