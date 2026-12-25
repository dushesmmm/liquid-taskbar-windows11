"""Монтаж: камера плавно едет по меткам из cam.txt, сверху подписи. python cut.py <папка> -> demo.mp4
Режет запись на части и считает их одновременно."""
import subprocess, sys, os
from concurrent.futures import ProcessPoolExecutor
from PIL import Image, ImageDraw, ImageFont
import imageio_ffmpeg
FF = imageio_ffmpeg.get_ffmpeg_exe()
W, H, FPS, MOVE, FADE = 1600, 900, 60, 1.1, 0.3

def ease(k):
    k = min(1, max(0, k)); return k * k * k * (k * (6 * k - 15) + 10)

def read(folder):
    cam, say = [], []
    for line in open(folder + '/cam.txt', encoding='utf-8-sig'):
        line = line.rstrip('\r\n')
        if line.startswith('say '): t, a, b = line[4:].split('|', 2); say.append((float(t), a, b))
        elif line: t, x, y, z = map(float, line.split()); cam.append((t, x, y, z))
    return cam, say

def path(cam):
    """Точка камеры в момент t. Новая метка перехватывает движение с места, где камера сейчас."""
    legs = [(cam[0][0] - 99, cam[0][1:], cam[0][1:])]
    def at(t, upto=None):
        leg = [l for l in legs if l[0] <= t][-1]; k = ease((t - leg[0]) / MOVE)
        return tuple(a + (b - a) * k for a, b in zip(leg[1], leg[2]))
    for c in cam[1:]: legs.append((c[0], at(c[0]), c[1:]))
    return at

def plate(a, b):
    s = 2; big = ImageFont.truetype('C:/Windows/Fonts/seguisb.ttf', 30 * s); small = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 18 * s)
    wide = max(big.getlength(a), small.getlength(b) if b else 0); w, h = int(wide + 56 * s), (92 if b else 64) * s
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((s, s, w - s, h - s), 22 * s, fill=(18, 18, 30, 214), outline=(255, 255, 255, 70), width=s)
    d.text((w / 2, 32 * s), a, font=big, fill='white', anchor='mm')
    if b: d.text((w / 2, 66 * s), b, font=small, fill=(255, 255, 255, 200), anchor='mm')
    return im.resize((w // s, h // s), Image.LANCZOS)

def part(job):
    folder, n, start, count, lead, end = job
    cam, say = read(folder); at = path(cam); plates = [plate(a, b) for _, a, b in say]
    src = subprocess.Popen([FF, '-loglevel', 'error', '-ss', str(start), '-i', folder + '/raw.mp4', '-vf', f'fps={FPS}', '-frames:v', str(count), '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], stdout=subprocess.PIPE)
    out = f'{folder}/part{n}.mp4'
    dst = subprocess.Popen([FF, '-loglevel', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-', '-c:v', 'libx264', '-preset', 'medium', '-threads', '3', '-crf', '21', '-pix_fmt', 'yuv420p', out], stdin=subprocess.PIPE)
    for i in range(count):
        raw = src.stdout.read(1920 * 1080 * 3)
        if len(raw) < 1920 * 1080 * 3: break
        t = start + i / FPS - lead; x, y, z = at(t); w, h = 1920 / z, 1080 / z
        l = min(max(0, x - w / 2), 1920 - w); u = min(max(0, y - h / 2), 1080 - h)
        im = Image.frombuffer('RGB', (1920, 1080), raw, 'raw', 'RGB', 0, 1).resize((W, H), Image.BICUBIC, box=(l, u, l + w, u + h))
        for k, (s, _, _) in enumerate(say):
            stop = say[k + 1][0] if k + 1 < len(say) else end + 9
            if s <= t < stop + FADE:
                o = min(ease((t - s) / FADE), 1 - ease((t - stop) / FADE)); p = plates[k]
                im.paste(p, ((W - p.width) // 2, 34 + int((1 - ease((t - s) / FADE)) * 12)), p.getchannel('A').point(lambda v: int(v * o)))
        dst.stdin.write(im.tobytes())
    dst.stdin.close(); dst.wait(); src.kill(); return out

if __name__ == '__main__':
    folder = sys.argv[1]; end = float(open(folder + '/length.txt').read())
    info = subprocess.run([FF, '-i', folder + '/raw.mp4'], capture_output=True, text=True).stderr
    h, m, s = info.split('Duration: ')[1].split(',')[0].split(':'); total = int(h) * 3600 + int(m) * 60 + float(s)
    lead = total - end; n = 5; frames = int((end - 0.2) * FPS); each = frames // n + 1
    jobs = [(folder, i, lead + 0.1 + i * each / FPS, min(each, frames - i * each), lead, end) for i in range(n)]
    with ProcessPoolExecutor(n) as pool: parts = list(pool.map(part, jobs))
    open(folder + '/list.txt', 'w').write(''.join(f"file '{os.path.basename(p)}'\n" for p in parts))
    subprocess.run([FF, '-loglevel', 'error', '-y', '-f', 'concat', '-i', folder + '/list.txt', '-c', 'copy', '-movflags', '+faststart', folder + '/demo.mp4'], check=True)
    for p in parts: os.remove(p)
    print(f'готово: {end:.0f} с, {os.path.getsize(folder + "/demo.mp4") / 1e6:.1f} МБ')
