"""Рисует фон и окна для видео: ничего настоящего на записи быть не должно."""
import math, os, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont
out = sys.argv[1]
LANG = sys.argv[2] if len(sys.argv) > 2 else 'ru'
EN = dict(l.rstrip('\n').split(' = ', 1) for l in open(__file__.replace('art.py', LANG + '.txt'), encoding='utf-8') if ' = ' in l) if LANG != 'ru' else {}
tr = lambda s: EN.get(s, s)
F = lambda s, b=False: ImageFont.truetype('C:/Windows/Fonts/' + (('msyhbd.ttc' if b else 'msyh.ttc') if LANG == 'zh' else 'seguisb.ttf' if b else 'segoeui.ttf'), s)
M = lambda s: ImageFont.truetype('C:/Windows/Fonts/' + ('msyh.ttc' if LANG == 'zh' else 'consola.ttf'), s)

def wallpaper():
    w, h = 1920, 1080
    im = Image.new('RGB', (w // 4, h // 4), (18, 16, 48)); d = ImageDraw.Draw(im)
    for x, y, r, c in [(60, 40, 150, (72, 52, 190)), (420, 30, 130, (28, 110, 210)), (300, 250, 170, (214, 72, 142)), (90, 260, 120, (30, 160, 190)), (440, 220, 90, (250, 150, 80)), (230, 110, 80, (120, 70, 220))]:
        d.ellipse((x - r, y - r, x + r, y + r), fill=c)
    im = im.filter(ImageFilter.GaussianBlur(34)).resize((w, h), Image.BICUBIC)
    lay = Image.new('RGBA', (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    for k in range(16):
        pts = [(x, 820 + k * 17 + 70 * math.sin(x / 260 + k * .16) + 30 * math.sin(x / 110 - k * .1)) for x in range(-10, w + 11, 10)]
        d.line(pts, fill=(255, 255, 255, 46 - k * 2), width=2)
    Image.alpha_composite(im.convert('RGBA'), lay).convert('RGB').save(out + '/wall.png')

def frame(name, title, w, h, body, dark=False):
    s = 2; im = Image.new('RGB', (w * s, h * s), (30, 32, 42) if dark else (250, 250, 252)); d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w * s, 40 * s), fill=(24, 25, 34) if dark else (236, 238, 243))
    ink = (225, 228, 240) if dark else (40, 42, 52)
    d.text((18 * s, 10 * s), title, font=F(14 * s, True), fill=ink)
    for i, g in enumerate('-□×'): d.text(((w - 120 + i * 40) * s, 8 * s), g, font=F(15 * s), fill=ink)
    body(im, d, s, w, h); im.resize((w, h), Image.LANCZOS).save(f'{out}/{name}.png')

def site(im, d, s, w, h):
    d.rounded_rectangle((18*s, 52*s, (w-18)*s, 84*s), 16*s, fill=(40, 43, 58)); d.text((36*s, 58*s), 'example.com/liquid', font=F(14*s), fill=(160, 166, 190))
    d.text((60*s, 130*s), tr('Стекло, а не панель'), font=F(44*s, True), fill=(240, 242, 252)); d.text((62*s, 196*s), tr('Бар, который хочется трогать'), font=F(20*s), fill=(150, 156, 180))
    for i, c in enumerate([(98, 72, 214), (32, 118, 184), (190, 74, 118)]):
        x = 60 + i * 280; d.rounded_rectangle((x*s, 260*s, (x+256)*s, 420*s), 22*s, fill=c); d.text(((x+22)*s, 376*s), [tr('Свет'), tr('Воздух'), tr('Тепло')][i], font=F(20*s, True), fill='white')
    for i in range(5): d.rounded_rectangle((60*s, (452+i*26)*s, (w-70-(i*97) % 240)*s, (462+i*26)*s), 5*s, fill=(48, 52, 70))

def shop(im, d, s, w, h):
    d.rounded_rectangle((18*s, 52*s, (w-18)*s, 84*s), 16*s, fill=(40, 43, 58)); d.text((36*s, 58*s), 'example.com/plants', font=F(14*s), fill=(160, 166, 190))
    d.text((50*s, 108*s), tr('Растения для дома'), font=F(30*s, True), fill=(230, 244, 236))
    for i in range(6):
        x, y = 50 + i % 3 * 260, 170 + i // 3 * 210; d.rounded_rectangle((x*s, y*s, (x+236)*s, (y+186)*s), 18*s, fill=(34, 62, 56))
        cx, cy = (x+118)*s, (y+92)*s
        for a in range(-60, 61, 24):
            r = math.radians(a - 90); d.line((cx, cy+30*s, cx+70*s*math.cos(r), cy+30*s+84*s*math.sin(r)), fill=(52, 146+a, 92), width=9*s)
        d.rounded_rectangle((cx-26*s, cy+26*s, cx+26*s, cy+70*s), 8*s, fill=(214, 128, 88))

def code(im, d, s, w, h):
    P, B, G, Y, T, C = (198, 146, 255), (122, 190, 255), (150, 220, 150), (240, 200, 120), (220, 224, 238), (110, 116, 140)
    lines = [[('import', P), (' { glass } ', T), ('from', P), (" './liquid'", G)], [], [(tr('// один островок - одна мысль'), C)], [('export function', P), (' Bar', B), ('({ items }) {', T)], [('  const', P), (' blur = ', T), ('glass', B), ('({ edge: ', T), ('12', Y), (' })', T)], [('  return', P), (' items.', T), ('map', B), ('(item => (', T)], [('    <', T), ('Island', B), (' key={item.id} style={blur}>', T)], [('      {item.icon}', T)], [('    </', T), ('Island', B), ('>', T)], [('  ))', T)], [('}', T)]]
    d.rectangle((0, 40*s, 170*s, h*s), fill=(26, 28, 38))
    for i, n in enumerate(['src', '  bar.jsx', '  glass.js', '  spring.js', 'package.json']): d.text((18*s, (58+i*28)*s), n, font=F(14*s), fill=T if i == 1 else (140, 146, 170))
    for i, l in enumerate(lines):
        x = 226*s; d.text((188*s, (60+i*30)*s), str(i+1), font=M(16*s), fill=(84, 90, 112))
        for t, c in l: d.text((x, (60+i*30)*s), t, font=M(16*s), fill=c); x += d.textlength(t, font=M(16*s))

def photo(im, d, s, w, h):
    for y in range(40*s, h*s):
        t = (y-40*s)/(h*s-40*s); d.line((0, y, w*s, y), fill=(int(250-90*t), int(150-40*t+40*(1-t)), int(110+110*t)))
    d.ellipse((w*.62*s, 130*s, w*.62*s+110*s, 240*s), fill=(255, 236, 190))
    for k, c in enumerate([(120, 84, 150), (84, 62, 122), (44, 38, 82)]):
        base = 300 + k*70; d.polygon([(0, h*s)] + [(x*s, (base+60*math.sin(x/(90-k*14)+k*2)+22*math.sin(x/31+k))*s) for x in range(0, w+8, 8)] + [(w*s, h*s)], fill=c)

def player(im, d, s, w, h):
    for y in range(40*s, h*s):
        t = y/(h*s); d.line((0, y, w*s, y), fill=(int(120-90*t), int(52-24*t), int(58-22*t)))
    song = out + '/data/cover-0.jpg'
    cx, cy, r = 190*s, 230*s, 130*s
    d.ellipse((cx-r, cy-r, cx+r, cy+r), fill=(18, 18, 22))
    for k in range(5): q = r - (14 + k*14)*s; d.ellipse((cx-q, cy-q, cx+q, cy+q), outline=(44, 44, 52), width=s)
    d.ellipse((cx-46*s, cy-46*s, cx+46*s, cy+46*s), fill=(240, 180, 70)); d.ellipse((cx-8*s, cy-8*s, cx+8*s, cy+8*s), fill=(18, 18, 22))
    if os.path.exists(song): im.paste(Image.open(song).convert('RGB').resize((2*r, 2*r), Image.LANCZOS), (cx-r, cy-r))
    d.text((360*s, 130*s), 'Get Lucky', font=F(40*s, True), fill='white')
    d.text((362*s, 194*s), 'Daft Punk', font=F(20*s), fill=(226, 200, 204))
    d.rounded_rectangle((362*s, 304*s, (w-40)*s, 309*s), 2*s, fill=(140, 96, 102)); d.rounded_rectangle((362*s, 304*s, 520*s, 309*s), 2*s, fill='white'); d.ellipse((513*s, 299*s, 528*s, 314*s), fill='white')
    d.text((362*s, 320*s), '1:27', font=F(13*s), fill=(226, 200, 204)); d.text(((w-70)*s, 320*s), '4:08', font=F(13*s), fill=(226, 200, 204))

def folder(im, d, s, w, h):
    d.rectangle((0, 40*s, 150*s, h*s), fill=(36, 39, 52))
    for i, n in enumerate([tr('Документы'), tr('Картинки'), tr('Музыка'), tr('Видео')]): d.text((22*s, (62+i*34)*s), n, font=F(14*s, i == 1), fill=(232, 235, 246) if i == 1 else (150, 156, 180))
    big = Image.open(out + '/photo.png')
    for i, n in enumerate([tr('Горы'), tr('Закат'), tr('Вечер'), tr('Рассвет'), tr('Туман'), tr('Хребет')]):
        x, y = 180 + i % 3 * 250, 66 + i // 3 * 210; t = big.crop((40+i*50, 60, 40+i*50+440, 60+300)).resize((220*s, 150*s), Image.LANCZOS)
        if i % 2: t = t.transpose(Image.FLIP_LEFT_RIGHT)
        if i == 0: d.rounded_rectangle(((x-10)*s, (y-10)*s, (x+230)*s, (y+182)*s), 12*s, fill=(56, 62, 86))
        im.paste(t, (x*s, y*s)); d.text(((x+4)*s, (y+156)*s), n + '.jpg', font=F(13*s), fill=(214, 218, 234))

def cursor():
    s = 8; im = Image.new('RGBA', (32*s, 40*s), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    p = [(3, 2), (3, 25), (9, 19.6), (13, 28.6), (17, 26.8), (13.2, 18), (21, 18)]
    p = [(x*s, y*s) for x, y in p]; d.polygon(p, fill=(255, 255, 255, 255)); d.line(p + [p[0], p[1]], fill=(20, 20, 26, 255), width=int(1.6*s), joint='curve')
    im.resize((32, 40), Image.LANCZOS).save(out + '/cursor.png')

wallpaper(); cursor()
frame('site', tr('Liquid - браузер'), 980, 620, site, True); frame('shop', tr('Растения - браузер'), 860, 600, shop, True)
frame('code', tr('bar.jsx - редактор'), 900, 440, code, True); frame('photo', tr('Горы.jpg - фото'), 760, 520, photo, True)
frame('player', tr('Плеер'), 780, 400, player, True); frame('folder', tr('Картинки'), 960, 500, folder, True)
