using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // Builds meshes out of boxes so every unit, zombie and building is one renderer.
    public class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<List<int>> subs = new List<List<int>>();
        // Boxes get texture coordinates in metres, for the tiled library surfaces.
        public bool metric;

        List<int> Sub(int i)
        {
            while (subs.Count <= i) subs.Add(new List<int>());
            return subs[i];
        }

        // u x r must equal n.
        void Face(Vector3 c, Quaternion rot, Vector3 n, Vector3 r, Vector3 u, float hn, float hr, float hu, int sub, Rect uv)
        {
            int b = verts.Count;
            if (metric) uv = new Rect(0, 0, hr * 2f, hu * 2f);
            Vector3 o = n * hn;
            verts.Add(c + rot * (o - r * hr - u * hu));
            verts.Add(c + rot * (o - r * hr + u * hu));
            verts.Add(c + rot * (o + r * hr + u * hu));
            verts.Add(c + rot * (o + r * hr - u * hu));
            Vector3 wn = rot * n;
            for (int i = 0; i < 4; i++) normals.Add(wn);
            uvs.Add(new Vector2(uv.xMin, uv.yMin));
            uvs.Add(new Vector2(uv.xMin, uv.yMax));
            uvs.Add(new Vector2(uv.xMax, uv.yMax));
            uvs.Add(new Vector2(uv.xMax, uv.yMin));
            var t = Sub(sub);
            t.Add(b); t.Add(b + 1); t.Add(b + 2);
            t.Add(b); t.Add(b + 2); t.Add(b + 3);
        }

        public void Box(Vector3 c, Vector3 size, Quaternion rot, int sub = 0)
        {
            Vector3 h = size * 0.5f;
            var uv = new Rect(0, 0, 1, 1);
            Face(c, rot, Vector3.back, Vector3.right, Vector3.up, h.z, h.x, h.y, sub, uv);
            Face(c, rot, Vector3.forward, Vector3.left, Vector3.up, h.z, h.x, h.y, sub, uv);
            Face(c, rot, Vector3.right, Vector3.forward, Vector3.up, h.x, h.z, h.y, sub, uv);
            Face(c, rot, Vector3.left, Vector3.back, Vector3.up, h.x, h.z, h.y, sub, uv);
            Face(c, rot, Vector3.up, Vector3.right, Vector3.forward, h.y, h.x, h.z, sub, uv);
            Face(c, rot, Vector3.down, Vector3.right, Vector3.back, h.y, h.x, h.z, sub, uv);
        }

        // Makes sure there are at least n submeshes, so a material list always lines up.
        public void Reserve(int n) { if (n > 0) Sub(n - 1); }

        public void Box(Vector3 c, Vector3 size, int sub = 0)
        {
            Box(c, size, Quaternion.identity, sub);
        }

        // A building shell with its base at y = 0. Walls go to submesh 0 with UVs in facade tiles,
        // the roof to submesh 1.
        public void Building(float w, float h, float d, float tile, float uOff)
        {
            Vector3 c = new Vector3(0, h * 0.5f, 0);
            Quaternion q = Quaternion.identity;
            float hw = w * 0.5f, hh = h * 0.5f, hd = d * 0.5f;
            float v = h / tile;
            Face(c, q, Vector3.back, Vector3.right, Vector3.up, hd, hw, hh, 0, new Rect(uOff, 0, w / tile, v));
            Face(c, q, Vector3.forward, Vector3.left, Vector3.up, hd, hw, hh, 0, new Rect(uOff, 0, w / tile, v));
            Face(c, q, Vector3.right, Vector3.forward, Vector3.up, hw, hd, hh, 0, new Rect(uOff, 0, d / tile, v));
            Face(c, q, Vector3.left, Vector3.back, Vector3.up, hw, hd, hh, 0, new Rect(uOff, 0, d / tile, v));
            Face(c, q, Vector3.up, Vector3.right, Vector3.forward, hh, hw, hd, 1, new Rect(0, 0, w / 8f, d / 8f));
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i);
            m.RecalculateBounds();
            return m;
        }
    }

    public static class MeshGen
    {
        static Quaternion E(float x, float y, float z) { return Quaternion.Euler(x, y, z); }

        // Submesh 0 clothes, 1 skin. Origin at the feet, facing +Z.
        public static Mesh Zombie()
        {
            var b = new MeshBuilder();
            b.Box(new Vector3(-0.11f, 0.40f, 0.02f), new Vector3(0.17f, 0.80f, 0.19f), E(-4, 0, 0), 0);
            b.Box(new Vector3(0.11f, 0.40f, -0.04f), new Vector3(0.17f, 0.80f, 0.19f), E(6, 0, 0), 0);
            b.Box(new Vector3(0, 1.08f, 0.06f), new Vector3(0.44f, 0.62f, 0.25f), E(14, 0, 0), 0);
            b.Box(new Vector3(0.02f, 1.55f, 0.17f), new Vector3(0.22f, 0.24f, 0.23f), E(18, 0, 6), 1);
            b.Box(new Vector3(-0.27f, 1.27f, 0.33f), new Vector3(0.10f, 0.10f, 0.58f), E(-8, 4, 0), 1);
            b.Box(new Vector3(0.27f, 1.20f, 0.30f), new Vector3(0.10f, 0.10f, 0.54f), E(10, -6, 0), 1);
            return b.Build("Zombie");
        }

        // Submesh 0 uniform, 1 gear, 2 skin.
        public static Mesh Soldier(bool flamer)
        {
            var b = new MeshBuilder();
            b.Box(new Vector3(-0.11f, 0.41f, 0), new Vector3(0.18f, 0.82f, 0.20f), E(0, 0, 0), 0);
            b.Box(new Vector3(0.11f, 0.41f, 0.05f), new Vector3(0.18f, 0.82f, 0.20f), E(-8, 0, 0), 0);
            b.Box(new Vector3(0, 1.10f, 0), new Vector3(0.46f, 0.60f, 0.26f), E(4, 0, 0), 0);
            b.Box(new Vector3(0, 1.14f, 0.02f), new Vector3(0.50f, 0.42f, 0.32f), E(4, 0, 0), 1);
            b.Box(new Vector3(0, 1.56f, 0.03f), new Vector3(0.20f, 0.22f, 0.21f), 2);
            b.Box(new Vector3(0, 1.66f, 0.02f), new Vector3(0.27f, 0.14f, 0.29f), 0);
            b.Box(new Vector3(-0.26f, 1.22f, 0.20f), new Vector3(0.11f, 0.11f, 0.46f), E(12, 18, 0), 0);
            b.Box(new Vector3(0.26f, 1.20f, 0.16f), new Vector3(0.11f, 0.11f, 0.40f), E(20, -24, 0), 0);
            if (flamer)
            {
                b.Box(new Vector3(0, 1.15f, -0.24f), new Vector3(0.36f, 0.52f, 0.22f), 1);
                b.Box(new Vector3(0.05f, 1.16f, 0.52f), new Vector3(0.09f, 0.09f, 0.95f), 1);
            }
            else
            {
                b.Box(new Vector3(0.05f, 1.20f, 0.50f), new Vector3(0.06f, 0.10f, 0.86f), 1);
            }
            return b.Build(flamer ? "Flamer" : "Rifleman");
        }

        // Submesh 0 paint, 1 dark (wheels, glass). Facing +Z.
        public static Mesh Vehicle(float w, float l, float h, bool military)
        {
            var b = new MeshBuilder();
            float clearance = military ? 0.45f : 0.28f;
            float bodyH = h * 0.42f;
            b.Box(new Vector3(0, clearance + bodyH * 0.5f, 0), new Vector3(w, bodyH, l), 0);
            float cabL = l * (military ? 0.5f : 0.52f);
            float cabH = h - clearance - bodyH;
            b.Box(new Vector3(0, clearance + bodyH + cabH * 0.5f, -l * 0.06f), new Vector3(w * 0.9f, cabH, cabL), 0);
            b.Box(new Vector3(0, clearance + bodyH + cabH * 0.52f, -l * 0.06f), new Vector3(w * 0.92f, cabH * 0.55f, cabL * 0.9f), 1);
            float wr = military ? 0.48f : 0.33f;
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                b.Box(new Vector3(sx * (w * 0.5f - 0.05f), wr, sz * l * 0.32f), new Vector3(0.3f, wr * 2, wr * 2), 1);
            if (military)
            {
                b.Box(new Vector3(0, clearance + bodyH * 0.5f, l * 0.5f + 0.1f), new Vector3(w * 0.9f, 0.3f, 0.25f), 1);
                b.Box(new Vector3(0, h + 0.08f, -l * 0.06f), new Vector3(0.9f, 0.16f, 0.9f), 1);
            }
            return b.Build("Vehicle");
        }

        // Turret gun, pivot at origin, barrel along +Z.
        public static Mesh Turret()
        {
            var b = new MeshBuilder();
            b.Box(new Vector3(0, 0.18f, 0), new Vector3(0.5f, 0.36f, 0.5f), 0);
            b.Box(new Vector3(0, 0.30f, 0.65f), new Vector3(0.10f, 0.12f, 1.3f), 0);
            b.Box(new Vector3(0, 0.30f, -0.1f), new Vector3(0.62f, 0.5f, 0.08f), 0);
            return b.Build("Turret");
        }

        public static Mesh Building(float w, float h, float d, float uOff)
        {
            var b = new MeshBuilder();
            b.Building(w, h, d, 12.8f, uOff);
            return b.Build("Building");
        }

        public static Mesh Sandbags()
        {
            var b = new MeshBuilder();
            var rnd = new System.Random(7);
            for (int row = 0; row < 3; row++)
            for (int i = 0; i < 3 - (row == 2 ? 1 : 0); i++)
            {
                float x = -0.66f + i * 0.66f + (row % 2) * 0.33f + (float)(rnd.NextDouble() - 0.5) * 0.08f;
                b.Box(new Vector3(x, 0.17f + row * 0.31f, (float)(rnd.NextDouble() - 0.5) * 0.12f),
                    new Vector3(0.62f, 0.3f, 0.5f + row * -0.04f), E(0, (float)(rnd.NextDouble() - 0.5) * 14, 0), 0);
            }
            return b.Build("Sandbags");
        }

        public static Mesh Wire()
        {
            var b = new MeshBuilder();
            for (int i = 0; i < 7; i++)
            {
                float x = -0.9f + i * 0.3f;
                b.Box(new Vector3(x, 0.45f, 0), new Vector3(0.04f, 1.25f, 0.04f), E(0, 0, 45), 0);
                b.Box(new Vector3(x, 0.45f, 0), new Vector3(0.04f, 1.25f, 0.04f), E(45, 0, 0), 0);
                b.Box(new Vector3(x + 0.15f, 0.45f, 0), new Vector3(0.04f, 1.25f, 0.04f), E(0, 0, -45), 0);
                b.Box(new Vector3(x + 0.15f, 0.45f, 0), new Vector3(0.04f, 1.25f, 0.04f), E(-45, 0, 0), 0);
            }
            b.Box(new Vector3(-0.98f, 0.5f, 0), new Vector3(0.07f, 1.0f, 0.07f), 0);
            b.Box(new Vector3(0.98f, 0.5f, 0), new Vector3(0.07f, 1.0f, 0.07f), 0);
            return b.Build("Wire");
        }

        // Flat irregular splat lying on the ground, facing up.
        public static Mesh Splat(int seed)
        {
            var rnd = new System.Random(seed);
            const int n = 11;
            var v = new Vector3[n + 1];
            var nm = new Vector3[n + 1];
            var uv = new Vector2[n + 1];
            var t = new int[n * 3];
            v[0] = Vector3.zero;
            nm[0] = Vector3.up;
            uv[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2;
                float r = 0.45f + (float)rnd.NextDouble() * 0.55f;
                v[i + 1] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                nm[i + 1] = Vector3.up;
                uv[i + 1] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f);
                t[i * 3] = 0;
                t[i * 3 + 1] = 1 + (i + 1) % n;
                t[i * 3 + 2] = 1 + i;
            }
            var m = new Mesh { name = "Splat", vertices = v, normals = nm, uv = uv, triangles = t };
            m.RecalculateBounds();
            return m;
        }

        public static Mesh GroundQuad(float size)
        {
            float h = size * 0.5f;
            var m = new Mesh { name = "Ground" };
            m.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        public static Mesh Cube()
        {
            var b = new MeshBuilder();
            b.Box(Vector3.zero, Vector3.one, 0);
            return b.Build("Cube");
        }

        // Flat ring on the ground.
        public static Mesh Ring(float inner, float outer, int seg = 28)
        {
            var v = new Vector3[seg * 2];
            var nm = new Vector3[seg * 2];
            var t = new int[seg * 6];
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v[i * 2] = d * inner;
                v[i * 2 + 1] = d * outer;
                nm[i * 2] = nm[i * 2 + 1] = Vector3.up;
                int j = (i + 1) % seg;
                t[i * 6] = i * 2; t[i * 6 + 1] = j * 2; t[i * 6 + 2] = i * 2 + 1;
                t[i * 6 + 3] = j * 2; t[i * 6 + 4] = j * 2 + 1; t[i * 6 + 5] = i * 2 + 1;
            }
            var m = new Mesh { name = "Ring", vertices = v, normals = nm, triangles = t };
            m.RecalculateBounds();
            return m;
        }
    }

    public static class TexGen
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        public static float Noise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        public static float Fbm(float x, float y, int seed)
        {
            return Noise(x, y, seed) * 0.55f + Noise(x * 2.1f, y * 2.1f, seed + 1) * 0.3f + Noise(x * 4.3f, y * 4.3f, seed + 2) * 0.15f;
        }

        // Greyscale facade tile (4 x 4 windows) that the material colour tints, plus a lit-window map.
        public static Texture2D Facade(int seed, bool office, out Texture2D glow)
        {
            const int S = 256, C = 64;
            var px = new Color32[S * S];
            var gl = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                int cx = x / C, cy = y / C, lx = x % C, ly = y % C;
                float grime = Fbm(x * 0.03f, y * 0.02f, seed) * 0.35f + Noise(x * 0.35f, y * 0.05f, seed + 9) * 0.18f;
                float wall = 0.98f - grime + (Hash(x, y, seed) - 0.5f) * 0.14f;
                if (!office && (ly % 8 == 0 || (lx + (ly / 8 % 2) * 8) % 16 == 0)) wall *= 0.82f;
                if (ly < 3) wall *= 0.7f;
                int x0 = office ? 6 : 16, x1 = office ? 58 : 48, y0 = office ? 14 : 16, y1 = office ? 54 : 52;
                bool win = lx >= x0 && lx < x1 && ly >= y0 && ly < y1;
                bool frame = win && (lx < x0 + 2 || lx >= x1 - 2 || ly < y0 + 2 || ly >= y1 - 2 || lx == 32 || (!office && ly == 34));
                byte g = 0;
                float v = wall;
                if (win && !frame)
                {
                    float h = Hash(cx, cy, seed + 31);
                    bool broken = h > 0.8f;
                    v = 0.10f + Hash(x / 3, y / 3, seed + 5) * 0.06f + (broken ? 0f : (1f - (ly - y0) / (float)(y1 - y0)) * 0.10f);
                    if (h < 0.09f)
                    {
                        float flick = 0.6f + Hash(x / 5, y / 7, seed + 77) * 0.4f;
                        g = (byte)(255 * flick);
                        v = 0.5f;
                    }
                }
                else if (frame) v = wall * 0.55f;
                else if (ly >= y0 - 3 && ly < y0 && lx >= x0 - 2 && lx < x1 + 2) v = wall * 1.12f;
                byte bv = (byte)(Mathf.Clamp01(v) * 255);
                px[y * S + x] = new Color32(bv, bv, bv, 255);
                gl[y * S + x] = new Color32(g, g, g, 255);
            }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            t.SetPixels32(px);
            t.Apply(true, true);
            glow = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            glow.SetPixels32(gl);
            glow.Apply(true, true);
            return t;
        }

        public static Texture2D Roof(int seed)
        {
            const int S = 128;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float v = 0.75f + Fbm(x * 0.06f, y * 0.06f, seed) * 0.35f + (Hash(x, y, seed) - 0.5f) * 0.16f;
                if (x % 32 == 0 || y % 32 == 0) v *= 0.8f;
                byte b = (byte)(Mathf.Clamp01(v) * 255);
                px[y * S + x] = new Color32(b, b, b, 255);
            }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        // Irregular splatter with soft edges and a few stray droplets, white with alpha.
        public static Texture2D Splatter(int seed)
        {
            const int S = 128;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x - 63.5f) / 63.5f, dy = (y - 63.5f) / 63.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float arm = 0.55f + 0.3f * Noise(ang * 2.2f + 10f, seed * 3.1f, seed) + 0.15f * Noise(ang * 7f, 4f, seed + 3);
                float body = Mathf.Clamp01((arm - d) * 7f);
                float drop = Noise(x * 0.16f, y * 0.16f, seed + 7);
                float drops = d < 0.97f ? Mathf.Clamp01((drop - 0.78f) * 14f) * Mathf.Clamp01((1f - d) * 4f) : 0f;
                float a = Mathf.Clamp01(Mathf.Max(body, drops)) * (0.75f + 0.25f * Fbm(x * 0.09f, y * 0.09f, seed + 11));
                byte shade = (byte)(200 + 55 * Fbm(x * 0.2f, y * 0.2f, seed + 5));
                px[y * S + x] = new Color32(shade, shade, shade, (byte)(a * 255));
            }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        // Soft noisy puff for smoke, dust and fire.
        public static Texture2D Puff(int seed)
        {
            const int S = 64;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (0.55f + Fbm(x * 0.12f, y * 0.12f, seed) * 0.9f);
                byte b = (byte)(Mathf.Clamp01(a) * 255);
                px[y * S + x] = new Color32(255, 255, 255, b);
            }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
