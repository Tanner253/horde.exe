"""Filmstrips of looping gaits, for tuning gait.py layers without Unity.

    python -I strip.py <config.json> <body> <clip,clip,...> <out.png> [--cells 16] [--step 1]

Per clip: a row seen from the side and a row from the front-left, consecutive frames at the bake fps (every
`step` frames), with ground marks sliding back at the clip's pace: a planted foot keeps still against them.
Also prints pace, how far a planted foot slides, the jump at the loop seam, and how close the hands come to the body.
"""
import json
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bake
import glb
import pv
import rig
import cv2
import numpy as np


def arg(name, default):
    return type(default)(sys.argv[sys.argv.index(name) + 1]) if name in sys.argv else default


def main():
    cfg = json.load(open(sys.argv[1], encoding="utf-8"))
    body = next(b for b in cfg["bodies"] if b["name"] == sys.argv[2])
    names = sys.argv[3].split(",")
    out = sys.argv[4]
    cells, step, cell = arg("--cells", 16), arg("--step", 1.0), arg("--cell", 170)
    fps = float(cfg.get("fps", 30))
    cfg["clips"] = [c for n in names for c in cfg["clips"] if c["name"] == n]
    clips = bake.load_clips(cfg, fps)
    g0 = glb.Glb(body["glb"])
    sk = rig.Skeleton(g0)
    _, (pos, uv, bones, wts, idx) = bake.export_mesh(g0, sk, os.path.join(tempfile.gettempdir(), "strip.mesh"))
    img_bytes = g0.base_color_image(0)
    texture = cv2.resize(cv2.imdecode(np.frombuffer(img_bytes[0], np.uint8), cv2.IMREAD_COLOR), (512, 512), interpolation=cv2.INTER_AREA)
    stride = (pos.max(0)[1]) / 1.78
    lab = 150
    sheet = np.full((len(clips) * cell * 2, lab + cells * cell, 3), 46, np.uint8)
    hands = [rig.JOINTS.index(n) for n in ("LeftHand", "RightHand", "LeftForeArm", "RightForeArm")]
    for r, e in enumerate(clips):
        rt = rig.Retarget(e["skel"], sk)
        s = e["s"]
        pace = e["pace"] * stride
        cfps = fps * e.get("rowRate", 1.0)
        # seam: biggest bone turn from the last frame back to the first, against the median frame-to-frame turn
        q = s["q"]
        steps = [float(np.abs(np.abs((q[f] * q[f + 1]).sum(1)) - 1).max()) for f in range(e["frames"] - 1)]
        seam = float(np.abs(np.abs((q[e["frames"] - 1] * q[0]).sum(1)) - 1).max())
        worst = int(np.argmax(steps))
        jw = int(np.argmax(np.abs(np.abs((q[worst] * q[worst + 1]).sum(1)) - 1)))
        near = 9.0
        for f in range(e["frames"]):
            wr, wp = rt.frame(q[f], s["hips"][f])
            for h in hands:
                for a, b, rad in (("Hips", "neck", 0.15), ("Spine", "Head", 0.12)):
                    near = min(near, float(np.linalg.norm(bake_cap(wp, h, a, b))) - rad)
        print("%-16s frames %3d pace %.2f (body %.2f m/s) seam %.4f (max step %.4f) hands-body %.2f m  worst step f%d %s  %s" % (
            e["name"], e["frames"], e["pace"], pace, seam, float(np.max(steps)), near, worst, rig.JOINTS[jw], e["note"]))
        y0 = r * cell * 2
        cv2.putText(sheet, e["name"], (6, y0 + 22), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (240, 240, 240), 1, cv2.LINE_AA)
        cv2.putText(sheet, "%df %.1fm/s" % (e["frames"], pace), (6, y0 + 44), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (160, 220, 160), 1, cv2.LINE_AA)
        for k in range(cells):
            t = k * step
            f = int(round(t)) % e["frames"]
            wr, wp = rt.frame(q[f], s["hips"][f])
            v = pv.skin(pos.astype(np.float64), bones, wts.astype(np.float64), bake.to_unity(sk.skin_matrices(wr, wp)))
            for row, yaw in ((0, 90), (1, 35)):
                x0, yy = lab + k * cell, y0 + row * cell
                gy = int(yy + cell * 0.93)
                cv2.line(sheet, (x0 + 4, gy), (x0 + cell - 4, gy), (90, 90, 90), 1)
                if row == 0:
                    for m in range(-12, 13):
                        z = m * 0.4 - (pace * t / cfps) % 0.4
                        px = int(x0 + cell * 0.5 - z * cell / 2.4)
                        if x0 + 2 < px < x0 + cell - 2:
                            cv2.line(sheet, (px, gy), (px, gy + 6), (150, 150, 150), 1)
                pv.draw(sheet, x0, yy, cell, v, uv, idx, texture, yaw)
            cv2.putText(sheet, str(f), (lab + k * cell + 4, y0 + 14), cv2.FONT_HERSHEY_SIMPLEX, 0.38, (200, 200, 120), 1, cv2.LINE_AA)
    cv2.imwrite(out, sheet)
    print("wrote", out)


def bake_cap(wp, h, a, b):
    """Offset from joint h to the nearest point of the segment between joints a and b."""
    pa, pb = wp[rig.JOINTS.index(a)], wp[rig.JOINTS.index(b)]
    ab = pb - pa
    t = np.clip(np.dot(wp[h] - pa, ab) / max(1e-9, np.dot(ab, ab)), 0, 1)
    return wp[h] - (pa + ab * t)


if __name__ == "__main__":
    main()
