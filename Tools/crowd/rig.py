"""Skeleton, clip sampling and retargeting for Meshy biped rigs (24 joints, bone-aligned frames).

Everything here works in glTF space (right-handed, +Y up, metres after the armature scale).
"""
import sys

sys.path.insert(0, __file__.rsplit("\\", 1)[0].rsplit("/", 1)[0])
import glb
import numpy as np

JOINTS = ["Hips", "Spine02", "Spine01", "Spine", "neck", "Head", "head_end", "headfront",
          "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand",
          "RightShoulder", "RightArm", "RightForeArm", "RightHand",
          "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase",
          "RightUpLeg", "RightLeg", "RightFoot", "RightToeBase"]
PARENT = {"Hips": None, "Spine02": "Hips", "Spine01": "Spine02", "Spine": "Spine01", "neck": "Spine", "Head": "neck",
          "head_end": "Head", "headfront": "Head",
          "LeftShoulder": "Spine", "LeftArm": "LeftShoulder", "LeftForeArm": "LeftArm", "LeftHand": "LeftForeArm",
          "RightShoulder": "Spine", "RightArm": "RightShoulder", "RightForeArm": "RightArm", "RightHand": "RightForeArm",
          "LeftUpLeg": "Hips", "LeftLeg": "LeftUpLeg", "LeftFoot": "LeftLeg", "LeftToeBase": "LeftFoot",
          "RightUpLeg": "Hips", "RightLeg": "RightUpLeg", "RightFoot": "RightLeg", "RightToeBase": "RightFoot"}
# The child that defines a bone's direction (None = leaf, keep the rest orientation relative to its parent delta).
MAIN_CHILD = {"Hips": "Spine02", "Spine02": "Spine01", "Spine01": "Spine", "Spine": "neck", "neck": "Head", "Head": "head_end",
              "LeftShoulder": "LeftArm", "LeftArm": "LeftForeArm", "LeftForeArm": "LeftHand",
              "RightShoulder": "RightArm", "RightArm": "RightForeArm", "RightForeArm": "RightHand",
              "LeftUpLeg": "LeftLeg", "LeftLeg": "LeftFoot", "LeftFoot": "LeftToeBase",
              "RightUpLeg": "RightLeg", "RightLeg": "RightFoot", "RightFoot": "RightToeBase"}
NJ = len(JOINTS)
PIDX = [JOINTS.index(PARENT[j]) if PARENT[j] else -1 for j in JOINTS]


def mat_to_quat(m):
    m = np.asarray(m, dtype=np.float64)
    t = m[0, 0] + m[1, 1] + m[2, 2]
    if t > 0:
        s = np.sqrt(t + 1.0) * 2
        q = [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, 0.25 * s]
    elif m[0, 0] > m[1, 1] and m[0, 0] > m[2, 2]:
        s = np.sqrt(1.0 + m[0, 0] - m[1, 1] - m[2, 2]) * 2
        q = [0.25 * s, (m[0, 1] + m[1, 0]) / s, (m[0, 2] + m[2, 0]) / s, (m[2, 1] - m[1, 2]) / s]
    elif m[1, 1] > m[2, 2]:
        s = np.sqrt(1.0 + m[1, 1] - m[0, 0] - m[2, 2]) * 2
        q = [(m[0, 1] + m[1, 0]) / s, 0.25 * s, (m[1, 2] + m[2, 1]) / s, (m[0, 2] - m[2, 0]) / s]
    else:
        s = np.sqrt(1.0 + m[2, 2] - m[0, 0] - m[1, 1]) * 2
        q = [(m[0, 2] + m[2, 0]) / s, (m[1, 2] + m[2, 1]) / s, 0.25 * s, (m[1, 0] - m[0, 1]) / s]
    return np.array(q)


def arc(a, b):
    """Shortest rotation matrix taking unit vector a onto unit vector b."""
    a = a / np.linalg.norm(a)
    b = b / np.linalg.norm(b)
    v = np.cross(a, b)
    c = float(np.dot(a, b))
    if c < -0.999999:
        axis = np.cross(a, [1, 0, 0])
        if np.linalg.norm(axis) < 1e-6:
            axis = np.cross(a, [0, 1, 0])
        axis /= np.linalg.norm(axis)
        return 2 * np.outer(axis, axis) - np.eye(3)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + k + k @ k * (1.0 / (1.0 + c))


class Skeleton:
    """Rest pose of one rigged character."""

    def __init__(self, g):
        self.g = g
        names = [n["name"] for n in g.nodes]
        self.node = [names.index(j) for j in JOINTS]
        self.armature = g.nodes[self.node[0]]["parent"]
        self.arm_world = glb.world_matrices(g)[self.armature] if self.armature >= 0 else np.eye(4)
        self.rest_t = np.array([g.nodes[i]["translation"] for i in self.node])
        self.rest_q = np.array([g.nodes[i]["rotation"] for i in self.node])
        self.rest_local = glb.quat_to_mat(self.rest_q)
        self.rest_world_r, self.rest_world_p = self.fk(self.rest_local, self.rest_t[0])
        sk = g.skin(0)
        self.skin_joints = sk["joints"]
        # inverse bind matrices in canonical joint order
        self.ibm = np.zeros((NJ, 4, 4))
        for k, jn in enumerate(sk["joints"]):
            self.ibm[JOINTS.index(g.nodes[jn]["name"])] = sk["ibm"][k]
        # skin joint index -> canonical joint index
        self.remap = np.array([JOINTS.index(g.nodes[jn]["name"]) for jn in sk["joints"]], dtype=np.int32)
        self.hip_height = float(self.rest_world_p[0][1])

    def fk(self, local_r, hips_t):
        """local_r (NJ,3,3), hips local translation (armature space) -> world rotations (NJ,3,3), world positions (NJ,3) in metres."""
        ar = self.arm_world[:3, :3]
        scale = np.linalg.norm(ar[:, 0])
        arot = ar / scale
        wr = np.zeros((NJ, 3, 3))
        wp = np.zeros((NJ, 3))
        for j in range(NJ):
            p = PIDX[j]
            if p < 0:
                wr[j] = arot @ local_r[j]
                wp[j] = self.arm_world[:3, 3] + ar @ np.asarray(hips_t)
            else:
                wr[j] = wr[p] @ local_r[j]
                wp[j] = wp[p] + wr[p] @ (self.rest_t[j] * scale)
        return wr, wp

    def skin_matrices(self, wr, wp):
        """World joint rotations/positions -> skinning matrices (NJ,4,4) = jointWorld * inverseBind (metres)."""
        scale = np.linalg.norm(self.arm_world[:3, 0])
        out = np.zeros((NJ, 4, 4))
        for j in range(NJ):
            jw = np.eye(4)
            jw[:3, :3] = wr[j] * scale
            jw[:3, 3] = wp[j]
            out[j] = jw @ self.ibm[j]
        return out


def sample_clip(g, anim, fps=30.0, skel=None):
    """Sample every joint's local rotation and the hips translation at fixed fps.
    Returns dict(n, duration, q (F,NJ,4), hips (F,3), moved (max non-root translation drift))."""
    skel = skel or Skeleton(g)
    dur = anim["duration"]
    n = max(2, int(round(dur * fps)) + 1)
    q = np.zeros((n, NJ, 4))
    hips = np.zeros((n, 3))
    drift = 0.0
    for f in range(n):
        t = min(dur, f / fps)
        for j in range(NJ):
            node = skel.node[j]
            ch = anim["channels"].get((node, "rotation"))
            q[f, j] = glb.sample(ch[0], ch[1], t, ch[2], True) if ch else skel.rest_q[j]
            tc = anim["channels"].get((node, "translation"))
            if tc:
                tv = glb.sample(tc[0], tc[1], t, tc[2])
                if j == 0:
                    hips[f] = tv
                else:
                    drift = max(drift, float(np.abs(tv - skel.rest_t[j]).max()))
            elif j == 0:
                hips[f] = skel.rest_t[0]
    return {"n": n, "duration": dur, "q": q, "hips": hips, "drift": drift, "fps": fps}


class Retarget:
    """Copies a clip sampled on `src` onto `tgt`: every bone keeps the source's world direction, the target keeps
    its own proportions and its own twist about each bone."""

    def __init__(self, src, tgt):
        self.src, self.tgt = src, tgt
        self.k = np.zeros((NJ, 3, 3))
        for j, name in enumerate(JOINTS):
            c = MAIN_CHILD.get(name)
            corr = np.eye(3)
            if c is not None:
                cj = JOINTS.index(c)
                ds = src.rest_world_p[cj] - src.rest_world_p[j]
                dt = tgt.rest_world_p[cj] - tgt.rest_world_p[j]
                if np.linalg.norm(ds) > 1e-6 and np.linalg.norm(dt) > 1e-6:
                    corr = arc(dt, ds)
            # world_tgt_anim = world_src_anim * K
            self.k[j] = src.rest_world_r[j].T @ corr @ tgt.rest_world_r[j]
        self.scale = tgt.hip_height / src.hip_height

    def frame(self, q_src, hips_src):
        """One frame: source local quats (NJ,4) + hips translation -> target world rotations, positions."""
        wr_s, _ = self.src.fk(glb.quat_to_mat(q_src), hips_src)
        wr_t = np.einsum("jab,jbc->jac", wr_s, self.k)
        tgt = self.tgt
        ar = tgt.arm_world[:3, :3]
        scale = np.linalg.norm(ar[:, 0])
        wp = np.zeros((NJ, 3))
        for j in range(NJ):
            p = PIDX[j]
            if p < 0:
                # hips travel scales with leg length; the source value is in the source armature's units
                src_ar = self.src.arm_world[:3, :3]
                wp[j] = tgt.arm_world[:3, 3] + (src_ar @ np.asarray(hips_src)) * self.scale
            else:
                wp[j] = wp[p] + wr_t[p] @ (tgt.rest_t[j] * scale)
        return wr_t, wp
