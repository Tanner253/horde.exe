"""Minimal GLB reader (numpy). Meshes, skins, node hierarchy, animations.

    import glb
    g = glb.Glb(path)
    g.nodes[i] -> dict (name, children, translation, rotation(xyzw), scale, parent)
    g.skin(0)  -> joints (node indices), names, inverse bind matrices (N,4,4) column-vector convention
    g.anims    -> list of {name, duration, channels: {(node, path): (times, values, interpolation)}}
    g.prims()  -> list of dict(POSITION, NORMAL, TEXCOORD_0, JOINTS_0, WEIGHTS_0, indices, material)
"""
import json
import struct
import sys

sys.path.append(r"C:\Users\perci\AppData\Local\Packages\PythonSoftwareFoundation.Python.3.12_qbz5n2kfra8p0\LocalCache\local-packages\Python312\site-packages")
import numpy as np

CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16, "MAT3": 9, "MAT2": 4}


class Glb:
    def __init__(self, path):
        self.path = path
        with open(path, "rb") as f:
            data = f.read()
        magic, _ver, _length = struct.unpack_from("<4sII", data, 0)
        if magic != b"glTF":
            raise ValueError("not a GLB: " + path)
        off = 12
        self.js = None
        self.bin = b""
        while off < len(data):
            clen, ctype = struct.unpack_from("<II", data, off)
            chunk = data[off + 8: off + 8 + clen]
            if ctype == 0x4E4F534A:
                self.js = json.loads(chunk.decode("utf-8"))
            elif ctype == 0x004E4942:
                self.bin = chunk
            off += 8 + clen
        js = self.js
        self.nodes = []
        for i, n in enumerate(js.get("nodes", [])):
            self.nodes.append({
                "name": n.get("name", "node%d" % i),
                "children": n.get("children", []),
                "translation": np.array(n.get("translation", [0, 0, 0]), dtype=np.float64),
                "rotation": np.array(n.get("rotation", [0, 0, 0, 1]), dtype=np.float64),
                "scale": np.array(n.get("scale", [1, 1, 1]), dtype=np.float64),
                "matrix": n.get("matrix"),
                "mesh": n.get("mesh"),
                "skin": n.get("skin"),
                "parent": -1,
            })
        for i, n in enumerate(self.nodes):
            for c in n["children"]:
                self.nodes[c]["parent"] = i
        self.anims = []
        for a in js.get("animations", []):
            ch = {}
            dur = 0.0
            for c in a["channels"]:
                s = a["samplers"][c["sampler"]]
                t = self.accessor(s["input"]).astype(np.float64)
                v = self.accessor(s["output"]).astype(np.float64)
                if len(t):
                    dur = max(dur, float(t[-1]))
                ch[(c["target"]["node"], c["target"]["path"])] = (t, v, s.get("interpolation", "LINEAR"))
            self.anims.append({"name": a.get("name", "?"), "duration": dur, "channels": ch})

    def accessor(self, idx):
        a = self.js["accessors"][idx]
        nc = NC[a["type"]]
        dt = np.dtype(CT[a["componentType"]])
        count = a["count"]
        if "bufferView" not in a:
            return np.zeros((count, nc), dtype=dt) if nc > 1 else np.zeros(count, dtype=dt)
        bv = self.js["bufferViews"][a["bufferView"]]
        start = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        stride = bv.get("byteStride", 0)
        size = dt.itemsize * nc
        if stride and stride != size:
            raw = np.frombuffer(self.bin, dtype=np.uint8, count=stride * (count - 1) + size, offset=start)
            idxs = (np.arange(count)[:, None] * stride + np.arange(size)[None, :]).reshape(-1)
            arr = np.frombuffer(raw[idxs].tobytes(), dtype=dt).reshape(count, nc)
        else:
            arr = np.frombuffer(self.bin, dtype=dt, count=count * nc, offset=start).reshape(count, nc)
        if a.get("normalized"):
            if dt == np.uint8:
                arr = arr.astype(np.float32) / 255.0
            elif dt == np.uint16:
                arr = arr.astype(np.float32) / 65535.0
            elif dt == np.int8:
                arr = np.maximum(arr.astype(np.float32) / 127.0, -1.0)
            elif dt == np.int16:
                arr = np.maximum(arr.astype(np.float32) / 32767.0, -1.0)
        return arr[:, 0] if nc == 1 else arr

    def skin(self, idx=0):
        s = self.js["skins"][idx]
        joints = s["joints"]
        ibm = self.accessor(s["inverseBindMatrices"]).astype(np.float64).reshape(-1, 4, 4).transpose(0, 2, 1)
        return {"joints": joints, "names": [self.nodes[j]["name"] for j in joints], "ibm": ibm,
                "skeleton": s.get("skeleton")}

    def prims(self):
        out = []
        for ni, n in enumerate(self.nodes):
            if n["mesh"] is None:
                continue
            m = self.js["meshes"][n["mesh"]]
            for p in m["primitives"]:
                d = {"node": ni, "mesh_name": m.get("name", "?"), "material": p.get("material"), "skin": n["skin"]}
                for k, ai in p["attributes"].items():
                    d[k] = self.accessor(ai)
                d["indices"] = self.accessor(p["indices"]).astype(np.uint32) if "indices" in p else np.arange(len(d["POSITION"]), dtype=np.uint32)
                out.append(d)
        return out

    def image_bytes(self, idx):
        im = self.js["images"][idx]
        bv = self.js["bufferViews"][im["bufferView"]]
        start = bv.get("byteOffset", 0)
        return self.bin[start:start + bv["byteLength"]], im.get("mimeType", "")

    def base_color_image(self, material_index):
        mat = self.js["materials"][material_index]
        tex = mat.get("pbrMetallicRoughness", {}).get("baseColorTexture")
        if tex is None:
            return None
        return self.image_bytes(self.js["textures"][tex["index"]]["source"])


def quat_to_mat(q):
    """q: (..., 4) xyzw -> (..., 3, 3)"""
    q = np.asarray(q, dtype=np.float64)
    q = q / np.linalg.norm(q, axis=-1, keepdims=True)
    x, y, z, w = q[..., 0], q[..., 1], q[..., 2], q[..., 3]
    m = np.empty(q.shape[:-1] + (3, 3), dtype=np.float64)
    m[..., 0, 0] = 1 - 2 * (y * y + z * z)
    m[..., 0, 1] = 2 * (x * y - z * w)
    m[..., 0, 2] = 2 * (x * z + y * w)
    m[..., 1, 0] = 2 * (x * y + z * w)
    m[..., 1, 1] = 1 - 2 * (x * x + z * z)
    m[..., 1, 2] = 2 * (y * z - x * w)
    m[..., 2, 0] = 2 * (x * z - y * w)
    m[..., 2, 1] = 2 * (y * z + x * w)
    m[..., 2, 2] = 1 - 2 * (x * x + y * y)
    return m


def trs(t, q, s):
    m = np.eye(4)
    m[:3, :3] = quat_to_mat(q) * np.asarray(s)[None, :]
    m[:3, 3] = t
    return m


def node_local(n):
    if n["matrix"] is not None:
        return np.array(n["matrix"], dtype=np.float64).reshape(4, 4).T
    return trs(n["translation"], n["rotation"], n["scale"])


def world_matrices(g, overrides=None):
    """World matrix of every node. overrides: {node: (t, q, s)} replacing the rest local TRS."""
    out = [None] * len(g.nodes)

    def rec(i, parent):
        n = g.nodes[i]
        if overrides and i in overrides:
            t, q, s = overrides[i]
            local = trs(t, q, s)
        else:
            local = node_local(n)
        w = parent @ local
        out[i] = w
        for c in n["children"]:
            rec(c, w)

    for i, n in enumerate(g.nodes):
        if n["parent"] < 0:
            rec(i, np.eye(4))
    return out


def sample(times, values, t, interp="LINEAR", is_rot=False):
    """Sample one channel at time t (clamped)."""
    if len(times) == 1:
        return values[0]
    if interp == "CUBICSPLINE":
        values = values.reshape(len(times), 3, -1)[:, 1, :]
    if t <= times[0]:
        return values[0]
    if t >= times[-1]:
        return values[-1]
    i = int(np.searchsorted(times, t, side="right") - 1)
    i = min(i, len(times) - 2)
    t0, t1 = times[i], times[i + 1]
    f = 0.0 if t1 <= t0 else (t - t0) / (t1 - t0)
    a, b = values[i], values[i + 1]
    if interp == "STEP":
        return a
    if is_rot:
        if np.dot(a, b) < 0:
            b = -b
        q = a + (b - a) * f
        return q / np.linalg.norm(q)
    return a + (b - a) * f
