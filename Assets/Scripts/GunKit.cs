using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // One machine gun on a tripod, drawn: the mount that turns, a cradle per barrel that kicks back, where each barrel
    // ends (in the mount's own space, at rest), the men on it. Everything here is for the picture: the tick only tells
    // it where the last shot went (WorksView.NestShot), and nothing in the fight reads it back.
    public class GunRig
    {
        public Transform mount;
        public Transform[] cradles;
        public Vector3[] rest, tips;
        public float[] kick;
        public SoldierActor[] gunners;
        public Vector3[] gunnerRest;
        // The way the gun was last told to point, the way it is drawn pointing, the way it looks when idle (world yaw).
        public float aim, drawn, front, lastShot = -99f, phase, reloadEnd = -1f;
        public bool hasAim, reloaded = true;
        public int next, shots, heard;
    }

    // A mortar pit, drawn: per tube a yaw pivot, a pitch, a tube that slides back on firing, an A-frame bipod (two
    // legs, the spreader between them, the elevating screw up to the collar).
    public class MortarRig
    {
        public Transform[] pivots, pitches, slides, legs, braces, screws;
        public float[] yaw, pitch, wantYaw, wantPitch, recoil;
        public float front, lastShot = -99f, shellInAt = -1f, loaderBack = -1f;
        public bool thrown = true;
        public int next;
        public SoldierActor gunner, loader;
        // At rest it leans at 62 degrees the way it last fired: steeper reads as a post from the play camera.
        public const float Length = 1.25f, Collar = 0.62f, Rest = 62f;
        // Where the bipod's feet stand (pivot space, either side): wide and ahead of the plate.
        public static readonly Vector3 Foot = new Vector3(0.36f, 0.02f, 0.64f);
        public static readonly Vector3 PitchAt = new Vector3(0, 0.12f, -0.12f);
    }

    // The drawn parts of one defence or building that the draw pass moves (WorksView). Data only: no Update of its own.
    public class WorkRig : MonoBehaviour
    {
        public GunRig[] guns = new GunRig[0];
        public int nextGun;
        public MortarRig mortar;
        public SiteModels.Raise raise, addon;
        // Everyone standing on it, who falls when it does.
        public readonly List<SoldierActor> crew = new List<SoldierActor>();
        // The command post's sentries (turning to look about) and its beacon's lens.
        public SoldierActor[] sentries = new SoldierActor[0];
        public float[] sentryYaw = new float[0];
        public Renderer lens;
        public int level;
        public bool post;
    }

    // Builds the crewed guns: an MG on a tripod in a horseshoe of sandbags, a mortar tube with its baseplate and bipod,
    // and the round it fires. Meshes are built once and shared; materials come from the shared cache.
    public static class GunKit
    {
        static Mesh tripod, receiver, bar, plate, tube, collar, unit, shell, shellRack, lampCage, lampLens;
        static Material metal, olive, shellMat, brass, tubeMat, bore;
        static Bounds rifleBounds;
        static bool rifleKnown;
        public const float MountY = 0.84f, RifleScale = 1.45f;

        static void Init()
        {
            if (metal != null) return;
            metal = Mats.Lit(new Color(0.16f, 0.17f, 0.17f), 0.45f);
            olive = Mats.Lit(new Color(0.30f, 0.33f, 0.2f), 0.2f);
            shellMat = Mats.Lit(new Color(0.33f, 0.36f, 0.22f), 0.35f);
            brass = Mats.Lit(new Color(0.42f, 0.36f, 0.2f), 0.55f);
            // The tube a lighter, greener drab than the dark plate and legs, so its shape reads against them; the bore black.
            tubeMat = Mats.Lit(new Color(0.27f, 0.31f, 0.18f), 0.3f);
            bore = Mats.Lit(new Color(0.03f, 0.03f, 0.03f), 0f);
        }

        public static Material Metal { get { Init(); return metal; } }

        // A strut from one point to another.
        static void Beam(MeshBuilder mb, Vector3 a, Vector3 b, float t, int sub = 0)
        {
            Vector3 d = b - a;
            mb.Box((a + b) * 0.5f, new Vector3(t, d.magnitude, t), Quaternion.FromToRotation(Vector3.up, d), sub);
        }

        static GameObject Part(Transform parent, string name, Mesh m, Vector3 at, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        public static Mesh Unit()
        {
            if (unit != null) return unit;
            var mb = new MeshBuilder();
            mb.Box(Vector3.zero, Vector3.one);
            return unit = mb.Build("UnitBox");
        }

        // The rifle model's extent in its own space, so the gun sits on its cradle and the flash comes from its muzzle.
        static Bounds RifleBounds(GameObject prefab)
        {
            if (rifleKnown) return rifleBounds;
            rifleKnown = true;
            rifleBounds = new Bounds(new Vector3(0, 0.05f, 0.1f), new Vector3(0.06f, 0.18f, 0.75f));
            if (prefab == null) return rifleBounds;
            bool any = false;
            var root = prefab.transform.worldToLocalMatrix;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var m = root * mf.transform.localToWorldMatrix;
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (!any) { rifleBounds = new Bounds(p, Vector3.zero); any = true; }
                    else rifleBounds.Encapsulate(p);
                }
            }
            return rifleBounds;
        }

        // ---- the machine gun -------------------------------------------------------------------

        static void MgMeshes()
        {
            if (tripod != null) return;
            // Three legs splayed from the head, a head, two ammunition cans by the gunner's knee.
            var mb = new MeshBuilder();
            mb.Reserve(2);
            float h = MountY - 0.05f;
            Vector3 head = new Vector3(0, h, 0);
            foreach (float a in new[] { 0f, 135f, -135f })
            {
                Vector3 foot = Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 0.52f);
                Beam(mb, head, foot, 0.05f, 0);
                mb.Box(foot + new Vector3(0, 0.015f, 0), new Vector3(0.09f, 0.03f, 0.09f), 0);
            }
            mb.Box(head, new Vector3(0.16f, 0.09f, 0.16f), 0);
            mb.Box(new Vector3(-0.42f, 0.1f, -0.5f), new Vector3(0.3f, 0.2f, 0.13f), Quaternion.Euler(0, 20f, 0), 1);
            mb.Box(new Vector3(-0.5f, 0.1f, -0.24f), new Vector3(0.3f, 0.2f, 0.13f), Quaternion.Euler(0, 75f, 0), 1);
            mb.Box(new Vector3(-0.42f, 0.215f, -0.5f), new Vector3(0.1f, 0.03f, 0.04f), Quaternion.Euler(0, 20f, 0), 0);
            tripod = mb.Build("MgTripod");

            // The receiver, its feed tray and the belt hanging from its left: kicks with the gun.
            mb = new MeshBuilder();
            mb.Reserve(2);
            mb.Box(new Vector3(0, 0.02f, 0.0f), new Vector3(0.13f, 0.12f, 0.46f), 0);
            mb.Box(new Vector3(0, 0.1f, -0.02f), new Vector3(0.11f, 0.04f, 0.16f), 0);
            mb.Box(new Vector3(0, -0.06f, -0.2f), new Vector3(0.04f, 0.1f, 0.06f), 0);
            mb.Box(new Vector3(0, 0.02f, -0.3f), new Vector3(0.08f, 0.08f, 0.14f), 0);
            mb.Box(new Vector3(-0.1f, -0.03f, 0.02f), new Vector3(0.05f, 0.18f, 0.08f), Quaternion.Euler(0, 0, -18f), 1);
            mb.Box(new Vector3(-0.13f, -0.14f, 0.02f), new Vector3(0.05f, 0.1f, 0.08f), Quaternion.Euler(0, 0, 10f), 1);
            receiver = mb.Build("MgReceiver");

            // The twin's cross bar the two cradles sit on.
            mb = new MeshBuilder();
            mb.Box(new Vector3(0, -0.05f, 0), new Vector3(0.66f, 0.06f, 0.1f));
            mb.Box(new Vector3(0, -0.05f, -0.12f), new Vector3(0.08f, 0.06f, 0.22f));
            bar = mb.Build("MgBar");
        }

        // A machine gun on a tripod with `barrels` guns side by side on one mount, and a gunner on each gun.
        // Returns its parts for the draw pass. `parent` is the gun's own place: the tripod stands at its origin.
        public static GunRig Mg(Transform parent, int barrels, bool crew, List<SoldierActor> all)
        {
            Init();
            MgMeshes();
            Part(parent, "Tripod", tripod, Vector3.zero, metal, olive).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var mount = new GameObject("Mount").transform;
            mount.SetParent(parent, false);
            mount.localPosition = new Vector3(0, MountY, 0);
            if (barrels > 1) Part(mount, "Bar", bar, Vector3.zero, metal);
            var prefab = Resources.Load<GameObject>("Prefabs/Rifle");
            var rb = RifleBounds(prefab);
            var k = new GunRig
            {
                mount = mount,
                cradles = new Transform[barrels],
                rest = new Vector3[barrels],
                tips = new Vector3[barrels],
                kick = new float[barrels],
                gunners = new SoldierActor[crew ? barrels : 0],
                gunnerRest = new Vector3[crew ? barrels : 0],
                phase = Random.value * 20f
            };
            for (int i = 0; i < barrels; i++)
            {
                float x = barrels > 1 ? (i == 0 ? -0.24f : 0.24f) : 0f;
                var cradle = new GameObject("Cradle").transform;
                cradle.SetParent(mount, false);
                cradle.localPosition = new Vector3(x, 0.02f, 0);
                Part(cradle, "Receiver", receiver, Vector3.zero, metal, olive);
                // The rifle laid along the cradle, its middle a little ahead of the pivot, its belly on the receiver.
                Vector3 at = new Vector3(-rb.center.x * RifleScale, 0.09f - rb.min.y * RifleScale, 0.12f - rb.center.z * RifleScale);
                if (prefab != null)
                {
                    var gun = Object.Instantiate(prefab, cradle);
                    gun.transform.localPosition = at;
                    gun.transform.localScale = Vector3.one * RifleScale;
                }
                k.cradles[i] = cradle;
                k.rest[i] = cradle.localPosition;
                k.tips[i] = cradle.localPosition + at + new Vector3(rb.center.x, rb.center.y + rb.extents.y * 0.35f, rb.max.z) * RifleScale;
                if (!crew || Bench.Blind) continue;
                // Kneeling behind the gun, turning with it; his own rifle is put away while he works this one.
                // A crewman: no rifle and no pack of his own (his hands are on this gun).
                var man = SoldierActor.Create(mount, UnitSpec.Of(UnitType.Gunner), true);
                if (man == null) continue;
                Lean(man);
                man.transform.localPosition = new Vector3(x, -MountY, -0.74f);
                man.Play("kneel", 0f);
                k.gunners[i] = man;
                k.gunnerRest[i] = man.transform.localPosition;
                all.Add(man);
            }
            return k;
        }

        // Five lengths of sandbag in a horseshoe round a gun, each turned to face out, open at the back.
        public static void Horseshoe(Transform parent, float r)
        {
            var bags = Resources.Load<GameObject>("Prefabs/Sandbags");
            if (bags == null) return;
            foreach (float a in new[] { -90f, -45f, 0f, 45f, 90f })
            {
                var o = Object.Instantiate(bags, parent);
                o.transform.localPosition = Quaternion.Euler(0, a, 0) * new Vector3(0, 0, r);
                o.transform.localRotation = Quaternion.Euler(0, a, 0);
                o.transform.localScale = new Vector3(0.5f, 1f, 1f);
            }
        }

        // A crewman seen from the play camera (his far shapes) casts no shadow: one less draw for each, on phones too.
        public static void Lean(SoldierActor man)
        {
            foreach (var r in man.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == "L1" || r.name == "L2") r.shadowCastingMode = ShadowCastingMode.Off;
        }

        public static void Unarm(SoldierActor man)
        {
            var w = man.transform.Find("Weapon");
            if (w != null) w.gameObject.SetActive(false);
        }

        public static SoldierActor Man(Transform parent, UnitType kind, Vector3 at, float yaw, string clip, bool armed, List<SoldierActor> all)
        {
            if (Bench.Blind) return null;
            // Unarmed, he is crew: no weapon and no kit (SoldierActor's crew build).
            var man = SoldierActor.Create(parent, UnitSpec.Of(kind), !armed);
            if (man == null) return null;
            Lean(man);
            man.transform.localPosition = at;
            man.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            // Standing at ease is the rifle held ready, slowly (see Unit.Stand).
            man.Play(clip, 0f, clip == "aim" ? Random.Range(0.45f, 0.55f) : Random.Range(0.9f, 1.1f));
            if (all != null) all.Add(man);
            return man;
        }

        // ---- the mortar ------------------------------------------------------------------------

        static void MortarMeshes()
        {
            if (tube != null) return;
            // The baseplate: eight bars as wide as a side of a sixteen-sided plate, turned through half a turn, fill that
            // plate exactly (squares turned leave teeth and read as a star or a cog); a lower, wider one is its rim.
            var mb = new MeshBuilder();
            const float plateR = 0.23f, rimR = 0.25f, side = 0.3978f; // 2 tan(11.25 deg)
            for (int i = 0; i < 8; i++)
            {
                var q = Quaternion.Euler(0, i * 22.5f, 0);
                mb.Box(new Vector3(0, 0.035f, -0.12f), new Vector3(plateR * 2f, 0.04f, plateR * side), q);
                mb.Box(new Vector3(0, 0.012f, -0.12f), new Vector3(rimR * 2f, 0.024f, rimR * side), q);
            }
            mb.Box(new Vector3(0, 0.08f, -0.12f), new Vector3(0.16f, 0.07f, 0.16f));
            // The bipod's two feet: small spades where its legs come down.
            for (int sd = -1; sd <= 1; sd += 2)
            {
                Vector3 f = new Vector3(MortarRig.Foot.x * sd, 0.025f, MortarRig.Foot.z);
                mb.Box(f, new Vector3(0.1f, 0.05f, 0.13f), Quaternion.Euler(0, sd * 18f, 0));
            }
            plate = mb.Build("MortarPlate");

            // The tube: eight staves round the bore in drab, a dark band at the muzzle and at the breech cap, a black
            // bore just inside the mouth (from above it reads as a tube, not a post), and the sight on its bracket.
            mb = new MeshBuilder();
            mb.Reserve(3);
            const float r = 0.068f, L = MortarRig.Length;
            float stave = 2f * r * Mathf.Tan(22.5f * Mathf.Deg2Rad) * 1.12f;
            for (int i = 0; i < 8; i++)
            {
                var q = Quaternion.Euler(0, 0, i * 45f);
                mb.Box(q * new Vector3(0, r, 0) + new Vector3(0, 0, L * 0.5f), new Vector3(stave, 0.024f, L), q, 0);
                mb.Box(q * new Vector3(0, r + 0.012f, 0) + new Vector3(0, 0, L - 0.05f), new Vector3(stave * 1.25f, 0.03f, 0.08f), q, 1);
                mb.Box(q * new Vector3(0, r + 0.01f, 0) + new Vector3(0, 0, 0.11f), new Vector3(stave * 1.2f, 0.026f, 0.06f), q, 1);
            }
            mb.Box(new Vector3(0, 0, 0.03f), new Vector3(0.16f, 0.16f, 0.08f), 1);
            mb.Box(new Vector3(0, 0, L - 0.04f), new Vector3(0.11f, 0.11f, 0.012f), 2);
            mb.Box(new Vector3(0.11f, 0.04f, 0.42f), new Vector3(0.05f, 0.09f, 0.12f), 1);
            mb.Box(new Vector3(0.11f, 0.11f, 0.42f), new Vector3(0.03f, 0.05f, 0.05f), 2);
            tube = mb.Build("MortarTube");

            // The collar the bipod holds the tube by.
            mb = new MeshBuilder();
            mb.Box(new Vector3(0, 0, MortarRig.Collar), new Vector3(0.2f, 0.2f, 0.08f));
            mb.Box(new Vector3(0, -0.1f, MortarRig.Collar), new Vector3(0.36f, 0.04f, 0.05f));
            // The shock absorbers either side of the collar, along the tube.
            mb.Box(new Vector3(0.12f, 0.02f, MortarRig.Collar - 0.1f), new Vector3(0.045f, 0.045f, 0.2f));
            mb.Box(new Vector3(-0.12f, 0.02f, MortarRig.Collar - 0.1f), new Vector3(0.045f, 0.045f, 0.2f));
            collar = mb.Build("MortarCollar");
        }

        // One tube on its baseplate, at `at` in the pit. Returns its index in the rig.
        public static void MortarTube(Transform parent, Vector3 at, MortarRig m, int i)
        {
            Init();
            MortarMeshes();
            var pivot = new GameObject("Tube").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = at;
            Part(pivot, "Plate", plate, Vector3.zero, metal);
            var pitch = new GameObject("Pitch").transform;
            pitch.SetParent(pivot, false);
            pitch.localPosition = MortarRig.PitchAt;
            Part(pitch, "Collar", collar, Vector3.zero, metal);
            var slide = new GameObject("Slide").transform;
            slide.SetParent(pitch, false);
            Part(slide, "Barrel", tube, Vector3.zero, tubeMat, metal, bore);
            m.pivots[i] = pivot;
            m.pitches[i] = pitch;
            m.slides[i] = slide;
            for (int k = 0; k < 2; k++)
            {
                var leg = Part(pivot, "Leg", Unit(), Vector3.zero, metal);
                leg.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                m.legs[i * 2 + k] = leg.transform;
            }
            var brace = Part(pivot, "Brace", Unit(), Vector3.zero, metal);
            brace.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            m.braces[i] = brace.transform;
            var screw = Part(pivot, "Screw", Unit(), Vector3.zero, metal);
            screw.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            m.screws[i] = screw.transform;
            m.yaw[i] = m.wantYaw[i] = m.front;
            m.pitch[i] = m.wantPitch[i] = MortarRig.Rest;
        }

        public static MortarRig NewMortar(int tubes, float front)
        {
            return new MortarRig
            {
                front = front,
                pivots = new Transform[tubes], pitches = new Transform[tubes], slides = new Transform[tubes], legs = new Transform[tubes * 2],
                braces = new Transform[tubes], screws = new Transform[tubes],
                yaw = new float[tubes], pitch = new float[tubes], wantYaw = new float[tubes], wantPitch = new float[tubes], recoil = new float[tubes]
            };
        }

        // Puts a tube where the rig says: turned, raised, slid back by its recoil, the bipod's legs from the collar
        // down to their feet wide and ahead of the plate, the spreader across them low down, the elevating screw from
        // the spreader up to the collar.
        public static void PoseTube(MortarRig m, int i)
        {
            m.pivots[i].rotation = Quaternion.Euler(0, m.yaw[i], 0);
            var lift = Quaternion.Euler(-m.pitch[i], 0, 0);
            m.pitches[i].localRotation = lift;
            float e = m.recoil[i];
            m.slides[i].localPosition = new Vector3(0, 0, -0.13f * e * (2f - e));
            Vector3 hold = MortarRig.PitchAt + lift * new Vector3(0, -0.1f, MortarRig.Collar);
            Vector3 lowL = Vector3.zero, lowR = Vector3.zero;
            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? -1f : 1f;
                Vector3 top = hold + new Vector3(side * 0.15f, 0, 0), foot = new Vector3(side * MortarRig.Foot.x, MortarRig.Foot.y + 0.03f, MortarRig.Foot.z);
                Stretch(m.legs[i * 2 + k], foot, top, 0.042f);
                Vector3 low = Vector3.Lerp(foot, top, 0.36f);
                if (k == 0) lowL = low; else lowR = low;
            }
            if (m.braces == null || m.braces[i] == null) return;
            Stretch(m.braces[i], lowL, lowR, 0.032f);
            Vector3 mid = (lowL + lowR) * 0.5f;
            Stretch(m.screws[i], mid, hold + lift * new Vector3(0, -0.04f, 0), 0.055f);
        }

        // A unit box laid from a to b, t thick.
        static void Stretch(Transform s, Vector3 a, Vector3 b, float t)
        {
            Vector3 d = b - a;
            s.localPosition = (a + b) * 0.5f;
            s.localRotation = Quaternion.FromToRotation(Vector3.up, d);
            s.localScale = new Vector3(t, d.magnitude, t);
        }

        // Where a tube's mouth is in the world, posed as the rig has it now, and the way the tube points.
        public static Vector3 Mouth(MortarRig m, int i, out Vector3 axis)
        {
            var q = Quaternion.Euler(0, m.yaw[i], 0) * Quaternion.Euler(-m.pitch[i], 0, 0);
            axis = q * Vector3.forward;
            return m.pivots[i].position + Quaternion.Euler(0, m.yaw[i], 0) * MortarRig.PitchAt + axis * MortarRig.Length;
        }

        // ---- the round in flight ---------------------------------------------------------------

        // A finned mortar round turned on a lathe: tail boom and fins, a fat body, an ogive, a brass fuze. Nose at +z.
        public static Mesh Shell()
        {
            if (shell != null) return shell;
            Vector2[] prof =
            {
                new Vector2(0f, 0.0f), new Vector2(0.024f, 0.0f), new Vector2(0.024f, 0.17f), new Vector2(0.04f, 0.2f),
                new Vector2(0.062f, 0.27f), new Vector2(0.064f, 0.4f), new Vector2(0.056f, 0.47f), new Vector2(0.04f, 0.53f),
                new Vector2(0.026f, 0.57f), new Vector2(0.018f, 0.6f), new Vector2(0.008f, 0.63f), new Vector2(0f, 0.64f)
            };
            const int seg = 10;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var body = new List<int>();
            var tip = new List<int>();
            for (int p = 0; p < prof.Length - 1; p++)
            {
                Vector2 a = prof[p], b = prof[p + 1];
                Vector2 slope = new Vector2(b.y - a.y, -(b.x - a.x)).normalized;
                var tris = p < 2 || p >= prof.Length - 3 ? tip : body;
                int start = verts.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float ang = s * Mathf.PI * 2f / seg;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0);
                    Vector3 n = (dir * slope.x + Vector3.forward * slope.y).normalized;
                    verts.Add(dir * a.x + Vector3.forward * a.y);
                    verts.Add(dir * b.x + Vector3.forward * b.y);
                    norms.Add(n);
                    norms.Add(n);
                }
                for (int s = 0; s < seg; s++)
                {
                    int i0 = start + s * 2;
                    // Wound so the face's normal (Unity's left-handed cross of its two edges) points out of the round.
                    tris.Add(i0); tris.Add(i0 + 3); tris.Add(i0 + 1);
                    tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
                }
            }
            // Four fins on the boom, from a box builder, added to the tip set.
            var fins = new MeshBuilder();
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0, 0, k * 90f + 45f);
                fins.Box(q * new Vector3(0, 0.05f, 0) + new Vector3(0, 0, 0.08f), new Vector3(0.008f, 0.06f, 0.14f), q);
            }
            var fm = fins.Build("Fins");
            int off = verts.Count;
            verts.AddRange(fm.vertices);
            norms.AddRange(fm.normals);
            foreach (int t in fm.GetTriangles(0)) tip.Add(off + t);
            Object.Destroy(fm);
            shell = new Mesh { name = "MortarRound" };
            shell.SetVertices(verts);
            shell.SetNormals(norms);
            shell.subMeshCount = 2;
            shell.SetTriangles(body, 0);
            shell.SetTriangles(tip, 1);
            shell.RecalculateBounds();
            return shell;
        }

        static Material[] shellMats;
        public static Material[] ShellMats() { Init(); return shellMats ?? (shellMats = new[] { shellMat, brass }); }

        // The round drawn on a shell in flight (WorksView keeps it under its own object and moves it with the
        // simulation's empty shell; landed rounds are kept and flown again).
        public static Transform Round(Transform parent, float size)
        {
            var go = Part(parent, "Round", Shell(), Vector3.zero, ShellMats());
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            go.transform.localScale = Vector3.one * size / Mathf.Max(0.01f, parent.lossyScale.x);
            return go.transform;
        }

        // Three rounds standing ready in the pit, one mesh.
        public static void Ready(Transform parent, Vector3 at)
        {
            if (shellRack == null)
            {
                var src = Shell();
                var parts = new CombineInstance[6];
                for (int i = 0; i < 3; i++)
                {
                    var m = Matrix4x4.TRS(new Vector3(i * 0.15f - 0.15f, 0, (i % 2) * 0.1f), Quaternion.Euler(-90f, 0, 0), Vector3.one);
                    parts[i] = new CombineInstance { mesh = src, subMeshIndex = 0, transform = m };
                    parts[3 + i] = new CombineInstance { mesh = src, subMeshIndex = 1, transform = m };
                }
                var a = new Mesh();
                a.CombineMeshes(new[] { parts[0], parts[1], parts[2] }, true, true);
                var b = new Mesh();
                b.CombineMeshes(new[] { parts[3], parts[4], parts[5] }, true, true);
                shellRack = new Mesh { name = "ShellRack" };
                shellRack.CombineMeshes(new[] { new CombineInstance { mesh = a }, new CombineInstance { mesh = b } }, false, false);
                Object.Destroy(a);
                Object.Destroy(b);
            }
            Part(parent, "Rounds", shellRack, at, ShellMats());
        }

        // ---- the command post's beacon -------------------------------------------------------

        // A lamp in a cage at the top of the pole: a base, four posts, a cap; the lens is its own renderer so its glow can
        // pulse through a property block.
        public static Renderer Lamp(Transform parent, Vector3 at)
        {
            Init();
            if (lampCage == null)
            {
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0, -0.13f, 0), new Vector3(0.34f, 0.05f, 0.34f));
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    mb.Box(new Vector3(sx * 0.13f, 0.02f, sz * 0.13f), new Vector3(0.035f, 0.28f, 0.035f));
                mb.Box(new Vector3(0, 0.17f, 0), new Vector3(0.36f, 0.05f, 0.36f));
                mb.Box(new Vector3(0, 0.22f, 0), new Vector3(0.14f, 0.06f, 0.14f));
                lampCage = mb.Build("LampCage");
                mb = new MeshBuilder();
                mb.Box(Vector3.zero, new Vector3(0.2f, 0.24f, 0.2f));
                mb.Box(Vector3.zero, new Vector3(0.2f, 0.24f, 0.2f), Quaternion.Euler(0, 45f, 0));
                lampLens = mb.Build("LampLens");
            }
            Part(parent, "Lamp", lampCage, at, metal);
            var lens = Part(parent, "Lens", lampLens, at, Mats.Unlit(Palette.Danger, 1f)).GetComponent<MeshRenderer>();
            lens.shadowCastingMode = ShadowCastingMode.Off;
            return lens;
        }
    }
}
