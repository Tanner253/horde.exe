using UnityEngine;

namespace Horde
{
    // A soldier drawn with the crowd shader: interpolated clips, cross-fades, and a rifle that stays in
    // both hands because every animation frame carries the positions of the hands.
    public class SoldierActor : MonoBehaviour
    {
        static CrowdLibrary lib;
        static readonly int AnimId = Shader.PropertyToID("_CrowdAnim"), TintId = Shader.PropertyToID("_CrowdTint");

        CrowdBody body;
        UnitSpec spec;
        MeshRenderer[] lods;
        MaterialPropertyBlock block;
        Transform weapon;
        int clipA = -1, clipB = -1;
        float timeA, timeB, fade, rate = 1f, kick;
        Color tint = Color.white;
        // The end of the barrel in the soldier's own space (the unit turns it into the world from where the simulation
        // has him, not from where he is drawn between ticks).
        public Vector3 MuzzleLocal { get; private set; }
        public bool Ready { get { return body != null; } }

        public static SoldierActor Create(Transform parent, UnitSpec spec)
        {
            if (lib == null) lib = Resources.Load<CrowdLibrary>("Crowd/Soldiers");
            if (lib == null || lib.bodies.Length == 0) return null;
            var go = new GameObject("Soldier");
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<SoldierActor>();
            a.spec = spec;
            a.Build(spec.weapon.Length == 0);
            return a;
        }

        void Build(bool flamer)
        {
            body = lib.bodies[0];
            block = new MaterialPropertyBlock();
            lods = new MeshRenderer[body.lods.Length];
            var set = new LOD[lods.Length];
            for (int k = 0; k < lods.Length; k++)
            {
                var go = new GameObject("L" + k);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = body.lods[k];
                lods[k] = go.AddComponent<MeshRenderer>();
                lods[k].sharedMaterial = body.mats[k];
                // The meshes' bounds are roomy (see CrowdImport), so the ratios look larger than usual.
                set[k] = new LOD(k == 0 ? 0.26f : k == 1 ? 0.12f : 0.004f, new Renderer[] { lods[k] });
            }
            var group = gameObject.AddComponent<LODGroup>();
            group.SetLODs(set);
            group.RecalculateBounds();
            tint = spec.tint;
            weapon = new GameObject("Weapon").transform;
            weapon.SetParent(transform, false);
            var gun = EnvLibrary.Model(spec.weapon);
            if (!flamer && gun != null)
            {
                // The modelled rifle up close, a handful of boxes from any distance.
                var near = Instantiate(gun, weapon);
                near.transform.localPosition = new Vector3(0, 0.02f, spec.gunZ);
                var old = near.GetComponent<LODGroup>();
                if (old != null) DestroyImmediate(old);
                var rs = near.GetComponentsInChildren<MeshRenderer>();
                for (int i = 1; i < rs.Length; i++) DestroyImmediate(rs[i].gameObject);
                if (spec.name == "Machine Gunner" && EnvLibrary.Model("w_akdrum") != null)
                {
                    var drum = Instantiate(EnvLibrary.Model("w_akdrum"), near.transform);
                    drum.transform.localPosition = new Vector3(0, -0.17f, 0.06f);
                }
                if (farRifle == null)
                {
                    var fb = new MeshBuilder();
                    fb.Box(new Vector3(0, 0.05f, 0.1f), new Vector3(0.05f, 0.08f, 0.42f));
                    fb.Box(new Vector3(0, 0.06f, 0.46f), new Vector3(0.03f, 0.03f, 0.34f));
                    fb.Box(new Vector3(0, 0.03f, -0.22f), new Vector3(0.04f, 0.11f, 0.24f));
                    fb.Box(new Vector3(0, -0.07f, 0.18f), new Vector3(0.03f, 0.17f, 0.06f));
                    farRifle = fb.Build("RifleFar");
                }
                var far = new GameObject("Far");
                far.transform.SetParent(weapon, false);
                far.AddComponent<MeshFilter>().sharedMesh = farRifle;
                var fr = far.AddComponent<MeshRenderer>();
                fr.sharedMaterial = Mats.Lit(new Color(0.05f, 0.05f, 0.052f), 0.35f);
                rs[0].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var wg = weapon.gameObject.AddComponent<LODGroup>();
                wg.SetLODs(new[] { new LOD(0.055f, new Renderer[] { rs[0] }), new LOD(0.002f, new Renderer[] { fr }) });
                wg.RecalculateBounds();
            }
            else
            {
                // Flame projector: a long lance, with a pair of tanks on the back.
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0, 0, 0.3f), new Vector3(0.06f, 0.07f, 0.8f));
                mb.Box(new Vector3(0, 0, 0.82f), new Vector3(0.09f, 0.09f, 0.16f));
                mb.Box(new Vector3(0, -0.08f, 0.05f), new Vector3(0.05f, 0.14f, 0.07f));
                var lance = new GameObject("Lance");
                lance.transform.SetParent(weapon, false);
                lance.AddComponent<MeshFilter>().sharedMesh = mb.Build("Lance");
                lance.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(Palette.Gear, 0.4f);
                var tank = EnvLibrary.Model("propane_tank");
                for (int i = 0; tank != null && i < 2; i++)
                {
                    var t = Instantiate(tank, transform);
                    t.transform.localPosition = new Vector3(i == 0 ? -0.12f : 0.12f, 0.98f, -0.3f);
                    t.transform.localRotation = Quaternion.Euler(-8f, 0, 0);
                    t.transform.localScale = new Vector3(0.62f, 0.95f, 0.62f);
                    tanks[i] = t.transform;
                }
            }
            Play("idle", 0f);
            timeA = Random.value * lib.clips[clipA].frames;
            Apply();
        }

        readonly Transform[] tanks = new Transform[2];

        public void Play(string name, float fadeTime = 0.15f, float speed = 1f)
        {
            int c = lib.Find(name);
            if (c < 0) return;
            rate = speed;
            if (c == clipA) return;
            clipB = clipA < 0 ? c : clipA;
            timeB = timeA;
            fade = fadeTime > 0 && clipA >= 0 ? 1f : 0f;
            fadeRate = 1f / Mathf.Max(0.01f, fadeTime);
            clipA = c;
            timeA = 0;
        }

        float fadeRate = 8f;
        static Mesh farRifle;

        // Runs at the speed that keeps the feet on the ground for this ground speed.
        public void Move(string name, float speed)
        {
            int c = lib.Find(name);
            if (c >= 0) Play(name, 0.16f, Mathf.Clamp(speed / Mathf.Max(0.1f, lib.clips[c].pace), 0.5f, 2f));
        }

        public float Length(string name)
        {
            int c = lib.Find(name);
            return c < 0 ? 1f : lib.clips[c].frames / lib.fps;
        }

        public void Kick() { kick = 1f; }

        public void Die()
        {
            Play(Random.value < 0.5f ? "death" : "death2", 0.12f, 1.15f);
            foreach (var t in tanks) if (t != null) t.gameObject.SetActive(false);
            // The rifle drops where the soldier stood.
            weapon.SetParent(transform.parent, true);
            weapon.position = new Vector3(weapon.position.x, 0.06f, weapon.position.z);
            weapon.rotation = Quaternion.Euler(0, Random.value * 360f, 88f);
            dead = true;
        }

        bool dead, settled;

        static float Step(CrowdClip c, float t, float d)
        {
            t += d;
            if (!c.loop) return Mathf.Min(t, c.frames);
            return t - c.frames * Mathf.Floor(t / c.frames);
        }

        // The baked kneel and prone "loops" are nine frames in which the hands drift 25 cm (11 cm prone) and then
        // snap back, which shook the arms and rifle three times a second. Their first frame is the settled pose
        // (the same one their reloads start and end on), so those clips hold it.
        // The aiming clip is a look-round: twice a cycle the hands swing 34 cm to the side and back, which swung the
        // rifle about while men stood ready or fired. Its first 20 frames are the still, shouldered part (under 3 cm
        // of breathing), so it rocks back and forth inside those.
        // Returns the frames a clip is kept within: 0 = hold the first frame, -1 = play the whole clip.
        static float Window(CrowdClip c)
        {
            if (c.name == "kneel" || c.name == "prone") return 0f;
            if (c.name == "aim") return 20f;
            return -1f;
        }

        static float Advance(CrowdClip c, float t, float d)
        {
            float w = Window(c);
            if (w == 0f) return 0f;
            if (w < 0f) return Step(c, t, d);
            t += d;
            return t - 2f * w * Mathf.Floor(t / (2f * w));
        }

        static float Row(CrowdClip c, float t)
        {
            float w = Window(c);
            return c.start + (w < 0f ? t : w == 0f ? 0f : Mathf.PingPong(t, w));
        }

        void LateUpdate()
        {
            // Nothing is drawn on the bench, but the gun still needs a muzzle at the man: a shot's line runs from it.
            if (Bench.Blind) { MuzzleLocal = Vector3.up * 1.4f; return; }
            if (body == null) return;
            float d = Time.deltaTime * lib.fps * rate;
            timeA = Advance(lib.clips[clipA], timeA, d);
            if (fade > 0)
            {
                timeB = Advance(lib.clips[clipB], timeB, d);
                fade = Mathf.Max(0, fade - Time.deltaTime * fadeRate);
            }
            kick = Mathf.Max(0, kick - Time.deltaTime * 14f);
            Apply();
        }

        Vector3 Hand(int which, float row)
        {
            int a = Mathf.FloorToInt(row), n = body.hands.Length / 3;
            float f = row - a;
            return Vector3.Lerp(body.hands[Mathf.Clamp(a, 0, n - 1) * 3 + which], body.hands[Mathf.Clamp(a + 1, 0, n - 1) * 3 + which], f);
        }

        void Apply()
        {
            float ra = Row(lib.clips[clipA], timeA), rb = Row(lib.clips[clipB], timeB), w = fade * fade * (3f - 2f * fade);
            block.SetVector(AnimId, new Vector4(ra, rb, w, 0));
            block.SetVector(TintId, new Vector4(tint.r, tint.g, tint.b, 0));
            foreach (var r in lods) r.SetPropertyBlock(block);
            if (dead || body.hands == null || body.hands.Length == 0) return;
            Vector3 right = Vector3.Lerp(Hand(0, ra), Hand(0, rb), w), left = Vector3.Lerp(Hand(1, ra), Hand(1, rb), w);
            Vector3 dir = left - right;
            // In the aiming, kneeling and prone clips the hands nearly overlap, so the line between them is noise:
            // there the barrel follows the facing and the hands only nudge it. Running, the hands carry it.
            var kind = lib.clips[clipA].kind;
            bool steady = kind == "aim" || kind == "idle";
            float hands = lib.clips[clipA].name == "run" ? 1f : steady ? 0.12f : 0.55f;
            dir = (dir.normalized * hands + Vector3.forward).normalized;
            var want = Quaternion.LookRotation(dir, Vector3.up);
            // Never a snap from one frame to the next.
            weapon.localRotation = settled ? Quaternion.Slerp(weapon.localRotation, want, 1f - Mathf.Exp(-Time.deltaTime * 16f)) : want;
            settled = true;
            weapon.localPosition = right - dir * (0.02f + kick * 0.05f);
            MuzzleLocal = weapon.localPosition + weapon.localRotation * new Vector3(0, 0.04f, spec.muzzle);
        }
    }
}
