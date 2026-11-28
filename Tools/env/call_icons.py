"""Draws the medic, helicopter, gunship and AC-130 icons (weapon_6..9) next to the weapon renders.

    python -I call_icons.py <outDir>
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
out = sys.argv[1]
sys.argv[1] = os.environ["TEMP"]          # weapon_icons writes its own icons on import; keep those out of the project
from weapon_icons import icon, load
import cv2
import numpy as np

N, K = 160, 8
D = N * K


def save(i, img):
    a = cv2.resize(img, (N, N), interpolation=cv2.INTER_AREA)
    cv2.imwrite(os.path.join(out, "weapon_%d.png" % i), np.dstack([np.full_like(a, 235)] * 3 + [a]))


def poly(img, pts, mirror=False):
    p = np.array(pts, np.float64)
    cv2.fillPoly(img, [(p * D).astype(np.int32)], 255, cv2.LINE_AA)
    if mirror:
        p = p.copy(); p[:, 0] = 1 - p[:, 0]
        cv2.fillPoly(img, [(p * D).astype(np.int32)], 255, cv2.LINE_AA)


def bar(x, y, z, w, h, l):
    s = np.array([[a, b, c] for a in (-.5, .5) for b in (-.5, .5) for c in (-.5, .5)]) * [w, h, l] + [x, y, z]
    return s, np.array([[0, 1, 3], [0, 3, 2], [4, 7, 5], [4, 6, 7], [0, 5, 1], [0, 4, 5], [2, 3, 7], [2, 7, 6], [0, 2, 6], [0, 6, 4], [1, 5, 7], [1, 7, 3]])


# medic: a cross
m = np.zeros((D, D), np.uint8)
poly(m, [(.38, .14), (.62, .14), (.62, .38), (.86, .38), (.86, .62), (.62, .62), (.62, .86), (.38, .86), (.38, .62), (.14, .62), (.14, .38), (.38, .38)])
save(6, m)
# helicopters: the models from the side, with their rotors drawn as bars
def bright(im):
    im[..., :3] = np.clip(im[..., :3].astype(np.float64) * 1.5 + 40, 0, 235).astype(np.uint8)
    return im


cv2.imwrite(os.path.join(out, "weapon_7.png"), bright(icon([load("bird_body"), bar(0, 2.75, .32, .5, .24, 5.6)], 8)))
cv2.imwrite(os.path.join(out, "weapon_8.png"), bright(icon([load("heli_body"), bar(0, 6.7, 0, 1, .5, 13)], 8)))
# AC-130: four engines from above
m = np.zeros((D, D), np.uint8)
poly(m, [(.5, .03), (.545, .07), (.565, .16), (.565, .62), (.53, .90), (.47, .90), (.435, .62), (.435, .16), (.455, .07)])
poly(m, [(.5, .33), (.98, .37), (.98, .43), (.5, .50)], True)
poly(m, [(.5, .80), (.70, .84), (.70, .89), (.5, .90)], True)
for x in (.63, .78):
    poly(m, [(x, .27), (x + .045, .27), (x + .045, .45), (x, .45)], True)
    poly(m, [(x - .035, .265), (x + .08, .265), (x + .08, .28), (x - .035, .28)], True)
save(9, m)
print("icons written")
