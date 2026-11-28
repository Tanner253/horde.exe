"""Draws the recruiting icons: each weapon model rendered from the side in shades of white on transparency.

    python -I weapon_icons.py <outDir>
"""
import os
import struct
import sys

sys.path.append(r"C:\Users\perci\AppData\Local\Packages\PythonSoftwareFoundation.Python.3.12_qbz5n2kfra8p0\LocalCache\local-packages\Python312\site-packages")
import cv2
import numpy as np

SRC = r"C:\Users\perci\source\repos\Unity\LastCordon\ArtSource\env"
N, SS = 160, 4


def load(name):
    d = open(os.path.join(SRC, name + "_lod0.smesh"), "rb").read()
    v, i, s = struct.unpack_from("<iii", d, 4)
    o = 16 + s * 8
    p = np.frombuffer(d, np.float32, v * 3, o).reshape(-1, 3).astype(np.float64)
    return p, np.frombuffer(d, np.uint32, i, o + v * 48).reshape(-1, 3)


def icon(parts, tilt):
    img = np.zeros((N * SS, N * SS), np.float64)
    cov = np.zeros((N * SS, N * SS), np.uint8)
    P = np.concatenate([p for p, _ in parts])
    off = np.cumsum([0] + [len(p) for p, _ in parts[:-1]])
    T = np.concatenate([t + o for (_, t), o in zip(parts, off)])
    a = np.radians(tilt)
    x, y = P[:, 2] * np.cos(a) - P[:, 1] * np.sin(a), P[:, 2] * np.sin(a) + P[:, 1] * np.cos(a)
    k = N * SS * 0.94 / max(np.ptp(x), np.ptp(y))
    px = (x - (x.min() + x.max()) / 2) * k + N * SS / 2
    py = N * SS / 2 - (y - (y.min() + y.max()) / 2) * k
    n = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    n /= np.maximum(1e-12, np.linalg.norm(n, axis=1, keepdims=True))
    lit = 0.5 + 0.5 * np.abs(n[:, 0]) * 0.35 + 0.42 * np.abs(n[:, 1]) * (n[:, 1] > 0) + 0.06
    pts = np.stack([px, py], 1)
    for t in np.argsort(P[T].mean(1)[:, 0]):
        q = pts[T[t]].astype(np.int32)
        cv2.fillConvexPoly(img, q, float(min(1.0, lit[t])))
        cv2.fillConvexPoly(cov, q, 255)
    a = cv2.resize(cov, (N, N), interpolation=cv2.INTER_AREA)
    g = cv2.resize(img, (N, N), interpolation=cv2.INTER_AREA) / np.maximum(a / 255.0, 1e-3)
    g = np.clip(g * 255, 0, 255).astype(np.uint8)
    return np.dstack([g, g, g, a])


out = sys.argv[1]
drum, tri = load("w_akdrum")
drum = drum + np.array([0, -0.17, 0.06])
for i, parts in enumerate([[load("ar15")], [load("w_mp7")], [load("w_m3")], [load("w_ak"), (drum, tri)], [load("w_barrett")], [load("w_frag")]]):
    cv2.imwrite(os.path.join(out, "weapon_%d.png" % i), icon(parts, 22 if i < 5 else 0))
print("icons written")
