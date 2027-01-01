import sys, os
import numpy as np
from PIL import Image, ImageFilter

SRC = sys.argv[1]; OUT = sys.argv[2]
os.makedirs(OUT, exist_ok=True)
TOP = {
    'blue-rp-f-1': (40, 72, 123), 'blue-rp-m-1': (40, 72, 123),
    'bus-f-1': (186, 141, 30), 'bus-m-1': (186, 141, 30),
    'cab-f-1': (192, 123, 40), 'cab-m-1': (192, 123, 40),
    'cop-rp-f-1': (76, 109, 181), 'cop-rp-m-1': (76, 109, 181),
    'det-f-1': (76, 109, 181), 'det-m-1': (76, 109, 181),
    'elder-f-1': (108, 72, 83),
    'ems-f-1': (26, 141, 123), 'ems-m-1': (26, 141, 123),
    'gold-rp-f-1': (186, 141, 30), 'gold-rp-m-1': (186, 141, 30),
    'mech-m-1': (72, 123, 57),
    'office-f-1': (91, 99, 116),
    'orange-rp-f-1': (200, 97, 26), 'orange-rp-m-1': (200, 97, 26),
    'reds-f-2': (160, 40, 40), 'reds-m-3': (160, 40, 40),
    'swat-f-1': (62, 90, 129), 'swat-m-1': (62, 90, 129), 'swat-m-2': (61, 91, 129),
    'vendor-m-1': (116, 83, 46),
}
FINAL = 1024
for f in sorted(os.listdir(SRC)):
    if not f.endswith('__clear.png'): continue
    slug = f[:-11]
    im = Image.open(os.path.join(SRC, f)).convert('RGBA')
    # supersampled 2048 down to 1024, then a light unsharp mask so the face reads sharp on the card
    im = im.resize((FINAL, FINAL), Image.LANCZOS)
    rgb = im.convert('RGB').filter(ImageFilter.UnsharpMask(radius=1.6, percent=70, threshold=2))
    a = np.asarray(im)[..., 3:4].astype(np.float32) / 255.0
    fg = np.asarray(rgb).astype(np.float32)
    top = np.array(TOP[slug], np.float32)
    h, w = a.shape[:2]
    t = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None, None]
    bg = top * (1.0 - t) + top * 0.105 * t
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = ((xx / w - 0.5) ** 2 + (yy / h - 0.42) ** 2) / 0.5
    glow = np.clip(1.0 - d, 0, 1)[..., None] * 0.18
    bg = bg + (255.0 - bg) * glow * 0.35
    bg = np.broadcast_to(bg, (h, w, 3))
    out = fg * a + bg * (1 - a)
    Image.fromarray(np.clip(out + 0.5, 0, 255).astype(np.uint8), 'RGB').save(os.path.join(OUT, slug + '.png'))
    print('card', slug)
