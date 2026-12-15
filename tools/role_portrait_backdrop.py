# Lays each role portrait (a clear PNG from tools/render_role_portraits.py) on its role color card.
# The card is the roster gradient: the role color at the top fading to about a tenth of it at the bottom.
# Run with plain Python 3 and Pillow: python3 tools/role_portrait_backdrop.py [slug,slug]
import sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets/Art/UI/RolePortraits"
TOP = {
    "mech-m-1": (73, 124, 57), "ems-m-1": (26, 142, 124),
    "bus-m-1": (187, 142, 30), "bus-f-1": (187, 142, 30),
    "cab-m-1": (193, 124, 40), "cab-f-1": (193, 124, 40),
    "swat-m-1": (62, 91, 130), "swat-m-2": (62, 91, 130), "swat-f-1": (62, 91, 130),
    "det-m-1": (77, 110, 182), "det-f-1": (77, 110, 182),
    "cop-rp-m-1": (77, 110, 182), "cop-rp-f-1": (77, 110, 182),
    "reds-m-3": (161, 40, 40), "reds-f-2": (161, 40, 40),
    "vendor-m-1": (60, 60, 66), "office-f-1": (60, 60, 66), "elder-f-1": (60, 60, 66),
}
BOTTOM = 0.105

def card(slug):
    src = Image.open(OUT / f"{slug}.png").convert("RGBA")
    a = np.asarray(src).astype(np.float32)
    if a[..., 3].min() > 250:
        print("skip", slug, "(already on a card)")
        return
    h, w = a.shape[:2]
    top = np.array(TOP[slug], np.float32)
    t = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None, None]
    bg = top * (1.0 - t) + top * BOTTOM * t
    bg = np.broadcast_to(bg, (h, w, 3))
    al = a[..., 3:4] / 255.0
    rgb = a[..., :3] * al + bg * (1.0 - al)
    Image.fromarray(np.clip(rgb + 0.5, 0, 255).astype(np.uint8), "RGB").save(OUT / f"{slug}.png")
    print("card", slug)

if __name__ == "__main__":
    wanted = sys.argv[1].split(",") if len(sys.argv) > 1 else list(TOP)
    for s in wanted:
        if (OUT / f"{s}.png").exists():
            card(s)
