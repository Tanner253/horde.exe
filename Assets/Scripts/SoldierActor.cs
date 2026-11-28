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
        MeshRenderer[] lods;
        MaterialPropertyBlock block;
        Transform weapon;
        int clipA = -1, clipB = -1;
        float timeA, timeB, fade, rate = 1f, kick;
        Color tint = Color.white;
        public Vector3 Muzzle { get; private set; }
        public bool Ready { get { return body != null; } }

        public static SoldierActor Create(Transform parent, bool flamer)
        {
            if (lib == null) lib = Resources.Load<CrowdLibrary>("Crowd/Soldiers");
            if (lib == null || lib.bodies.Length == 0) return null;
            var go = new GameObject("Soldier");
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<SoldierActor>();
            a.Build(flamer);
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
            tint = flamer ? new Color(0.95f, 0.82f, 0.66f) : new Color(1.45f, 1.36f, 1.2f);
            weapon = new GameObject("Weapon").transform;
            weapon.SetParent(transform, false);
            var gun = EnvLibrary.Model("ar15");
            if (!flamer && gun != null) { var o = Instantiate(gun, weapon); o.transform.localPosition = new Vector3(0, 0.02f, 0.16f); foreach (var r in o.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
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

        // Runs at the speed that keeps the feet on the ground for this ground speed.
        public void Move(string name, float speed)
        {
            int c = lib.Find(name);
            if (c >= 0) Play(name, 0.16f, Mathf.Clamp(speed / Mathf.Max(0.1f, lib.clips[c].pace), 0.5f, 2f));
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

        bool dead;

        static float Step(CrowdClip c, float t, float d)
        {
            t += d;
            if (!c.loop) return Mathf.Min(t, c.frames);
            return t - c.frames * Mathf.Floor(t / c.frames);
        }

        void LateUpdate()
        {
            if (body == null) return;
            float d = Time.deltaTime * lib.fps * rate;
            timeA = Step(lib.clips[clipA], timeA, d);
            if (fade > 0)
            {
                timeB = Step(lib.clips[clipB], timeB, d);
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
            float ra = lib.clips[clipA].start + timeA, rb = lib.clips[clipB].start + timeB, w = fade * fade * (3f - 2f * fade);
            block.SetVector(AnimId, new Vector4(ra, rb, w, 0));
            block.SetVector(TintId, new Vector4(tint.r, tint.g, tint.b, 0));
            foreach (var r in lods) r.SetPropertyBlock(block);
            if (dead || body.hands == null || body.hands.Length == 0) return;
            Vector3 right = Vector3.Lerp(Hand(0, ra), Hand(0, rb), w), left = Vector3.Lerp(Hand(1, ra), Hand(1, rb), w);
            Vector3 dir = left - right;
            // While aiming the hands overlap in the clips, so the barrel leans on the facing as well.
            dir = (dir.normalized * 0.55f + Vector3.forward * (lib.clips[clipA].name == "run" ? 0.25f : 1.0f)).normalized;
            weapon.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            weapon.localPosition = right - dir * (0.02f + kick * 0.05f);
            Muzzle = weapon.position + weapon.forward * 0.62f + weapon.up * 0.04f;
        }
    }
}
