# Original launcher wallpaper: wasteland dusk, ruined skyline, Big Dipper + Alcor. 1280x1520 (2x of the 640x760 window).
import os
import numpy as np, random
from PIL import Image, ImageDraw, ImageFilter
W, H = 1280, 1520
HOR = 300                      # horizon line (logical ~150px)
rng = np.random.default_rng(7); random.seed(7)

y = np.linspace(0, 1, H)[:, None]
def lerp(a, b, t): return a + (b - a) * t
# sky gradient: near-black violet -> blood red -> ember at horizon; ground below
stops = [(0.00, (14, 8, 20)), (0.09, (38, 12, 22)), (0.16, (110, 22, 18)), (HOR / H, (205, 86, 34)),
         (HOR / H + 0.004, (40, 14, 12)), (0.40, (20, 9, 9)), (1.00, (9, 6, 7))]
img = np.zeros((H, W, 3), np.float32)
for c in range(3):
    xs = [s[0] for s in stops]; vs = [s[1][c] for s in stops]
    img[:, :, c] = np.interp(np.linspace(0, 1, H), xs, vs)[:, None]

# large dim sun low on the horizon
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
cx, cy, R = 300, HOR - 30, 120
d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
glow = np.exp(-(np.maximum(d - R, 0) / 160) ** 2) * (yy < HOR + 4)
disc = np.clip((R - d) / 2.5, 0, 1) * (yy < HOR + 1)
img += glow[..., None] * np.array([90, 30, 10]) + disc[..., None] * np.array([70, 45, 25])

# faint stars in the upper sky
for _ in range(260):
    sx, sy = rng.integers(0, W), int(rng.beta(1.2, 4) * HOR * 0.75)
    b = rng.uniform(40, 150) * (1 - sy / HOR)
    img[sy, sx] += b

im = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).convert('RGBA')

# Big Dipper (upper right) with Alcor beside Mizar
dip = [(760, 70), (850, 58), (935, 80), (1010, 112), (1150, 96), (1172, 168), (1040, 178)]
alcor = (862, 46)
glowL = Image.new('RGBA', (W, H), (0, 0, 0, 0)); g = ImageDraw.Draw(glowL)
for x, yv in dip: g.ellipse([x - 16, yv - 16, x + 16, yv + 16], fill=(255, 200, 170, 90))
g.ellipse([alcor[0] - 12, alcor[1] - 12, alcor[0] + 12, alcor[1] + 12], fill=(255, 70, 60, 110))
glowL = glowL.filter(ImageFilter.GaussianBlur(9))
im = Image.alpha_composite(im, glowL)
lines = Image.new('RGBA', (W, H), (0, 0, 0, 0)); l = ImageDraw.Draw(lines)
l.line(dip[:4] + [dip[4], dip[5], dip[6], dip[3]], fill=(255, 220, 200, 45), width=2)
im = Image.alpha_composite(im, lines)
d2 = ImageDraw.Draw(im)
for x, yv in dip: d2.ellipse([x - 3.5, yv - 3.5, x + 3.5, yv + 3.5], fill=(255, 248, 240, 255))
d2.ellipse([alcor[0] - 2.2, alcor[1] - 2.2, alcor[0] + 2.2, alcor[1] + 2.2], fill=(255, 150, 140, 255))

# horizon dust haze
haze = Image.new('RGBA', (W, H), (0, 0, 0, 0)); hz = ImageDraw.Draw(haze)
for i in range(40):
    x = random.randint(-100, W); w = random.randint(150, 420); yv = HOR - random.randint(10, 60)
    hz.ellipse([x, yv - 18, x + w, yv + 18], fill=(230, 120, 60, random.randint(10, 30)))
im = Image.alpha_composite(im, haze.filter(ImageFilter.GaussianBlur(14)))

# ruined skyline: far layer (hazy) then near layer (black), broken jagged tops
def skyline(seed, base, hmin, hmax, wmin, wmax, color, windows):
    r = random.Random(seed); L = Image.new('RGBA', (W, H), (0, 0, 0, 0)); dd = ImageDraw.Draw(L)
    x = -20
    while x < W + 20:
        w = r.randint(wmin, wmax); h = r.randint(hmin, hmax); top = base - h
        # mostly flat roof, one corner sheared off, a notch or two blown out
        cut = r.randint(int(h * 0.1), int(h * 0.45))
        if r.random() < 0.5:
            pts = [(x, base), (x, top + cut), (x + w * r.uniform(0.25, 0.6), top), (x + w, top), (x + w, base)]
        else:
            pts = [(x, base), (x, top), (x + w * r.uniform(0.4, 0.75), top), (x + w, top + cut), (x + w, base)]
        dd.polygon(pts, fill=color)
        if r.random() < 0.5:  # blown-out notch
            nx = x + r.uniform(0.2, 0.7) * w; nw = r.uniform(6, 16)
            dd.polygon([(nx, top - 1), (nx + nw, top - 1), (nx + nw * 0.5, top + r.uniform(8, 22))], fill=(0, 0, 0, 0))
        if r.random() < 0.3:  # exposed rebar
            ax = x + r.randint(3, max(4, w - 3)); dd.line([(ax, top + 2), (ax + r.randint(-4, 4), top - r.randint(8, 22))], fill=color, width=2)
        if windows:  # a few gaping windows showing the glow behind
            for _ in range(r.randint(0, 5)):
                wx = x + r.randint(4, max(5, w - 10)); wy = r.randint(top + cut + 6, base - 10) if base - 10 > top + cut + 6 else None
                if wy: dd.rectangle([wx, wy, wx + 4, wy + 6], fill=windows)
        x += w + r.randint(2, 26)
    return L
im = Image.alpha_composite(im, skyline(1, HOR + 2, 50, 112, 26, 70, (78, 28, 22, 255), (44, 16, 15, 255)).filter(ImageFilter.GaussianBlur(1.0)))
im = Image.alpha_composite(im, skyline(2, HOR + 8, 18, 85, 34, 110, (16, 8, 9, 255), None))

# ground: low dunes rising into the bottom, darker
gnd = Image.new('RGBA', (W, H), (0, 0, 0, 0)); gd = ImageDraw.Draw(gnd)
pts = [(0, H)] + [(x, HOR + 10 + 18 * np.sin(x / 140.0) + 8 * np.sin(x / 47.0)) for x in range(0, W + 1, 8)] + [(W, H)]
gd.polygon(pts, fill=(12, 7, 8, 255))
im = Image.alpha_composite(im, gnd)

# film grain + vignette
a = np.asarray(im.convert('RGB')).astype(np.float32)
a += rng.normal(0, 3.5, a.shape[:2])[..., None]
vx = (xx / W - 0.5); vy = (yy / H - 0.25)
a *= (1 - 0.35 * np.clip(vx ** 2 * 2.2 + vy ** 2 * 0.8, 0, 1))[..., None]
Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'assets', 'wallpaper.jpg'), quality=88)
Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).crop((0, 0, W, 520)).save('/tmp/s/wp_top.png')
