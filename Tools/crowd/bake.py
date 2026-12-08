"""Bakes rigged bodies + animation clips into GPU-skinning data for Unity.

    python -I bake.py <config.json> [--preview]

For every body: meshes per LOD (.mesh), base colour (.png), and a half-float texture of skinning matrices
(.anim) holding every clip retargeted to that body. One shared clip table (crowd.json).
Unity space is left-handed: X is negated, triangle winding flipped, V flipped.
"""
import json
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import gait
import glb
import rig
import numpy as np

NJ = rig.NJ
FLIP = np.array([-1.0, 1.0, 1.0, 1.0])


def feet_track(skel, q, hips):
    """Per frame: foot centre positions (n,2,3), foot heights (n,2) and hips position (n,3), in metres."""
    n = len(q)
    feet = [("LeftFoot", "LeftToeBase"), ("RightFoot", "RightToeBase")]
    pos = np.zeros((n, 2, 3))
    hgt = np.zeros((n, 2))
    hip = np.zeros((n, 3))
    for f in range(n):
        _, wp = skel.fk(glb.quat_to_mat(q[f]), hips[f])
        hip[f] = wp[0]
        for k, (a, b) in enumerate(feet):
            pa, pb = wp[rig.JOINTS.index(a)], wp[rig.JOINTS.index(b)]
            pos[f, k] = (pa + pb) * 0.5
            hgt[f, k] = min(pa[1], pb[1])
    return pos, hgt, hip


def smooth_loop(curve, k):
    if k <= 1:
        return curve
    pad = np.concatenate([curve[-k:], curve, curve[:k]])
    return np.convolve(pad, np.ones(k) / k, mode="same")[k:-k]


def close_cycle(skel, s):
    """A sampled clip as one seamless in-place cycle: (q, hips, cycle frames, travel m/s, note).
    q and hips keep all sampled rows; the cycle is the first `cycle` of them."""
    q, hips = s["q"].copy(), s["hips"].copy()
    n = len(q)
    fps = s["fps"]
    unit = float(np.linalg.norm(skel.arm_world[:3, 0]))  # armature units -> metres
    gap = float(np.abs(np.abs((q[0] * q[-1]).sum(1)) - 1).max())
    step = float(np.median([np.abs(np.abs((q[f] * q[f + 1]).sum(1)) - 1).max() for f in range(n - 1)]))
    dup = gap < max(0.0015, step * 0.5)
    per_frame = (hips[-1] - hips[0]) / (n - 1)
    per_frame[1] = 0.0
    cycle = n - 1 if dup else n
    for f in range(n):
        hips[f] -= per_frame * f
    travel = float(per_frame[2] * unit * fps)
    note = "dup-end" if dup else "open-end"
    if not dup:
        # close the loop: ease the tail into the first frame so the wrap is smooth
        k = max(2, min(5, n // 6))
        for i in range(k):
            w = (i + 1) / (k + 1)
            f = n - k + i
            for j in range(rig.NJ):
                a, b = q[f, j], q[0, j]
                if np.dot(a, b) < 0:
                    b = -b
                m = a + (b - a) * (w * w)
                q[f, j] = m / np.linalg.norm(m)
            hips[f] = hips[f] + (hips[0] - hips[f]) * (w * w)
    return q, hips, cycle, travel, note


def prepare_loop(skel, s, kind):
    """Turns a sampled clip into a seamless in-place cycle.
    Returns (q rows, hips rows, cycle length in frames, pace m/s, note). Rows = cycle + 1 (last row repeats the first).
    The body keeps its natural surge inside the cycle, so an instance moving at the constant pace has planted feet."""
    q, hips, cycle, travel, note = close_cycle(skel, s)
    fps = s["fps"]
    unit = float(np.linalg.norm(skel.arm_world[:3, 0]))
    pos, hgt, hip = feet_track(skel, q[:cycle], hips[:cycle])
    rel = pos[:, :, 2] - hip[:, None, 2]
    nxt = np.roll(rel, -1, axis=0)
    back = -(nxt - rel) * fps                       # backward speed of each foot relative to the body
    low = 0.5 * (hgt + np.roll(hgt, -1, axis=0)) < hgt.min() + 0.06
    if abs(travel) > 0.3:
        pace = abs(travel)
        note += " root-motion"
    elif kind == "run":
        vals = back[low & (back > 0)]
        pace = float(min(7.0, np.percentile(vals, 90))) if len(vals) else 4.0
        note += " est-run"
    else:
        v = smooth_loop(np.maximum(back.max(1), 0.0), 3)
        pace = float(v.mean())
        note += " est-walk"
        if pace > 0.05:
            # put the surge back: integrate (v - pace) so the stance foot stays planted
            r = np.cumsum(v - pace) / fps
            r -= r.mean()
            hips[:cycle, 2] += r / unit
            note += " surge %.2fm" % float(r.max() - r.min())
    rows_q = np.concatenate([q[:cycle], q[:1]])
    rows_h = np.concatenate([hips[:cycle], hips[:1]])
    return rows_q, rows_h, cycle, pace, note


def export_mesh(g, skel, path):
    prims = g.prims()
    pos, nrm, uv, bones, wts, idx = [], [], [], [], [], []
    base = 0
    for p in prims:
        v = p["POSITION"].astype(np.float32)
        nn = p["NORMAL"].astype(np.float32) if "NORMAL" in p else np.zeros_like(v)
        t = p["TEXCOORD_0"].astype(np.float32) if "TEXCOORD_0" in p else np.zeros((len(v), 2), np.float32)
        j = p["JOINTS_0"].astype(np.int64)
        w = p["WEIGHTS_0"].astype(np.float64)
        w = np.where(w < 1e-4, 0.0, w)
        cj = skel.remap[j]
        order = np.argsort(-w, axis=1)
        w = np.take_along_axis(w, order, 1)
        cj = np.take_along_axis(cj, order, 1)
        w = w / np.maximum(1e-9, w.sum(1, keepdims=True))
        cj = np.where(w > 0, cj, cj[:, :1])
        pos.append(v * np.array([-1, 1, 1], np.float32))
        nrm.append(nn * np.array([-1, 1, 1], np.float32))
        uv.append(np.stack([t[:, 0], 1.0 - t[:, 1]], 1))
        bones.append(cj.astype(np.float32))
        wts.append(w.astype(np.float32))
        tri = p["indices"].reshape(-1, 3)[:, [0, 2, 1]] + base
        idx.append(tri.reshape(-1))
        base += len(v)
    pos, nrm, uv = np.concatenate(pos), np.concatenate(nrm), np.concatenate(uv)
    bones, wts, idx = np.concatenate(bones), np.concatenate(wts), np.concatenate(idx).astype(np.uint32)
    with open(path, "wb") as f:
        f.write(b"CMSH")
        f.write(struct.pack("<ii", len(pos), len(idx)))
        for a in (pos, nrm, uv, bones, wts):
            f.write(np.ascontiguousarray(a, dtype=np.float32).tobytes())
        f.write(idx.tobytes())
    return {"verts": int(len(pos)), "tris": int(len(idx) // 3), "min": pos.min(0).round(3).tolist(), "max": pos.max(0).round(3).tolist()}, (pos, uv, bones, wts, idx)


def to_unity(sm):
    """(..., 4, 4) glTF skin matrices -> (..., 3, 4) Unity-space rows."""
    m = sm * FLIP[:, None] * FLIP[None, :]
    return m[..., :3, :]


def load_clips(cfg, fps):
    """Every clip in the config, sampled on the skeleton it was authored for and made into a cycle if it loops."""
    cache = {}
    clips = []
    for c in cfg["clips"]:
        if c["file"] not in cache:
            g = glb.Glb(c["file"])
            cache[c["file"]] = (g, rig.Skeleton(g))
        g, sk = cache[c["file"]]
        anim = next((a for a in g.anims if a["name"] == c["anim"]), None)
        if anim is None:
            raise SystemExit("clip %s not in %s (has %s)" % (c["anim"], c["file"], [a["name"] for a in g.anims]))
        s = rig.sample_clip(g, anim, fps, sk)
        t0, t1 = c.get("from", 0.0), c.get("to", None)
        if t0 or t1:
            a = int(round(t0 * fps))
            b = int(round(t1 * fps)) + 1 if t1 else s["n"]
            s["q"], s["hips"] = s["q"][a:b], s["hips"][a:b]
            s["n"] = len(s["q"])
        up = c.get("upper")
        if up:
            # everything above the hips comes from a second clip, re-timed to this one
            if up["file"] not in cache:
                g2 = glb.Glb(up["file"])
                cache[up["file"]] = (g2, rig.Skeleton(g2))
            g2, sk2 = cache[up["file"]]
            s2 = rig.sample_clip(g2, next(x for x in g2.anims if x["name"] == up["anim"]), fps, sk2)
            lo, hi = int(up.get("from", 0) * fps), int(up["to"] * fps) if "to" in up else s2["n"] - 1
            upper = [j for j in range(NJ) if j not in (0,) and not any(k in rig.JOINTS[j] for k in ("UpLeg", "Leg", "Foot", "Toe"))]
            for f in range(s["n"]):
                k = min(hi, lo + int(round((hi - lo) * 0.5 * (1 - np.cos(2 * np.pi * f / max(1, s["n"] - 1)))))) if up.get("pingpong") else lo + int(round((hi - lo) * f / max(1, s["n"] - 1)))
                for j in upper:
                    s["q"][f, j] = s2["q"][k, j]
        loop = bool(c.get("loop", False))
        entry = {"name": c["name"], "kind": c.get("kind", ""), "loop": loop, "skel": sk, "s": s, "note": "", "rowRate": 1.0}
        if loop and c.get("gait"):
            # a human gait made unnatural: procedural layers on one seamless cycle, feet re-planted (gait.py)
            q, h, cyc, _, note = close_cycle(sk, s)
            s["q"], s["hips"], entry["frames"], entry["pace"], entry["note"] = gait.build(sk, q[:cyc], h[:cyc], fps, c["gait"], feet_track)
            entry["rowRate"] = float(c["gait"].get("rows", 1.0))   # rows per 1/fps second
        elif loop and c.get("kind") in ("walk", "run"):
            s["q"], s["hips"], entry["frames"], entry["pace"], entry["note"] = prepare_loop(sk, s, c.get("kind"))
        elif loop:
            # in-place cycle (attack, idle): the sampled clip ends on its first frame
            entry["frames"] = s["n"] - 1
            entry["pace"] = 0.0
        else:
            entry["frames"] = s["n"] - 1
            entry["pace"] = 0.0
        s["n"] = len(s["q"])
        entry["rows"] = s["n"]
        _, wp_end = sk.fk(glb.quat_to_mat(s["q"][-1]), s["hips"][-1])
        _, wp_start = sk.fk(glb.quat_to_mat(s["q"][0]), s["hips"][0])
        d = wp_end[0] - wp_start[0]
        entry["end"] = [round(-float(d[0]), 3), round(float(d[1]), 3), round(float(d[2]), 3)]
        clips.append(entry)
    return clips


def main():
    cfg = json.load(open(sys.argv[1], encoding="utf-8"))
    preview = "--preview" in sys.argv
    # --out DIR writes somewhere else than the config says (another checkout); --only a,b bakes just those bodies
    out = sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv else cfg["out"]
    if "--only" in sys.argv:
        keep = sys.argv[sys.argv.index("--only") + 1].split(",")
        cfg["bodies"] = [b for b in cfg["bodies"] if b["name"] in keep]
    os.makedirs(out, exist_ok=True)
    fps = float(cfg.get("fps", 30))

    # 1. clips, sampled on the skeleton they were authored for
    clips = load_clips(cfg, fps)
    start = 0
    for e in clips:
        e["start"] = start
        start += e["rows"]
    height = start
    width = NJ * 3
    print("clips: %d, rows %d, texture %dx%d" % (len(clips), height, width, height))
    for e in clips:
        print("  %-18s %-6s start %4d frames %3d %s pace %.3f end %s %s" % (e["name"], e["kind"], e["start"], e["frames"], "loop" if e["loop"] else "once", e["pace"], e["end"], e["note"] + (" rows x%.2f" % e["rowRate"] if e["rowRate"] != 1 else "")))

    # 2. bodies
    bodies = []
    for b in cfg["bodies"]:
        g0 = glb.Glb(b["glb"])
        sk = rig.Skeleton(g0)
        rest = sk.skin_matrices(*sk.fk(sk.rest_local, sk.rest_t[0]))
        dev = float(np.abs(rest - np.eye(4)).max())
        if dev > 1e-3:
            print("  WARNING %s rest pose skin deviation %.5f" % (b["name"], dev))
        info = {"name": b["name"], "lods": [], "kind": b.get("kind", "zombie")}
        meshdata = None
        for k, path in enumerate([b["glb"]] + list(b.get("lods", []))):
            gk = g0 if k == 0 else glb.Glb(path)
            skk = sk if k == 0 else rig.Skeleton(gk)
            st, md = export_mesh(gk, skk, os.path.join(out, "%s_lod%d.mesh" % (b["name"], k)))
            info["lods"].append(st)
            if k == 0:
                meshdata = md
        info["height"] = info["lods"][0]["max"][1]
        mats = g0.js.get("materials", [])
        img = g0.base_color_image(0) if mats else None
        if img:
            ext = ".png" if "png" in img[1] else ".jpg"
            with open(os.path.join(out, b["name"] + ext), "wb") as f:
                f.write(img[0])
            info["texture"] = b["name"] + ext
        tex = np.zeros((height, NJ, 3, 4), dtype=np.float32)
        rt_cache = {}
        hands = np.zeros((height, 3, 3), dtype=np.float32)
        for e in clips:
            src = e["skel"]
            if id(src) not in rt_cache:
                rt_cache[id(src)] = rig.Retarget(src, sk)
            rt = rt_cache[id(src)]
            s = e["s"]
            for f in range(e["rows"]):
                wr, wp = rt.frame(s["q"][f], s["hips"][f])
                tex[e["start"] + f] = to_unity(sk.skin_matrices(wr, wp))
                if b.get("hands"):
                    for jn, axis in (("RightHand", 0.09), ("LeftHand", 0.07), ("RightForeArm", 0.0)):
                        j = rig.JOINTS.index(jn)
                        ppt = wp[j] + wr[j] @ np.array([0, axis, 0])
                        hands[e["start"] + f, ("RightHand", "LeftHand", "RightForeArm").index(jn)] = [-ppt[0], ppt[1], ppt[2]]
        with open(os.path.join(out, b["name"] + ".anim"), "wb") as f:
            f.write(b"CANM")
            f.write(struct.pack("<ii", width, height))
            f.write(tex.reshape(height, width, 4).astype(np.float16).tobytes())
        if b.get("hands"):
            hands.tofile(os.path.join(out, b["name"] + ".hands"))
        info["maxTranslation"] = round(float(np.abs(tex[..., 3]).max()), 3)
        bodies.append(info)
        print("body %-10s lods %s height %.3f max|t| %.2f" % (b["name"], ["%dv/%dt" % (l["verts"], l["tris"]) for l in info["lods"]], info["height"], info["maxTranslation"]))
        if preview:
            import pv
            pv.sheet(b["name"], meshdata, tex, clips, g0, os.path.join(out, "preview_%s.jpg" % b["name"]))

    table = {"joints": NJ, "texWidth": width, "texHeight": height, "fps": fps,
             "clips": [{k: e[k] for k in ("name", "kind", "start", "frames", "loop", "pace", "end", "rowRate")} for e in clips],
             "bodies": bodies}
    with open(os.path.join(out, "crowd.json"), "w", encoding="utf-8") as f:
        json.dump(table, f, indent=1)
    print("wrote", os.path.join(out, "crowd.json"))


if __name__ == "__main__":
    main()
