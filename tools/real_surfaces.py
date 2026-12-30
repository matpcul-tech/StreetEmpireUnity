# The street, the sidewalk and the grain of the walls, made from photo scans.
#   python3 tools/real_surfaces.py <folder with the scans> <repo>
# Scans (CC0 1.0, see docs/TEXTURE-CREDITS.md): Poly Haven clean_asphalt and plaster_grey_04, ambientCG Concrete034.
# The street was a scan of leaf litter on dirt, brown from any distance, and the walk was brown paving.
import sys
import numpy as np
from PIL import Image
src, repo = sys.argv[1], sys.argv[2]
out = repo + '/Assets/Art/Textures/Ground/'
N = 1024


def load(p): return np.asarray(Image.open(src + '/' + p).convert('RGB').resize((N, N), Image.LANCZOS)).astype(np.float64) / 255
def lum(a): return a @ np.array([.2126, .7152, .0722])


def soft(a, r):
    """A blur that wraps round, so the picture still tiles."""
    f = np.fft.fftfreq(N)
    g = np.exp(-2 * (np.pi * r) ** 2 * (f[:, None] ** 2 + f[None, :] ** 2))
    return np.real(np.fft.ifft2(np.fft.fft2(a) * g))


def even(a): return (a - a.mean()) / a.std()


def noise(seed, r):
    return even(soft(np.random.default_rng(seed).standard_normal((N, N)), r))


def save(a, name, q=90): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(out + name, quality=q)


def vec(p):
    n = load(p) * 2 - 1
    return n[..., 0], n[..., 1]


def normal(x, y, name):
    z = np.sqrt(np.clip(1 - x * x - y * y, .05, 1)); l = np.sqrt(x * x + y * y + z * z)
    save(np.dstack([x / l, y / l, z / l]) * .5 + .5, name, 92)


def slope(h, k):
    return (np.roll(h, 1, 1) - np.roll(h, -1, 1)) * k, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k


plaster = lum(load('PolyHaven/plaster_grey_04/plaster_grey_04_diff_1k.jpg'))
stain = even(soft(plaster, 18) - soft(plaster, 160))          # the slow stains, without the light across the scan

# asphalt, 4.5 m a tile: the scan's own fine stone, coarser stone worn bare in it, and slow gray stains
a = lum(load('PolyHaven/clean_asphalt/clean_asphalt_diff_1k.jpg')); grain = even(a - soft(a, 12))
stone = noise(7, .9); bare = np.clip(stone - 1.15, 0, 2)
tone = .335 + .030 * grain + .018 * noise(8, 2.2) + .008 * stain + .010 * noise(9, 60) + .075 * bare
save(tone[..., None] * np.array([1.0, .992, .972]), 'worn_asphalt_basecolor.jpg')
x, y = vec('PolyHaven/clean_asphalt/clean_asphalt_nor_gl_1k.jpg'); sx, sy = slope(stone + .6 * noise(8, 2.2), .10)
normal(np.clip(x * 1.2 + sx, -.8, .8), np.clip(y * 1.2 + sy, -.8, .8), 'worn_asphalt_normal.jpg')

# poured concrete, 2.6 m a tile: no paving joints in it, the walk has its own drawn on
c = lum(load('ambientCG/Concrete034/Concrete034_1K-JPG_Color.jpg')); c = even(c - soft(c, 200))
pits = np.clip(noise(21, 1.1) - 2.1, 0, 1.5)
tone = .545 + .026 * c + .013 * stain + .014 * noise(22, .7) - .16 * pits
save(tone[..., None] * np.array([1.0, .982, .945]), 'concrete_pavement_basecolor.jpg')
x, y = vec('ambientCG/Concrete034/Concrete034_1K-JPG_NormalGL.jpg'); sx, sy = slope(noise(22, .7) * .5 - pits * 1.6, .10)
normal(np.clip(x + sx, -.8, .8), np.clip(y + sy, -.8, .8), 'concrete_pavement_normal.jpg')

# the walls' grain, laid over each building's own paint: 0.5 changes nothing
g = even(plaster - soft(plaster, 14))
d = .5 + .040 * g + .024 * stain - .012 * np.clip(-stain - 1.2, 0, 2)
Image.fromarray((np.clip(d + (.5 - d.mean()), 0, 1) * 255 + .5).astype(np.uint8)).convert('RGB').save(out + 'wall_detail.png')
x, y = vec('PolyHaven/plaster_grey_04/plaster_grey_04_nor_gl_1k.jpg')
normal(x, y, 'wall_detail_normal.jpg')
