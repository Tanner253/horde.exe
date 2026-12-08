"""Procedural "infection" layered onto a looping gait at bake time, so a human run becomes an unnatural one at no
runtime cost. A clip in bake.json gets a "gait" block:

    "gait": {"repeat": 2,                                   # tile the base cycle first (longer, less repetitive loop)
             "warp": {"frames": 1.1, "waves": [[1, 0.4, 0]], "stutter": {"per": 2, "sharp": 2.5}},
             "layers": [{"rot": "Spine02", "pitch": 18, "wave": [{"c": 2, "pitch": 5}]}, ...]}

Character space: +X is the body's left, +Y up, +Z forward. Angles are degrees: pitch bends forward, yaw turns left,
roll leans to the left. A wave is {"c": cycles per loop (whole number, so the loop stays seamless), "p": phase 0..1,
and amplitudes by name}. Layers run in order, each over the whole loop:

    rot     turn a bone and everything below it about its joint
    aim     point a bone ("dir" + waves of "dir") with weight "w" (reaching arms); "rest": true aims it from its rest
            angle, steadier when the aim is far from what the clip does, by way of
            hanging down unless "via": "rest" (best for an arm held out to the side)
    dangle  a dead arm: elbow and hand hang from the shoulder as a damped chain under gravity and drag ("push":
            waves of extra force, so the arm is flung about and lags behind it; "cone": how far from hanging straight
            down the upper arm may swing, degrees)
Top-level "surge" (m) caps how far the body runs ahead of or behind its steady pace inside the loop.

    hips    lower ("drop" m), sway ("side" waves, m) and flatten the bounce ("flat" 0..1) of the hips; "strike" sags
            them (and leans the body, "roll") as a given foot lands, a buckling knee; the legs are re-solved so the
            feet stay put
    leg     one leg made wrong: shorter step ("stride"), wider ("out" m), foot turned out ("turn", degrees; negative
            turns it in), kept low in the swing ("lift" 0..1, a dragged foot, its toe scraping), a stiff knee that
            swings round the side ("stiff" 0..1), knee pushed in or out ("knee" m)
    tremor  small shaking of some bones; twitch: sudden jerks of one bone at given moments, or "on" a foot landing

The warp can also go step by step: "steps" weights how long each step takes (a hitch, or a gallop of two quick
steps and a long one; "first": "Left" or "Right" says whose landing starts the first step) and "hold" stops the body for a moment (seconds) just after a foot lands, so a stutter never
freezes a runner in mid-air. "rows" bakes the loop at that many times the usual rows per second, for gaits whose
limbs move fast (the game plays it back at the same rate).

Then the hips are moved along the cycle so whichever foot is on the ground stays planted while the body travels at a
constant pace (the pace comes out of the result), which is what lets time warps (hitches, stutters) keep feet still.
"""
import glb  # first: it puts numpy on the path
import rig
import numpy as np

J = {n: i for i, n in enumerate(rig.JOINTS)}
KIDS = [[k for k in range(rig.NJ) if rig.PIDX[k] == j] for j in range(rig.NJ)]


def subtree(j):
    out = [j]
    for k in KIDS[j]:
        out += subtree(k)
    return out


SUB = [subtree(j) for j in range(rig.NJ)]


def rotvec(v):
    """Rotation vector (axis * radians) -> matrix."""
    a = float(np.linalg.norm(v))
    if a < 1e-12:
        return np.eye(3)
    k = np.asarray(v) / a
    K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]])
    return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K


def to_rotvec(m):
    q = rig.mat_to_quat(m)
    if q[3] < 0:
        q = -q
    s = float(np.linalg.norm(q[:3]))
    if s < 1e-12:
        return np.zeros(3)
    return q[:3] / s * 2 * np.arctan2(s, q[3])


def euler(pitch=0.0, yaw=0.0, roll=0.0):
    """Degrees in character space -> rotation (roll first, then pitch, then yaw)."""
    r = np.radians
    return rotvec([0, r(yaw), 0]) @ rotvec([r(pitch), 0, 0]) @ rotvec([0, 0, -r(roll)])


def waves(spec, u, key):
    """Sum of a layer's waves for one named amplitude at loop position u (0..1). Vector amplitudes allowed."""
    total = 0.0
    for w in spec.get("wave", []):
        a = w.get(key)
        if a is None:
            continue
        total = total + np.asarray(a, dtype=np.float64) * np.sin(2 * np.pi * (w.get("c", 1) * u + w.get("p", 0.0)))
    return total


def envelope(f, n, ats, rise=1.5, hold=1.0, fall=6.0):
    """0..1: a quick rise, a hold and an eased fall after each moment in `ats` (frames), wrapping round the loop."""
    env = 0.0
    for at in ats:
        t = (f - at) % n
        if t < rise:
            e = t / rise
        elif t < rise + hold:
            e = 1.0
        elif t < rise + hold + fall:
            x = (t - rise - hold) / fall
            e = 1 - x * x * (3 - 2 * x)
        else:
            e = 0.0
        env = max(env, e)
    return env


LEGS = {"Left": ("LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase"), "Right": ("RightUpLeg", "RightLeg", "RightFoot", "RightToeBase")}


def strikes(P):
    """Frames where each foot comes down: {"Left": [...], "Right": [...]}."""
    n = P.n
    hs = {}
    for side, (_, _, a, t) in LEGS.items():
        hs[side] = np.array([min(wp[J[a]][1], wp[J[t]][1]) for wp in (P.pos(f) for f in range(n))])
    g = min(h.min() for h in hs.values())
    out = {}
    for side, h in hs.items():
        on = h < g + 0.04
        out[side] = [f for f in range(n) if on[f] and not on[f - 1]]
    return out


def strike_frames(P, on, pick=None):
    st = P.st
    ats = sorted(st["Left"] + st["Right"]) if on == "both" else st[on]
    if pick is not None:
        ats = [ats[i % len(ats)] for i in pick] if ats else []
    return ats


class Pose:
    """A loop as world rotations (F,NJ,3,3) and hips positions (F,3) in metres, on one skeleton."""

    def __init__(self, sk, q, hips):
        self.sk = sk
        self.scale = float(np.linalg.norm(sk.arm_world[:3, 0]))
        self.ar = sk.arm_world[:3, :3]
        self.arot = self.ar / self.scale
        n = len(q)
        self.WR = np.zeros((n, rig.NJ, 3, 3))
        self.H = np.zeros((n, 3))
        for f in range(n):
            self.WR[f], wp = sk.fk(glb.quat_to_mat(q[f]), hips[f])
            self.H[f] = wp[0]
        self.off = sk.rest_t * self.scale

    @property
    def n(self):
        return len(self.WR)

    def pos(self, f):
        wr = self.WR[f]
        wp = np.zeros((rig.NJ, 3))
        wp[0] = self.H[f]
        for j in range(1, rig.NJ):
            p = rig.PIDX[j]
            wp[j] = wp[p] + wr[p] @ self.off[j]
        return wp

    def turn(self, f, j, R):
        """Rotate bone j and its subtree about joint j by R (character space)."""
        for k in SUB[j]:
            self.WR[f, k] = R @ self.WR[f, k]

    def rest(self, f, j):
        """Put bone j back to its rest angle against its parent (children follow)."""
        p = rig.PIDX[j]
        self.turn(f, j, (self.WR[f, p] @ self.sk.rest_local[j]) @ self.WR[f, j].T)

    def point(self, f, j, child, target, w=1.0, from_rest=False):
        """Rotate bone j so its child joint lies toward `target` (weight w: 1 = fully). from_rest turns it from its
        rest angle instead of its animated one, which keeps the twist steady when the aim is far from the clip's."""
        if from_rest:
            self.rest(f, j)
            if from_rest == "down":
                # by way of hanging straight down, as a shoulder lifts an arm from the side: the twist then only
                # flips for an aim straight up, never for an arm swung across the body (for arms held forward or
                # hanging; an arm held out sideways turns least straight from its rest angle)
                wp = self.pos(f)
                self.turn(f, j, rig.arc(wp[child] - wp[j], np.array([0.0, -1.0, 0.0])))
        wp = self.pos(f)
        cur = wp[child] - wp[j]
        want = target - wp[j]
        if np.linalg.norm(cur) < 1e-9 or np.linalg.norm(want) < 1e-9:
            return
        R = rig.arc(cur, want)
        if w < 1.0:
            R = rotvec(to_rotvec(R) * w)
        self.turn(f, j, R)

    def local(self):
        """Back to local quaternions + hips translation in armature units."""
        n = self.n
        q = np.zeros((n, rig.NJ, 4))
        hips = np.zeros((n, 3))
        inv_ar = np.linalg.inv(self.ar)
        for f in range(n):
            for j in range(rig.NJ):
                p = rig.PIDX[j]
                m = self.arot.T @ self.WR[f, j] if p < 0 else self.WR[f, p].T @ self.WR[f, j]
                q[f, j] = rig.mat_to_quat(m)
                q[f, j] /= np.linalg.norm(q[f, j])
            hips[f] = inv_ar @ (self.H[f] - self.sk.arm_world[:3, 3])
        # keep neighbouring frames on the same quaternion hemisphere (bilinear rows interpolate matrices, but tidy)
        for f in range(1, n):
            flip = (q[f] * q[f - 1]).sum(1) < 0
            q[f, flip] *= -1
        return q, hips


# ---- time ----

def warp(q, hips, spec):
    """Re-times a loop: returns new (q, hips) with round(n * frames) rows, playing faster or slower inside the loop."""
    n = len(q)
    m = max(4, int(round(n * spec.get("frames", 1.0))))
    u = (np.arange(4000) + 0.5) / 4000
    d = np.ones_like(u)
    for c, a, p in spec.get("waves", []):
        d += a * np.cos(2 * np.pi * (c * u + p))
    st = spec.get("stutter")
    if st:
        # bursts: almost still, then a snap forward, "per" times a loop
        d *= st.get("floor", 0.08) + (0.5 - 0.5 * np.cos(2 * np.pi * (st["per"] * u + st.get("phase", 0.0)))) ** st.get("sharp", 2.0)
    d = np.maximum(d, 0.02)
    cum = np.concatenate([[0.0], np.cumsum(d)])
    cum /= cum[-1]
    grid = np.linspace(0, 1, len(cum))
    out_q = np.zeros((m, rig.NJ, 4))
    out_h = np.zeros((m, 3))
    for i in range(m):
        s = float(np.interp(i / m, grid, cum)) * n
        a = int(np.floor(s)) % n
        b = (a + 1) % n
        t = s - np.floor(s)
        for j in range(rig.NJ):
            qa, qb = q[a, j], q[b, j]
            if np.dot(qa, qb) < 0:
                qb = -qb
            v = qa + (qb - qa) * t
            out_q[i, j] = v / np.linalg.norm(v)
        out_h[i] = hips[a] + (hips[b] - hips[a]) * t   # the base cycle is periodic, so b wraps to 0
    return out_q, out_h


def warp_steps(sk, q, hips, spec, fps):
    """Re-times a loop step by step, from one foot landing to the next: "steps" weights each step's length (cycled),
    "hold" (seconds, cycled) keeps the body nearly still just after that landing, then it catches up."""
    n = len(q)
    m = max(4, int(round(n * spec.get("frames", 1.0))))
    st = strikes(Pose(sk, q, hips))
    S = sorted(set(st["Left"] + st["Right"]))
    if len(S) < 2:
        return warp(q, hips, spec)
    if spec.get("first") in st and st[spec["first"]]:
        # the weights start from this foot's landing
        k0 = S.index(st[spec["first"]][0])
        S = S[k0:] + S[:k0]
    K = len(S)
    ws = spec.get("steps", [1.0])
    hold = spec.get("hold", [0.0])
    floor = spec.get("floor", 0.12)
    base = np.array([((S[(k + 1) % K] - S[k]) % n) or n for k in range(K)], dtype=np.float64)
    L = base * np.array([ws[k % len(ws)] for k in range(K)])
    L *= m / L.sum()
    O = np.concatenate([[0.0], np.cumsum(L)])
    grid = np.linspace(0, 1, 401)
    prof = []
    for k in range(K):
        a = min(0.6, hold[k % len(hold)] * fps / L[k])
        r = np.ones_like(grid)
        if a > 0:
            # nearly still until a, then a quick (smoothed) catch-up
            x = np.clip((grid - a) / 0.12, 0, 1)
            r = floor + (1 - floor) * x * x * (3 - 2 * x)
        c = np.concatenate([[0.0], np.cumsum(r[:-1] + r[1:])])
        prof.append(c / c[-1])
    out_q = np.zeros((m, rig.NJ, 4))
    out_h = np.zeros((m, 3))
    for i in range(m):
        k = min(K - 1, int(np.searchsorted(O, i, side="right")) - 1)
        x = (i - O[k]) / L[k]
        s = (S[k] + base[k] * float(np.interp(x, grid, prof[k]))) % n
        a = int(np.floor(s)) % n
        b = (a + 1) % n
        t = s - np.floor(s)
        for j in range(rig.NJ):
            qa, qb = q[a, j], q[b, j]
            if np.dot(qa, qb) < 0:
                qb = -qb
            v = qa + (qb - qa) * t
            out_q[i, j] = v / np.linalg.norm(v)
        out_h[i] = hips[a] + (hips[b] - hips[a]) * t
    return out_q, out_h


# ---- layers ----

def layer_rot(P, L):
    j = J[L["rot"]]
    for f in range(P.n):
        u = f / P.n
        R = euler(L.get("pitch", 0.0) + waves(L, u, "pitch"), L.get("yaw", 0.0) + waves(L, u, "yaw"),
                  L.get("roll", 0.0) + waves(L, u, "roll"))
        P.turn(f, j, R)


def layer_aim(P, L):
    j = J[L["aim"]]
    child = J[rig.MAIN_CHILD[L["aim"]]]
    for f in range(P.n):
        u = f / P.n
        d = np.asarray(L["dir"], dtype=np.float64) + waves(L, u, "dir")
        wp = P.pos(f)
        rest = L.get("rest", False)
        P.point(f, j, child, wp[j] + d / np.linalg.norm(d), float(L.get("w", 1.0)), (L.get("via", "down") if rest else False))


def push_out(x, a, b, r):
    """Moves point x out of the capsule a-b of radius r."""
    ab = b - a
    t = np.clip(np.dot(x - a, ab) / max(1e-9, np.dot(ab, ab)), 0.0, 1.0)
    c = a + ab * t
    d = x - c
    dist = float(np.linalg.norm(d))
    if dist >= r:
        return x
    if dist < 1e-6:
        d, dist = np.array([0.0, 0.0, -1.0]), 1.0
    return c + d / dist * r


def layer_dangle(P, L, fps):
    side = L["dangle"]
    s = 1.0 if side == "Left" else -1.0
    ja, je, jh = J[side + "Arm"], J[side + "ForeArm"], J[side + "Hand"]
    l1 = float(np.linalg.norm(P.off[je]))
    l2 = float(np.linalg.norm(P.off[jh]))
    grav = np.array([s * L.get("out", 1.0), -L.get("grav", 9.8), -L.get("drag", 3.0)])
    damp = 1 - np.exp(-L.get("damp", 4.0) / (fps * 6))   # "damp": how fast a swing dies away, per second
    bend = L.get("bend", 0.35)        # how far the forearm prefers to fold forward
    fold = np.array([0.0, -1.0, bend]) / np.sqrt(1 + bend * bend)
    spring = 1 - np.exp(-L.get("spring", 8.0) / (fps * 6))   # pull toward that fold, per second (no backward elbows)
    sub = 6
    h = 1.0 / (fps * sub)
    cone_c, cone_s = np.cos(np.radians(L.get("cone", 75.0))), np.sin(np.radians(L.get("cone", 75.0)))
    n = P.n
    # the elbow's hinge, in the upper arm's own frame, from how the clip bends it
    hinge = np.zeros(3)
    for f in range(n):
        wp = P.pos(f)
        c = np.cross(wp[je] - wp[ja], wp[jh] - wp[je])
        if np.linalg.norm(c) > 1e-6:
            hinge += P.WR[f, ja].T @ (c / np.linalg.norm(c)) * np.linalg.norm(c)
    hinge /= max(1e-9, np.linalg.norm(hinge))
    poses = [P.pos(f) for f in range(n)]
    e = poses[0][je].copy()
    hd = poses[0][jh].copy()
    pe, ph = e.copy(), hd.copy()
    rec = np.zeros((n, 2, 3))
    loops = 10
    for loop in range(loops):
        for f in range(n):
            if loop == loops - 1:
                rec[f] = (e, hd)
            a0, a1 = poses[f], poses[(f + 1) % n]
            for k in range(sub):
                t = k / sub
                wp = a0 + (a1 - a0) * t
                sh = wp[ja]
                force = grav + waves(L, (f + t) / n, "push")
                ne = e + (e - pe) * (1 - damp) + force * h * h
                nh = hd + (hd - ph) * (1 - damp) + force * h * h
                pe, ph, e, hd = e, hd, ne, nh
                # the forearm is pulled to hang a little forward of straight down: a fixed pull, so it cannot
                # feed the swing it causes (a pull that turned with the upper arm kept a dead arm windmilling)
                rest = e + fold * l2
                hd = hd + (rest - hd) * spring
                for _ in range(4):
                    v = e - sh
                    v = v / max(1e-9, np.linalg.norm(v))
                    if v[1] > -cone_c:
                        # a hanging arm swings, it does not windmill: the elbow stays within "cone" degrees of down
                        sd = np.array([v[0], 0.0, v[2]])
                        sd = sd / max(1e-9, np.linalg.norm(sd))
                        v = sd * cone_s - np.array([0.0, cone_c, 0.0])
                    e = sh + v * l1
                    v = hd - e
                    hd = e + v / max(1e-9, np.linalg.norm(v)) * l2
                    # keep the hanging arm out of the body and the legs
                    for x in ("e", "h"):
                        p = e if x == "e" else hd
                        p = push_out(p, wp[J["Hips"]], wp[J["neck"]], 0.17)
                        p = push_out(p, wp[J["LeftUpLeg"]], wp[J["LeftLeg"]], 0.12)
                        p = push_out(p, wp[J["RightUpLeg"]], wp[J["RightLeg"]], 0.12)
                        p = push_out(p, wp[J["Spine"]], wp[J["Head"]], 0.14)
                        if x == "e":
                            e = p
                        else:
                            hd = p
    # spread any leftover gap between the end and the start over the loop, so it wraps without a pop
    gap = np.array([e, hd]) - rec[0]
    prev = None
    for f in range(n):
        rec[f] -= gap * (f / n)
        P.point(f, ja, je, rec[f, 0], from_rest="down")
        # the forearm only folds about the hinge, forward, at most 150 degrees: no backward or twisted elbows
        P.rest(f, je)
        wp = P.pos(f)
        a = wp[jh] - wp[je]
        a /= np.linalg.norm(a)
        ax = P.WR[f, ja] @ hinge
        d = rec[f, 1] - wp[je]
        d -= ax * np.dot(d, ax)
        a = a - ax * np.dot(a, ax)
        ang = np.arctan2(np.dot(np.cross(a, d), ax), np.dot(a, d)) if np.linalg.norm(d) > 1e-6 else 0.0
        top = np.radians(150)
        if not 0.0 <= ang <= top:
            # a hand that would need a backward elbow: keep the fold it had, not a jump to the other end
            ang = prev if prev is not None else (top if ang > top or ang < -np.pi + (np.pi - top) / 2 else 0.0)
        prev = ang
        P.turn(f, je, rotvec(ax * float(ang)))
        if L.get("droop"):
            P.turn(f, jh, euler(L["droop"]))


def two_bone(P, f, hip, knee, ankle, target, pole):
    """Bends hip->knee->ankle so the ankle reaches `target`, knee on the side of `pole`."""
    wp = P.pos(f)
    l1 = float(np.linalg.norm(P.off[knee]))
    l2 = float(np.linalg.norm(P.off[ankle]))
    a = wp[hip]
    d = target - a
    dist = float(np.clip(np.linalg.norm(d), abs(l1 - l2) + 1e-4, l1 + l2 - 1e-4))
    nrm = d / max(1e-9, np.linalg.norm(d))
    ca = (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist)
    sa = np.sqrt(max(0.0, 1 - ca * ca))
    m = (pole - a) - nrm * np.dot(pole - a, nrm)
    m = m / max(1e-9, np.linalg.norm(m))
    k = a + l1 * (ca * nrm + sa * m)
    P.point(f, hip, knee, k)
    P.point(f, knee, ankle, a + nrm * dist)


def layer_hips(P, L):
    legs = [LEGS["Left"], LEGS["Right"]]
    low_y = P.H[:, 1].min()
    sags = []
    for sg in L.get("strike", []):
        sags.append((sg, strike_frames(P, sg.get("leg", "both"), sg.get("pick"))))
    for f in range(P.n):
        u = f / P.n
        wp = P.pos(f)
        keep = {leg: (wp[J[leg[2]]].copy(), wp[J[leg[1]]].copy(), P.WR[f, J[leg[2]]].copy(), P.WR[f, J[leg[3]]].copy()) for leg in legs}
        drop = L.get("drop", 0.0)
        for sg, ats in sags:
            e = envelope(f, P.n, ats, sg.get("rise", 1.0), sg.get("hold", 0.5), sg.get("fall", 5.0))
            drop += sg.get("drop", 0.0) * e
            if sg.get("roll") or sg.get("pitch"):
                P.turn(f, 0, euler(sg.get("pitch", 0.0) * e, 0.0, sg.get("roll", 0.0) * e))
        # flatten the bounce from the top down, so a leg on the ground can still reach it
        P.H[f, 1] -= (P.H[f, 1] - low_y) * L.get("flat", 0.0)
        P.H[f] += np.array([float(waves(L, u, "side")), -drop + float(waves(L, u, "bob")), 0.0])
        for leg in legs:
            ankle, knee, rf, rt = keep[leg]
            # the knee goes forward of where it was, so a lowered body bends at the knee, not backwards
            two_bone(P, f, J[leg[0]], J[leg[1]], J[leg[2]], ankle, knee + np.array([0, 0, 0.3]))
            P.WR[f, J[leg[2]]] = rf
            P.WR[f, J[leg[3]]] = rt


def layer_leg(P, L):
    side = L["leg"]
    s = 1.0 if side == "Left" else -1.0
    up, kn, an, to = (J[x] for x in LEGS[side])
    n = P.n
    wps = [P.pos(f) for f in range(n)]
    ank = np.array([w[an] for w in wps])
    toe = np.array([w[to] for w in wps])
    ga, gt = ank[:, 1].min(), toe[:, 1].min()
    rel = ank - P.H
    mz = rel[:, 2].mean()
    full = float(np.linalg.norm(P.off[kn]) + np.linalg.norm(P.off[an]))
    stride, out, lift = L.get("stride", 1.0), L.get("out", 0.0), L.get("lift", 1.0)
    stiff, turn, toe_down, kout = L.get("stiff", 0.0), L.get("turn", 0.0), L.get("toe", 0.0), L.get("knee", 0.0)
    for f in range(n):
        wp = P.pos(f)
        rf, rt = P.WR[f, an].copy(), P.WR[f, to].copy()
        r = rel[f].copy()
        r[2] = mz + (r[2] - mz) * stride
        r[0] += s * out
        tgt = P.H[f] + r
        h = max(0.0, tgt[1] - ga)
        tgt[1] = ga + h * lift
        air = min(1.0, h / 0.1)
        air = air * air * (3 - 2 * air)
        if stiff > 0 and air > 0:
            # a knee that will not bend: the leg stays long, so it swings round the side to clear the ground
            hip = wp[up]
            v = tgt - hip
            d = float(np.linalg.norm(v))
            v *= (d + (full * 0.97 - d) * stiff * air) / max(1e-9, d)
            need = ga + 0.015 + h * lift * 0.4
            for _ in range(40):
                if hip[1] + v[1] >= need:
                    break
                v = rotvec([0, 0, s * np.radians(2.0)]) @ v
            tgt = hip + v
        pole = wp[kn] + np.array([s * kout, 0, 0.3])
        two_bone(P, f, up, kn, an, tgt, pole)
        R = euler(toe_down * air, s * turn, 0.0)
        P.WR[f, an] = R @ rf
        P.WR[f, to] = R @ rt
        # the toe never goes through the ground: it scrapes along it instead
        for _ in range(30):
            tp = P.pos(f)[to]
            if tp[1] >= gt - 0.005:
                break
            Rx = euler(-2.0)
            P.WR[f, an] = Rx @ P.WR[f, an]
            P.WR[f, to] = Rx @ P.WR[f, to]


def layer_tremor(P, L, fps):
    rng = np.random.default_rng(L.get("seed", 1))
    secs = P.n / fps
    for name in L["tremor"]:
        j = J[name]
        parts = []
        for hz in L.get("hz", [4.0, 6.5]):
            c = max(1, int(round(hz * secs)))
            parts.append((c, rng.uniform(0, 1, 3), rng.normal(0, 1, 3)))
        for f in range(P.n):
            u = f / P.n
            v = np.zeros(3)
            for c, ph, ax in parts:
                v += ax * np.sin(2 * np.pi * (c * u + ph))
            P.turn(f, j, rotvec(np.radians(L.get("deg", 3.0)) * v / max(1, len(parts))))


def layer_twitch(P, L):
    j = J[L["twitch"]]
    ats = strike_frames(P, L["on"], L.get("pick")) if "on" in L else [at * P.n for at in L["at"]]
    ats = [a + L.get("delay", 0.0) for a in ats]
    for f in range(P.n):
        env = envelope(f, P.n, ats, L.get("rise", 1.5), L.get("hold", 1.0), L.get("fall", 6.0))
        if env > 0:
            P.turn(f, j, euler(L.get("pitch", 0.0) * env, L.get("yaw", 0.0) * env, L.get("roll", 0.0) * env))


# ---- feet ----

def plant(sk, q, hips, fps, feet_track, cap=None):
    """Moves the hips forward and back along the loop so the foot on the ground stays put while the body travels at
    one constant pace. Returns (hips, pace m/s, worst stance slip m/s). With `cap` (m) the body's surge back and
    forth is held to that, at the cost of a little foot slide, so the body stays near where the game has it."""
    unit = float(np.linalg.norm(sk.arm_world[:3, 0]))
    n = len(q)
    pos, hgt, hip = feet_track(sk, q, hips)
    rel = pos[:, :, 2] - hip[:, None, 2]
    back = -(np.roll(rel, -1, axis=0) - rel) * fps
    mid = 0.5 * (hgt + np.roll(hgt, -1, axis=0))
    low = mid < hgt.min() + 0.06
    v = np.full(n, np.nan)
    for f in range(n):
        # of the feet near the ground, the one carrying the body is going backward (a dragged foot scraping
        # forward in its swing is not)
        k = [i for i in range(2) if low[f, i] and back[f, i] > 0]
        if k:
            v[f] = back[f, max(k, key=lambda i: back[f, i])]
    ok = ~np.isnan(v)
    if not ok.any():
        return hips, 4.0, 0.0, 0.0
    idx = np.arange(n)
    v = np.interp(idx, idx[ok], v[ok], period=n)
    pace = float(v.mean())
    r = np.concatenate([[0.0], np.cumsum(v - pace)[:-1]]) / fps
    r -= r.mean()
    if cap and r.max() - r.min() > cap:
        r *= cap / (r.max() - r.min())
    out = hips.copy()
    out[:, 2] = hips[:, 2].mean() + r / unit
    # how much a planted foot still slides once the body moves at the pace
    pos2, hgt2, _ = feet_track(sk, q, out)
    wz = pos2[:, :, 2] + pace * idx[:, None] / fps
    sv = np.abs(np.roll(wz, -1, axis=0) - wz)[:-1] * fps
    lo = (0.5 * (hgt2 + np.roll(hgt2, -1, axis=0)) < hgt2.min() + 0.03)[:-1]
    slip = float(np.median(sv[lo])) if lo.any() else 0.0
    return out, pace, slip, float(r.max() - r.min())


def build(sk, q, hips, fps, spec, feet_track):
    """One seamless base cycle (no repeated last row) -> (rows q, rows hips, frames, pace, note).
    With "pace" (m/s) the loop is re-timed (faster or slower legs) until the planted feet travel at that pace, so a
    gait keeps the speed the game expects of a runner."""
    fps = fps * spec.get("rows", 1.0)
    out = make(sk, q, hips, fps, spec, feet_track)
    want = spec.get("pace")
    if want:
        best, best_spec = out, spec
        for _ in range(8):
            if abs(out[3] / want - 1) < 0.01:
                break
            w = dict(spec.get("warp") or {})
            w["frames"] = w.get("frames", 1.0) * out[3] / want
            spec = dict(spec, warp=w)
            out = make(sk, q, hips, fps, spec, feet_track)
            if abs(out[3] / want - 1) < abs(best[3] / want - 1):
                best, best_spec = out, spec
        if abs(best[3] / want - 1) > 0.01:
            # the measured pace steps a little with the row count: try the neighbouring counts too
            w = dict(best_spec.get("warp") or {})
            f0 = w.get("frames", 1.0)
            for d in (-2, -1, 1, 2):
                w2 = dict(w, frames=f0 * (best[2] + d) / best[2])
                o = make(sk, q, hips, fps, dict(best_spec, warp=w2), feet_track)
                if abs(o[3] / want - 1) < abs(best[3] / want - 1):
                    best = o
        out = best
    return out


def make(sk, q, hips, fps, spec, feet_track):
    rep = int(spec.get("repeat", 1))
    if rep > 1:
        q = np.concatenate([q] * rep)
        hips = np.concatenate([hips] * rep)
    w = spec.get("warp")
    if w and ("steps" in w or "hold" in w):
        q, hips = warp_steps(sk, q, hips, w, fps)
    elif w:
        q, hips = warp(q, hips, w)
    P = Pose(sk, q, hips)
    P.st = strikes(P)   # landings as the clip has them, before any layer drags a foot
    for L in spec.get("layers", []):
        if "rot" in L:
            layer_rot(P, L)
        elif "aim" in L:
            layer_aim(P, L)
        elif "dangle" in L:
            layer_dangle(P, L, fps)
        elif "hips" in L:
            layer_hips(P, L)
        elif "leg" in L:
            layer_leg(P, L)
        elif "tremor" in L:
            layer_tremor(P, L, fps)
        elif "twitch" in L:
            layer_twitch(P, L)
        else:
            raise SystemExit("unknown gait layer %s" % L)
    q, hips = P.local()
    hips, pace, slip, surge = plant(sk, q, hips, fps, feet_track, spec.get("surge"))
    n = len(q)
    rows_q = np.concatenate([q, q[:1]])
    rows_h = np.concatenate([hips, hips[:1]])
    return rows_q, rows_h, n, pace, "gait x%d slip %.2f surge %.2fm" % (rep, slip, surge)
