using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // How your defences and buildings are drawn living: guns that turn smoothly and kick, crews that work them, a mortar
    // tube that aims and recoils and the round it fires, buildings that come up out of the ground with men at work,
    // shake when bitten, darken, smoke and burn as they fall, and collapse into a wreck that stays a while.
    //
    // Presentation only. It runs after the game's own draw (LateUpdate, order 100), reads the simulation (structures,
    // their health, cooldowns, the horde's positions) and never writes it: no Rng stream, nothing hashed, nothing the
    // tick reads. Its looks come from UnityEngine.Random and its own clock, which runs with the game and stands still
    // while it is paused or held. The tick tells it three things through calls that only record them for the picture:
    // a nest or post fired (NestShot, BaseShot, which also say where the drawn muzzle is, for the tracer and flash),
    // and a mortar fired (MortarFired, Round).
    [DefaultExecutionOrder(100)]
    public class WorksView : MonoBehaviour
    {
        static WorksView I;
        Game game;
        // Pieces still dropping into place as they are laid (Game.Rise).
        public static readonly HashSet<GameObject> Landing = new HashSet<GameObject>();
        public static float Now { get; private set; }
        float frameDt;
        int frame;

        // ---- what is kept per structure -----------------------------------------------------------

        class Look
        {
            public Structure s;
            public GameObject go;
            public WorkRig rig;
            public int frame, state = -1;
            public float lastHp, hitCool, shake, amp, smokeT, fireT, radius;
            public Vector3 home;
            // The pieces of a wall or gun pit that sag and fall out as it is worn down, and where they stood.
            public Transform[] bags;
            public Vector3[] bagPos, bagScale;
            public Quaternion[] bagRot;
            // Points on the roofs (in the structure's own space, with the way the roof faces there) where soot, smoke
            // and fire show; the one the smoke column rises from, the two or three that burn, the soot laid on them.
            public Spot[] hot;
            public int column = -1;
            public int[] fires;
            public float[] fireAt;
            public readonly List<GameObject> soot = new List<GameObject>();
            // Its sandbags, guns and props merged into one mesh while it stands whole (see Settle), and the separate
            // renderers that were hidden for it.
            public MeshRenderer merged;
            public MeshRenderer[] parts;
        }

        public struct Spot { public Vector3 p, n; public float area; }

        readonly Dictionary<Structure, Look> looks = new Dictionary<Structure, Look>();
        readonly List<Structure> stale = new List<Structure>();

        class Wreck { public GameObject go, debris; public Vector3 pos; public float hx, hz, until, sink, goneT, smokeT; public int wave; public bool going, big; }
        readonly List<Wreck> wrecks = new List<Wreck>();

        class Flight { public Transform root, round; public Vector3 offset, last, axis; public float age; }
        readonly List<Flight> rounds = new List<Flight>();
        // Rounds that have landed, kept to be flown again (no object made per shot).
        readonly Stack<Transform> spareRounds = new Stack<Transform>();

        // Effects are spent from small budgets so a hundred bitten sandbags cannot fill the screen with dust.
        float dustTokens = 10f, smokeTokens = 8f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block, clear;
        readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        readonly List<Material> mats = new List<Material>();

        static AudioClip[] nail, sledge, saw, dig, heavy, hitMetal, hitWood, breakWood, breakMetal, shellIn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { Ensure(); }

        public static void Ensure()
        {
            if (I != null) return;
            var go = new GameObject("WorksView");
            DontDestroyOnLoad(go);
            I = go.AddComponent<WorksView>();
        }

        static AudioClip[] Set(string name, int n)
        {
            var list = new List<AudioClip>();
            for (int i = 1; i <= n; i++)
            {
                var c = Resources.Load<AudioClip>("Audio/Works/" + name + (i > 1 ? "_" + i : ""));
                if (c != null) list.Add(c);
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        static void LoadClips()
        {
            if (nail != null || dig != null) return;
            nail = Set("nail", 4); sledge = Set("sledge", 4); saw = Set("saw", 1); dig = Set("dig", 5); heavy = Set("take_heavy", 5);
            hitMetal = Set("hit_metal", 4); hitWood = Set("hit_wood", 4); breakWood = Set("break_wood", 3); breakMetal = Set("break_metal", 1);
            shellIn = Set("shell_in", 1);
        }

        void Say(AudioClip[] set, Vector3 p, float vol, float pitch = 1f, float gap = 0.1f)
        {
            if (set == null || game == null || game.sfx == null) return;
            game.sfx.Play(set[Random.Range(0, set.Length)], p, vol, pitch * Random.Range(0.92f, 1.08f), gap);
        }

        // ---- every frame ------------------------------------------------------------------------

        void LateUpdate()
        {
            if (Bench.Blind) return;
            if (game == null)
            {
                game = FindFirstObjectByType<Game>();
                looks.Clear();
                wrecks.Clear();
                Landing.Clear();
                foreach (var f in rounds) if (f.round != null) { f.round.gameObject.SetActive(false); spareRounds.Push(f.round); }
                rounds.Clear();
                Now = 0;
                if (game == null) return;
                LoadClips();
                block = new MaterialPropertyBlock();
                clear = new MaterialPropertyBlock();
            }
            bool live = game.state == GameState.Playing && !game.Held;
            float dt = live ? Time.deltaTime : 0f;
            frameDt = dt;
            Now += dt;
            dustTokens = Mathf.Min(12f, dustTokens + dt * 14f);
            smokeTokens = Mathf.Min(8f, smokeTokens + dt * 10f);
            frame++;
            var list = game.structures;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s.dead || s.go == null) continue;
                if (!looks.TryGetValue(s, out Look k))
                {
                    k = new Look { s = s, lastHp = s.hp };
                    looks[s] = k;
                }
                k.frame = frame;
                if (k.go != s.go) Bind(k);
                Draw(k, dt, live);
            }
            if (frame % 90 == 0) Sweep();
            DrawRounds(dt);
            DrawWrecks(dt);
        }

        void Sweep()
        {
            stale.Clear();
            foreach (var kv in looks) if (kv.Value.frame != frame) stale.Add(kv.Key);
            foreach (var s in stale) looks.Remove(s);
        }

        // A structure's object is new (just put down, or rebuilt by an upgrade): find its parts again.
        void Bind(Look k)
        {
            k.go = k.s.go;
            k.home = k.go.transform.position;
            k.rig = k.go.GetComponent<WorkRig>();
            k.bags = null;
            k.hot = null;
            k.column = -1;
            k.fires = null;
            k.soot.Clear();
            k.merged = null;
            k.parts = null;
            k.state = -1;
            k.shake = 0;
            k.radius = Radius(k.s);
            if (k.s.type == StructType.HQ || k.s.type == StructType.Fob) Post(k);
        }

        float Radius(Structure s)
        {
            if (s.works != null) return Mathf.Max(s.works.w, s.works.h) * MapGrid.Cell * 0.5f;
            if (s.type == StructType.Fob) return Mathf.Sqrt(s.cells.Count) * MapGrid.Cell * 0.5f;
            return s.type == StructType.Nest || s.type == StructType.Mortar ? 1.5f : 1f;
        }

        void Draw(Look k, float dt, bool live)
        {
            var s = k.s;
            var w = s.works;
            if (w != null && w != (game.hq != null ? game.hq.works : null))
            {
                if (k.rig == null && w.AddonRising) k.rig = k.go.GetComponent<WorkRig>();
                if (k.rig != null)
                {
                    // Drawn from how far the work has got, carried on by the part of a tick this frame is past the last.
                    float ahead = live ? Game.TickDt * game.Alpha : 0f;
                    if (k.rig.raise != null && !w.Done)
                    {
                        SiteModels.Rise(k.rig.raise, Mathf.Clamp01(w.built + ahead / Mathf.Max(0.1f, w.spec.time)));
                        Work(k, k.rig.raise, dt);
                    }
                    if (k.rig.addon != null && w.AddonRising)
                    {
                        var a = AddOnSpec.Of(w.addon);
                        SiteModels.RiseAddon(w, k.rig, Mathf.Clamp01(w.addonBuilt + ahead / Mathf.Max(0.1f, a != null ? a.time : 20f)));
                        Work(k, k.rig.addon, dt);
                    }
                }
            }
            if (k.rig != null)
            {
                var guns = k.rig.guns;
                for (int i = 0; i < guns.Length; i++) DrawGun(k, guns[i], dt);
                if (k.rig.mortar != null) DrawMortar(k, k.rig.mortar, dt);
                if (k.rig.post) DrawPost(k, k.rig);
            }
            Damage(k, dt);
        }

        // ---- the command post and forward bases: a crewed gun at the front, a beacon, sentries ----

        void Post(Look k)
        {
            var rig = k.go.GetComponent<WorkRig>();
            if (rig == null) rig = k.go.AddComponent<WorkRig>();
            k.rig = rig;
            if (rig.post) return;
            rig.post = true;
            rig.level = 1;
            var t = k.go.transform;
            if (k.s.type == StructType.HQ)
            {
                // The orange cube on the pole becomes a lamp in a cage that blinks.
                var beacon = t.Find("Beacon");
                if (beacon != null)
                {
                    rig.lens = GunKit.Lamp(t, beacon.localPosition);
                    Destroy(beacon.gameObject);
                }
                rig.guns = new[] { PostGun(k, PostSpot(k, 0)) };
                var a = GunKit.Man(t, UnitType.Rifle, new Vector3(1.7f, 0, 4.3f), 10f, "aim", true, rig.crew);
                var b = GunKit.Man(t, UnitType.Rifle, new Vector3(6.9f, 0, -2.9f), 135f, "aim", true, rig.crew);
                // A radio operator kneeling at the case by the crates.
                GunKit.Man(t, UnitType.Rifle, new Vector3(-5.35f, 0, 0.9f), -90f, "kneel", false, rig.crew);
                rig.sentries = new[] { a, b };
                rig.sentryYaw = new[] { 10f, 135f };
            }
            else rig.guns = new[] { PostGun(k, PostSpot(k, 0)) };
        }

        // Where a post's guns stand: at the front corners, the first on the left.
        Vector3 PostSpot(Look k, int i)
        {
            float side = i == 0 ? -1f : 1f;
            if (k.s.type == StructType.HQ)
            {
                // Out from the tent's front corner along the diagonal until the whole pit (bags 1.15 m round the gun,
                // the gunner kneeling behind it) stands at least half a metre clear of the tent and its eaves.
                Bounds tent = TentBounds(k.go.transform);
                Vector3 way = new Vector3(side, 0, 1f).normalized, corner = new Vector3(tent.center.x + side * tent.extents.x, 0, tent.max.z);
                for (float d = 0f; d < 6f; d += 0.1f)
                {
                    Vector3 c = corner + way * d;
                    float gapX = side * (c.x - tent.center.x) - tent.extents.x - 1.5f, gapZ = c.z - 1.25f - tent.max.z;
                    if (Mathf.Max(gapX, gapZ) >= 0.5f) return c;
                }
                return corner + way * 6f;
            }
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (int c in k.s.cells)
            {
                Vector3 p = MapGrid.Center(c);
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
            }
            float hx = (x1 - x0) * 0.5f + 1f, hz = (z1 - z0) * 0.5f + 1f;
            Vector3 mid = new Vector3((x0 + x1) * 0.5f, 0, (z0 + z1) * 0.5f) - k.s.pos;
            return mid + new Vector3(side * hx * 0.55f, 0, Mathf.Max(1.5f, hz - 1.9f));
        }

        // The command post's tent in the post's own space (its eaves included), from its drawn model.
        static Bounds TentBounds(Transform post)
        {
            var b = new Bounds(Vector3.zero, new Vector3(9f, 4f, 6f));
            bool any = false;
            var inv = post.worldToLocalMatrix;
            foreach (var r in post.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.transform.IsChildOf(post) || r.GetComponentInParent<SoldierActor>() != null) continue;
                var t = r.transform;
                while (t.parent != post) t = t.parent;
                if (!t.name.StartsWith("tent_military") && t.name != "Cylinder") continue;
                var wb = r.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 p = inv.MultiplyPoint3x4(wb.center + Vector3.Scale(wb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }

        GunRig PostGun(Look k, Vector3 at)
        {
            var root = new GameObject("PostGun").transform;
            root.SetParent(k.go.transform, false);
            root.localPosition = at;
            GunKit.Horseshoe(root, 1.15f);
            var g = GunKit.Mg(root, 1, true, k.rig.crew);
            g.front = g.drawn = g.aim = root.eulerAngles.y;
            return g;
        }

        void DrawPost(Look k, WorkRig rig)
        {
            // Fortified: a second gun at the other corner.
            if (k.s.level > rig.level)
            {
                rig.level = k.s.level;
                if (rig.guns.Length < 2)
                {
                    var two = new GunRig[rig.guns.Length + 1];
                    rig.guns.CopyTo(two, 0);
                    two[rig.guns.Length] = PostGun(k, PostSpot(k, 1));
                    rig.guns = two;
                    game.fx.Dust(k.go.transform.TransformPoint(PostSpot(k, 1)) + Vector3.up * 0.3f, 1.2f, 4, 1.4f, 0.8f);
                }
            }
            if (rig.lens != null)
            {
                float p = Mathf.Repeat(Time.time, 1f), glow = p < 0.1f ? 3.2f : 0.3f + 1.4f * Mathf.Exp(-p * 7f);
                block.Clear();
                block.SetColor(BaseColor, Palette.Danger * glow);
                rig.lens.SetPropertyBlock(block);
            }
            for (int i = 0; i < rig.sentries.Length; i++)
            {
                var man = rig.sentries[i];
                if (man == null) continue;
                man.transform.localRotation = Quaternion.Euler(0, rig.sentryYaw[i] + 24f * Mathf.Sin(Now * 0.28f + i * 2.1f), 0);
            }
        }

        // ---- guns -------------------------------------------------------------------------------

        // A shot from a nest (from the tick): the gun is told where to point and which barrel kicks, and the flash and
        // tracer start at that barrel's muzzle. Only the effects use the point returned.
        public static Vector3 NestShot(Structure s, float aim)
        {
            var rig = Bench.Blind || s.go == null ? null : s.go.GetComponent<WorkRig>();
            if (rig == null || rig.guns.Length == 0) return s.pos + new Vector3(0, 1.25f, 0) + Quaternion.Euler(0, aim, 0) * new Vector3(0, 0, 1.0f);
            return Fire(rig.guns[0], aim);
        }

        // A shot from the command post or a forward base: its guns take turns.
        public static Vector3 BaseShot(Structure s, Vector3 at)
        {
            var rig = Bench.Blind || s.go == null ? null : s.go.GetComponent<WorkRig>();
            if (rig == null || rig.guns.Length == 0) return s.pos + Vector3.up * 3.6f;
            rig.nextGun = (rig.nextGun + 1) % rig.guns.Length;
            var g = rig.guns[rig.nextGun];
            Vector3 d = at - g.mount.position;
            return Fire(g, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        }

        static Vector3 Fire(GunRig g, float aim)
        {
            int b = g.next;
            g.next = (b + 1) % g.cradles.Length;
            g.aim = aim;
            g.hasAim = true;
            g.kick[b] = 1f;
            g.lastShot = Now;
            g.shots++;
            g.reloaded = false;
            return g.mount.position + Quaternion.Euler(0, aim, 0) * g.tips[b];
        }

        void DrawGun(Look k, GunRig g, float dt)
        {
            if (g.mount == null) return;
            float idle = Now - g.lastShot;
            // On a target it swings fast; with nothing to shoot for a while it sweeps slowly across its front.
            float want = g.hasAim && idle < 4f ? g.aim : g.front + 28f * Mathf.Sin((Now + g.phase) * 0.33f);
            g.drawn = Mathf.MoveTowardsAngle(g.drawn, want, (idle < 1.5f ? 420f : 50f) * dt);
            g.mount.rotation = Quaternion.Euler(0, g.drawn, 0);
            for (int b = 0; b < g.cradles.Length; b++)
            {
                g.kick[b] = Mathf.Max(0f, g.kick[b] - dt / 0.08f);
                float e = g.kick[b];
                g.cradles[b].localPosition = g.rest[b] + new Vector3(0, 0, -0.06f * e);
                g.cradles[b].localRotation = Quaternion.Euler(-1.8f * e, 0, 0);
            }
            for (int i = 0; i < g.gunners.Length; i++)
                if (g.gunners[i] != null) g.gunners[i].transform.localPosition = g.gunnerRest[i] + new Vector3(0, 0, -0.025f * g.kick[Mathf.Min(i, g.kick.Length - 1)]);
            // A second with nothing to shoot: the gunners see to the belt, then settle again.
            if (!g.reloaded && idle > 1f)
            {
                g.reloaded = true;
                foreach (var man in g.gunners)
                    if (man != null) { man.Play("kneel_reload", 0.2f); g.reloadEnd = Now + man.Length("kneel_reload"); }
            }
            if (g.reloadEnd > 0f && (Now > g.reloadEnd || idle < 0.05f))
            {
                g.reloadEnd = -1f;
                foreach (var man in g.gunners) if (man != null) man.Play("kneel", 0.25f);
            }
        }

        // A mortar firing (from the tick): the tube is told where the round will fall, kicks, and the round is drawn
        // leaving its mouth. Returns the mouth as the tube is drawn now (for the flash), or `from` when nothing is drawn.
        public static Vector3 MortarFired(Structure s, Vector3 to, Vector3 from, out Vector3 axis)
        {
            axis = Vector3.up;
            var rig = Bench.Blind || s.go == null ? null : s.go.GetComponent<WorkRig>();
            if (rig == null || rig.mortar == null || rig.mortar.pivots[0] == null) return from;
            var m = rig.mortar;
            int i = m.next;
            m.next = (i + 1) % m.pivots.Length;
            Vector3 d = to - m.pivots[i].position;
            d.y = 0;
            m.wantYaw[i] = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            // Close in, the tube stands nearly upright; at full reach it leans to 45 degrees.
            m.wantPitch[i] = Mathf.Lerp(75f, 45f, Mathf.InverseLerp(15f, StructSpec.Of(StructType.Mortar).range, d.magnitude));
            m.recoil[i] = 1f;
            m.lastShot = Now;
            m.thrown = false;
            return GunKit.Mouth(m, i, out axis);
        }

        // Dresses a mortar round in flight: the simulation's shell is an empty object it flies; the round is drawn on
        // it, nose along its flight, starting at the tube's mouth and closing on the simulation's point in 0.2 s.
        public static void Round(Transform shell, Vector3 offset, Vector3 axis)
        {
            if (Bench.Blind || I == null || shell == null) return;
            var r = I.spareRounds.Count > 0 ? I.spareRounds.Pop() : GunKit.Round(I.transform, 1.2f);
            r.gameObject.SetActive(true);
            r.SetPositionAndRotation(shell.position + offset, Quaternion.LookRotation(axis));
            I.rounds.Add(new Flight { root = shell, round = r, offset = offset, axis = axis, last = shell.position });
        }

        void DrawRounds(float dt)
        {
            for (int i = rounds.Count - 1; i >= 0; i--)
            {
                var f = rounds[i];
                if (f.root == null || f.round == null)
                {
                    // Landed: put away for the next.
                    if (f.round != null) { f.round.gameObject.SetActive(false); spareRounds.Push(f.round); }
                    rounds.RemoveAt(i);
                    continue;
                }
                f.age += dt;
                Vector3 p = f.root.position, v = p - f.last;
                if (v.sqrMagnitude > 1e-6f) { f.axis = v.normalized; f.last = p; }
                float e = 1f - Mathf.Clamp01(f.age / 0.2f);
                f.round.SetPositionAndRotation(p + f.offset * (e * e), Quaternion.LookRotation(f.axis));
            }
        }

        void DrawMortar(Look k, MortarRig m, float dt)
        {
            float idle = Now - m.lastShot;
            for (int i = 0; i < m.pivots.Length; i++)
            {
                if (m.pivots[i] == null) return;
                // At rest it leans at 70 degrees the way it last fired (from the play camera, upright reads as a post).
                if (idle > 8f) m.wantPitch[i] = MortarRig.Rest;
                m.yaw[i] = Mathf.MoveTowardsAngle(m.yaw[i], m.wantYaw[i], 140f * dt);
                m.pitch[i] = Mathf.MoveTowards(m.pitch[i], m.wantPitch[i], 90f * dt);
                m.recoil[i] = Mathf.Max(0f, m.recoil[i] - dt / 0.25f);
                GunKit.PoseTube(m, i);
            }
            if (m.gunner != null && m.recoil[0] > 0.9f) m.gunner.transform.localPosition = new Vector3(-0.6f, 0, 0.25f) + new Vector3(-0.04f, 0, -0.04f) * m.recoil[0];
            // The loader drops the next round in just before it goes: his throw is timed to end as the tube fires.
            if (m.loader != null)
            {
                float len = m.loader.Length("throw"), fit = Mathf.Min(len, 1.1f);
                if (!m.thrown && idle < 12f && k.s.cooldown > 0f && k.s.cooldown < fit)
                {
                    m.thrown = true;
                    m.loader.Play("throw", 0.12f, len / fit);
                    m.shellInAt = Now + fit * 0.45f;
                    m.loaderBack = Now + fit + 0.1f;
                }
                if (m.loaderBack > 0f && Now >= m.loaderBack)
                {
                    m.loaderBack = -1f;
                    m.loader.Play("kneel", 0.3f);
                }
            }
            if (m.shellInAt > 0f && Now >= m.shellInAt)
            {
                m.shellInAt = -1f;
                Say(shellIn, m.pivots[0].position, 0.45f, 0.9f, 0.2f);
            }
        }

        // ---- building work ----------------------------------------------------------------------

        void Work(Look k, SiteModels.Raise r, float dt)
        {
            if (dt <= 0f) return;
            Vector3 at = k.s.pos;
            r.soundT -= dt;
            if (r.soundT <= 0f)
            {
                r.soundT = Random.Range(0.35f, 0.9f);
                float roll = Random.value;
                Say(roll < 0.55f ? nail : roll < 0.85f ? sledge : dig, at, 0.32f, 1f, 0.12f);
                if (Random.value < 0.05f) Say(saw, at, 0.22f, 1f, 3f);
                // A puff where a man is working.
                var man = r.workers.Length > 0 ? r.workers[Random.Range(0, r.workers.Length)] : null;
                if (man != null && dustTokens >= 1f)
                {
                    dustTokens -= 1f;
                    game.fx.Dust(man.transform.position + man.transform.forward * 0.7f + Vector3.up * 0.3f, 0.25f, 1, 0.7f, 0.5f);
                }
            }
            r.workT -= dt;
            if (r.workT <= 0f)
            {
                // The men go back to it every few seconds: a non-looping clip only plays again after another.
                r.workT = Random.Range(1.4f, 2.6f);
                for (int i = 0; i < r.workers.Length; i++)
                {
                    var man = r.workers[i];
                    if (man == null) continue;
                    bool kneel = i == 0;
                    man.Play(kneel ? "kneel" : "idle", 0.15f);
                    man.Play(kneel ? "kneel_reload" : "reload", 0.25f, Random.Range(0.85f, 1.15f));
                }
            }
        }

        // ---- damage -----------------------------------------------------------------------------

        void Damage(Look k, float dt)
        {
            var s = k.s;
            if (s.type == StructType.Barrel || s.type == StructType.Wire) return;
            k.hitCool -= dt;
            if (s.hp < k.lastHp - 0.01f && k.hitCool <= 0f && s.type != StructType.Wire && dt > 0f) Hit(k);
            k.lastHp = s.hp;
            if (k.shake > 0f)
            {
                k.shake -= dt;
                var t = k.go.transform;
                if (k.shake > 0f)
                {
                    Vector2 j = Random.insideUnitCircle * k.amp;
                    t.position = k.home + new Vector3(j.x, 0, j.y);
                }
                else t.position = k.home;
            }
            var w = s.works;
            if (w != null && !w.Done) return;
            float f = s.maxHp > 0f ? s.hp / s.maxHp : 1f;
            if (w != null || s.type == StructType.Fob)
            {
                // Buildings. Under half: sooted, greyer and darker, soot on the roof and one steady column of smoke that
                // reads from the play camera. Under a quarter: blacker still, and two or three tall fires on the roof.
                int st = f < 0.25f ? 2 : f < 0.5f ? 1 : 0;
                if (st != k.state)
                {
                    if (st > 0 || k.state > 0) Darken(k.go, st);
                    Soot(k, st);
                    k.state = st;
                }
                if (st == 0 || dt <= 0f || k.hot == null || k.hot.Length == 0) return;
                var t = k.go.transform;
                k.smokeT -= dt;
                if (k.smokeT <= 0f && smokeTokens >= 1f && k.column >= 0)
                {
                    smokeTokens -= 1f;
                    k.smokeT = st == 2 ? 0.4f : 0.55f;
                    game.fx.Column(t.TransformPoint(k.hot[k.column].p) + Vector3.up * 0.4f, st == 2 ? 4.6f : 3.6f, st == 2 ? 5.5f : 4.5f);
                }
                if (st < 2 || k.fires == null) return;
                for (int i = 0; i < k.fires.Length; i++)
                {
                    k.fireAt[i] -= dt;
                    if (k.fireAt[i] > 0f) continue;
                    k.fireAt[i] = Random.Range(0.3f, 0.45f);
                    Vector3 p = t.TransformPoint(k.hot[k.fires[i]].p);
                    game.fx.Flame(p + new Vector3(Random.Range(-0.3f, 0.3f), 0, Random.Range(-0.3f, 0.3f)), Random.Range(2.3f, 2.8f));
                    if (Random.value < 0.06f) game.sfx.Crackle(p);
                }
                return;
            }
            // Walls and gun pits: the bags lean and slump, then a third fall out; a hurt gun smokes. Not while its
            // bags are still dropping into place (where they stand then is not where they rest).
            int ws = f < 0.33f ? 2 : f < 0.66f ? 1 : 0;
            if (ws != k.state && !Landing.Contains(k.go))
            {
                Bags(k, ws);
                k.state = ws;
            }
            if (ws < 2 || dt <= 0f) return;
            bool gun = s.type == StructType.Nest || s.type == StructType.Mortar;
            k.smokeT -= dt;
            if (k.smokeT > 0f) return;
            k.smokeT = gun ? 1.5f : Random.Range(3f, 5f);
            if (smokeTokens < 1f || !gun && Random.value > 0.3f) return;
            smokeTokens -= 1f;
            game.fx.Smoke(s.pos + new Vector3(Random.Range(-0.4f, 0.4f), 0.8f, Random.Range(-0.4f, 0.4f)), gun ? 2.4f : 1.6f, gun ? 3.5f : 2.5f);
        }

        // A bite or a hit: a short shake, dust on the side it came from, a knock that sounds like what it struck.
        void Hit(Look k)
        {
            var s = k.s;
            bool big = s.works != null || s.type == StructType.Fob;
            k.hitCool = 0.25f;
            k.shake = big ? 0.12f : 0.08f;
            k.amp = big ? 0.06f : 0.035f;
            if (dustTokens >= 1f)
            {
                dustTokens -= 1f;
                int z = game.horde.FindNearest(s.pos.x, s.pos.z, k.radius + 5f, false);
                Vector3 dir = z >= 0 ? new Vector3(game.horde.px[z] - s.pos.x, 0, game.horde.pz[z] - s.pos.z) : new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f));
                dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
                game.fx.Dust(s.pos + dir * k.radius * 0.9f + Vector3.up * 0.5f, 0.4f, big ? 2 : 1, big ? 1.6f : 1f, 0.7f);
            }
            switch (s.type)
            {
                case StructType.Depot: case StructType.Armory: case StructType.Comms: case StructType.Motor: case StructType.Helipad:
                    Say(hitMetal, s.pos, 0.4f, 1f, 0.12f); break;
                case StructType.Barracks: case StructType.HQ: case StructType.Fob:
                    Say(hitWood, s.pos, 0.4f, 1f, 0.12f); break;
                case StructType.Nest: case StructType.Mortar:
                    Say(Random.value < 0.5f ? hitMetal : dig, s.pos, 0.28f, 1f, 0.15f); break;
                case StructType.Barrier:
                    Say(dig, s.pos, 0.25f, 0.7f, 0.15f); break;
                default:
                    Say(dig, s.pos, 0.22f, 1.1f, 0.15f); break;
            }
        }

        static bool IsBag(Transform t)
        {
            string n = t.name;
            return n.StartsWith("Sandbags") || n.StartsWith("Bags") || n.StartsWith("concrete_road_barrier") || n.StartsWith("Coil");
        }

        // Worn down: under two thirds every bag leans 15 to 25 degrees and sags into the ground; under a third about a
        // third of them are gone, side by side, so a gap shows, and the rest lean further.
        void Bags(Look k, int st)
        {
            if (k.bags == null)
            {
                if (st == 0) return;
                var t = k.go.transform;
                var list = new List<Transform>();
                for (int i = 0; i < t.childCount; i++) if (IsBag(t.GetChild(i))) list.Add(t.GetChild(i));
                k.bags = list.ToArray();
                k.bagPos = new Vector3[k.bags.Length];
                k.bagScale = new Vector3[k.bags.Length];
                k.bagRot = new Quaternion[k.bags.Length];
                for (int i = 0; i < k.bags.Length; i++) { k.bagPos[i] = k.bags[i].localPosition; k.bagScale[i] = k.bags[i].localScale; k.bagRot[i] = k.bags[i].localRotation; }
            }
            if (st > 0) Unmerge(k);
            int n = k.bags.Length;
            for (int i = 0; i < n; i++)
            {
                var b = k.bags[i];
                if (b == null) continue;
                b.gameObject.SetActive(true);
                b.localPosition = k.bagPos[i];
                b.localScale = k.bagScale[i];
                b.localRotation = k.bagRot[i];
            }
            if (st == 0 || n == 0) return;
            int gone = st < 2 || n < 2 ? 0 : Mathf.Max(1, Mathf.RoundToInt(n * 0.3f)), from = Random.Range(0, n);
            for (int i = 0; i < n; i++)
            {
                var b = k.bags[i];
                if (b == null) continue;
                if ((i - from + n) % n < gone) { b.gameObject.SetActive(false); continue; }
                float lean = st == 2 ? Random.Range(20f, 30f) : Random.Range(15f, 25f);
                // Slumped over forwards or back along its length, rolled a little, never straight up.
                b.localRotation = k.bagRot[i] * Quaternion.Euler(lean * (Random.value < 0.6f ? 1f : -1f), Random.Range(-8f, 8f), Random.Range(-6f, 6f));
                b.localPosition = k.bagPos[i] + Vector3.down * (st == 2 ? Random.Range(0.2f, 0.3f) : Random.Range(0.12f, 0.22f));
                if (st == 2) b.localScale = Vector3.Scale(k.bagScale[i], new Vector3(1f, 0.8f, 1f));
            }
        }

        // ---- one mesh while it stands whole ------------------------------------------------------

        static readonly Dictionary<string, Mesh> mergedMeshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material[]> mergedMats = new Dictionary<string, Material[]>();

        // A gun pit has landed (the end of its drop-in): its sandbags, case, tripod and ready rounds, which do not move
        // while it stands whole, are drawn as one mesh with one draw per material (built once for each kind and level,
        // in the pit's own space), and their own renderers are switched off. They are switched back on (Unmerge) the
        // moment it is worn down, or falls, so each bag can sag and spill by itself.
        public static void Settle(GameObject go, string key)
        {
            if (Bench.Blind || I == null || go == null || key == null) return;
            var root = go.transform;
            var keep = new List<MeshRenderer>();
            var groups = new List<Material>();
            var parts = new List<List<CombineInstance>>();
            bool built = mergedMeshes.ContainsKey(key);
            var inv = root.worldToLocalMatrix;
            for (int c = 0; c < root.childCount; c++)
            {
                var child = root.GetChild(c);
                string n = child.name;
                if (!(IsBag(child) || n.StartsWith("weapons_case") || n == "Tripod" || n == "Rounds")) continue;
                // A prop with levels of detail: every level is hidden, the middle one (a small thing seen from above) is
                // the one merged.
                var lod = child.GetComponent<LODGroup>();
                Renderer[] use = null;
                if (lod != null) { var levels = lod.GetLODs(); if (levels.Length > 0) use = levels[Mathf.Min(1, levels.Length - 1)].renderers; }
                foreach (var mr in child.GetComponentsInChildren<MeshRenderer>(false))
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mr.enabled) continue;
                    if (!mf.sharedMesh.isReadable) continue;
                    keep.Add(mr);
                    if (built || use != null && System.Array.IndexOf(use, mr) < 0) continue;
                    var mats = mr.sharedMaterials;
                    for (int sub = 0; sub < mf.sharedMesh.subMeshCount && sub < mats.Length; sub++)
                    {
                        int g = groups.IndexOf(mats[sub]);
                        if (g < 0) { groups.Add(mats[sub]); parts.Add(new List<CombineInstance>()); g = groups.Count - 1; }
                        parts[g].Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = sub, transform = inv * mr.transform.localToWorldMatrix });
                    }
                }
            }
            if (keep.Count < 2) return;
            if (!built)
            {
                var pieces = new CombineInstance[groups.Count];
                for (int g = 0; g < groups.Count; g++)
                {
                    var one = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    one.CombineMeshes(parts[g].ToArray(), true, true);
                    pieces[g] = new CombineInstance { mesh = one, transform = Matrix4x4.identity };
                }
                var m = new Mesh { name = "Merged" + key, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.CombineMeshes(pieces, false, false);
                foreach (var p in pieces) Destroy(p.mesh);
                m.UploadMeshData(true);
                mergedMeshes[key] = m;
                mergedMats[key] = groups.ToArray();
            }
            var whole = new GameObject("Merged");
            whole.transform.SetParent(root, false);
            whole.AddComponent<MeshFilter>().sharedMesh = mergedMeshes[key];
            var r = whole.AddComponent<MeshRenderer>();
            r.sharedMaterials = mergedMats[key];
            foreach (var mr in keep) mr.enabled = false;
            var look = I.LookOf(go);
            if (look != null) { look.merged = r; look.parts = keep.ToArray(); }
            else { var tag = go.AddComponent<MergedTag>(); tag.merged = r; tag.parts = keep.ToArray(); }
        }

        // What Settle hid, while no Look has been made for it yet.
        class MergedTag : MonoBehaviour { public MeshRenderer merged; public MeshRenderer[] parts; }

        Look LookOf(GameObject go)
        {
            foreach (var kv in looks) if (kv.Value.go == go) return kv.Value;
            return null;
        }

        static void Unmerge(Look k)
        {
            if (k.merged == null && k.go != null)
            {
                var tag = k.go.GetComponent<MergedTag>();
                if (tag != null) { k.merged = tag.merged; k.parts = tag.parts; Destroy(tag); }
            }
            if (k.merged == null) return;
            foreach (var mr in k.parts) if (mr != null) mr.enabled = true;
            Destroy(k.merged.gameObject);
            k.merged = null;
            k.parts = null;
        }

        static void Unmerge(GameObject go)
        {
            var tag = go.GetComponent<MergedTag>();
            if (tag != null)
            {
                foreach (var mr in tag.parts) if (mr != null) mr.enabled = true;
                if (tag.merged != null) Destroy(tag.merged.gameObject);
                Destroy(tag);
            }
            var k = I != null ? I.LookOf(go) : null;
            if (k != null) Unmerge(k);
        }

        // Every lit surface under it sooted: state 1 greyer and a third darker, state 2 under half as bright and nearly
        // grey (a dark tent only darkened would look the same as before). 0 puts it back. The men on it and the lamp
        // keep their own; the soot patches have their own colour.
        void Darken(GameObject go, int st) { Darken(go, st == 2 ? 0.45f : st == 1 ? 0.66f : 1f, st == 2 ? 0.7f : st == 1 ? 0.45f : 0f); }

        void Darken(GameObject go, float mul, float grey = 0f)
        {
            if (block == null) return;
            go.GetComponentsInChildren(true, renderers);
            foreach (var r in renderers)
            {
                if (r.name == "Lens" || r.name == "Soot" || r.GetComponentInParent<SoldierActor>() != null) continue;
                r.GetSharedMaterials(mats);
                for (int i = 0; i < mats.Count; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.HasProperty(BaseColor)) continue;
                    if (mul >= 0.999f) { r.SetPropertyBlock(clear, i); continue; }
                    Color c = m.GetColor(BaseColor);
                    // Towards a warm soot grey as well as darker, so a textured surface (whose colour is mostly its
                    // texture) still loses its colour.
                    float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    Color g = new Color(lum * 0.9f, lum * 0.86f, lum * 0.8f);
                    c = Color.Lerp(c, g, grey);
                    block.Clear();
                    block.SetColor(BaseColor, new Color(c.r * mul, c.g * mul * 0.97f, c.b * mul * 0.92f, c.a));
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        static Mesh sootMesh;
        static Material sootMat;

        // Black soot on the roof where it burns, laid on the roof's own slope; gone again if it is repaired. One shared
        // mesh and material, a handful of patches on a hurt building only.
        void Soot(Look k, int st)
        {
            foreach (var g in k.soot) if (g != null) Destroy(g);
            k.soot.Clear();
            if (st == 0) { k.fires = null; k.column = -1; return; }
            var t = k.go.transform;
            if (k.hot == null) k.hot = Roofs(t);
            if (k.hot.Length == 0) return;
            if (sootMesh == null)
            {
                sootMesh = MeshGen.GroundQuad(1f);
                sootMat = Mats.Decal(TexGen.Splatter(131), new Color(0.03f, 0.028f, 0.025f, 0.92f));
            }
            if (k.column < 0) k.column = Random.Range(0, k.hot.Length);
            int patches = st == 2 ? 5 : 3;
            for (int i = 0; i < patches; i++)
            {
                var spot = k.hot[i == 0 ? k.column : Random.Range(0, k.hot.Length)];
                var go = new GameObject("Soot");
                go.transform.SetParent(t, false);
                // Flat roofs take a wide patch; a sloped or curved one a smaller patch, so it does not stand off it.
                float size = spot.n.y > 0.95f ? Random.Range(1.8f, 3f) : Random.Range(1.1f, 1.6f);
                go.transform.localPosition = spot.p + spot.n * 0.04f;
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, spot.n) * Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                go.transform.localScale = new Vector3(size, 1f, size);
                go.AddComponent<MeshFilter>().sharedMesh = sootMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = sootMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                k.soot.Add(go);
            }
            if (st == 2)
            {
                // Two or three fires, apart from each other where the roof allows.
                int n = Mathf.Min(k.hot.Length, Random.Range(2, 4));
                k.fires = new int[n];
                k.fireAt = new float[n];
                for (int i = 0; i < n; i++)
                {
                    int best = Random.Range(0, k.hot.Length);
                    float far = -1f;
                    for (int tries = 0; tries < 8; tries++)
                    {
                        int c = Random.Range(0, k.hot.Length);
                        float near = float.MaxValue;
                        for (int j = 0; j < i; j++) near = Mathf.Min(near, (k.hot[c].p - k.hot[k.fires[j]].p).sqrMagnitude);
                        if (near > far) { far = near; best = c; }
                    }
                    k.fires[i] = best;
                    k.fireAt[i] = Random.Range(0f, 0.4f);
                }
            }
            else k.fires = null;
        }

        // Points on the roofs of a building, in its own space, with the way the roof faces there: the upward faces of
        // its meshes, high on it, that are part of a real surface. Nothing thin (a flag pole, a ladder rung, a gate's
        // beam, a flag, a hoist rope: a face under about 0.35 m across) and nothing alone (the top of an aerial): a
        // spot counts only where at least 0.8 square metres of roof lie within about a metre of it. Picked once.
        static Spot[] Roofs(Transform t)
        {
            var found = new List<Spot>();
            var inv = Matrix4x4.TRS(t.position, t.rotation, Vector3.one).inverse;
            float top = 0f;
            var cells = new Dictionary<long, float>();
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(false))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || mf.name == "Lens" || mf.name == "Soot" || mf.name == "Merged" || mf.name.StartsWith("Scaffold") || mf.GetComponentInParent<SoldierActor>() != null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                if (mr.bounds.size.x * mr.bounds.size.z < 0.6f) continue;
                var m = inv * mf.transform.localToWorldMatrix;
                if (mesh.isReadable && mesh.vertexCount < 80000)
                {
                    var v = mesh.vertices;
                    var nrm = mesh.normals;
                    bool hasN = nrm.Length == v.Length;
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    {
                        var tri = mesh.GetTriangles(sub);
                        for (int i = 0; i + 2 < tri.Length; i += 3)
                        {
                            Vector3 a = m.MultiplyPoint3x4(v[tri[i]]), b = m.MultiplyPoint3x4(v[tri[i + 1]]), c = m.MultiplyPoint3x4(v[tri[i + 2]]);
                            Vector3 cr = Vector3.Cross(b - a, c - a);
                            float area = cr.magnitude * 0.5f;
                            if (area < 1e-4f) continue;
                            Vector3 n = cr / (area * 2f);
                            if (hasN && Vector3.Dot(n, m.MultiplyVector(nrm[tri[i]] + nrm[tri[i + 1]] + nrm[tri[i + 2]])) < 0f) n = -n;
                            if (n.y < 0.5f) continue; // a tent roof slopes at about 50 degrees
                            float edge = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (a - c).magnitude));
                            Vector3 mid = (a + b + c) / 3f;
                            if (mid.y < 0.6f) continue;
                            // A long sliver (the top of a beam or a pole) is no roof, however long.
                            if (area > 0.02f && 2f * area / edge < 0.35f) continue;
                            found.Add(new Spot { p = mid, n = n, area = area });
                            long key = Key(mid);
                            cells.TryGetValue(key, out float have);
                            cells[key] = have + area;
                            top = Mathf.Max(top, mid.y);
                        }
                    }
                }
                else
                {
                    // A model whose mesh cannot be read (a tent, a shed): points over the middle of its top, if it is big.
                    var b = mesh.bounds;
                    if (mr.bounds.size.x * mr.bounds.size.z < 4f) continue;
                    for (int u = -1; u <= 1; u++)
                        for (int w = -1; w <= 1; w++)
                        {
                            Vector3 p = m.MultiplyPoint3x4(b.center + new Vector3(b.extents.x * 0.4f * u, b.extents.y, b.extents.z * 0.4f * w));
                            found.Add(new Spot { p = p, n = Vector3.up, area = 1f });
                            long key = Key(p);
                            cells.TryGetValue(key, out float have);
                            cells[key] = have + 1f;
                            top = Mathf.Max(top, p.y);
                        }
                }
            }
            // Keep the ones high on it and with roof round them, then pick up to twelve, the bigger faces likelier.
            var good = new List<Spot>();
            float sum = 0f;
            foreach (var sp in found)
            {
                if (sp.p.y < top * 0.35f) continue;
                float around = 0f;
                int cx = Mathf.FloorToInt(sp.p.x), cz = Mathf.FloorToInt(sp.p.z), cy = Mathf.FloorToInt(sp.p.y * 2f);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dy = -1; dy <= 1; dy++)
                            if (cells.TryGetValue(Key(cx + dx, cy + dy, cz + dz), out float a)) around += a;
                if (around < 0.8f) continue;
                good.Add(sp);
                sum += Mathf.Sqrt(sp.area);
            }
            var pick = new Spot[Mathf.Min(12, good.Count)];
            for (int i = 0; i < pick.Length; i++)
            {
                float r = Random.value * sum;
                int j = 0;
                for (; j < good.Count - 1; j++) { r -= Mathf.Sqrt(good[j].area); if (r <= 0f) break; }
                pick[i] = good[j];
            }
            return pick;
        }

        static long Key(Vector3 p) { return Key(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y * 2f), Mathf.FloorToInt(p.z)); }
        static long Key(int x, int y, int z) { return ((long)(x + 4096) << 32) | ((long)(y + 512) << 16) | (long)(z + 4096 & 0xffff); }

        // ---- falling ----------------------------------------------------------------------------

        // Destroyed (by the horde, `wreck`) or taken down by its own side: instead of vanishing, the structure's object
        // is taken over by the draw, which brings it down and leaves a wreck for a while. The structure itself is already
        // gone from the fight. Returns false when nothing is drawn (the bench), so the caller destroys it as before.
        public static bool Fall(Game g, Structure s, bool wreck)
        {
            if (Bench.Blind || I == null || s.go == null) return false;
            if (I.game != g) return false;
            var go = s.go;
            s.go = null;
            I.StartCoroutine(I.Collapse(s, go, wreck));
            return true;
        }

        // A new piece put down where a wreck lies clears it.
        public static void ClearAt(Vector3 p, float hx, float hz)
        {
            if (I == null) return;
            for (int i = I.wrecks.Count - 1; i >= 0; i--)
            {
                var w = I.wrecks[i];
                if (Mathf.Abs(w.pos.x - p.x) > hx + w.hx || Mathf.Abs(w.pos.z - p.z) > hz + w.hz) continue;
                if (w.go != null) Destroy(w.go);
                if (w.debris != null) Destroy(w.debris);
                I.wrecks.RemoveAt(i);
            }
        }

        // A sandbag landing as a wall goes up.
        public static void BagDown(Game g, Vector3 p)
        {
            if (I == null || I.game != g) return;
            if (I.dustTokens >= 1f) { I.dustTokens -= 1f; g.fx.Dust(p + Vector3.up * 0.15f, 0.35f, 1, 0.8f, 0.5f); }
            I.Say(Random.value < 0.5f ? dig : heavy, p, 0.3f, 1f, 0.05f);
        }

        Vector3 Away(Vector3 p, float reach)
        {
            int z = game.horde.FindNearest(p.x, p.z, reach, false);
            Vector3 d = z >= 0 ? new Vector3(p.x - game.horde.px[z], 0, p.z - game.horde.pz[z]) : Vector3.zero;
            if (d.sqrMagnitude < 0.01f) { Vector2 r = Random.insideUnitCircle.normalized; d = new Vector3(r.x, 0, r.y); }
            return d.normalized;
        }

        IEnumerator Collapse(Structure s, GameObject go, bool wreck)
        {
            var root = go.transform;
            // Back where it stood if it was mid-shake, and in its separate pieces again, each to fall by itself.
            if (looks.TryGetValue(s, out Look k) && k.go == go) root.position = k.home;
            Unmerge(go);
            var rig = go.GetComponent<WorkRig>();
            // The men on it go down with it; when it is taken down by its own side they have already left.
            if (rig != null)
            {
                foreach (var man in rig.crew)
                {
                    if (man == null) continue;
                    if (!wreck) { Destroy(man.gameObject); continue; }
                    man.transform.SetParent(root, true);
                    man.Die();
                }
                rig.crew.Clear();
            }
            bool big = s.works != null || s.type == StructType.Fob || s.type == StructType.HQ;
            Vector3 away = Away(s.pos, 14f);
            if (big) yield return Topple(s, root, away, wreck);
            else yield return Spill(s, root, away);
        }

        // A wall or gun pit: its bags tumble flat and spread, the gun goes over on its side, its tripod with it.
        IEnumerator Spill(Structure s, Transform root, Vector3 away)
        {
            var axis = Vector3.Cross(Vector3.up, away);
            int n = root.childCount;
            var parts = new Transform[n];
            var p0 = new Vector3[n]; var p1 = new Vector3[n];
            var r0 = new Quaternion[n]; var r1 = new Quaternion[n];
            var s0 = new Vector3[n]; var s1 = new Vector3[n];
            var wait = new float[n];
            int kept = 0;
            for (int i = 0; i < n; i++)
            {
                var c = root.GetChild(i);
                parts[i] = c;
                p0[i] = p1[i] = c.position;
                r0[i] = r1[i] = c.rotation;
                s0[i] = s1[i] = c.localScale;
                wait[i] = Random.Range(0f, 0.15f);
                if (c.GetComponent<SoldierActor>() != null || c.name == "Merged") { parts[i] = null; continue; }
                if (IsBag(c))
                {
                    if (c.name.StartsWith("concrete_road_barrier"))
                    {
                        // A concrete block is shoved over and sinks a little.
                        p1[i] = c.position + away * 0.4f + Vector3.down * 0.25f;
                        r1[i] = Quaternion.AngleAxis(Random.Range(22f, 34f), axis) * c.rotation;
                    }
                    else if (c.name.StartsWith("Coil"))
                    {
                        p1[i] = new Vector3(c.position.x, 0f, c.position.z);
                        s1[i] = Vector3.Scale(c.localScale, new Vector3(1f, 0.35f, 1f));
                    }
                    else if (kept < 3 && c.gameObject.activeSelf)
                    {
                        // Knocked flat, a little way off, at any angle.
                        kept++;
                        p1[i] = new Vector3(c.position.x, 0f, c.position.z) + away * Random.Range(0.1f, 0.6f) + new Vector3(Random.Range(-0.3f, 0.3f), 0, Random.Range(-0.3f, 0.3f));
                        r1[i] = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                        s1[i] = new Vector3(Mathf.Min(1f, c.localScale.x) * 0.9f, c.localScale.y * 0.5f, c.localScale.z);
                    }
                    else s1[i] = Vector3.zero;
                    continue;
                }
                // Anything that stood up (the gun, its tripod, a mortar tube, a case, the ready rounds) goes over.
                float tip = c.name == "Mount" || c.name == "Tripod" || c.name == "Tube" ? Random.Range(65f, 85f) : Random.Range(15f, 40f);
                r1[i] = Quaternion.AngleAxis(tip, axis) * c.rotation;
                p1[i] = new Vector3(c.position.x, Mathf.Min(c.position.y, 0.25f), c.position.z) + away * Random.Range(0.2f, 0.5f);
            }
            game.fx.Dust(s.pos + Vector3.up * 0.4f, 1f, 5, 1.4f, 0.9f);
            bool gun = s.type == StructType.Nest || s.type == StructType.Mortar;
            if (gun) { Say(breakMetal, s.pos, 0.5f, 1.2f, 0.3f); Say(hitMetal, s.pos, 0.5f, 0.8f, 0.1f); }
            else if (s.type == StructType.Barrier) { if (game.sfx.stone != null) game.sfx.Play(game.sfx.stone, s.pos, 0.6f, Random.Range(1.1f, 1.3f), 0.08f); }
            else Say(breakWood, s.pos, 0.35f, 0.8f, 0.15f);
            float t = 0f;
            const float dur = 0.5f;
            while (t < dur + 0.15f)
            {
                if (root == null) yield break;
                t += frameDt;
                for (int i = 0; i < n; i++)
                {
                    var c = parts[i];
                    if (c == null) continue;
                    float k = Mathf.Clamp01((t - wait[i]) / dur), e = k * k;
                    c.SetPositionAndRotation(Vector3.Lerp(p0[i], p1[i], e), Quaternion.Slerp(r0[i], r1[i], e));
                    c.localScale = Vector3.Lerp(s0[i], s1[i], e);
                }
                yield return null;
            }
            if (root == null) yield break;
            game.fx.Dust(s.pos + Vector3.up * 0.2f, 1.2f, 4, 1.6f, 1.1f);
            game.fx.Scorch(s.pos, gun ? 2.4f : 1.6f);
            wrecks.Add(new Wreck { go = root.gameObject, pos = s.pos, hx = 1.3f, hz = 1.3f, until = Now + 30f, wave = game.wave, sink = 1.2f, big = false });
        }

        // A building: it shudders, leans away from what brought it down and sinks most of the way into its own dust;
        // then junk lies about the footprint, scorched, for a while. Taken down by its own side, it simply goes down.
        IEnumerator Topple(Structure s, Transform root, Vector3 away, bool wreck)
        {
            var w = s.works;
            if (w != null)
            {
                if (w.scaffold != null) Destroy(w.scaffold.gameObject);
                if (w.addonScaffold != null) Destroy(w.addonScaffold.gameObject);
            }
            var rig = root.GetComponent<WorkRig>();
            if (rig != null)
            {
                foreach (var r in new[] { rig.raise, rig.addon })
                    if (r != null && r.site != null) Destroy(r.site);
            }
            float h = Mathf.Max(2f, Tall(root));
            float hx = w != null ? w.w * MapGrid.Cell * 0.5f : Mathf.Sqrt(s.cells.Count) * MapGrid.Cell * 0.5f;
            float hz = w != null ? w.h * MapGrid.Cell * 0.5f : hx;
            var axis = Vector3.Cross(Vector3.up, away);
            var start = root.rotation;
            Vector3 home = root.position;
            float tilt = wreck ? Random.Range(5f, 10f) : 0f, depth = wreck ? h * 0.6f : h + 0.5f, dur = wreck ? 1.2f : 1.4f;
            Darken(root.gameObject, wreck ? 0.5f : 0.8f);
            bool metal = s.type != StructType.Barracks && s.type != StructType.Fob && s.type != StructType.HQ;
            if (game.sfx.collapse != null) game.sfx.Play(game.sfx.collapse, s.pos, wreck ? 0.8f : 0.5f, 1.1f);
            if (metal) { Say(breakMetal, s.pos, 0.7f); Say(hitMetal, s.pos, 0.6f, 0.7f, 0.1f); }
            else Say(breakWood, s.pos, 0.6f, 0.85f, 0.1f);
            if (wreck && game.sfx.stone != null) game.sfx.Play(game.sfx.stone, s.pos, 0.6f, 0.9f);
            if (wreck) game.rig.Shake(0.35f, s.pos);
            float t = 0f, puff = 0f;
            while (t < dur)
            {
                if (root == null) yield break;
                float dt = frameDt;
                t += dt;
                float k = Mathf.Clamp01(t / dur), e = k * k;
                root.SetPositionAndRotation(home + Vector3.down * depth * e, Quaternion.AngleAxis(tilt * e, axis) * start);
                puff -= dt;
                if (puff <= 0f && dt > 0f)
                {
                    puff = 0.12f;
                    for (int i = 0; i < 3; i++)
                        game.fx.Dust(s.pos + new Vector3(Random.Range(-hx, hx), Random.Range(0.3f, h * (1f - k) + 0.5f), Random.Range(-hz, hz)), 1.2f, 1, Random.Range(3f, 6f), Random.Range(1.8f, 3f));
                }
                yield return null;
            }
            if (root == null) yield break;
            game.fx.Dust(s.pos + Vector3.up * 0.5f, Mathf.Max(hx, hz) * 0.8f, 10, 4f, 2.4f);
            if (!wreck) { Destroy(root.gameObject); yield break; }
            // Junk across the footprint, a scorch or two, and smoke going up for a while.
            var debris = new GameObject("Debris").transform;
            debris.SetParent(root.parent, false);
            debris.position = s.pos;
            // What stood is gone into the ground: a model sunk part-way shows its open insides and stray posts, so it is
            // hidden whole (the men who fell with it stay) and a heap of its own sheets and boards lies in its place.
            Rubble(root, debris, hx, hz);
            string[] junk = { "junk_heap", "old_tyre", "cardboard_box_01", "wooden_military_crate", "junk_heap", "cardboard_box_01", "old_tyre" };
            int count = Mathf.Clamp(Mathf.RoundToInt(hx * hz / 8f), 3, junk.Length);
            for (int i = 0; i < count; i++)
            {
                var pf = EnvLibrary.Model(junk[i]);
                if (pf == null) continue;
                var o = Instantiate(pf, debris);
                o.transform.localPosition = new Vector3(Random.Range(-hx, hx) * 0.7f, 0, Random.Range(-hz, hz) * 0.7f);
                o.transform.localRotation = Quaternion.Euler(junk[i] == "wooden_military_crate" ? Random.Range(10f, 25f) : 0f, Random.Range(0f, 360f), 0);
                o.transform.localScale = Vector3.one * Random.Range(1f, 1.3f);
            }
            for (int i = 0; i < 2; i++) game.fx.Scorch(s.pos + new Vector3(Random.Range(-hx, hx) * 0.5f, 0, Random.Range(-hz, hz) * 0.5f), Mathf.Max(hx, hz) * 0.9f);
            wrecks.Add(new Wreck { go = root.gameObject, debris = debris.gameObject, pos = s.pos, hx = hx, hz = hz, until = Now + 30f, wave = game.wave, sink = h, big = true });
        }

        // Its walls and roofs fallen in: a dozen sheets and boards of its own materials lying broken across the
        // footprint at any angle, half in the ground, one mesh (a draw per material, three at most).
        void Rubble(Transform root, Transform debris, float hx, float hz)
        {
            var use = new List<Material>();
            float best = 0f;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r.GetComponentInParent<SoldierActor>() != null) continue;
                float size = r.bounds.size.x * r.bounds.size.z;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || use.Contains(m) || use.Count >= 3 || m.name.Contains("Unlit")) continue;
                    if (size > best) { use.Insert(0, m); best = size; } else use.Add(m);
                }
                r.enabled = false;
            }
            if (use.Count == 0) return;
            var mb = new MeshBuilder { metric = true };
            mb.Reserve(use.Count);
            int count = Mathf.Clamp(Mathf.RoundToInt(hx * hz / 2.5f), 8, 16);
            for (int i = 0; i < count; i++)
            {
                Vector3 at = new Vector3(Random.Range(-hx, hx) * 0.75f, Random.Range(0.05f, 0.35f), Random.Range(-hz, hz) * 0.75f);
                bool heap = i < 3;
                Vector3 size = heap ? new Vector3(Random.Range(1.4f, 2.4f), Random.Range(0.4f, 0.8f), Random.Range(1.2f, 2f))
                                    : new Vector3(Random.Range(1.2f, 3f), Random.Range(0.05f, 0.12f), Random.Range(0.7f, 2.2f));
                var q = Quaternion.Euler(Random.Range(-30f, 30f), Random.Range(0f, 360f), Random.Range(-30f, 30f) * (heap ? 0.3f : 1f));
                mb.Box(at, size, q, i % use.Count);
            }
            var go = new GameObject("Rubble");
            go.transform.SetParent(debris, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.Build("Rubble");
            go.AddComponent<MeshRenderer>().sharedMaterials = use.ToArray();
            go.AddComponent<RubbleMesh>();
            Darken(go, 0.5f, 0.5f);
        }

        // Frees the heap's own mesh with it.
        class RubbleMesh : MonoBehaviour
        {
            void OnDestroy() { var f = GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null) Destroy(f.sharedMesh); }
        }

        static float Tall(Transform t)
        {
            float top = 0f;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(false))
                if (r.GetComponentInParent<SoldierActor>() == null) top = Mathf.Max(top, r.bounds.max.y - t.position.y);
            return top;
        }

        // Wrecks stay 30 s, or until the next wave starts, then sink away.
        void DrawWrecks(float dt)
        {
            for (int i = wrecks.Count - 1; i >= 0; i--)
            {
                var w = wrecks[i];
                if (w.go == null && w.debris == null) { wrecks.RemoveAt(i); continue; }
                if (w.big && !w.going && dt > 0f && Now < w.until - 18f)
                {
                    w.smokeT -= dt;
                    if (w.smokeT <= 0f && smokeTokens >= 1f)
                    {
                        smokeTokens -= 1f;
                        w.smokeT = Random.Range(1.2f, 2f);
                        game.fx.Smoke(w.pos + new Vector3(Random.Range(-w.hx, w.hx) * 0.5f, 1f, Random.Range(-w.hz, w.hz) * 0.5f), 5f, 5f);
                    }
                }
                if (!w.going && (Now > w.until || game.wave != w.wave)) w.going = true;
                if (!w.going) continue;
                float before = w.goneT;
                w.goneT += dt;
                const float dur = 2.5f;
                float a = Mathf.SmoothStep(0f, 1f, before / dur), b = Mathf.SmoothStep(0f, 1f, w.goneT / dur), d = (b - a) * w.sink;
                if (w.go != null) w.go.transform.position += Vector3.down * d;
                if (w.debris != null) w.debris.transform.position += Vector3.down * d * 0.6f;
                if (w.goneT < dur) continue;
                if (w.go != null) Destroy(w.go);
                if (w.debris != null) Destroy(w.debris);
                wrecks.RemoveAt(i);
            }
        }
    }
}
