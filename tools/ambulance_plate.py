#!/usr/bin/env python3
"""The ambulance's pictures (JobStageRig.cs): its side wall and the view to the front as they are, and a tile of its floor, as
Assets/Resources/plate-rig-{side,front,floor}.bytes (JPEG).
  python3 tools/ambulance_plate.py side.jpg front.jpg Assets/Resources"""
import sys, os, numpy as np, cv2
def save(im, name, q=90):
    cv2.imwrite(name + ".jpg", np.clip(im, 0, 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, q]); os.replace(name + ".jpg", name + ".bytes")
if __name__ == "__main__":
    side, front = cv2.imread(sys.argv[1]), cv2.imread(sys.argv[2]); out = sys.argv[3]; assert side.shape == front.shape == (720, 1280, 3), "JobStageRig.cs has the lens of 1280 x 720 pictures"
    save(side, out + "/plate-rig-side"); save(front, out + "/plate-rig-front")
    # the floor is one speckled sheet: its grain without the light on it, and the light's middle put back
    f = cv2.resize(side[600:716, 200:1080], (880, 232), interpolation=cv2.INTER_CUBIC)[:, :464].astype(np.float32); m = f.mean((0, 1)); f = f - cv2.GaussianBlur(f, (0, 0), 16) + m
    f = np.vstack([f, f[::-1]]); save(cv2.resize(f, (512, 512), interpolation=cv2.INTER_AREA), out + "/plate-rig-floor")
