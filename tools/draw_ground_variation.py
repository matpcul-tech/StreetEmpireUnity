# Own-work tone variation for the hard ground (asphalt, sidewalk): a URP detail albedo, multiplied x2 over the
# surface, 0.5 grey is no change. Large soft patches a little darker and lighter, with a few long streaks, so a
# street is not one tile repeated to the horizon. Seamless (periodic noise). Colourless on purpose.
#   python3 draw_ground_variation.py <out.png>
import sys, numpy as np
from PIL import Image
N = 512; rng = np.random.default_rng(23)
def periodic(scale, sx=1.0):
    f = (np.fft.fftfreq(N)[:, None] * sx) ** 2 + np.fft.fftfreq(N)[None, :] ** 2
    spec = (rng.normal(size=(N, N)) + 1j * rng.normal(size=(N, N))) * np.exp(-f * (N / scale) ** 2)
    n = np.real(np.fft.ifft2(spec)); return (n - n.mean()) / (n.std() + 1e-9)
a, b, c, s = periodic(2.5), periodic(6.0), periodic(16.0), periodic(10.0, 6.0)
v = 0.5 + 0.055 * a + 0.04 * b + 0.02 * c + 0.03 * np.clip(s, -1.5, 1.5)
v = np.clip(v, 0.34, 0.66)
Image.fromarray((np.dstack([v, v, v]) * 255).astype(np.uint8)).save(sys.argv[1]); print('ok', v.min(), v.max())
