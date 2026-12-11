# Phase 1 crew colors, zero credits. Derived albedo maps only. The delivered Meshy JPEGs stay as they are.
#
# Blue Hand vests move toward crew blue #3377ee. Gold Line coats move toward the boss mustard.
# The four unused player bodies get an orange crew accent in the player's crew color #ff8a1a
# (shirt #d9741c in crews.json). Skin, hair, and the black gutters between UV islands are left alone.
#
# Run: python3 tools/crew_colors.py
#      python3 tools/crew_colors.py --out /tmp/crewprev
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
MODELS = os.path.join(ROOT, "Assets/Art/Models/Characters")
OUT = os.path.join(ROOT, "Assets/Art/Textures/Characters")

# crew identity, sRGB 0-1
BLUE = (0x33 / 255, 0x77 / 255, 0xee / 255)       # #3377ee
ORANGE = (0xff / 255, 0x8a / 255, 0x1a / 255)     # #ff8a1a
SHIRT = (0xd9 / 255, 0x74 / 255, 0x1c / 255)      # #d9741c

def hsv_of(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mx = a.max(-1); mn = a.min(-1); d = mx - mn
    h = np.zeros_like(mx); m = d > 1e-6
    rc = (mx == r) & m; gc = (mx == g) & m & ~rc; bc = m & ~rc & ~gc
    h[rc] = ((g - b)[rc] / d[rc]) % 6
    h[gc] = (b - r)[gc] / d[gc] + 2
    h[bc] = (r - g)[bc] / d[bc] + 4
    s = np.where(mx > 0, d / np.maximum(mx, 1e-6), 0)
    return h * 60, s, mx

def rgb_of(h, s, v):
    h = (h % 360) / 60.0
    i = np.floor(h).astype(np.int32) % 6
    f = h - np.floor(h)
    p = v * (1 - s); q = v * (1 - f * s); t = v * (1 - (1 - f) * s)
    out = np.zeros(h.shape + (3,), np.float32)
    for k, (rr, gg, bb) in enumerate([(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)]):
        m = i == k
        out[m, 0] = rr[m]; out[m, 1] = gg[m]; out[m, 2] = bb[m]
    return out

def hue_of(rgb):
    a = np.array(rgb, np.float32)[None, None, :]
    h, s, v = hsv_of(a)
    return float(h[0, 0]), float(s[0, 0]), float(v[0, 0])

def load(rel):
    im = Image.open(os.path.join(MODELS, rel)).convert("RGB")
    if im.size != (1024, 1024):
        raise SystemExit(f"{rel} is {im.size}, expected 1024")
    return np.asarray(im).astype(np.float32) / 255.0

def skin(im, h, s, v):
    # peach and pink: warmer than the brown coats, and not a yellow-brown garment
    return (h < 20) & (im[..., 0] > im[..., 1] + 0.045) & (v > 0.34) & (s > 0.10) & (s < 0.65)

def neighbors(mask):
    # a texel stays only when most of its 3x3 agrees, so a one pixel speck on denim or skin does not flip
    p = np.pad(mask.astype(np.uint8), 1, mode="constant")
    c = np.zeros(mask.shape, np.int32)
    for dy in range(3):
        for dx in range(3):
            c += p[dy:dy + mask.shape[0], dx:dx + mask.shape[1]]
    return c >= 5

def drop_small(mask, minimum):
    # islands under the minimum are noise, not a garment panel
    from scipy import ndimage
    lab, n = ndimage.label(mask)
    if n == 0:
        return mask
    counts = np.bincount(lab.ravel())
    keep = counts >= minimum
    keep[0] = False
    return keep[lab]

def away_from_skin(mask, skin_m, pixels=2):
    from scipy import ndimage
    dist = ndimage.distance_transform_edt(~skin_m)
    return mask & (dist >= pixels)

def clean(mask, skin_m, minimum=48, gap=2):
    return drop_small(away_from_skin(neighbors(mask) & ~skin_m, skin_m, gap), minimum)

def dye(im, mask, hue, sat, value_target, smooth=1, sat_keep=0.0):
    """Paint masked texels a hue. The median value lands on value_target and the folds stay in proportion."""
    from scipy.ndimage import uniform_filter
    _, s, v = hsv_of(im)
    if int(mask.sum()) < 100:
        raise SystemExit("mask is empty")
    vv = uniform_filter(v, size=smooth) if smooth > 1 else v
    med = float(np.median(vv[mask]))
    rel = vv / max(med, 1e-3)
    nv = np.clip(value_target * (0.62 + 0.38 * rel), 0.04, 0.90)
    # sat_keep leaves a little of the cloth's own saturation so a vest does not turn into flat paint
    ns = np.clip(sat * (1.0 - sat_keep) + s * sat_keep, 0.0, 0.92)
    nh = np.full_like(v, hue)
    painted = rgb_of(nh, ns, nv)
    out = im.copy()
    out[mask] = painted[mask]
    return out

def save_jpg(path, arr):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img = Image.fromarray(np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8), "RGB")
    # no chroma subsample: a 4:2:0 save bleeds the new color into the skin at an island edge
    img.save(path, quality=95, subsampling=0)

def job(name, src, mask_fn, hue, sat, value_target, skin_limit=0.004, smooth=1, sat_keep=0.0):
    im = load(src)
    h, s, v = hsv_of(im)
    sk = skin(im, h, s, v)
    mask = mask_fn(im, h, s, v, sk)
    overlap = int((mask & sk).sum())
    skin_n = max(1, int(sk.sum()))
    share = overlap / skin_n
    if share > skin_limit:
        raise SystemExit(f"{name}: skin overlap {share:.3%} is over the limit")
    out = dye(im, mask, hue, sat, value_target, smooth=smooth, sat_keep=sat_keep)
    med = np.median(out[mask], 0) if mask.any() else None
    print(f"{name}: {int(mask.sum())} texels ({100 * mask.mean():.1f}%), skin overlap {overlap} ({share:.3%}), median rgb {None if med is None else np.round(med, 3)}")
    return im, out, mask

def vest(im, h, s, v, sk):
    # saturated blue panels. Denim sits under about 0.45 saturation and stays.
    m = (h > 205) & (h < 242) & (s > 0.50) & (v > 0.10) & (v < 0.85) & (im[..., 2] > im[..., 0] + 0.05)
    return clean(m, sk, minimum=40, gap=2)

def coat(im, h, s, v, sk):
    # yellow-brown cloth. Pink skin is hue under 20 and is excluded. Hair and shoes are darker than 0.18.
    m = (h >= 20) & (h <= 46) & (s > 0.20) & (v > 0.18) & (v < 0.72) & (im[..., 1] > im[..., 2] + 0.05)
    return clean(m, sk, minimum=40, gap=2)

def white_top(im, h, s, v, sk):
    m = (s < 0.09) & (v > 0.72)
    return clean(m, sk, minimum=400, gap=1)

def tan_jacket(im, h, s, v, sk):
    m = (h >= 24) & (h <= 46) & (s > 0.14) & (s < 0.55) & (v > 0.32) & (v < 0.88) & (im[..., 1] > im[..., 2] + 0.03)
    return clean(m, sk, minimum=80, gap=2)

def gray_shirt(im, h, s, v, sk):
    # player-f-1: the coat and the hair are the same dark brown in this atlas, and dyeing the coat
    # comes out as orange speckles. The shirt is a clean gray, so that is the orange accent.
    m = (s < 0.10) & (v > 0.50) & (v < 0.92)
    return clean(m, sk, minimum=200, gap=1)

def dark_outfit(im, h, s, v, sk):
    # player-f-4: the black jacket and dark jeans. Hair is darker than this band and stays black. Shoes are white.
    m = (s < 0.22) & (v > 0.08) & (v < 0.38)
    return clean(m, sk, minimum=80, gap=2)

def main():
    out_dir = OUT
    if "--out" in sys.argv:
        out_dir = sys.argv[sys.argv.index("--out") + 1]
    oh, _, _ = hue_of(ORANGE)
    bh, _, _ = hue_of(BLUE)
    # boss mustard is sampled from boss-goldline so the coats chase that suit, not a guessed yellow
    boss = load("Named/boss-goldline_basecolor.jpg")
    hb, sb, vb = hsv_of(boss)
    gold_px = (hb > 30) & (hb < 48) & (sb > 0.55) & (vb > 0.45)
    gold_rgb = np.median(boss[gold_px], 0)
    gh, gs, gv = hue_of(tuple(float(x) for x in gold_rgb))
    print(f"boss mustard median rgb {np.round(gold_rgb, 3)} hue {gh:.1f}")

    work = []
    # name, source, mask, hue, sat, value target, outfile, smooth, sat_keep
    # vests and coats keep a little of their own saturation so the weave stays. Orange accents are a flat dye.
    work.append(("blues-m-3", "Crews/blues-m-3_basecolor.jpg", vest, bh, 0.80, 0.62, "blues-m-3_basecolor.jpg", 1, 0.28))
    work.append(("blues-f-2", "Crews/blues-f-2_basecolor.jpg", vest, bh, 0.82, 0.64, "blues-f-2_basecolor.jpg", 1, 0.22))
    work.append(("golds-m-3", "Crews/golds-m-3_basecolor.jpg", coat, gh, 0.70, 0.58, "golds-m-3_basecolor.jpg", 1, 0.20))
    work.append(("golds-f-2", "Crews/golds-f-2_basecolor.jpg", coat, gh, 0.70, 0.56, "golds-f-2_basecolor.jpg", 1, 0.20))
    work.append(("orange-m-2", "Player/player-m-2_basecolor.jpg", white_top, oh, 0.86, 0.78, "orange-m-2_basecolor.jpg", 1, 0.0))
    work.append(("orange-m-3", "Player/player-m-3_basecolor.jpg", tan_jacket, oh, 0.84, 0.70, "orange-m-3_basecolor.jpg", 1, 0.0))
    work.append(("orange-f-1", "Player/player-f-1_basecolor.jpg", gray_shirt, oh, 0.86, 0.74, "orange-f-1_basecolor.jpg", 1, 0.0))
    work.append(("orange-f-4", "Player/player-f-4_basecolor.jpg", dark_outfit, oh, 0.82, 0.50, "orange-f-4_basecolor.jpg", 1, 0.0))

    done = []
    for name, src, fn, hue, sat, vt, fnout, smooth, sat_keep in work:
        before, after, mask = job(name, src, fn, hue, sat, vt, smooth=smooth, sat_keep=sat_keep)
        save_jpg(os.path.join(out_dir, fnout), after)
        done.append((name, before, after))
    if "--sheet" in sys.argv:
        sheet_path = sys.argv[sys.argv.index("--sheet") + 1]
        sheet(done, sheet_path)
    print("wrote", out_dir)

def sheet(done, path):
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 18)
    except Exception:
        font = ImageFont.load_default()
    tw, th = 360, 360
    pad = 8
    W = pad + 2 * (tw + pad)
    H = 36 + len(done) * (th + 28)
    canvas = Image.new("RGB", (W, H), (24, 22, 20))
    draw = ImageDraw.Draw(canvas)
    draw.text((pad, 8), "Before (left) and derived (right). Originals are not overwritten.", fill=(255, 204, 80), font=font)
    y = 36
    for name, before, after in done:
        draw.text((pad, y), name + " before", fill=(230, 230, 230), font=font)
        draw.text((pad + tw + pad, y), name + " derived", fill=(230, 230, 230), font=font)
        y += 22
        b = Image.fromarray((before * 255).astype(np.uint8)).resize((tw, th), Image.BOX)
        a = Image.fromarray((after * 255).astype(np.uint8)).resize((tw, th), Image.BOX)
        canvas.paste(b, (pad, y)); canvas.paste(a, (pad + tw + pad, y))
        y += th + 6
    os.makedirs(os.path.dirname(path) or ".", exist_ok=True)
    canvas.save(path, quality=88)
    print("sheet", path, canvas.size)

if __name__ == "__main__":
    main()
