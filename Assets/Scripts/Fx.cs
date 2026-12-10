using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // All transient visuals. Fire, smoke, dust, blood, sparks and flashes are cards in one sorted mesh (see
    // FxCard.shader), played in the layers and on the clocks the Zona project's blasts use. Blasts also throw
    // the ground up (FxBurst). Tracers, lights and scorch marks are pooled here too.
    public class Fx : MonoBehaviour
    {
        const int MaxCards = 5000, MaxTracers = 256, MaxScorch = 600, LightCount = 6, MaxBursts = 10;

        // Tiles of the puff sheet, four to a row from the top.
        const int Puffs = 6, Clod = 6, Streak = 9, Embers = 10, Rays = 12, Ring = 13, Dot = 14, Hoop = 15;
        // Photographs on the flame sheet: rolling ball, round ball, hot heart, net of flame, red rags, three tall flames.
        static readonly Vector4[] Stills =
        {
            Px(784, 123, 1009, 321), Px(787, 536, 1012, 800), Px(137, 158, 540, 525), Px(786, 330, 1010, 528), Px(550, 328, 775, 526),
            Px(320, 538, 544, 1013), Px(552, 537, 777, 1012), Px(787, 536, 1012, 1011)
        };

        static Vector4 Px(float l, float t, float r, float b) { return new Vector4(l / 1024f, 1f - b / 1024f, r / 1024f, 1f - t / 1024f); }
        static Vector4 Tile(int i) { float x = i % 4 * 0.25f, y = 0.75f - i / 4 * 0.25f; return new Vector4(x, y, x + 0.25f, y + 0.25f); }

        public struct Card
        {
            public Vector3 p, v, c0, c1;
            public Vector4 rect;
            public float age, life, wait, r0, r1, swell, tall, turn, spin, drag, fall, wind, a, fadeIn, fadeOut, heat0, heat1, glow, thick, heart, floor, soft, own, along;
            // 0 faces the eye, 1 a streak along its way, 2 laid on the ground, 3 stands upright and turns to the eye
            public int lies, kind;
            public bool live;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Vtx { public Vector3 pos; public Vector4 on, rect, tint, kind, more; }

        readonly Card[] cards = new Card[MaxCards];
        int cardHead;
        readonly float[] far = new float[MaxCards];
        readonly int[] order = new int[MaxCards];
        NativeArray<Vtx> verts;
        Mesh cardMesh;
        Material cardMat, burstMat;
        Mesh burstMesh;
        struct Burst { public Vector3 p; public float t, size, turn; public bool live; }
        readonly Burst[] bursts = new Burst[MaxBursts];
        int burstHead;
        MaterialPropertyBlock block;
        public int live;

        Game game;
        Mesh cube, splat;
        Material tracerMat, scorchMat;
        struct Shot { public Vector3 a, b; public float t; }
        readonly Shot[] tracers = new Shot[MaxTracers];
        int tracerHead;
        readonly Matrix4x4[] matrices = new Matrix4x4[MaxTracers];
        readonly Matrix4x4[] scorch = new Matrix4x4[MaxScorch];
        int scorchCount, scorchHead;

        readonly Light[] lights = new Light[LightCount];
        readonly float[] lightLife = new float[LightCount], lightDur = new float[LightCount], lightPeak = new float[LightCount];
        int lightHead;
        Transform ping;
        float pingT = 1f;
        Bounds world = new Bounds(Vector3.zero, new Vector3(900, 300, 900));
        static readonly Vector3 Wind = new Vector3(0.45f, 0, 0.28f);

        static float R(float a, float b) { return Random.Range(a, b); }
        static Vector3 Grey(float k) { return new Vector3(k, k * 0.97f, k * 0.93f); }
        static Vector3 Rgb(Color c, float k = 1f) { c = c.linear; return new Vector3(c.r * k, c.g * k, c.b * k); }

        public void Init(Game g)
        {
            game = g;
            cube = g.meshCube;
            block = new MaterialPropertyBlock();
            cardMat = new Material(Resources.Load<Material>("Fx/Card"));
            cardMat.SetTexture("_Ripple", MakeRipple());
            burstMat = Resources.Load<Material>("Fx/Burst");
            burstMesh = Resources.Load<Mesh>("Fx/burst");
            verts = new NativeArray<Vtx>(MaxCards * 4, Allocator.Persistent);
            cardMesh = new Mesh { name = "FxCards", bounds = world };
            cardMesh.MarkDynamic();
            cardMesh.SetVertexBufferParams(MaxCards * 4,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord4, VertexAttributeFormat.Float32, 4));
            cardMesh.SetIndexBufferParams(MaxCards * 6, IndexFormat.UInt16);
            var idx = new ushort[MaxCards * 6];
            for (int i = 0; i < MaxCards; i++)
            {
                int b = i * 4, o = i * 6;
                idx[o] = (ushort)b; idx[o + 1] = (ushort)(b + 1); idx[o + 2] = (ushort)(b + 2);
                idx[o + 3] = (ushort)b; idx[o + 4] = (ushort)(b + 2); idx[o + 5] = (ushort)(b + 3);
            }
            cardMesh.SetIndexBufferData(idx, 0, 0, idx.Length);

            tracerMat = Mats.Tracer(Palette.Tracer, 3.2f);
            scorchMat = Mats.Lit(Palette.Scorch, 0.3f);
            splat = MeshGen.Splat(9);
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

        void OnDestroy()
        {
            if (verts.IsCreated) verts.Dispose();
        }

        // Two numbers that vary smoothly over a square and meet themselves at its edges.
        static Texture2D MakeRipple()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var rnd = new System.Random(0x5eed);
            var v = new float[2, n, n];
            for (int ch = 0; ch < 2; ch++)
                for (int o = 0; o < 2; o++)
                {
                    int g = o == 0 ? 8 : 16;
                    var l = new float[g, g];
                    for (int y = 0; y < g; y++) for (int x = 0; x < g; x++) l[x, y] = (float)rnd.NextDouble();
                    for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float fx = x * g / (float)n, fy = y * g / (float)n;
                        int x0 = (int)fx, y0 = (int)fy, x1 = (x0 + 1) % g, y1 = (y0 + 1) % g;
                        float ux = Mathf.SmoothStep(0, 1, fx - x0), uy = Mathf.SmoothStep(0, 1, fy - y0);
                        v[ch, x, y] += Mathf.Lerp(Mathf.Lerp(l[x0, y0], l[x1, y0], ux), Mathf.Lerp(l[x0, y1], l[x1, y1], ux), uy) * (o == 0 ? 0.667f : 0.333f);
                    }
                }
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, new Color(v[0, x, y], v[1, x, y], 0, 1));
            t.Apply();
            return t;
        }

        static Card New(Vector3 p, float life, Vector4 rect)
        {
            return new Card
            {
                p = p, life = life, rect = rect, r0 = 1, r1 = 1, swell = 2, tall = 1, turn = R(0, 6.3f), a = 1, fadeIn = 0.03f, fadeOut = 0.3f,
                thick = 1.5f, heart = 1, floor = -1000f, soft = 0.4f, own = Random.value, c0 = Vector3.one, c1 = Vector3.one
            };
        }

        void Add(Card c)
        {
            c.live = true;
            cards[cardHead] = c;
            cardHead = (cardHead + 1) % MaxCards;
        }

        void Puff(Vector3 p, Vector3 v, float r0, float r1, float life, Vector3 c0, Vector3 c1, float a, float drag, float fall, float lit = 0, float litFor = 0, float wait = 0)
        {
            var c = New(p, life, Tile(Random.Range(0, Puffs)));
            c.v = v; c.r0 = r0; c.r1 = r1; c.c0 = c0; c.c1 = c1; c.a = a; c.drag = drag; c.fall = fall; c.wait = wait;
            c.spin = R(-0.4f, 0.4f); c.wind = 0.4f; c.fadeIn = Mathf.Min(0.12f, life * 0.15f); c.thick = 1.7f; c.heart = 0.5f; c.heat0 = lit; c.heat1 = litFor;
            c.floor = 0; c.soft = 0.5f;
            Add(c);
        }

        // ---- shots -----------------------------------------------------------------------------

        public void Tracer(Vector3 a, Vector3 b)
        {
            tracers[tracerHead] = new Shot { a = a, b = b, t = 0 };
            tracerHead = (tracerHead + 1) % MaxTracers;
        }

        public void Muzzle(Vector3 p, float size, Vector3 dir = default)
        {
            if (dir != Vector3.zero)
            {
                // Burning gas along the barrel, then the glow of it.
                int t = Random.Range(0, 5);
                var c = New(p + dir * size * 0.75f, 0.06f, new Vector4(t / 5f, 0, (t + 1) / 5f, 1));
                c.kind = 2; c.lies = 1; c.v = dir * 0.01f; c.along = size * 1.4f; c.r0 = size * 0.8f; c.r1 = size; c.c0 = new Vector3(9f, 5.2f, 1.8f); c.c1 = new Vector3(5f, 2f, 0.4f); c.fadeIn = 0; c.fadeOut = 0.5f;
                Add(c);
            }
            var g = New(p, 0.06f, Tile(Dot));
            g.kind = 3; g.r0 = size * 0.35f; g.r1 = size * 0.7f; g.c0 = new Vector3(5f, 3.2f, 1.3f); g.c1 = new Vector3(2.5f, 1f, 0.2f); g.glow = 1; g.fadeIn = 0; g.a = 0.8f;
            Add(g);
            if (Random.value < 0.3f) Glow(p, Palette.Tracer, 14f, 9f, 0.06f);
            if (Random.value < 0.2f) Puff(p, Vector3.up * 0.5f + dir * 1.5f, 0.12f, 0.55f, 0.9f, Grey(0.4f), Grey(0.45f), 0.22f, 2f, -0.2f);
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

        // ---- gore ------------------------------------------------------------------------------

        public void Blood(Vector3 p)
        {
            var red = new Vector3(0.11f, 0.006f, 0.005f);
            var c = New(p, R(0.45f, 0.7f), Tile(Clod + Random.Range(0, 3)));
            c.v = new Vector3(R(-1.6f, 1.6f), R(1.6f, 3.2f), R(-1.6f, 1.6f)); c.fall = 9.8f; c.drag = 0.8f; c.r0 = 0.12f; c.r1 = R(0.55f, 0.95f); c.c0 = c.c1 = red; c.thick = 3f; c.floor = 0; c.soft = 0.15f; c.fadeOut = 0.5f; c.fadeIn = 0.02f;
            Add(c);
            Puff(p, new Vector3(R(-0.8f, 0.8f), R(0.3f, 1f), R(-0.8f, 0.8f)), 0.15f, R(0.6f, 1.1f), R(0.5f, 1.1f), red * 1.2f, red * 0.9f, 0.45f, 3f, 0.4f);
        }

        // ---- fire ------------------------------------------------------------------------------

        // One flame standing on something: a photograph of a tall flame, boiling, gone in under a second.
        public void Flame(Vector3 p, float size)
        {
            bool tall = Random.value < 0.75f;
            var c = New(p + new Vector3(R(-0.25f, 0.25f), -0.1f, R(-0.25f, 0.25f)) * size, R(0.55f, 1.0f), Stills[tall ? Random.Range(5, 8) : Random.Range(3, 5)]);
            c.kind = 1; c.lies = tall ? 3 : 0; c.tall = tall ? 2.0f : 1f;
            c.r0 = size * R(0.28f, 0.4f); c.r1 = size * R(0.42f, 0.6f); c.swell = 1.5f;
            c.v = new Vector3(R(-0.2f, 0.2f), R(0.5f, 1.2f), R(-0.2f, 0.2f)); c.fall = -0.8f; c.wind = 0.5f;
            c.heat0 = R(1.0f, 1.25f); c.heat1 = 0.25f; c.fadeIn = 0.14f; c.fadeOut = 0.45f; c.turn = tall ? 0 : c.turn; c.spin = tall ? 0 : R(-0.4f, 0.4f);
            Add(c);
            if (size > 1.5f && Random.value < 0.35f)
                Puff(p + Vector3.up * size * 1.1f, new Vector3(R(-0.4f, 0.4f), R(1.6f, 2.8f), R(-0.4f, 0.4f)), size * 0.35f, size * R(0.9f, 1.3f), R(2.6f, 4.2f), Grey(0.02f), Grey(0.09f), 0.6f, 0.5f, -0.5f, 0.35f, 0.5f);
        }

        float jetCarry;

        // A stream of burning fuel: a thin white-hot rope that opens into rolling fire.
        public void FlameJet(Vector3 muzzle, Vector3 dir, float dt)
        {
            jetCarry += dt * 75f;
            while (jetCarry >= 1f)
            {
                jetCarry -= 1f;
                float life = R(0.42f, 0.62f);
                var c = New(muzzle + dir * R(0f, 0.4f), life, Stills[Random.Range(0, 4)]);
                c.kind = 1; c.v = (dir + Random.insideUnitSphere * 0.05f) * R(20f, 25f); c.drag = 0.9f; c.fall = -1.5f;
                c.r0 = 0.12f; c.r1 = R(1.1f, 1.8f); c.swell = 0.75f; c.heat0 = 1.9f; c.heat1 = 0.15f; c.fadeIn = 0.02f; c.fadeOut = 0.6f; c.spin = R(-2f, 2f);
                Add(c);
                if (Random.value < 0.6f)
                {
                    var s = New(muzzle + dir * R(0.2f, 1.5f), 0.22f, Tile(Streak));
                    s.kind = 3; s.lies = 1; s.v = dir * 26f; s.along = 1.3f; s.r0 = 0.14f; s.r1 = 0.3f; s.glow = 1; s.c0 = new Vector3(9f, 5.6f, 2f); s.c1 = new Vector3(6f, 2.2f, 0.4f); s.thick = 2.5f; s.fadeIn = 0;
                    Add(s);
                }
            }
            if (Random.value < dt * 10f) Puff(muzzle + dir * R(6f, 11f) + Vector3.up, Vector3.up * 2.2f, 0.6f, R(1.8f, 2.8f), R(2f, 3.4f), Grey(0.02f), Grey(0.08f), 0.55f, 0.6f, -0.5f, 0.4f, 0.4f);
        }

        public void Dust(Vector3 p, float spread, int count, float size, float life)
        {
            Vector3 d0 = Rgb(Palette.Dust, 0.75f), d1 = Rgb(Palette.Dust, 0.95f);
            for (int i = 0; i < count; i++)
            {
                Vector3 o = new Vector3(R(-spread, spread), R(0f, spread * 0.4f), R(-spread, spread));
                Vector3 v = new Vector3(o.x, 0, o.z).normalized * R(1f, 5f) + Vector3.up * R(0.3f, 2f);
                Puff(p + o, v, size * 0.25f, size * R(0.5f, 0.85f), life * R(0.8f, 1.4f), d0 * R(0.7f, 1f), d1, 0.5f, 1.6f, -0.1f);
            }
        }

        public void Smoke(Vector3 p, float size, float life)
        {
            Puff(p, new Vector3(R(-0.4f, 0.4f), R(1.5f, 3f), R(-0.4f, 0.4f)), size * 0.3f, size * 0.7f, life, Grey(0.025f), Grey(0.10f), 0.7f, 0.4f, -0.5f, 0.2f, 0.5f);
        }

        public void Scorch(Vector3 p, float size)
        {
            scorch[scorchHead] = Matrix4x4.TRS(new Vector3(p.x, 0.012f + (scorchHead % 10) * 0.0008f, p.z), Quaternion.Euler(0, Random.value * 360f, 0), new Vector3(size, 1, size));
            scorchHead = (scorchHead + 1) % MaxScorch;
            if (scorchCount < MaxScorch) scorchCount++;
        }

        // The layers of a car going up, scaled to the blast: flash, fireball, the smoke it turns into, a black
        // column, dust rolled out along the ground with a ring ahead of it, sparks, embers and thrown ground.
        // Only what is seen and heard by the player: what the horde hears of a blast is Game.Blast's.
        public void Explosion(Vector3 p, float radius)
        {
            float k = radius / 3.0f;
            Vector3 foot = new Vector3(p.x, 0.05f, p.z);
            System.Func<Vector3> any = () => Random.onUnitSphere;

            var f = New(p, 0.09f, Tile(Dot));
            f.kind = 3; f.r0 = 2.4f * k; f.r1 = 4f * k; f.c0 = new Vector3(7f, 5f, 2.6f); f.c1 = new Vector3(4f, 2f, 0.6f); f.glow = 1; f.fadeIn = 0; f.fadeOut = 0.15f; f.thick = 1.3f;
            Add(f);
            f = New(p, 0.07f, Tile(Rays));
            f.kind = 3; f.r0 = 2.2f * k; f.r1 = 5f * k; f.c0 = new Vector3(8f, 5.4f, 2.4f); f.c1 = new Vector3(4f, 2f, 0.6f); f.glow = 1; f.fadeIn = 0; f.fadeOut = 0.1f; f.thick = 1.6f;
            Add(f);

            const int balls = 18;
            for (int i = 0; i < balls; i++)
            {
                Vector3 way = any();
                way.y = Mathf.Abs(way.y) * 0.8f + 0.15f;
                bool last = i / (float)balls > 0.72f;
                int still = last ? Random.Range(3, 5) : new[] { 0, 0, 0, 1, 1, 2 }[Random.Range(0, 6)];
                var c = New(p + way * R(0.05f, 0.45f) * 1.4f * k, R(0.85f, 1.45f), Stills[still]);
                c.kind = 1; c.v = way * R(0.45f, 1f) * 4f * k * (last ? 0.5f : 1f); c.v.y = (way.y * 1.6f + R(0.5f, 1f) * 4f) * k;
                c.wait = i < 2 ? 0 : R(0, 0.28f); c.drag = 2.6f; c.fall = -2.4f * k;
                c.r0 = 0.7f * k * R(0.8f, 1.2f); c.r1 = 2.7f * k * R(0.75f, 1.15f) * (last ? 0.8f : 1f); c.swell = 2.4f; c.tall = still == 0 ? 0.9f : 1f;
                c.turn = still == 0 ? R(-0.5f, 0.5f) : R(0, 6.3f); c.spin = R(-0.5f, 0.5f); c.fadeOut = 0.45f; c.heat0 = 1.6f * R(0.9f, 1.1f); c.heat1 = 0; c.floor = 0; c.soft = 0.4f;
                Add(c);
            }
            for (int i = 0; i < 12; i++)
            {
                Vector3 way = any();
                way.y = Mathf.Abs(way.y);
                Puff(p + way * R(0.1f, 0.6f) * k, new Vector3(way.x * 3.2f * R(0.4f, 1f), R(3.4f, 6.6f) * (0.35f + 0.65f * way.y), way.z * 3.2f * R(0.4f, 1f)) * k,
                    0.9f * k * R(0.8f, 1.2f), 3.4f * k * R(0.8f, 1.2f), R(3.2f, 5f), Grey(0.03f * R(0.8f, 1.5f)), Grey(0.16f), 0.95f, 2.0f, -1.6f, 0.9f, 0.6f, R(0.05f, 0.5f));
            }
            for (int i = 0; i < 8; i++)
                Puff(p + new Vector3(R(-0.5f, 0.5f), 2f * R(0.6f, 1.1f), R(-0.5f, 0.5f)) * k, new Vector3(R(-0.4f, 0.4f), 2.5f * R(0.85f, 1.2f), R(-0.4f, 0.4f)) * k,
                    1.0f * k, 3.4f * k * R(0.85f, 1.2f), R(5f, 8f), Grey(0.035f), Grey(0.17f), 0.92f, 0.42f, -0.55f, 0.5f, 0.8f, 0.4f + i * 0.3f);

            Vector3 d0 = Rgb(Palette.Dust, 0.55f), d1 = Rgb(Palette.Dust, 0.75f);
            for (int i = 0; i < 12; i++)
            {
                float a = (i + Random.value) / 12f * 6.283f;
                Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Puff(foot + o * 0.4f + Vector3.up * 0.3f, o * 7.5f * k * 2.6f * R(0.5f, 0.8f) + Vector3.up * R(0.3f, 1.1f), 0.5f * k, 1.7f * k * R(0.8f, 1.25f), R(1.7f, 3f), d0, d1, 0.5f, 2.8f, -0.15f, 0.25f, 0.2f);
            }
            var ring = New(foot + Vector3.up * 0.1f, 0.9f, Tile(Ring));
            ring.kind = 3; ring.lies = 2; ring.r0 = 0.5f * k; ring.r1 = 6f * k; ring.swell = 2.2f; ring.spin = 0.25f; ring.c0 = d0; ring.c1 = d1; ring.a = 0.5f; ring.fadeOut = 0.2f;
            Add(ring);
            ring = New(foot + Vector3.up * 0.12f, 0.24f, Tile(Hoop));
            ring.kind = 3; ring.lies = 2; ring.r0 = 0.4f * k; ring.r1 = 7f * k; ring.swell = 1.2f; ring.c0 = ring.c1 = Vector3.one * 0.85f; ring.a = 0.15f; ring.fadeOut = 0.35f; ring.glow = 1;
            Add(ring);
            for (int i = 0; i < 24; i++)
            {
                Vector3 way = any();
                way.y = Mathf.Abs(way.y) * 0.9f + 0.05f;
                var c = New(p, R(0.35f, 1f), Tile(Streak));
                c.kind = 3; c.lies = 1; c.v = way * R(10f, 28f) * Mathf.Sqrt(k); c.along = 0.022f; c.drag = 1.5f; c.fall = 9.8f; c.r0 = R(0.05f, 0.09f); c.r1 = 0.03f; c.glow = 1; c.c0 = new Vector3(8f, 4.2f, 1.3f); c.c1 = new Vector3(3f, 1f, 0.15f); c.thick = 2.5f; c.fadeIn = 0; c.fadeOut = 0.5f;
                Add(c);
            }
            for (int i = 0; i < 4; i++)
            {
                var c = New(p + any() * 0.3f, R(0.25f, 0.4f), Tile(Embers));
                c.kind = 3; c.v = any() * 2f + Vector3.up * 2f; c.drag = 2; c.r0 = 0.4f * k; c.r1 = 2.7f * k * R(0.9f, 1.3f); c.glow = 1; c.c0 = new Vector3(4f, 1.9f, 0.45f); c.c1 = new Vector3(2f, 0.6f, 0.06f); c.a = 0.6f; c.thick = 2.2f; c.fadeIn = 0.015f;
                Add(c);
            }
            bursts[burstHead] = new Burst { p = foot, t = 0, size = Mathf.Clamp(k * 0.75f, 0.8f, 1.9f), turn = R(0, 6.28f), live = true };
            burstHead = (burstHead + 1) % MaxBursts;

            Glow(p, new Color(1f, 0.62f, 0.3f), 520f * k, radius * 7f, 0.9f);
            Scorch(p, radius * 0.9f);
            game.rig.Shake(Mathf.Clamp(radius * 0.12f, 0.2f, 1.2f), p);
            game.sfx.Play(game.sfx.explosion, p, 1f, R(0.85f, 1.1f), 0.08f);
            if (game.sfx.heavy != null) game.sfx.Play(game.sfx.heavy, p, 0.8f, R(0.45f, 0.6f), 0.08f);
        }

        public void HealSpark(Vector3 p)
        {
            for (int i = 0; i < 3; i++)
            {
                var c = New(p + Random.insideUnitSphere * 0.4f, R(0.5f, 0.8f), Tile(Dot));
                c.kind = 3; c.v = Vector3.up * R(0.6f, 1.1f); c.r0 = 0.07f; c.r1 = 0.03f; c.glow = 1; c.c0 = new Vector3(0.5f, 2.6f, 0.9f); c.c1 = new Vector3(0.2f, 1.2f, 0.4f); c.drag = 0.5f;
                Add(c);
            }
        }

        // A scream seen: a ring thrown out along the ground.
        public void ShockRing(Vector3 p, float radius)
        {
            var c = New(p, 0.7f, Tile(Hoop));
            c.kind = 3; c.lies = 2; c.r0 = 0.5f; c.r1 = radius; c.swell = 2f; c.c0 = new Vector3(1.4f, 0.2f, 0.12f); c.c1 = new Vector3(0.6f, 0.05f, 0.03f); c.glow = 1; c.a = 0.16f; c.fadeOut = 0.3f;
            Add(c);
        }

        // A bloater going: a burst of filth and a bank of gas that hangs.
        public void Filth(Vector3 p)
        {
            var dark = new Vector3(0.10f, 0.11f, 0.02f);
            for (int i = 0; i < 7; i++)
            {
                var c = New(p + Vector3.up, R(0.6f, 1f), Tile(Clod + Random.Range(0, 3)));
                c.v = new Vector3(R(-4f, 4f), R(3f, 6f), R(-4f, 4f)); c.fall = 9.8f; c.r0 = 0.3f; c.r1 = R(0.9f, 1.6f); c.c0 = c.c1 = i % 2 == 0 ? dark : new Vector3(0.13f, 0.02f, 0.01f); c.thick = 3f; c.floor = 0; c.soft = 0.15f;
                Add(c);
            }
            for (int i = 0; i < 9; i++)
                Puff(p + Random.insideUnitSphere + Vector3.up * 0.8f, new Vector3(R(-2f, 2f), R(0.3f, 1.4f), R(-2f, 2f)), 0.6f, R(1.8f, 2.8f), R(2.4f, 4f), new Vector3(0.16f, 0.20f, 0.04f), new Vector3(0.22f, 0.24f, 0.10f), 0.5f, 1.8f, 0.02f);
        }

        // Smoke left behind by something flying.
        public void Trail(Vector3 p)
        {
            Puff(p, Random.insideUnitSphere * 0.3f, 0.1f, 0.5f, 1.1f, Grey(0.45f), Grey(0.5f), 0.4f, 1f, -0.1f);
        }

        readonly Vector4[] flashAt = new Vector4[4], flashRgb = new Vector4[4];

        // The same lights as plain numbers, for shaders that do not go through the pipeline's lighting.
        void Flashes()
        {
            int n = 0;
            for (int i = 0; i < LightCount && n < 4; i++)
            {
                var l = lights[i];
                if (!l.enabled) continue;
                Vector3 p = l.transform.position;
                Color c = l.color.linear * l.intensity;
                flashAt[n] = new Vector4(p.x, p.y, p.z, 1f / (l.range * l.range));
                flashRgb[n++] = new Vector4(c.r, c.g, c.b, 0);
            }
            for (; n < 4; n++) flashRgb[n] = Vector4.zero;
            Shader.SetGlobalVectorArray("_HordeFlashAt", flashAt);
            Shader.SetGlobalVectorArray("_HordeFlash", flashRgb);
        }

        public void Clear()
        {
            for (int i = 0; i < cards.Length; i++) cards[i].live = false;
            for (int i = 0; i < bursts.Length; i++) bursts[i].live = false;
            for (int i = 0; i < tracers.Length; i++) tracers[i].t = 99f;
            for (int i = 0; i < LightCount; i++) { lights[i].enabled = false; lightLife[i] = 0; }
            scorchCount = 0;
        }

        public void Heat(Vector3 p, float radius, float life)
        {
            var c = New(new Vector3(p.x, p.y + 0.05f, p.z), life, Tile(Dot));
            c.kind = 3; c.lies = 2; c.r0 = radius * 0.8f; c.r1 = radius; c.glow = 1; c.c0 = Vector3.one * 1.1f; c.c1 = Vector3.one * 0.25f; c.a = 0.6f; c.thick = 1.2f; c.fadeIn = 0; c.fadeOut = 0.85f;
            Add(c);
        }

        // Dust driven out along the ground under a rotor.
        public void Wash(Vector3 p, Vector3 way)
        {
            Puff(p, way * R(7f, 12f) + Vector3.up * R(0.1f, 0.5f), 0.4f, R(1.2f, 2f), R(0.7f, 1.2f), Rgb(Palette.Dust, 0.6f), Rgb(Palette.Dust, 0.7f), 0.22f, 2.2f, 0f);
        }

        // A heavy round striking the street.
        public void Spark(Vector3 p)
        {
            for (int i = 0; i < 4; i++)
            {
                var c = New(p, R(0.12f, 0.3f), Tile(Streak));
                c.kind = 3; c.lies = 1; c.v = new Vector3(R(-7f, 7f), R(3f, 9f), R(-7f, 7f)); c.along = 0.02f; c.fall = 9.8f; c.r0 = 0.05f; c.r1 = 0.02f; c.glow = 1; c.c0 = new Vector3(7f, 4f, 1.4f); c.c1 = new Vector3(3f, 1f, 0.2f); c.thick = 2.5f; c.fadeIn = 0;
                Add(c);
            }
            Puff(p, Vector3.up * R(1f, 2.5f), 0.15f, R(0.6f, 1f), R(0.5f, 0.9f), Rgb(Palette.Dust, 0.6f), Rgb(Palette.Dust, 0.8f), 0.55f, 2f, 0.1f);
        }

        public void Ping(Vector3 p)
        {
            ping.position = new Vector3(p.x, 0.08f, p.z);
            ping.gameObject.SetActive(true);
            pingT = 0;
        }

        // ---- every frame -----------------------------------------------------------------------

        static float Smooth(float a, float b, float x)
        {
            x = Mathf.Clamp01((x - a) / Mathf.Max(1e-5f, b - a));
            return x * x * (3f - 2f * x);
        }

        void DrawCards(float dt)
        {
            Vector3 eye = game.cam.transform.position;
            Vector3 sun = RenderSettings.sun != null ? -RenderSettings.sun.transform.forward : Vector3.up;
            int n = 0;
            for (int i = 0; i < MaxCards; i++)
            {
                if (!cards[i].live) continue;
                ref Card c = ref cards[i];
                if (c.wait > 0) { c.wait -= dt; continue; }
                c.age += dt;
                if (c.age >= c.life) { c.live = false; continue; }
                c.v.y -= c.fall * dt;
                if (c.drag > 0 || c.wind > 0)
                {
                    float slow = Mathf.Exp(-c.drag * dt);
                    Vector3 w = Wind * c.wind;
                    c.v.x = w.x + (c.v.x - w.x) * slow;
                    c.v.z = w.z + (c.v.z - w.z) * slow;
                    c.v.y *= slow;
                }
                c.p += c.v * dt;
                c.turn += c.spin * dt;
                if (c.lies == 1 && c.p.y < -0.2f) { c.live = false; continue; }
                far[n] = -(c.p - eye).sqrMagnitude;
                order[n++] = i;
            }
            live = n;
            if (n == 0) return;
            System.Array.Sort(far, order, 0, n);
            int q = 0;
            for (int k = 0; k < n; k++)
            {
                ref Card c = ref cards[order[k]];
                float u = c.age / c.life;
                float shows = c.a * (c.fadeIn > 0 ? Smooth(0, c.fadeIn, c.age) : 1f) * (1f - Smooth(c.fadeOut, 1f, u));
                if (shows <= 0.003f) continue;
                float r = c.r0 + (c.r1 - c.r0) * (1f - Mathf.Pow(1f - u, c.swell));
                Vector3 toEye = eye - c.p;
                float dist = toEye.magnitude;
                Vector3 e = toEye / Mathf.Max(dist, 1e-4f), right, up, mid = c.p;
                if (c.lies == 1)
                {
                    float len = c.along > 0.1f ? c.along * 0.5f : Mathf.Max(c.along * c.v.magnitude, r * 2f) * 0.5f;
                    up = c.v.normalized * len;
                    right = Vector3.Cross(up, e).normalized * r;
                }
                else if (c.lies == 2)
                {
                    float cs = Mathf.Cos(c.turn), sn = Mathf.Sin(c.turn);
                    right = new Vector3(cs, 0, sn) * r;
                    up = new Vector3(-sn, 0, cs) * r;
                }
                else if (c.lies == 3)
                {
                    // Stands on its foot; looked at from above it leans back just far enough not to thin to a line.
                    Vector3 stand = Vector3.up;
                    float along = e.y;
                    const float steep = 0.62f;
                    if (along > steep)
                    {
                        Vector3 across = Vector3.up - e * along + new Vector3(Mathf.Cos(c.own * 31.4f), 0, Mathf.Sin(c.own * 31.4f)) * 0.22f;
                        across = (across - e * Vector3.Dot(across, e)).normalized;
                        stand = e * steep + across * Mathf.Sqrt(1f - steep * steep);
                    }
                    right = Vector3.Cross(stand, e).normalized * r;
                    up = stand * (r * c.tall);
                    mid += up * 0.85f;
                }
                else
                {
                    Vector3 rf = Mathf.Abs(e.y) > 0.98f ? Vector3.right : Vector3.up;
                    Vector3 r0 = Vector3.Cross(rf, e).normalized, u0 = Vector3.Cross(e, r0);
                    float cs = Mathf.Cos(c.turn), sn = Mathf.Sin(c.turn);
                    right = (r0 * cs + u0 * sn) * r;
                    up = (u0 * cs - r0 * sn) * (r * c.tall);
                }
                if (c.lies != 2) shows *= Smooth(0.3f * r, 0.3f * r + Mathf.Max(0.7f, 0.6f * r), dist);
                Vector3 col = Vector3.Lerp(c.c0, c.c1, u);
                var tint = new Vector4(col.x, col.y, col.z, shows);
                float heat = c.kind == 1 ? c.heat1 + (c.heat0 - c.heat1) * Mathf.Pow(1f - u, 1.6f) : c.heat1 > 0 ? c.heat0 * Mathf.Exp(-c.age / c.heat1) : 0f;
                var kind = new Vector4(c.kind, c.glow, heat, c.own);
                float hw = right.magnitude, hh = up.magnitude;
                for (int j = 0; j < 4; j++)
                {
                    float x = j == 0 || j == 1 ? -1 : 1, y = j == 0 || j == 3 ? -1 : 1;
                    Vector3 off = right * x + up * y, w = mid + off;
                    float m = off.magnitude;
                    Vector3 way = m > 1e-4f ? off / m : Vector3.up;
                    float lit = c.lies == 2 ? 1f : 0.8f + 0.22f * way.y + 0.3f * Mathf.Max(0, Vector3.Dot(way, sun));
                    verts[q * 4 + j] = new Vtx
                    {
                        pos = w, on = new Vector4(x, y, hw, hh), rect = c.rect, tint = tint, kind = kind,
                        more = new Vector4(c.thick, c.heart, lit, c.floor < -999f ? 1f : (w.y - c.floor) / c.soft)
                    };
                }
                q++;
            }
            if (q == 0) return;
            cardMesh.SetVertexBufferData(verts, 0, 0, q * 4, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers);
            cardMesh.SetSubMesh(0, new SubMeshDescriptor(0, q * 6) { bounds = world, vertexCount = q * 4 }, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            Graphics.RenderMesh(new RenderParams(cardMat) { worldBounds = world, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, cardMesh, 0, Matrix4x4.identity);
        }

        void LateUpdate()
        {
            if (Bench.Blind) return;
            if (game == null) return;
            float dt = Time.deltaTime;
            DrawCards(dt);
            for (int i = 0; i < MaxBursts; i++)
            {
                if (!bursts[i].live) continue;
                bursts[i].t += dt;
                float t = bursts[i].t;
                // It lies a few seconds, then sinks into the ground.
                float sink = Mathf.Max(0, t - 6f) * 0.12f;
                if (t > 10f) { bursts[i].live = false; continue; }
                block.SetVector("_Clock", new Vector4(t, bursts[i].size, bursts[i].turn, sink));
                block.SetColor("_Top", new Color(0.16f, 0.15f, 0.14f));
                Graphics.RenderMesh(new RenderParams(burstMat) { worldBounds = new Bounds(bursts[i].p, Vector3.one * 40f), matProps = block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true }, burstMesh, 0, Matrix4x4.Translate(bursts[i].p));
            }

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
            if (n > 0)
                Graphics.RenderMeshInstanced(new RenderParams(tracerMat) { worldBounds = world, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, cube, 0, matrices, n, 0);
            if (scorchCount > 0)
                Graphics.RenderMeshInstanced(new RenderParams(scorchMat) { worldBounds = world, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true }, splat, 0, scorch, scorchCount, 0);

            Flashes();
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

    // Draws a thing that moves in the tick (30 a second) smoothly on a faster screen. The root transform is where
    // the simulation has it, and everything that reads a position for the fight reads the root. What is drawn hangs
    // under `view`, a child that each frame is put part-way from where the root stood when the last tick began to
    // where that tick left it. During a tick the view sits on the root, so parts placed in world space land right.
    public class Smooth
    {
        // Further than this in one tick is a placement (onto a roof, out of a door), not a movement: no streak.
        const float Jump = 4f;
        readonly Transform root, view;
        Vector3 from;
        Quaternion turn;
        bool off;

        public Smooth(Transform root, Transform view)
        {
            this.root = root;
            this.view = view;
            from = root.position;
            turn = root.rotation;
        }

        // The start of a tick, before anything moves.
        public void Keep()
        {
            Rest();
            from = root.position;
            turn = root.rotation;
        }

        // Back on the root.
        public void Rest()
        {
            if (!off) return;
            off = false;
            view.localPosition = Vector3.zero;
            view.localRotation = Quaternion.identity;
        }

        // A frame: a of the way (0 to 1) from the last tick's start to its end.
        public void Draw(float a)
        {
            Vector3 p = root.position;
            Quaternion r = root.rotation;
            if (a >= 1f || p == from && r == turn || (p - from).sqrMagnitude > Jump * Jump) { Rest(); return; }
            off = true;
            view.SetPositionAndRotation(Vector3.Lerp(from, p, a), Quaternion.Slerp(turn, r, a));
        }
    }
}
