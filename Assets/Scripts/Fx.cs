using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // All transient visuals. Everything is pooled: five particle systems driven by Emit(), instanced
    // tracers and muzzle flashes, a handful of reusable point lights, and scorch marks that stay.
    public class Fx : MonoBehaviour
    {
        const int MaxTracers = 256, MaxFlashes = 128, MaxScorch = 600, LightCount = 5;

        Game game;
        ParticleSystem smoke, dust, fire, blood, spark;
        Mesh cube, splat, ringMesh;
        Material tracerMat, scorchMat;

        struct Streak { public Vector3 a, b; public float t; }
        struct Flash { public Vector3 p; public float t, size; }
        readonly Streak[] tracers = new Streak[MaxTracers];
        readonly Flash[] flashes = new Flash[MaxFlashes];
        int tracerHead, flashHead;
        readonly Matrix4x4[] matrices = new Matrix4x4[MaxTracers + MaxFlashes];
        readonly Matrix4x4[] scorch = new Matrix4x4[MaxScorch];
        int scorchCount, scorchHead;

        readonly Light[] lights = new Light[LightCount];
        readonly float[] lightLife = new float[LightCount], lightDur = new float[LightCount], lightPeak = new float[LightCount];
        int lightHead;

        Transform ping;
        float pingT = 1f;
        Bounds world = new Bounds(Vector3.zero, new Vector3(700, 200, 700));

        public void Init(Game g)
        {
            game = g;
            cube = g.meshCube;
            splat = MeshGen.Splat(9);
            var puff = TexGen.Puff(4);
            var grey = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            smoke = Make("Smoke", Mats.Alpha(puff, grey), -0.02f, 0.5f, 1.7f, 3000);
            dust = Make("Dust", Mats.Alpha(puff, grey), 0.01f, 0.4f, 1.9f, 1600);
            // Fire burns from a pale core through orange to a dull red before it dies, and swells as it rises.
            var burn = new Gradient();
            burn.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.74f, 0.3f), 0.35f), new GradientColorKey(new Color(1f, 0.42f, 0.08f), 0.72f), new GradientColorKey(new Color(0.4f, 0.08f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.08f), new GradientAlphaKey(0.9f, 0.55f), new GradientAlphaKey(0, 1) });
            var flameMat = Mats.Additive(puff, new Color(1.7f, 1.45f, 1.15f, 0.5f));
            flameMat.renderQueue += 20;   // flame glows through its own smoke
            fire = Make("Fire", flameMat, -0.25f, 0.55f, 1.35f, 6000, burn);
            blood = Make("Blood", Mats.Alpha(puff, grey), 1.4f, 1f, 0.2f, 2500);
            spark = Make("Spark", Mats.Additive(puff, grey), 0.9f, 1f, 0f, 900);
            tracerMat = Mats.Unlit(Palette.Tracer, 3.2f);
            scorchMat = Mats.Lit(Palette.Scorch, 0.3f);
            if (Mats.HasDecal)
            {
                scorchMat = Mats.Decal(TexGen.Splatter(77), Palette.A(Palette.Scorch, 0.85f));
                splat = MeshGen.GroundQuad(2.6f);
            }

            for (int i = 0; i < LightCount; i++)
            {
                var go = new GameObject("FxLight");
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.enabled = false;
                lights[i] = l;
            }

            var pg = new GameObject("Ping");
            pg.transform.SetParent(transform, false);
            pg.AddComponent<MeshFilter>().sharedMesh = MeshGen.Ring(0.8f, 1f);
            var pr = pg.AddComponent<MeshRenderer>();
            pr.sharedMaterial = Mats.Unlit(Palette.Accent, 2f);
            pr.shadowCastingMode = ShadowCastingMode.Off;
            ping = pg.transform;
            pg.SetActive(false);
        }

        ParticleSystem Make(string name, Material mat, float gravity, float sizeStart, float sizeEnd, int max, Gradient custom = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.startSpeed = 0;
            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = custom ?? grad;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, sizeStart, 1, sizeEnd));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, float size, float life, Color c)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startSize = size,
                startLifetime = life,
                startColor = c,
                rotation = Random.value * 360f
            };
            ps.Emit(e, 1);
        }

        public void Tracer(Vector3 a, Vector3 b)
        {
            tracers[tracerHead] = new Streak { a = a, b = b, t = 0 };
            tracerHead = (tracerHead + 1) % MaxTracers;
        }

        public void Muzzle(Vector3 p, float size)
        {
            flashes[flashHead] = new Flash { p = p, t = 0.001f, size = size * 0.5f };
            flashHead = (flashHead + 1) % MaxFlashes;
            // A quick lick of flame and a few sparks at the muzzle.
            for (int i = 0; i < 2; i++)
                Emit(fire, p + Random.insideUnitSphere * 0.08f, Random.insideUnitSphere * 1.5f, size * Random.Range(1.2f, 2.0f), Random.Range(0.05f, 0.09f), Color.white);
            if (Random.value < 0.5f) Emit(spark, p, Random.onUnitSphere * Random.Range(3f, 7f), 0.07f, 0.25f, Palette.FireCore);
            if (Random.value < 0.3f) Glow(p, Palette.Tracer, 14f, 9f, 0.06f);
            if (Random.value < 0.25f) Emit(smoke, p, Vector3.up * 0.6f, 0.5f, 0.7f, Palette.A(Palette.Dust, 0.25f));
        }

        public void Glow(Vector3 p, Color c, float intensity, float range, float dur)
        {
            int i = lightHead;
            lightHead = (lightHead + 1) % LightCount;
            var l = lights[i];
            l.transform.position = p + Vector3.up * 1.5f;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.enabled = true;
            lightLife[i] = lightDur[i] = dur;
            lightPeak[i] = intensity;
        }

        public void Blood(Vector3 p)
        {
            // A dark red burst, then a mist that hangs over the fight for a moment.
            int n = Random.Range(5, 9);
            for (int i = 0; i < n; i++)
                Emit(blood, p, new Vector3(Random.Range(-2.5f, 2.5f), Random.Range(1f, 4f), Random.Range(-2.5f, 2.5f)), Random.Range(0.45f, 1.1f), Random.Range(0.45f, 0.8f), Palette.A(Palette.Blood * 1.25f, 0.9f));
            if (Random.value < 0.4f)
                Emit(smoke, p, new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.3f, 0.9f), Random.Range(-0.4f, 0.4f)), Random.Range(1.4f, 2.4f), Random.Range(1.4f, 2.4f), Palette.A(Palette.Blood * 0.9f, 0.32f));
        }

        public void Flame(Vector3 p, float size)
        {
            Emit(fire, p + Random.insideUnitSphere * 0.3f, new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(1.5f, 3.4f), Random.Range(-0.5f, 0.5f)), size * Random.Range(1.1f, 2.0f), Random.Range(0.5f, 1.0f), Color.white);
            if (Random.value < 0.3f)
                Emit(smoke, p + Vector3.up * size, new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(2f, 4f), Random.Range(-0.6f, 0.6f)), size * Random.Range(1.6f, 2.6f), Random.Range(2.2f, 4f), Palette.A(Palette.Smoke, 0.55f));
        }

        float jetCarry;
        public void FlameJet(Vector3 muzzle, Vector3 dir, float dt)
        {
            jetCarry += dt * 120f;
            while (jetCarry >= 1f)
            {
                jetCarry -= 1f;
                Vector3 v = (dir + Random.insideUnitSphere * 0.13f) * Random.Range(17f, 24f);
                v.y += Random.Range(0f, 1.5f);
                Emit(fire, muzzle, v, Random.Range(0.7f, 1.3f) * 2.0f, Random.Range(0.42f, 0.6f), Color.white);
            }
            if (Random.value < dt * 14f)
                Emit(smoke, muzzle + dir * Random.Range(5f, 11f) + Vector3.up, Vector3.up * 2.5f, Random.Range(2.5f, 4.5f), Random.Range(2f, 3.5f), Palette.A(Palette.Smoke, 0.55f));
        }

        public void Dust(Vector3 p, float spread, int count, float size, float life)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 o = new Vector3(Random.Range(-spread, spread), Random.Range(0f, spread * 0.4f), Random.Range(-spread, spread));
                Vector3 v = new Vector3(o.x, 0, o.z).normalized * Random.Range(0.5f, 4f) + Vector3.up * Random.Range(0.3f, 2.5f);
                Emit(dust, p + o, v, size * Random.Range(0.7f, 1.5f), life * Random.Range(0.7f, 1.3f), Palette.A(Color.Lerp(Palette.Dust, Palette.Smoke, Random.value * 0.5f), 0.55f));
            }
        }

        public void Smoke(Vector3 p, float size, float life)
        {
            Emit(smoke, p, new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(1.5f, 3f), Random.Range(-0.5f, 0.5f)), size, life, Palette.A(Palette.Smoke, 0.6f));
        }

        public void Scorch(Vector3 p, float size)
        {
            scorch[scorchHead] = Matrix4x4.TRS(new Vector3(p.x, 0.012f + (scorchHead % 10) * 0.0008f, p.z), Quaternion.Euler(0, Random.value * 360f, 0), new Vector3(size, 1, size));
            scorchHead = (scorchHead + 1) % MaxScorch;
            if (scorchCount < MaxScorch) scorchCount++;
        }

        public void Explosion(Vector3 p, float radius)
        {
            // Fireball, then a column of black smoke that hangs, sparks and a ring of ground dust.
            for (int i = 0; i < 34; i++)
            {
                Vector3 v = Random.insideUnitSphere * radius * 1.9f;
                v.y = Mathf.Abs(v.y) * 1.4f + 2f;
                Emit(fire, p + Random.insideUnitSphere * radius * 0.35f, v, radius * Random.Range(0.7f, 1.5f), Random.Range(0.5f, 1.1f), Color.white);
            }
            for (int i = 0; i < 20; i++)
                Emit(smoke, p + Random.insideUnitSphere * radius * 0.6f + Vector3.up * Random.Range(0f, radius), new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(2.5f, 7f), Random.Range(-1.8f, 1.8f)), radius * Random.Range(1.0f, 2.0f), Random.Range(3f, 6f), Palette.A(Palette.Smoke, 0.75f));
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                Emit(dust, p + new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * radius * 0.4f, new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a)) * radius * 1.6f, radius * 0.7f, Random.Range(1.2f, 2f), Palette.A(Palette.Dust, 0.5f));
            }
            for (int i = 0; i < 36; i++)
            {
                Vector3 v = Random.onUnitSphere * Random.Range(6f, 16f);
                v.y = Mathf.Abs(v.y);
                Emit(spark, p, v, Random.Range(0.12f, 0.3f), Random.Range(0.4f, 0.9f), Palette.FireCore);
            }
            Dust(p, radius * 0.7f, 6, radius * 0.6f, 1.8f);
            Glow(p, Palette.Fire, 700f, radius * 8f, 0.8f);
            Scorch(p, radius * 0.9f);
            game.rig.Shake(Mathf.Clamp(radius * 0.12f, 0.2f, 1.2f), p);
            game.sfx.Play(game.sfx.explosion, p, 1f, Random.Range(0.85f, 1.1f), 0.08f);
            if (game.sfx.heavy != null) game.sfx.Play(game.sfx.heavy, p, 0.8f, Random.Range(0.45f, 0.6f), 0.08f);
        }

        public void Ping(Vector3 p)
        {
            ping.position = new Vector3(p.x, 0.08f, p.z);
            ping.gameObject.SetActive(true);
            pingT = 0;
        }

        void LateUpdate()
        {
            if (game == null) return;
            float dt = Time.deltaTime;
            int n = 0;
            const float life = 0.07f;
            for (int i = 0; i < MaxTracers; i++)
            {
                if (tracers[i].b == Vector3.zero && tracers[i].a == Vector3.zero) continue;
                tracers[i].t += dt;
                float k = tracers[i].t / life;
                if (k >= 1f) { tracers[i].a = tracers[i].b = Vector3.zero; continue; }
                Vector3 d = tracers[i].b - tracers[i].a;
                float len = d.magnitude;
                if (len < 0.05f) continue;
                float seg = Mathf.Min(len, 3.2f);
                Vector3 mid = tracers[i].a + d / len * Mathf.Lerp(seg * 0.5f, len - seg * 0.5f, k);
                matrices[n++] = Matrix4x4.TRS(mid, Quaternion.LookRotation(d / len), new Vector3(0.028f, 0.028f, seg));
            }
            for (int i = 0; i < MaxFlashes; i++)
            {
                if (flashes[i].t <= 0) continue;
                flashes[i].t += dt;
                if (flashes[i].t > 0.05f) { flashes[i].t = 0; continue; }
                float s = flashes[i].size * 0.55f * (1f + flashes[i].t * 10f);
                matrices[n++] = Matrix4x4.TRS(flashes[i].p, Quaternion.Euler(45, 45, 0), new Vector3(s, s, s));
            }
            if (n > 0)
            {
                var rp = new RenderParams(tracerMat) { worldBounds = world, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
                Graphics.RenderMeshInstanced(rp, cube, 0, matrices, n, 0);
            }
            if (scorchCount > 0)
            {
                var rp = new RenderParams(scorchMat) { worldBounds = world, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
                Graphics.RenderMeshInstanced(rp, splat, 0, scorch, scorchCount, 0);
            }

            for (int i = 0; i < LightCount; i++)
            {
                if (!lights[i].enabled) continue;
                lightLife[i] -= dt;
                if (lightLife[i] <= 0) { lights[i].enabled = false; continue; }
                lights[i].intensity = lightPeak[i] * (lightLife[i] / lightDur[i]);
            }

            if (pingT < 1f)
            {
                pingT += dt / 0.45f;
                float k = Ease.OutCubic(Mathf.Clamp01(pingT));
                float s = Mathf.Lerp(2.4f, 0.5f, k);
                ping.localScale = new Vector3(s, 1, s);
                if (pingT >= 1f) ping.gameObject.SetActive(false);
            }
        }
    }

    public static class Ease
    {
        public static float OutCubic(float t) { t = 1f - t; return 1f - t * t * t; }

        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public static System.Collections.IEnumerator Tween(float duration, System.Action<float> apply, System.Func<float, float> ease, bool unscaled = true)
        {
            for (float t = 0f; t < 1f; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / duration)
            {
                apply(ease(t));
                yield return null;
            }
            apply(1f);
        }
    }
}
