"""Software preview of baked crowd data: skins a body with the baked matrices exactly as the shader will
(Unity space) and draws textured-colour triangles, so a bad retarget or conversion shows up before Unity."""
import sys

sys.path.append(r"C:\Users\perci\AppData\Local\Packages\PythonSoftwareFoundation.Python.3.12_qbz5n2kfra8p0\LocalCache\local-packages\Python312\site-packages")
import cv2
import numpy as np


def skin(pos, bones, wts, rows):
    """pos (V,3), bones (V,4), wts (V,4), rows (NJ,3,4) -> (V,3)"""
    out = np.zeros_like(pos, dtype=np.float64)
    p4 = np.concatenate([pos, np.ones((len(pos), 1))], 1)
    for k in range(4):
        m = rows[bones[:, k].astype(int)]
        out += wts[:, k:k + 1] * np.einsum("vij,vj->vi", m, p4)
    return out


def draw(img, x0, y0, size, verts, uv, idx, tex, yaw_deg, shade=True):
    a = np.radians(yaw_deg)
    c, s = np.cos(a), np.sin(a)
    # Unity space: +Z forward, +X right, +Y up. View from the front (camera on +Z looking back at the character).
    xr = verts[:, 0] * c + verts[:, 2] * s
    zr = -verts[:, 0] * s + verts[:, 2] * c
    px = x0 + size * 0.5 - xr * size / 2.4
    py = y0 + size * 0.93 - verts[:, 1] * size / 2.4
    tri = idx.reshape(-1, 3)
    depth = zr[tri].mean(1)
    order = np.argsort(depth)
    th, tw = tex.shape[:2]
    uvc = uv[tri].mean(1)
    cols = tex[np.clip(((1.0 - uvc[:, 1]) * th).astype(int), 0, th - 1), np.clip((uvc[:, 0] * tw).astype(int), 0, tw - 1)].astype(np.float64)
    if shade:
        v0, v1, v2 = verts[tri[:, 0]], verts[tri[:, 1]], verts[tri[:, 2]]
        n = np.cross(v1 - v0, v2 - v0)
        n /= np.maximum(1e-9, np.linalg.norm(n, axis=1, keepdims=True))
        light = np.array([0.4, 0.6, 0.7])
        light = np.array([light[0] * c - light[2] * s * 0 + 0, light[1], light[2]])
        lam = np.abs(n @ (light / np.linalg.norm(light))) * 0.55 + 0.45
        cols *= lam[:, None]
    pts = np.stack([px, py], 1)
    for t in order:
        cv2.fillConvexPoly(img, pts[tri[t]].astype(np.int32), cols[t].tolist(), lineType=cv2.LINE_AA)


def sheet(name, meshdata, tex, clips, g, path, cell=300):
    pos, uv, bones, wts, idx = meshdata
    img_bytes = g.base_color_image(0)
    texture = cv2.imdecode(np.frombuffer(img_bytes[0], np.uint8), cv2.IMREAD_COLOR) if img_bytes else np.full((8, 8, 3), 160, np.uint8)
    texture = cv2.resize(texture, (512, 512), interpolation=cv2.INTER_AREA)
    picks = [c for c in clips]
    cols = 6
    rows = len(picks)
    img = np.full((rows * cell, cols * cell + 150, 3), 46, np.uint8)
    for r, c in enumerate(picks):
        cv2.putText(img, c["name"], (6, r * cell + 24), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (240, 240, 240), 1, cv2.LINE_AA)
        cv2.putText(img, "%s %df pace %.2f" % (c["kind"], c["frames"], c["pace"]), (6, r * cell + 46), cv2.FONT_HERSHEY_SIMPLEX, 0.4, (160, 220, 160), 1, cv2.LINE_AA)
        for k in range(cols):
            f = int(round(k / (cols if c["loop"] else cols - 1) * c["frames"]))
            f = min(f, c["rows"] - 1)
            v = skin(pos.astype(np.float64), bones, wts.astype(np.float64), tex[c["start"] + f].astype(np.float64))
            yaw = 35 if k % 2 == 0 else -50
            cv2.line(img, (150 + k * cell + 20, int(r * cell + cell * 0.93)), (150 + (k + 1) * cell - 20, int(r * cell + cell * 0.93)), (90, 90, 90), 1)
            draw(img, 150 + k * cell, r * cell, cell, v, uv, idx, texture, yaw)
    cv2.imwrite(path, img, [cv2.IMWRITE_JPEG_QUALITY, 88])
    print("  preview", path)
