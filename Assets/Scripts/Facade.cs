using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // Builds a building's shell as real geometry: window openings cut into the wall with depth, sills,
    // frames and glass, a storefront ground floor, string courses, a cornice, parapet and roof.
    // UVs are in metres, so any library surface can be applied at its true scale.
    public class FacadeBuilder
    {
        public const int Wall = 0, Trim = 1, Glass = 2, Frame = 3, Roof = 4, Base = 5, Board = 6, Cloth = 7, Subs = 8;

        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector4> tan = new List<Vector4>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] t = new List<int>[Subs];

        // The face being worked on: origin at its lower left corner, r to the right, o outward.
        Vector3 origin, r, o;

        public FacadeBuilder()
        {
            for (int i = 0; i < Subs; i++) t[i] = new List<int>();
        }

        // Corners in clockwise order seen from the front (a lower left, b upper left, c upper right, d lower right).
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int sub, float u0, float v0)
        {
            int k = v.Count;
            Vector3 right = d - a, up = b - a;
            Vector3 nn = Vector3.Cross(up, right).normalized;
            float w = right.magnitude, h = up.magnitude;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            Vector3 tr = w > 1e-5f ? right / w : Vector3.right;
            for (int i = 0; i < 4; i++) { n.Add(nn); tan.Add(new Vector4(tr.x, tr.y, tr.z, -1f)); }
            uv.Add(new Vector2(u0, v0)); uv.Add(new Vector2(u0, v0 + h)); uv.Add(new Vector2(u0 + w, v0 + h)); uv.Add(new Vector2(u0 + w, v0));
            var l = t[sub];
            l.Add(k); l.Add(k + 1); l.Add(k + 2); l.Add(k); l.Add(k + 2); l.Add(k + 3);
        }

        Vector3 P(float x, float y, float depth) { return origin + r * x + Vector3.up * y + o * depth; }

        void Rect(float x0, float y0, float x1, float y1, float depth, int sub)
        {
            if (x1 - x0 < 0.001f || y1 - y0 < 0.001f) return;
            Quad(P(x0, y0, depth), P(x0, y1, depth), P(x1, y1, depth), P(x1, y0, depth), sub, x0, y0);
        }

        // A bar standing proud of the face (no back).
        void Bar(float x0, float y0, float x1, float y1, float d0, float d1, int sub)
        {
            Rect(x0, y0, x1, y1, d1, sub);
            Quad(P(x0, y1, d1), P(x0, y1, d0), P(x1, y1, d0), P(x1, y1, d1), sub, x0, d0);
            Quad(P(x0, y0, d0), P(x0, y0, d1), P(x1, y0, d1), P(x1, y0, d0), sub, x0, d0);
            Quad(P(x0, y0, d0), P(x0, y1, d0), P(x0, y1, d1), P(x0, y0, d1), sub, d0, y0);
            Quad(P(x1, y0, d1), P(x1, y1, d1), P(x1, y1, d0), P(x1, y0, d0), sub, d0, y0);
        }

        // The four inner sides of an opening.
        void Reveal(float x0, float y0, float x1, float y1, float depth, int sub)
        {
            Quad(P(x0, y0, 0), P(x0, y0, -depth), P(x1, y0, -depth), P(x1, y0, 0), sub, x0, 0);
            Quad(P(x0, y1, -depth), P(x0, y1, 0), P(x1, y1, 0), P(x1, y1, -depth), sub, x0, 0);
            Quad(P(x0, y0, 0), P(x0, y1, 0), P(x0, y1, -depth), P(x0, y0, -depth), sub, 0, y0);
            Quad(P(x1, y0, -depth), P(x1, y1, -depth), P(x1, y1, 0), P(x1, y0, 0), sub, 0, y0);
        }

        public void Box(Vector3 c, Vector3 s, int sub)
        {
            Vector3 so = origin, sr = r, sou = o;
            Vector3[] dirs = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            for (int i = 0; i < 4; i++)
            {
                o = dirs[i];
                r = Vector3.Cross(Vector3.up, -o);
                float w = i % 2 == 0 ? s.x : s.z, d = i % 2 == 0 ? s.z : s.x;
                origin = c + o * d * 0.5f - r * w * 0.5f - Vector3.up * s.y * 0.5f;
                Rect(0, 0, w, s.y, 0, sub);
            }
            origin = so; r = sr; o = sou;
            float x0 = c.x - s.x * 0.5f, x1 = c.x + s.x * 0.5f, z0 = c.z - s.z * 0.5f, z1 = c.z + s.z * 0.5f, y = c.y + s.y * 0.5f;
            Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), sub, x0, z0);
            y = c.y - s.y * 0.5f;
            Quad(new Vector3(x0, y, z1), new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), sub, x0, z0);
        }

        // One wall. `seed` drives which windows are boarded or smashed, so near and far versions agree.
        void Face(float width, float height, float storey, float winW, float winH, float sill, bool shops, bool far, int seed)
        {
            var rnd = new System.Random(seed);
            int floors = Mathf.Max(1, Mathf.RoundToInt(height / storey));
            float fh = height / floors;
            int bays = Mathf.Max(1, Mathf.RoundToInt(width / 3.1f));
            float bw = width / bays;
            float depth = far ? 0.06f : 0.24f;
            for (int f = 0; f < floors; f++)
            for (int b = 0; b < bays; b++)
            {
                float x = b * bw, y = f * fh;
                bool ground = f == 0;
                bool shop = ground && shops;
                float ww = Mathf.Min(shop ? bw - 0.5f : winW, bw - 0.5f), wh = shop ? fh * 0.72f : Mathf.Min(winH, fh - 0.8f);
                float wy = shop ? 0.45f : (ground ? 1.0f : sill);
                bool door = ground && !shop && b == bays / 2;
                if (door) { ww = Mathf.Min(1.4f, bw - 0.5f); wh = 2.3f; wy = 0.02f; }
                bool blank = !ground && rnd.NextDouble() < 0.03;
                int wall = ground ? Base : Wall;
                int fate = rnd.Next(100);
                if (blank) { Rect(x, y, x + bw, y + fh, 0, wall); continue; }
                float x0 = x + (bw - ww) * 0.5f, x1 = x0 + ww, y0 = y + wy, y1 = Mathf.Min(y0 + wh, y + fh - 0.25f);
                Rect(x, y, x0, y + fh, 0, wall);
                Rect(x1, y, x + bw, y + fh, 0, wall);
                Rect(x0, y, x1, y0, 0, wall);
                Rect(x0, y1, x1, y + fh, 0, wall);
                if (!far) Reveal(x0, y0, x1, y1, depth, wall);
                Rect(x0, y0, x1, y1, -depth, door ? Frame : Glass);
                if (far) continue;
                if (door)
                {
                    Bar(x0 - 0.15f, y1, x1 + 0.15f, y1 + 0.25f, 0, 0.12f, Trim);
                    continue;
                }
                // Frame and glazing bars.
                const float fr = 0.07f;
                Rect(x0, y0, x0 + fr, y1, -depth + 0.04f, Frame);
                Rect(x1 - fr, y0, x1, y1, -depth + 0.04f, Frame);
                Rect(x0, y0, x1, y0 + fr, -depth + 0.04f, Frame);
                Rect(x0, y1 - fr, x1, y1, -depth + 0.04f, Frame);
                if (shop)
                {
                    float m = (x0 + x1) * 0.5f;
                    Rect(m - 0.04f, y0, m + 0.04f, y1, -depth + 0.04f, Frame);
                }
                else
                {
                    float m = y0 + (y1 - y0) * 0.5f, mx = (x0 + x1) * 0.5f;
                    Rect(x0, m - 0.045f, x1, m + 0.045f, -depth + 0.05f, Frame);
                    if (ww > 1.5f) Rect(mx - 0.035f, y0, mx + 0.035f, y1, -depth + 0.045f, Frame);
                    Bar(x0 - 0.12f, y0 - 0.12f, x1 + 0.12f, y0, 0, 0.13f, Trim);
                    Bar(x0 - 0.1f, y1, x1 + 0.1f, y1 + 0.2f, 0, 0.05f, Trim);
                }
                // Boards nailed over, or a blind half drawn behind the glass.
                if (fate < (ground ? 30 : 7))
                {
                    int planks = 3 + rnd.Next(2);
                    for (int k = 0; k < planks; k++)
                    {
                        float py = y0 + (k + 0.2f) * (y1 - y0) / planks, ph = (y1 - y0) / planks * 0.62f, tilt = (float)rnd.NextDouble() * 0.16f - 0.08f;
                        Quad(P(x0 - 0.1f, py, 0.03f), P(x0 - 0.1f, py + ph, 0.03f), P(x1 + 0.1f, py + ph + tilt, 0.03f), P(x1 + 0.1f, py + tilt, 0.03f), Board, x0 + k * 0.7f, py);
                    }
                }
                else if (!ground && fate < 32)
                {
                    float drop = (y1 - y0) * (0.2f + 0.5f * (float)rnd.NextDouble());
                    Rect(x0 + fr, y1 - drop, x1 - fr, y1 - fr, -depth + 0.015f, Trim);
                }
                else if (fate > 91) Bar(x0 + 0.2f, y0 - 0.02f, x0 + 0.9f, y0 + 0.4f, -depth, 0.32f, Frame);
            }
            // Courses and cornice.
            Bar(-0.02f, fh - 0.16f, width + 0.02f, fh + 0.14f, 0, 0.16f, Trim);
            Bar(-0.02f, 0, width + 0.02f, 0.28f, 0, 0.07f, Trim);
            Bar(-0.22f, height - 0.35f, width + 0.22f, height - 0.1f, 0, 0.22f, Trim);
            Bar(-0.4f, height - 0.1f, width + 0.4f, height + 0.18f, 0, 0.4f, Trim);
            if (shops && !far)
            {
                // Sign boards and torn awnings over some of the shop bays.
                for (int b = 0; b < bays; b++)
                {
                    if (rnd.NextDouble() < 0.55) continue;
                    float x = b * bw;
                    if (rnd.NextDouble() < 0.5) Bar(x + 0.2f, fh - 0.75f, x + bw - 0.2f, fh - 0.2f, 0, 0.18f, Cloth);
                    else
                    {
                        Vector3 a = P(x + 0.15f, fh - 0.35f, 0.05f), d = P(x + bw - 0.15f, fh - 0.35f, 0.05f), a2 = P(x + 0.15f, fh - 0.95f, 1.35f), d2 = P(x + bw - 0.15f, fh - 0.95f, 1.35f);
                        Quad(a2, a, d, d2, Cloth, x, 0);
                        Quad(a, a2, d2, d, Cloth, x, 0);
                        Quad(a2 - Vector3.up * 0.2f, a2, d2, d2 - Vector3.up * 0.2f, Cloth, x, 0);
                    }
                }
            }
        }

        public struct Spec
        {
            public float width, depth, height, storey, winW, winH, sill;
            public bool[] shops;
            public int seed;
        }

        public static Mesh[] Build(Spec s, bool far)
        {
            var f = new FacadeBuilder();
            float hw = s.width * 0.5f, hd = s.depth * 0.5f;
            Vector3[] outs = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            for (int i = 0; i < 4; i++)
            {
                f.o = outs[i];
                f.r = Vector3.Cross(Vector3.up, -f.o);
                float w = i % 2 == 0 ? s.width : s.depth, d = i % 2 == 0 ? hd : hw;
                f.origin = f.o * d - f.r * w * 0.5f;
                f.Face(w, s.height, s.storey, s.winW, s.winH, s.sill, s.shops[i], far, s.seed * 31 + i);
            }
            // Roof slab, parapet and the plant on it.
            float h = s.height;
            f.Quad(new Vector3(-hw, h, -hd), new Vector3(-hw, h, hd), new Vector3(hw, h, hd), new Vector3(hw, h, -hd), Roof, 0, 0);
            const float pw = 0.32f, ph = 0.75f;
            f.Box(new Vector3(0, h + ph * 0.5f, -hd + pw * 0.5f), new Vector3(s.width, ph, pw), Wall);
            f.Box(new Vector3(0, h + ph * 0.5f, hd - pw * 0.5f), new Vector3(s.width, ph, pw), Wall);
            f.Box(new Vector3(-hw + pw * 0.5f, h + ph * 0.5f, 0), new Vector3(pw, ph, s.depth - pw * 2), Wall);
            f.Box(new Vector3(hw - pw * 0.5f, h + ph * 0.5f, 0), new Vector3(pw, ph, s.depth - pw * 2), Wall);
            f.Box(new Vector3(0, h + ph + 0.04f, -hd + pw * 0.5f), new Vector3(s.width + 0.1f, 0.08f, pw + 0.1f), Trim);
            f.Box(new Vector3(0, h + ph + 0.04f, hd - pw * 0.5f), new Vector3(s.width + 0.1f, 0.08f, pw + 0.1f), Trim);
            f.Box(new Vector3(-hw + pw * 0.5f, h + ph + 0.04f, 0), new Vector3(pw + 0.1f, 0.08f, s.depth), Trim);
            f.Box(new Vector3(hw - pw * 0.5f, h + ph + 0.04f, 0), new Vector3(pw + 0.1f, 0.08f, s.depth), Trim);
            var rnd = new System.Random(s.seed * 7 + 3);
            float ax = hw - 2.4f, az = hd - 2.4f;
            if (ax > 1.5f && az > 1.5f)
            {
                System.Func<float, float> R = k => ((float)rnd.NextDouble() * 2f - 1f) * k;
                // Stair head with a door.
                Vector3 sh = new Vector3(R(ax - 0.8f), h + 1.25f, R(az - 0.8f));
                f.Box(sh, new Vector3(2.6f, 2.5f, 3.2f), Wall);
                f.Box(sh + new Vector3(0, 1.31f, 0), new Vector3(2.9f, 0.12f, 3.5f), Trim);
                f.Box(sh + new Vector3(0, -0.2f, -1.62f), new Vector3(0.95f, 2.05f, 0.06f), Frame);
                int units = 2 + rnd.Next(5);
                for (int i = 0; i < units; i++)
                {
                    Vector3 p = new Vector3(R(ax), h, R(az));
                    if ((p - sh).magnitude < 3.6f) continue;
                    float w = 1f + (float)rnd.NextDouble() * 1.1f;
                    f.Box(p + new Vector3(0, 0.7f, 0), new Vector3(w, 0.95f, 1.1f), Trim);
                    f.Box(p + new Vector3(0, 1.2f, 0), new Vector3(w * 0.7f, 0.08f, 0.8f), Frame);
                    f.Box(p + new Vector3(0, 0.11f, 0), new Vector3(w + 0.2f, 0.22f, 1.3f), Frame);
                    if (rnd.NextDouble() < 0.5) f.Box(p + new Vector3(w * 0.5f + 1.2f, 0.3f, 0), new Vector3(2.4f, 0.3f, 0.35f), Trim);
                }
                int vents = 2 + rnd.Next(6);
                for (int i = 0; i < vents; i++) f.Box(new Vector3(R(ax), h + 0.4f, R(az)), new Vector3(0.3f, 0.8f, 0.3f), Frame);
                if (s.width > 14 && rnd.NextDouble() < 0.4)
                {
                    Vector3 p = new Vector3(R(ax - 1f), h + 0.25f, R(az - 1f));
                    f.Box(p, new Vector3(2.4f, 0.5f, 3.6f), Trim);
                    f.Box(p + Vector3.up * 0.27f, new Vector3(2.1f, 0.08f, 3.3f), Glass);
                }
            }
            return new[] { f.ToMesh() };
        }

        Mesh ToMesh()
        {
            var m = new Mesh { name = "Facade" };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTangents(tan);
            m.SetUVs(0, uv);
            m.subMeshCount = Subs;
            for (int i = 0; i < Subs; i++) m.SetTriangles(t[i], i);
            m.RecalculateBounds();
            m.UploadMeshData(true);
            return m;
        }
    }
}
