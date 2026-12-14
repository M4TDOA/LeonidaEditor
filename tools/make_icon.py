"""Draws Leonida Editor's app icon: a modern save disk in a sunset palette on a
night-violet tile. Original artwork, no game logos. Writes app.ico (16-256 px).

    python tools/make_icon.py src/LeonidaEditor/Assets/app.ico docs/images/icon-256.png
"""
import sys
from PIL import Image, ImageDraw, ImageFilter

S = 1024                                   # drawn large, scaled down for each size
NIGHT_TOP, NIGHT_BOTTOM = (38, 18, 72), (16, 8, 36)
SUNSET = [(255, 168, 76), (255, 94, 120), (196, 64, 196), (112, 72, 236)]   # amber, coral, magenta, violet


def lerp(a, b, t):
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def gradient(stops, size, vertical=True):
    w, h = size
    img = Image.new('RGBA', size)
    px = img.load()
    n = len(stops) - 1
    length = h if vertical else w
    for i in range(length):
        t = i / max(1, length - 1)
        k = min(int(t * n), n - 1)
        c = lerp(stops[k], stops[k + 1], t * n - k) + (255,)
        for j in range(w if vertical else h):
            px[(j, i) if vertical else (i, j)] = c
    return img


def mask(draw_fn):
    m = Image.new('L', (S, S), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


icon = Image.new('RGBA', (S, S), (0, 0, 0, 0))

# Tile: rounded square, night gradient
tile = gradient([NIGHT_TOP, NIGHT_BOTTOM], (S, S))
icon.paste(tile, (0, 0), mask(lambda d: d.rounded_rectangle([40, 40, S - 40, S - 40], radius=230, fill=255)))

# Disk body with a clipped top-right corner, sunset gradient
body = [(250, 220), (690, 220), (790, 320), (790, 800), (250, 800)]
disk_mask = mask(lambda d: d.polygon(body, fill=255))
disk_mask = disk_mask.filter(ImageFilter.GaussianBlur(2))
glow = disk_mask.filter(ImageFilter.GaussianBlur(40))
icon.paste(Image.new('RGBA', (S, S), (255, 94, 120, 90)), (0, 0), glow)
icon.paste(gradient(SUNSET, (S, S)), (0, 0), disk_mask)

# Shutter: dark slot at the top with a bright sliding window
icon.paste(Image.new('RGBA', (S, S), NIGHT_BOTTOM + (255,)), (0, 0),
           mask(lambda d: d.rounded_rectangle([340, 220, 640, 400], radius=26, fill=255)))
icon.paste(Image.new('RGBA', (S, S), (255, 214, 170, 255)), (0, 0),
           mask(lambda d: d.rounded_rectangle([530, 258, 600, 362], radius=14, fill=255)))

# Label: soft panel with two "horizon" lines, a nod to a sunset over the sea
icon.paste(Image.new('RGBA', (S, S), (255, 244, 236, 240)), (0, 0),
           mask(lambda d: d.rounded_rectangle([330, 500, 710, 740], radius=36, fill=255)))
for y, x0, x1 in ((585, 390, 650), (650, 390, 590)):
    icon.paste(Image.new('RGBA', (S, S), (196, 64, 196, 255)), (0, 0),
               mask(lambda d, y=y, x0=x0, x1=x1: d.rounded_rectangle([x0, y - 14, x1, y + 14], radius=14, fill=255)))

out = sys.argv[1]
small = icon.resize((256, 256), Image.LANCZOS)
small.save(out, sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
if len(sys.argv) > 2:
    small.save(sys.argv[2])
