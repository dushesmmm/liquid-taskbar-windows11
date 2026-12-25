"""Увеличить снимок tools/shot-bar.ps1 вчетверо в две строки: shots/b.png. И напечатать, где по высоте стоит содержимое."""
import sys
from PIL import Image
im = Image.open(sys.argv[1]).convert('RGB').crop((0, 50, 1920, 110)); px = im.load(); bg = (0x26, 0x41, 0x5e)
xs = [x for x in range(im.width) if any(sum(abs(a - b) for a, b in zip(px[x, y], bg)) > 60 for y in range(20, 40))]
x0, x1 = xs[0] - 6, xs[-1] + 6; m = (x0 + x1) // 2; k = 4
o = Image.new('RGB', (max(m - x0, x1 - m) * k, 500))
o.paste(im.crop((x0, 0, m, 60)).resize(((m - x0) * k, 240), Image.NEAREST), (0, 0))
o.paste(im.crop((m, 0, x1, 60)).resize(((x1 - m) * k, 240), Image.NEAREST), (0, 250)); o.save('shots/b.png'); print(x0, x1)
