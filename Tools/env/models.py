"""Converts unpacked static GLB models into Unity-ready meshes, textures and a model table.

    python -I models.py <config.json>

config: { "glbDir": "...", "out": ".../ArtSource/env", "models": [ { "name", "lods": N, "ground": true,
          "scale": 1.0, "yaw": 0, "parts": { "<mesh name>": { override material fields } } , "only": ["mesh names"] } ] }

Output per model: <name>_lod<k>.smesh, textures (<name>_<n>_d.jpg/.png, _n.jpg, _m.png) and one models.json.
Unity space is left-handed: X is negated, winding flipped, V flipped. Node transforms are baked in.
"""
import json
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "crowd"))
import glb
import numpy as np

sys.path.append(r"C:\Users\perci\AppData\Local\Packages\PythonSoftwareFoundation.Python.3.12_qbz5n2kfra8p0\LocalCache\local-packages\Python312\site-packages")
import cv2


def decode(g, image_index, flags=cv2.IMREAD_UNCHANGED):
    data, _mime = g.image_bytes(image_index)
    return cv2.imdecode(np.frombuffer(data, np.uint8), flags)


def tex_index(g, info):
    if not info:
        return None
    return g.js["textures"][info["index"]].get("source")


def uv_transform(info):
    if not info:
        return None
    t = (info.get("extensions") or {}).get("KHR_texture_transform")
    if not t:
        return None
    return t.get("offset", [0, 0]), t.get("scale", [1, 1]), t.get("rotation", 0.0)


def export_materials(g, name, out, used, overrides):
    """Returns (list of material dicts for models.json, map glTF material index -> output index)."""
    mats, remap = [], {}
    written = {}

    def save(img_key, build):
        if img_key not in written:
            written[img_key] = build()
        return written[img_key]

    for mi in used:
        m = g.js["materials"][mi] if mi is not None and mi < len(g.js.get("materials", [])) else {}
        pbr = m.get("pbrMetallicRoughness", {})
        entry = {"name": m.get("name", "mat"), "albedo": "", "normal": "", "mask": "",
                 "color": [float(c) for c in pbr.get("baseColorFactor", [1, 1, 1, 1])[:3]],
                 "metallic": float(pbr.get("metallicFactor", 1.0)), "roughness": float(pbr.get("roughnessFactor", 1.0)),
                 "cutout": m.get("alphaMode", "OPAQUE") == "MASK", "twoSided": bool(m.get("doubleSided", False))}
        glass = "glass" in entry["name"].lower() or "KHR_materials_transmission" in (m.get("extensions") or {})
        bi = tex_index(g, pbr.get("baseColorTexture"))
        ni = tex_index(g, m.get("normalTexture"))
        ri = tex_index(g, pbr.get("metallicRoughnessTexture"))
        oi = tex_index(g, m.get("occlusionTexture"))
        if bi is not None and not glass:
            def build_albedo():
                im = decode(g, bi)
                alpha = im.ndim == 3 and im.shape[2] == 4 and entry["cutout"]
                fn = "%s_%d_d.%s" % (name, bi, "png" if alpha else "jpg")
                if alpha:
                    cv2.imwrite(os.path.join(out, fn), im)
                else:
                    cv2.imwrite(os.path.join(out, fn), im[:, :, :3] if im.ndim == 3 else im, [cv2.IMWRITE_JPEG_QUALITY, 92])
                return fn
            entry["albedo"] = save(("d", bi, entry["cutout"]), build_albedo)
        if ni is not None and not glass:
            def build_normal():
                im = decode(g, ni, cv2.IMREAD_COLOR)
                fn = "%s_%d_n.jpg" % (name, ni)
                cv2.imwrite(os.path.join(out, fn), im, [cv2.IMWRITE_JPEG_QUALITY, 95])
                return fn
            entry["normal"] = save(("n", ni), build_normal)
        if ri is not None and not glass:
            def build_mask():
                mr = decode(g, ri, cv2.IMREAD_COLOR)                      # BGR: B metal, G roughness, R (often occlusion)
                rough = mr[:, :, 1].astype(np.float32) * entry["roughness"]
                metal = mr[:, :, 0].astype(np.float32) * entry["metallic"]
                if oi is not None:
                    oc = decode(g, oi, cv2.IMREAD_COLOR)[:, :, 2]
                    if oc.shape != rough.shape:
                        oc = cv2.resize(oc, (rough.shape[1], rough.shape[0]))
                else:
                    oc = np.full(rough.shape, 255, np.uint8)
                mask = np.dstack([np.zeros_like(oc), oc, np.clip(metal, 0, 255).astype(np.uint8), np.clip(255 - rough, 0, 255).astype(np.uint8)])
                fn = "%s_%d_m.png" % (name, ri)
                cv2.imwrite(os.path.join(out, fn), mask)
                return fn
            entry["mask"] = save(("m", ri, oi), build_mask)
        if glass:
            # see-through panes become dark, glossy and opaque: right for a top-down view and cheap to draw
            entry.update({"albedo": "", "normal": "", "mask": "", "color": [0.045, 0.055, 0.065], "metallic": 0.0, "roughness": 0.08, "cutout": False})
        entry.update(overrides.get(entry["name"], {}))
        remap[mi] = len(mats)
        mats.append(entry)
    return mats, remap


def read_lod(g, model, mat_remap_out):
    """Bakes every mesh primitive into model space; returns per-material vertex/index lists."""
    world = glb.world_matrices(g)
    only = model.get("only")
    groups = {}
    for p in g.prims():
        if only and p["mesh_name"] not in only and g.nodes[p["node"]]["name"] not in only:
            continue
        m = world[p["node"]]
        pos = p["POSITION"].astype(np.float64)
        pos = pos @ m[:3, :3].T + m[:3, 3]
        nm = np.linalg.inv(m[:3, :3]).T
        nrm = p["NORMAL"].astype(np.float64) @ nm.T if "NORMAL" in p else np.zeros_like(pos)
        ln = np.linalg.norm(nrm, axis=1, keepdims=True)
        nrm = nrm / np.maximum(ln, 1e-9)
        uv = p["TEXCOORD_0"].astype(np.float64) if "TEXCOORD_0" in p else np.zeros((len(pos), 2))
        mi = p["material"]
        mat = g.js["materials"][mi] if mi is not None and mi < len(g.js.get("materials", [])) else {}
        tt = uv_transform(mat.get("pbrMetallicRoughness", {}).get("baseColorTexture"))
        if tt:
            (ox, oy), (sx, sy), rot = tt
            c, s = np.cos(rot), np.sin(rot)
            u = uv[:, 0] * sx
            v = uv[:, 1] * sy
            uv = np.stack([c * u + s * v + ox, -s * u + c * v + oy], 1)
        flip = np.linalg.det(m[:3, :3]) < 0
        tri = p["indices"].reshape(-1, 3)
        if not flip:
            tri = tri[:, [0, 2, 1]]          # X is negated below, so winding flips unless the node mirrored already
        key = "all" if model.get("merge") else p["mesh_name"] if model.get("byMesh") else mat.get("name", "mat%s" % mi)
        grp = groups.setdefault(key, {"pos": [], "nrm": [], "uv": [], "idx": [], "n": 0, "mat": mi, "mesh": p["mesh_name"]})
        grp["pos"].append(pos)
        grp["nrm"].append(nrm)
        grp["uv"].append(np.stack([uv[:, 0], 1.0 - uv[:, 1]], 1))
        grp["idx"].append(tri.reshape(-1) + grp["n"])
        grp["n"] += len(pos)
    return groups


def main():
    cfg = json.load(open(sys.argv[1], encoding="utf-8"))
    out = cfg["out"]
    os.makedirs(out, exist_ok=True)
    table = []
    for model in cfg["models"]:
        name = model["name"]
        nl = 0
        while os.path.exists(os.path.join(cfg["glbDir"], "%s_lod%d.glb" % (name, nl))):
            nl += 1
        if nl == 0:
            print(name, "MISSING")
            continue
        g0 = glb.Glb(os.path.join(cfg["glbDir"], name + "_lod0.glb"))
        groups0 = read_lod(g0, model, None)
        keys = list(groups0.keys())
        by_mesh = bool(model.get("byMesh"))
        if by_mesh:
            # materials come from the config, one per mesh name (models that ship without materials)
            mats = []
            for k in keys:
                e = {"name": k, "albedo": "", "normal": "", "mask": "", "color": [1, 1, 1], "metallic": 0.0, "roughness": 0.9, "cutout": False, "twoSided": False}
                e.update(model.get("parts", {}).get(k, {}))
                mats.append(e)
            index_of = {k: i for i, k in enumerate(keys)}
        else:
            used = [groups0[k]["mat"] for k in keys]
            mats, remap = export_materials(g0, name, out, used, model.get("parts", {}))
            index_of = {k: remap[groups0[k]["mat"]] for k in keys}

        scale = float(model.get("scale", 1.0))
        yaw = np.radians(float(model.get("yaw", 0.0)))
        cy, sy = np.cos(yaw), np.sin(yaw)
        rot = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
        offset = None
        lods = []
        size = None
        for k in range(nl):
            g = g0 if k == 0 else glb.Glb(os.path.join(cfg["glbDir"], "%s_lod%d.glb" % (name, k)))
            groups = groups0 if k == 0 else read_lod(g, model, None)
            order = list(groups.keys())
            vs, ns, us, subs, idxs, mat_ids = [], [], [], [], [], []
            base = 0
            start = 0
            for key in order:
                grp = groups[key]
                pos = (np.concatenate(grp["pos"]) - np.array(model.get("pivot", [0, 0, 0]))) * scale @ rot.T
                nrm = np.concatenate(grp["nrm"]) @ rot.T
                pos[:, 0] *= -1
                nrm[:, 0] *= -1
                vs.append(pos)
                ns.append(nrm)
                us.append(np.concatenate(grp["uv"]))
                idx = np.concatenate(grp["idx"]) + base
                idxs.append(idx)
                subs.append((start, len(idx)))
                start += len(idx)
                base += len(pos)
                mat_ids.append(index_of.get(key, 0))
            pos = np.concatenate(vs)
            if offset is None:
                mn, mx = pos.min(0), pos.max(0)
                offset = np.zeros(3)
                if model.get("ground", True):
                    offset = np.array([-(mn[0] + mx[0]) * 0.5, -mn[1], -(mn[2] + mx[2]) * 0.5])
                size = (mx - mn).round(3).tolist()
            pos = pos + offset
            nrm = np.concatenate(ns)
            uv = np.concatenate(us)
            idx = np.concatenate(idxs).astype(np.uint32)
            fn = "%s_lod%d.smesh" % (name, k)
            with open(os.path.join(out, fn), "wb") as f:
                f.write(b"SMSH")
                f.write(struct.pack("<iii", len(pos), len(idx), len(subs)))
                for s0, c0 in subs:
                    f.write(struct.pack("<ii", s0, c0))
                f.write(pos.astype(np.float32).tobytes())
                f.write(nrm.astype(np.float32).tobytes())
                f.write(np.zeros((len(pos), 4), np.float32).tobytes())
                f.write(uv.astype(np.float32).tobytes())
                f.write(idx.tobytes())
            lods.append({"mesh": fn, "materials": mat_ids, "tris": int(len(idx) // 3)})
        lods = lods[int(model.get("skip", 0)):]
        table.append({"name": name, "lods": [{"mesh": l["mesh"], "materials": l["materials"]} for l in lods], "materials": mats, "size": size})
        print("%-26s size %s lods %s mats %d %s" % (name, size, [l["tris"] for l in lods], len(mats), [m["albedo"] or "-" for m in mats][:4]))
    with open(os.path.join(out, "models.json"), "w", encoding="utf-8") as f:
        json.dump({"models": table}, f, indent=1)
    print("wrote", os.path.join(out, "models.json"), len(table), "models")


if __name__ == "__main__":
    main()
