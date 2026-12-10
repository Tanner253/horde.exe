using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // Dressing for the city, presentation only. Nothing here reads or advances Rng.City (or any simulation stream),
    // writes the grid, or moves a building, lot, car or prop the simulation knows about. Every look that must be the
    // same for a seed comes from its own stream, DressRandom(pass), seeded from the run seed and the city stream
    // number with a pass of 100 or more, so the layout passes of a later city stage can never collide with it.
    //   districts  a few neighbourhoods per seed, each with its own walls, tints, roof colour, windows and roof plant
    //   roofs      water towers, tanks, masts, dishes, solar arrays, roof rooms, ducts, rubble and tar patches
    //   cars       body colours, burnt shells and the odd car on its roof (only where the grid already has a car)
    //   streets    hydrants, bins, benches, bus stops, kiosks, bollards, barricades, cones, planters and rubble on
    //              the pavements, merged into a few meshes; anything built over folds away (CityDressView)
    //   the park   one of several dressings for each of the two base parks, on the rim, never solid
    //   the edge   kerbs, oil and scorch marks, and a ring of city beyond the map edge that the roads run into
    public static partial class CityBuilder
    {
        const int DressBase = 100;
        const int PassDistricts = 1, PassBuildings = 2, PassRoofs = 3, PassCars = 4, PassStreet = 5, PassPark = 6, PassSkyline = 7, PassLitter = 8, PassStains = 9, PassMarks = 11, PassLots = 12;

        static System.Random DressRandom(int pass) { return new System.Random(Rng.Mix(Rng.Seed, Rng.CityStream, DressBase + pass)); }

        static System.Random dressBuild, dressRoof, dressCar;
        static readonly List<Vector3> scorchSpots = new List<Vector3>();
        static readonly List<Vector3> oilSpots = new List<Vector3>();

        // ---- the palette: every small dressing mesh is one material and a strip of flat colours ----------------

        const int cWhite = 0, cLight = 1, cMid = 2, cDark = 3, cBlack = 4, cRust = 5, cWood = 6, cDarkWood = 7,
            cBrick = 8, cOlive = 9, cHedge = 10, cBronze = 11, cBlue = 12, cRed = 13, cYellow = 14, cSolar = 15,
            cWater = 16, cConcrete = 17, cOrange = 18, cTarpBlue = 19, cTarpGreen = 20, cCream = 21, cGlass = 22, cSoot = 23,
            cTrack = 24, cCopper = 25, cTar = 26, cGravel = 27, cLeaf = 28, cKerb = 29, cPaint = 30, cSteel = 31;

        // (Round 3: the signage colours, tarps and glass muted, the kerb a weathered grey not a white line, the
        // running track a dull clay.)
        static readonly Color[] PaletteColours =
        {
            new Color(0.80f, 0.80f, 0.77f), new Color(0.60f, 0.61f, 0.62f), new Color(0.40f, 0.41f, 0.42f), new Color(0.21f, 0.22f, 0.23f),
            new Color(0.07f, 0.075f, 0.08f), new Color(0.42f, 0.24f, 0.14f), new Color(0.43f, 0.31f, 0.20f), new Color(0.25f, 0.18f, 0.12f),
            new Color(0.48f, 0.23f, 0.17f), new Color(0.27f, 0.33f, 0.20f), new Color(0.12f, 0.18f, 0.09f), new Color(0.24f, 0.33f, 0.27f),
            new Color(0.22f, 0.29f, 0.40f), new Color(0.48f, 0.16f, 0.13f), new Color(0.66f, 0.55f, 0.25f), new Color(0.09f, 0.12f, 0.24f),
            new Color(0.19f, 0.27f, 0.29f), new Color(0.55f, 0.53f, 0.49f), new Color(0.60f, 0.36f, 0.19f), new Color(0.24f, 0.33f, 0.43f),
            new Color(0.25f, 0.34f, 0.26f), new Color(0.72f, 0.67f, 0.55f), new Color(0.13f, 0.17f, 0.20f), new Color(0.045f, 0.04f, 0.035f),
            new Color(0.45f, 0.30f, 0.25f), new Color(0.52f, 0.33f, 0.20f), new Color(0.12f, 0.12f, 0.125f), new Color(0.44f, 0.42f, 0.38f),
            new Color(0.19f, 0.25f, 0.12f), new Color(0.44f, 0.43f, 0.40f), new Color(0.84f, 0.84f, 0.80f), new Color(0.50f, 0.54f, 0.57f)
        };

        static Texture2D paletteTex;
        static Material PaletteMat()
        {
            if (paletteTex == null)
            {
                paletteTex = new Texture2D(8, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "DressPalette" };
                var px = new Color[32];
                for (int i = 0; i < 32; i++) px[i] = PaletteColours[i];
                paletteTex.SetPixels(px);
                paletteTex.Apply(false, false);
            }
            return Mats.Lit(Color.white, 0.12f, paletteTex);
        }

        // Boxes, cylinders and flat quads in one list of vertices, coloured from the palette (or given UVs).
        sealed class Kit
        {
            public readonly List<Vector3> v = new List<Vector3>(1024);
            public readonly List<Vector3> n = new List<Vector3>(1024);
            public readonly List<Vector2> uv = new List<Vector2>(1024);
            public readonly List<int> t = new List<int>(2048);
            public Matrix4x4 M = Matrix4x4.identity;

            public int Count { get { return v.Count; } }
            public void Clear() { v.Clear(); n.Clear(); uv.Clear(); t.Clear(); M = Matrix4x4.identity; }

            public static Vector2 Pal(int c) { return new Vector2(((c & 7) + 0.5f) / 8f, ((c >> 3) + 0.5f) / 4f); }

            void V(Vector3 p, Vector3 nn, Vector2 u)
            {
                v.Add(M.MultiplyPoint3x4(p));
                n.Add(M.MultiplyVector(nn).normalized);
                uv.Add(u);
            }

            // Corners clockwise seen from the front: a lower left, b upper left, c upper right, d lower right.
            public void QuadUV(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Vector3 nn = Vector3.Cross(b - a, d - a);
                if (nn.sqrMagnitude < 1e-12f) return;
                nn.Normalize();
                int k = v.Count;
                V(a, nn, ua); V(b, nn, ub); V(c, nn, uc); V(d, nn, ud);
                t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3);
            }

            public void TriUV(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                Vector3 nn = Vector3.Cross(b - a, c - a);
                if (nn.sqrMagnitude < 1e-12f) return;
                nn.Normalize();
                int k = v.Count;
                V(a, nn, ua); V(b, nn, ub); V(c, nn, uc);
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int col)
            {
                Vector2 u = Pal(col);
                QuadUV(a, b, c, d, u, u, u, u);
            }

            void Face(Vector3 c, Quaternion q, Vector3 nn, Vector3 r, Vector3 up, float hn, float hr, float hu, int col)
            {
                Vector3 o = nn * hn;
                Quad(c + q * (o - r * hr - up * hu), c + q * (o - r * hr + up * hu), c + q * (o + r * hr + up * hu), c + q * (o + r * hr - up * hu), col);
            }

            public void Box(Vector3 c, Vector3 s, int col) { Box(c, s, Quaternion.identity, col); }

            public void Box(Vector3 c, Vector3 s, Quaternion q, int col, bool bottom = false)
            {
                Vector3 h = s * 0.5f;
                Face(c, q, Vector3.back, Vector3.right, Vector3.up, h.z, h.x, h.y, col);
                Face(c, q, Vector3.forward, Vector3.left, Vector3.up, h.z, h.x, h.y, col);
                Face(c, q, Vector3.right, Vector3.forward, Vector3.up, h.x, h.z, h.y, col);
                Face(c, q, Vector3.left, Vector3.back, Vector3.up, h.x, h.z, h.y, col);
                Face(c, q, Vector3.up, Vector3.right, Vector3.forward, h.y, h.x, h.z, col);
                if (bottom) Face(c, q, Vector3.down, Vector3.right, Vector3.back, h.y, h.x, h.z, col);
            }

            // Upright cylinder or cone frustum standing on b, radius r0 at the foot and r1 at the top.
            public void Cyl(Vector3 b, float r0, float r1, float h, int sides, int col, bool top = true)
            {
                Vector2 u = Pal(col);
                float step = Mathf.PI * 2f / sides;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * step, a1 = (i + 1) * step;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                    Vector3 n0 = (d0 * h + Vector3.up * (r0 - r1)).normalized, n1 = (d1 * h + Vector3.up * (r0 - r1)).normalized;
                    int k = v.Count;
                    V(b + d0 * r0, n0, u); V(b + Vector3.up * h + d0 * r1, n0, u); V(b + Vector3.up * h + d1 * r1, n1, u); V(b + d1 * r0, n1, u);
                    t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3);
                }
                if (!top || r1 < 0.01f) return;
                Vector3 tc = b + Vector3.up * h;
                int c0 = v.Count;
                V(tc, Vector3.up, u);
                for (int i = 0; i <= sides; i++) V(tc + new Vector3(Mathf.Cos(i * step), 0, Mathf.Sin(i * step)) * r1, Vector3.up, u);
                for (int i = 0; i < sides; i++) { t.Add(c0); t.Add(c0 + i + 2); t.Add(c0 + i + 1); }
            }

            // A cylinder lying along local x, centred on c.
            public void Drum(Vector3 c, float r, float len, int sides, int col)
            {
                Matrix4x4 keep = M;
                M = keep * Matrix4x4.TRS(c + Vector3.left * len * 0.5f, Quaternion.Euler(0, 0, -90), Vector3.one);
                Cyl(Vector3.zero, r, r, len, sides, col);
                M = keep;
            }

            public void Flat(float x0, float z0, float x1, float z1, float y, int col)
            {
                Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), col);
            }

            public void Disc(Vector3 c, float r, int sides, int col)
            {
                Vector2 u = Pal(col);
                float step = Mathf.PI * 2f / sides;
                int c0 = v.Count;
                V(c, Vector3.up, u);
                for (int i = 0; i <= sides; i++) V(c + new Vector3(Mathf.Cos(i * step), 0, Mathf.Sin(i * step)) * r, Vector3.up, u);
                for (int i = 0; i < sides; i++) { t.Add(c0); t.Add(c0 + i + 2); t.Add(c0 + i + 1); }
            }

            // A painted circle (a line of width w) lying flat at height c.y.
            public void Ring(Vector3 c, float r, float w, int sides, int col)
            {
                float step = Mathf.PI * 2f / sides, ri = r - w * 0.5f, ro = r + w * 0.5f;
                for (int i = 0; i < sides; i++)
                {
                    Vector3 d0 = new Vector3(Mathf.Cos(i * step), 0, Mathf.Sin(i * step)), d1 = new Vector3(Mathf.Cos((i + 1) * step), 0, Mathf.Sin((i + 1) * step));
                    Quad(c + d1 * ri, c + d1 * ro, c + d0 * ro, c + d0 * ri, col);
                }
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }

            // keep: the mesh's data stays readable in memory (the street and park chunks CityDressView rewrites, and
            // meshes that still take more data). Everything else is sent to the GPU and dropped from main memory.
            public GameObject ToObject(string name, Transform parent, Material mat, bool shadows = false, bool keep = false)
            {
                if (v.Count == 0) return null;
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var mesh = ToMesh(name);
                if (!keep) mesh.UploadMeshData(true);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return go;
            }
        }

        static float Rf(System.Random d, float lo, float hi) { return lo + (float)d.NextDouble() * (hi - lo); }

        static int Pick(System.Random d, float[] w)
        {
            float sum = 0;
            for (int i = 0; i < w.Length; i++) sum += w[i];
            float x = (float)d.NextDouble() * sum;
            for (int i = 0; i < w.Length; i++) { x -= w[i]; if (x < 0) return i; }
            return w.Length - 1;
        }

        // ---- library surfaces matched to a colour ------------------------------------------------------------

        static readonly Dictionary<string, Color> surfaceAverage = new Dictionary<string, Color>();

        // The tint that turns a library surface into (about) this colour, whatever the photo's own brightness.
        static Color Fit(string surface, Color target)
        {
            if (!surfaceAverage.TryGetValue(surface, out Color avg))
            {
                avg = new Color(0.45f, 0.45f, 0.45f);
                var lib = EnvLibrary.Get();
                if (lib != null)
                    foreach (var s in lib.surfaces)
                        if (s.name == surface && s.average.maxColorComponent > 0.02f) { avg = s.average; break; }
                surfaceAverage[surface] = avg;
            }
            return Quant(new Color(Mathf.Clamp(target.r / Mathf.Max(0.04f, avg.r), 0.2f, 2.6f),
                Mathf.Clamp(target.g / Mathf.Max(0.04f, avg.g), 0.2f, 2.6f), Mathf.Clamp(target.b / Mathf.Max(0.04f, avg.b), 0.2f, 2.6f)));
        }

        static readonly Dictionary<string, Material> brightCache = new Dictionary<string, Material>();

        // EnvLibrary.Surface keys its cache by the tint as a hex colour, which stops at 1, so two tints that brighten a
        // dark photo would share one material. Those get a copy of their own here.
        static Material Surf(string name, Color tint, float metresPerTile)
        {
            if (tint.maxColorComponent <= 1f) return EnvLibrary.Surface(name, tint, metresPerTile);
            string key = name + "/" + tint.r.ToString("F2") + "," + tint.g.ToString("F2") + "," + tint.b.ToString("F2") + "/" + metresPerTile;
            if (brightCache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(EnvLibrary.Surface(name, Color.white, metresPerTile)) { name = key };
            m.SetColor("_BaseColor", tint);
            m.enableInstancing = true;
            brightCache[key] = m;
            return m;
        }

        // Tints rounded so buildings share materials instead of each making its own (steps of 1/14: finer gave several
        // hundred wall and roof materials a city, each its own batch).
        static Color Quant(Color c)
        {
            return new Color(Mathf.Round(c.r * 14f) / 14f, Mathf.Round(c.g * 14f) / 14f, Mathf.Round(c.b * 14f) / 14f, 1f);
        }

        // ---- districts ---------------------------------------------------------------------------------------

        enum Roofy { AC, ACBank, WaterTower, SteelTank, HTank, Mast, Aerials, Dish, Solar, RoofRoom, Chimney, Stack, Duct, Rubble, Skylight, Billboard, Planter, Count }
        enum Kerbside { Hydrant, Bin, Bench, BusStop, Bollards, Kiosk, Phone, Barricade, Cones, Planter, Mailbox, Rubble, Papers, Pallets, Count }

        class Look
        {
            public int kind;
            public int[] styles;
            public float restyle, kw, kh, sill, density, street;
            public Color tint, roofColour;
            public string roofSurface;
            public float[] roof, kerb;
        }

        // Old town brick, panel blocks, shops and offices, works and yards, and the burnt-out quarter.
        const int OldTown = 0, Panels = 1, Shops = 2, Yards = 3, Ruins = 4, Kinds = 5;

        static Look Template(int kind)
        {
            var r = new float[(int)Roofy.Count];
            var k = new float[(int)Kerbside.Count];
            var l = new Look { kind = kind, roof = r, kerb = k, restyle = 0.8f, kw = 1f, kh = 1f, sill = 0f, density = 1f, street = 0.085f };
            k[(int)Kerbside.Hydrant] = 10; k[(int)Kerbside.Bin] = 12; k[(int)Kerbside.Bench] = 7; k[(int)Kerbside.BusStop] = 3; k[(int)Kerbside.Bollards] = 5;
            k[(int)Kerbside.Kiosk] = 3; k[(int)Kerbside.Phone] = 2; k[(int)Kerbside.Barricade] = 6; k[(int)Kerbside.Cones] = 5; k[(int)Kerbside.Planter] = 6;
            k[(int)Kerbside.Mailbox] = 3; k[(int)Kerbside.Rubble] = 8; k[(int)Kerbside.Papers] = 9; k[(int)Kerbside.Pallets] = 3;
            switch (kind)
            {
                case OldTown:
                    l.styles = new[] { 0, 9, 10, 4, 7 };
                    l.tint = new Color(1.03f, 0.99f, 0.95f); l.roofSurface = "hangar_concrete_floor"; l.roofColour = new Color(0.36f, 0.32f, 0.29f);
                    l.kw = 0.85f; l.kh = 1.08f; l.sill = -0.05f;
                    r[(int)Roofy.WaterTower] = 3; r[(int)Roofy.Chimney] = 4; r[(int)Roofy.Aerials] = 3; r[(int)Roofy.Dish] = 1; r[(int)Roofy.AC] = 1;
                    r[(int)Roofy.Skylight] = 1; r[(int)Roofy.Planter] = 1; r[(int)Roofy.Rubble] = 0.5f;
                    k[(int)Kerbside.Bench] = 10; k[(int)Kerbside.Planter] = 9; k[(int)Kerbside.Phone] = 3;
                    break;
                case Panels:
                    l.styles = new[] { 2, 13, 3, 6 };
                    l.tint = new Color(0.96f, 0.98f, 1.02f); l.roofSurface = "bitumen"; l.roofColour = new Color(0.17f, 0.17f, 0.18f);
                    l.kw = 1.2f; l.kh = 0.9f; l.sill = 0.05f;
                    r[(int)Roofy.Aerials] = 4; r[(int)Roofy.Mast] = 2; r[(int)Roofy.RoofRoom] = 3; r[(int)Roofy.Dish] = 3; r[(int)Roofy.AC] = 1; r[(int)Roofy.Duct] = 1; r[(int)Roofy.Rubble] = 0.6f;
                    k[(int)Kerbside.BusStop] = 6; k[(int)Kerbside.Kiosk] = 5;
                    break;
                case Shops:
                    l.styles = new[] { 1, 7, 12, 6, 3 };
                    l.tint = new Color(1.0f, 0.98f, 0.94f); l.roofSurface = "hangar_concrete_floor"; l.roofColour = new Color(0.42f, 0.42f, 0.41f);
                    l.kw = 1.1f; l.kh = 1.05f;
                    r[(int)Roofy.AC] = 3; r[(int)Roofy.ACBank] = 3; r[(int)Roofy.Solar] = 2; r[(int)Roofy.Duct] = 2; r[(int)Roofy.Billboard] = 1.2f;
                    r[(int)Roofy.Skylight] = 2; r[(int)Roofy.Dish] = 1; r[(int)Roofy.Planter] = 1;
                    k[(int)Kerbside.BusStop] = 5; k[(int)Kerbside.Kiosk] = 6; k[(int)Kerbside.Bench] = 9; k[(int)Kerbside.Planter] = 9; k[(int)Kerbside.Bin] = 14;
                    l.street = 0.1f;
                    break;
                case Yards:
                    l.styles = new[] { 11, 5, 2, 8 };
                    l.tint = new Color(0.97f, 0.98f, 0.97f); l.roofSurface = "metal_plate_02"; l.roofColour = new Color(0.34f, 0.34f, 0.34f);
                    l.kw = 1.25f; l.kh = 0.8f; l.sill = 0.25f; l.density = 1.1f; l.restyle = 0.85f;
                    r[(int)Roofy.SteelTank] = 3; r[(int)Roofy.HTank] = 3; r[(int)Roofy.Stack] = 2; r[(int)Roofy.Duct] = 3; r[(int)Roofy.AC] = 1; r[(int)Roofy.Solar] = 1; r[(int)Roofy.Rubble] = 1;
                    k[(int)Kerbside.Pallets] = 10; k[(int)Kerbside.Barricade] = 8; k[(int)Kerbside.Bench] = 2; k[(int)Kerbside.Planter] = 1; k[(int)Kerbside.Kiosk] = 1;
                    break;
                default:
                    l.styles = new[] { 5, 8, 10, 9 };
                    l.tint = new Color(0.92f, 0.90f, 0.88f); l.roofSurface = "bitumen"; l.roofColour = new Color(0.22f, 0.20f, 0.17f);
                    l.kw = 0.95f; l.sill = 0f; l.density = 0.9f;
                    r[(int)Roofy.Rubble] = 5; r[(int)Roofy.Aerials] = 1; r[(int)Roofy.WaterTower] = 1; r[(int)Roofy.Chimney] = 1; r[(int)Roofy.HTank] = 1; r[(int)Roofy.Duct] = 1;
                    k[(int)Kerbside.Rubble] = 22; k[(int)Kerbside.Barricade] = 12; k[(int)Kerbside.Papers] = 14; k[(int)Kerbside.Bench] = 3; k[(int)Kerbside.Planter] = 1;
                    l.street = 0.11f;
                    break;
            }
            return l;
        }

        // A building's roof: most take their district's surface and colour, a shade lighter or darker; the rest one of
        // the city's common roofs (tar, gravel-grey concrete, sheet metal, a warm rubber mat), so a block is never one
        // colour from above. Muted throughout: from the play camera roofs are most of what is seen, and they should sit
        // behind the streets, not shout over them. Its own stream (dressBuild), never the city's.
        // (The dotted anti-slip mat read as a polka-dot roof from the play camera: a worn concrete in its place.)
        static readonly string[] CommonRoofSurface = { "bitumen", "bitumen", "hangar_concrete_floor", "hangar_concrete_floor", "metal_plate_02", "dirty_concrete" };
        static readonly Color[] CommonRoofColour =
        {
            new Color(0.15f, 0.15f, 0.16f), new Color(0.21f, 0.19f, 0.17f), new Color(0.39f, 0.39f, 0.38f),
            new Color(0.33f, 0.32f, 0.30f), new Color(0.31f, 0.31f, 0.31f), new Color(0.30f, 0.28f, 0.26f)
        };

        static void RoofPick(Look look, out string surface, out Color colour)
        {
            var d = dressBuild;
            float shade = 0.84f + (float)d.NextDouble() * 0.3f;
            if (look == null || d.NextDouble() < 0.42)
            {
                int i = d.Next(CommonRoofSurface.Length);
                surface = CommonRoofSurface[i];
                colour = CommonRoofColour[i] * shade;
            }
            else
            {
                surface = look.roofSurface;
                colour = look.roofColour * shade;
            }
            colour.a = 1f;
        }

        static Look[] blockLook;

        // Each seed scatters 5 to 7 district centres over the blocks; a block takes the look of the nearest.
        static void BeginDress()
        {
            var d = DressRandom(PassDistricts);
            int B = Blocks.Length;
            int count = 5 + d.Next(3);
            var cx = new float[count];
            var cy = new float[count];
            var pull = new float[count];
            var looks = new Look[count];
            var order = new[] { 0, 1, 2, 3, 4 };
            for (int i = order.Length - 1; i > 0; i--) { int j = d.Next(i + 1); int s = order[i]; order[i] = order[j]; order[j] = s; }
            for (int i = 0; i < count; i++)
            {
                cx[i] = Rf(d, -0.5f, B - 0.5f);
                cy[i] = Rf(d, -0.5f, B - 0.5f);
                pull[i] = Rf(d, 0.8f, 1.25f);
                var l = Template(i < Kinds ? order[i] : d.Next(Kinds));
                // The same kind is not the same twice: its tint and roof drift a little per seed.
                // (In three steps, so the districts' drift does not multiply the materials.)
                l.tint = new Color(l.tint.r * Step3(Rf(d, 0.96f, 1.04f)), l.tint.g * Step3(Rf(d, 0.96f, 1.04f)), l.tint.b * Step3(Rf(d, 0.96f, 1.04f)));
                float rs = Rf(d, 0.85f, 1.15f);
                l.roofColour = new Color(l.roofColour.r * rs * Rf(d, 0.94f, 1.06f), l.roofColour.g * rs, l.roofColour.b * rs * Rf(d, 0.94f, 1.06f));
                looks[i] = l;
            }
            blockLook = new Look[B * B];
            for (int by = 0; by < B; by++)
            for (int bx = 0; bx < B; bx++)
            {
                int best = 0;
                float bd = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    float dx = bx - cx[i], dy = by - cy[i];
                    float dd = (dx * dx + dy * dy) / (pull[i] * pull[i]);
                    if (dd < bd) { bd = dd; best = i; }
                }
                blockLook[by * B + bx] = looks[best];
            }
            dressBuild = DressRandom(PassBuildings);
            dressRoof = DressRandom(PassRoofs);
            dressCar = DressRandom(PassCars);
            scorchSpots.Clear();
            oilSpots.Clear();
        }

        static float Step3(float k) { return k < 0.987f ? 0.96f : k > 1.013f ? 1.04f : 1f; }

        static int BlockOf(int c)
        {
            for (int i = 0; i < Blocks.Length; i++) if (c <= Blocks[i][1]) return i;
            return Blocks.Length - 1;
        }

        static Look LookAt(int x, int y)
        {
            if (blockLook == null) return null;
            return blockLook[BlockOf(y) * Blocks.Length + BlockOf(x)];
        }

        // Eight more wall styles from the library surfaces nothing used before. Their wall tint is fitted to a colour.
        static readonly Style[] MoreStyles =
        {
            new Style { wall = "painted_concrete_02", fit = true, wallTarget = new Color(0.52f, 0.48f, 0.41f), wallTile = 3f, trim = "concrete_floor_worn_001", trimTint = new Color(0.95f, 0.92f, 0.86f), ground = "dirty_concrete", groundTint = new Color(0.6f, 0.57f, 0.54f), frame = new Color(0.1f, 0.09f, 0.08f), winW = 1.5f, winH = 1.7f, sill = 0.85f },
            new Style { wall = "painted_plaster_wall", fit = true, wallTarget = new Color(0.54f, 0.43f, 0.32f), wallTile = 3f, trim = "concrete_floor_worn_001", trimTint = new Color(1.02f, 0.98f, 0.9f), ground = "red_brick_03", groundTint = new Color(0.66f, 0.58f, 0.54f), frame = new Color(0.22f, 0.16f, 0.12f), winW = 1.2f, winH = 1.8f, sill = 0.85f },
            new Style { wall = "peeling_painted_wall", fit = true, wallTarget = new Color(0.42f, 0.48f, 0.47f), wallTile = 2.6f, trim = "concrete_floor_worn_001", trimTint = new Color(0.86f, 0.84f, 0.8f), ground = "dirty_concrete", groundTint = new Color(0.55f, 0.53f, 0.5f), frame = new Color(0.12f, 0.13f, 0.12f), winW = 1.25f, winH = 1.7f, sill = 0.9f },
            new Style { wall = "red_brick_plaster_patch_02", fit = true, wallTarget = new Color(0.47f, 0.33f, 0.27f), wallTile = 2.4f, trim = "concrete_floor_worn_001", trimTint = new Color(1.0f, 0.97f, 0.9f), ground = "dirty_concrete", groundTint = new Color(0.6f, 0.56f, 0.52f), frame = new Color(0.08f, 0.07f, 0.07f), winW = 1.1f, winH = 1.85f, sill = 0.8f },
            new Style { wall = "rough_plaster_brick_02", fit = true, wallTarget = new Color(0.50f, 0.45f, 0.39f), wallTile = 2.6f, trim = "concrete_floor_worn_001", trimTint = new Color(0.92f, 0.9f, 0.85f), ground = "concrete_panels", groundTint = new Color(0.6f, 0.57f, 0.54f), frame = new Color(0.16f, 0.13f, 0.1f), winW = 1.3f, winH = 1.75f, sill = 0.85f },
            new Style { wall = "metal_plate_02", fit = true, wallTarget = new Color(0.40f, 0.43f, 0.44f), wallTile = 3f, trim = "concrete_floor_worn_001", trimTint = new Color(0.8f, 0.79f, 0.76f), ground = "dirty_concrete", groundTint = new Color(0.52f, 0.5f, 0.48f), frame = new Color(0.1f, 0.11f, 0.12f), winW = 2.4f, winH = 1.25f, sill = 1.3f },
            new Style { wall = "painted_plaster_wall", fit = true, wallTarget = new Color(0.42f, 0.48f, 0.54f), wallTile = 3f, trim = "concrete_floor_worn_001", trimTint = new Color(0.98f, 0.97f, 0.94f), ground = "concrete_panels", groundTint = new Color(0.62f, 0.6f, 0.58f), frame = new Color(0.9f, 0.88f, 0.84f), winW = 1.4f, winH = 1.6f, sill = 0.9f },
            new Style { wall = "painted_concrete_02", fit = true, wallTarget = new Color(0.55f, 0.54f, 0.52f), wallTile = 4f, trim = "concrete_floor_worn_001", trimTint = new Color(0.86f, 0.84f, 0.8f), ground = "dirty_concrete", groundTint = new Color(0.58f, 0.56f, 0.54f), frame = new Color(0.11f, 0.11f, 0.12f), winW = 2.0f, winH = 1.45f, sill = 0.95f }
        };

        static Style[] allStyles;
        static Style StyleAt(int i)
        {
            if (allStyles == null)
            {
                allStyles = new Style[Styles.Length + MoreStyles.Length];
                Styles.CopyTo(allStyles, 0);
                MoreStyles.CopyTo(allStyles, Styles.Length);
            }
            return allStyles[Mathf.Clamp(i, 0, allStyles.Length - 1)];
        }

        // The district may swap the style the city stream picked for one of its own, and sets the windows. The pick
        // from the city stream stays where it was, so nothing after it moves.
        static Style Restyle(Style st, Look look, out float winW, out float winH, out float sill)
        {
            var d = dressBuild;
            if (look != null && d.NextDouble() < look.restyle) st = StyleAt(look.styles[d.Next(look.styles.Length)]);
            winW = st.winW; winH = st.winH; sill = st.sill;
            if (look != null && d.NextDouble() < 0.7)
            {
                winW = Mathf.Clamp(winW * look.kw, 1.0f, 2.6f);
                winH = Mathf.Clamp(winH * look.kh, 1.1f, 2.1f);
                sill = Mathf.Clamp(sill + look.sill, 0.7f, 1.4f);
            }
            return st;
        }

        // ---- roofs -------------------------------------------------------------------------------------------

        static readonly Kit roofKit = new Kit();
        static readonly List<Vector3> roofTaken = new List<Vector3>();

        static bool RoofFree(float x, float z, float r)
        {
            for (int i = 0; i < roofTaken.Count; i++)
            {
                Vector3 o = roofTaken[i];
                float dx = x - o.x, dz = z - o.y, rr = r + o.z;
                if (dx * dx + dz * dz < rr * rr) return false;
            }
            return true;
        }

        // Plant, tanks and junk on one building's roof, in the building's own space so the cutaway squashes it with
        // the shell and a collapse takes it away. Kept off the parapet band where a garrison kneels, off the middle
        // where men climb out, and off the stair head and plant the facade already put there.
        static MeshRenderer RoofDress(Building b, Look look, Transform parent)
        {
            float h = b.height, hw = b.width * 0.5f, hd = b.depth * 0.5f;
            const float margin = 2.1f;
            if (hw < margin + 1.2f || hd < margin + 1.2f) return null;
            roofTaken.Clear();
            // Repeat FacadeBuilder's own little roof stream (its own seed, nothing shared) to know where its plant stands.
            {
                var fr = new System.Random((b.id + 17) * 7 + 3);
                float ax = hw - 2.4f, az = hd - 2.4f;
                if (ax > 1.5f && az > 1.5f)
                {
                    float shx = ((float)fr.NextDouble() * 2f - 1f) * (ax - 0.8f), shz = ((float)fr.NextDouble() * 2f - 1f) * (az - 0.8f);
                    roofTaken.Add(new Vector3(shx, shz, 2.2f));
                    int units = 2 + fr.Next(5);
                    for (int i = 0; i < units; i++)
                    {
                        float px = ((float)fr.NextDouble() * 2f - 1f) * ax, pz = ((float)fr.NextDouble() * 2f - 1f) * az;
                        float dx = px - shx, dz = pz - shz;
                        if (Mathf.Sqrt(dx * dx + 1.5625f + dz * dz) < 3.6f) continue;
                        float w = 1f + (float)fr.NextDouble() * 1.1f;
                        bool pipe = fr.NextDouble() < 0.5;
                        roofTaken.Add(new Vector3(px, pz, w * 0.5f + 0.45f));
                        if (pipe) roofTaken.Add(new Vector3(px + w * 0.5f + 1.2f, pz, 1.3f));
                    }
                }
            }
            roofTaken.Add(new Vector3(0, 0, 1.9f));

            var d = dressRoof;
            var k = roofKit;
            k.Clear();
            float area = (hw - margin) * (hd - margin) * 4f;
            // Fewer than before (one per 120 square metres, seven at most), and no landmark piece twice on one roof:
            // the same tower, hut and chimney on every block made the city read as copies from above.
            int want = Mathf.Clamp(Mathf.RoundToInt(area / 120f * (look != null ? look.density : 1f)), 1, 7) + d.Next(2);
            float[] weights = look != null ? look.roof : Template(Shops).roof;
            int seen = 0;
            for (int i = 0; i < want; i++)
            {
                var kind = (Roofy)Pick(d, weights);
                if (kind == Roofy.WaterTower || kind == Roofy.Chimney || kind == Roofy.RoofRoom || kind == Roofy.Billboard || kind == Roofy.Mast)
                {
                    int bit = 1 << (int)kind;
                    if ((seen & bit) != 0) continue;
                    seen |= bit;
                }
                float rad = RoofRadius(kind);
                float lx = hw - margin - rad, lz = hd - margin - rad;
                if (lx < 0.2f || lz < 0.2f) continue;
                for (int tries = 0; tries < 8; tries++)
                {
                    float x = Rf(d, -lx, lx), z = Rf(d, -lz, lz);
                    if (!RoofFree(x, z, rad)) continue;
                    roofTaken.Add(new Vector3(x, z, rad));
                    float yaw = d.Next(4) * 90f + (d.NextDouble() < 0.3 ? Rf(d, -20f, 20f) : 0f);
                    k.M = Matrix4x4.TRS(new Vector3(x, h, z), Quaternion.Euler(0, yaw, 0), Vector3.one);
                    RoofItem(k, kind, d, b);
                    break;
                }
            }
            // Tar patches, gravel and soot: what makes a roof read as its own from high up.
            k.M = Matrix4x4.identity;
            int patches = d.Next(4) + (look != null && look.kind == Ruins ? 2 : 0);
            for (int i = 0; i < patches; i++)
            {
                float pw = Rf(d, 1.5f, Mathf.Min(7f, hw)), pd = Rf(d, 1.2f, Mathf.Min(6f, hd));
                float x = Rf(d, -hw + 0.4f + pw * 0.5f, hw - 0.4f - pw * 0.5f), z = Rf(d, -hd + 0.4f + pd * 0.5f, hd - 0.4f - pd * 0.5f);
                int col = look != null && look.kind == Ruins && d.NextDouble() < 0.5 ? cSoot : d.NextDouble() < 0.6 ? cTar : cGravel;
                k.Flat(x - pw * 0.5f, z - pd * 0.5f, x + pw * 0.5f, z + pd * 0.5f, h + 0.035f + i * 0.004f, col);
            }
            if (k.Count == 0) return null;
            var go = new GameObject("Roof");
            go.transform.SetParent(parent, false);
            var roofMesh = k.ToMesh("Roof " + b.id);
            roofMesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh = roofMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = PaletteMat();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        static float RoofRadius(Roofy kind)
        {
            switch (kind)
            {
                case Roofy.ACBank: return 1.9f;
                case Roofy.WaterTower: return 1.5f;
                case Roofy.SteelTank: return 1.6f;
                case Roofy.HTank: return 2.0f;
                case Roofy.Solar: return 2.6f;
                case Roofy.RoofRoom: return 1.9f;
                case Roofy.Billboard: return 3.3f;
                case Roofy.Duct: return 2.4f;
                case Roofy.Planter: return 2.2f;
                case Roofy.Rubble: return 1.4f;
                case Roofy.Skylight: return 1.4f;
                default: return 0.9f;
            }
        }

        static void RoofItem(Kit k, Roofy kind, System.Random d, Building b)
        {
            switch (kind)
            {
                case Roofy.AC: AcUnit(k, Vector3.zero); break;
                case Roofy.ACBank:
                    for (int i = -1; i <= 1; i++) AcUnit(k, new Vector3(i * 1.25f, 0, 0));
                    k.Box(new Vector3(0, 0.3f, -0.75f), new Vector3(3.6f, 0.18f, 0.18f), cMid);
                    break;
                case Roofy.WaterTower:
                {
                    float legs = Rf(d, 1.6f, 2.6f);
                    for (int i = 0; i < 4; i++)
                        k.Box(new Vector3(i % 2 == 0 ? -0.85f : 0.85f, legs * 0.5f, i < 2 ? -0.85f : 0.85f), new Vector3(0.14f, legs, 0.14f), cDark);
                    k.Box(new Vector3(0, legs * 0.55f, 0), new Vector3(1.8f, 0.08f, 0.08f), cDark);
                    k.Box(new Vector3(0, legs + 0.05f, 0), new Vector3(2.1f, 0.12f, 2.1f), cDarkWood);
                    bool steel = d.NextDouble() < 0.3;
                    k.Cyl(new Vector3(0, legs + 0.1f, 0), 1.05f, 1.05f, 2.3f, 10, steel ? cSteel : cWood, false);
                    k.Cyl(new Vector3(0, legs + 0.75f, 0), 1.08f, 1.08f, 0.08f, 10, cDark, false);
                    k.Cyl(new Vector3(0, legs + 1.7f, 0), 1.08f, 1.08f, 0.08f, 10, cDark, false);
                    k.Cyl(new Vector3(0, legs + 2.4f, 0), 1.18f, 0.12f, 0.75f, 10, steel ? cMid : cDarkWood);
                    break;
                }
                case Roofy.SteelTank:
                {
                    float th = Rf(d, 2.6f, 4.4f);
                    k.Cyl(Vector3.zero, 1.3f, 1.3f, th, 12, d.NextDouble() < 0.5 ? cLight : cSteel, false);
                    k.Cyl(new Vector3(0, th, 0), 1.3f, 0.35f, 0.45f, 12, cMid);
                    k.Box(new Vector3(0, th * 0.5f, -1.36f), new Vector3(0.4f, th, 0.06f), cDark);
                    k.Box(new Vector3(1.6f, 0.3f, 0), new Vector3(0.9f, 0.2f, 0.2f), cRust);
                    break;
                }
                case Roofy.HTank:
                    k.Box(new Vector3(-1f, 0.35f, 0), new Vector3(0.25f, 0.7f, 1.4f), cDark);
                    k.Box(new Vector3(1f, 0.35f, 0), new Vector3(0.25f, 0.7f, 1.4f), cDark);
                    k.Drum(new Vector3(0, 1.15f, 0), 0.75f, 3.4f, 10, d.NextDouble() < 0.6 ? cLight : cRust);
                    break;
                case Roofy.Mast:
                {
                    float mh = Rf(d, 5f, 9f);
                    k.Box(new Vector3(0, mh * 0.5f, 0), new Vector3(0.12f, mh, 0.12f), cMid);
                    for (int i = 0; i < 3; i++) k.Box(new Vector3(0, mh - 0.4f - i * 0.8f, 0), new Vector3(1.6f - i * 0.3f, 0.05f, 0.05f), cMid);
                    k.Box(new Vector3(0, 0.1f, 0), new Vector3(0.6f, 0.2f, 0.6f), cDark);
                    k.Box(new Vector3(0, mh + 0.1f, 0), new Vector3(0.18f, 0.2f, 0.18f), cRed);
                    break;
                }
                case Roofy.Aerials:
                    for (int i = 0; i < 3; i++)
                    {
                        float ax = Rf(d, -0.6f, 0.6f), az = Rf(d, -0.6f, 0.6f), ah = Rf(d, 1.2f, 2.4f);
                        k.Box(new Vector3(ax, ah * 0.5f, az), new Vector3(0.05f, ah, 0.05f), cMid);
                        k.Box(new Vector3(ax, ah - 0.1f, az), new Vector3(0.9f, 0.03f, 0.03f), cMid);
                        k.Box(new Vector3(ax, ah - 0.4f, az), new Vector3(0.6f, 0.03f, 0.03f), cMid);
                    }
                    break;
                case Roofy.Dish:
                    k.Box(new Vector3(0, 0.5f, 0), new Vector3(0.1f, 1f, 0.1f), cDark);
                    {
                        Matrix4x4 keep = k.M;
                        k.M = keep * Matrix4x4.TRS(new Vector3(0, 1.05f, 0.05f), Quaternion.Euler(-48f, 0, 0), Vector3.one);
                        k.Cyl(new Vector3(0, -0.1f, 0), 0.08f, 0.62f, 0.32f, 10, cWhite);
                        k.M = keep;
                    }
                    break;
                case Roofy.Solar:
                {
                    int rows = 2 + d.Next(2);
                    float len = Rf(d, 3f, 4.6f);
                    for (int i = 0; i < rows; i++)
                    {
                        float z = (i - (rows - 1) * 0.5f) * 1.6f;
                        k.Box(new Vector3(0, 0.55f, z), new Vector3(len, 0.06f, 1.15f), Quaternion.Euler(-24f, 0, 0), cSolar);
                        k.Box(new Vector3(-len * 0.45f, 0.3f, z), new Vector3(0.06f, 0.6f, 0.06f), cMid);
                        k.Box(new Vector3(len * 0.45f, 0.3f, z), new Vector3(0.06f, 0.6f, 0.06f), cMid);
                    }
                    break;
                }
                case Roofy.RoofRoom:
                    k.Box(new Vector3(0, 1.3f, 0), new Vector3(2.6f, 2.6f, 3f), cConcrete);
                    k.Box(new Vector3(0, 2.66f, 0), new Vector3(2.85f, 0.12f, 3.25f), cMid);
                    k.Box(new Vector3(0, 1.05f, -1.52f), new Vector3(0.95f, 2.05f, 0.06f), cDark);
                    k.Box(new Vector3(0.9f, 3.0f, 0.6f), new Vector3(0.5f, 0.6f, 0.5f), cMid);
                    break;
                case Roofy.Chimney:
                    for (int i = 0; i < 1 + d.Next(3); i++)
                    {
                        float ch = Rf(d, 1.1f, 2f);
                        Vector3 p = new Vector3(i * 0.9f - 0.9f, 0, Rf(d, -0.3f, 0.3f));
                        // Old sooty brick, not new red: a clay stack, a stone band near the top, a cap, a pot.
                        k.Box(p + new Vector3(0, ch * 0.5f, 0), new Vector3(0.7f, ch, 0.7f), cTrack);
                        k.Box(p + new Vector3(0, ch - 0.22f, 0), new Vector3(0.76f, 0.1f, 0.76f), cConcrete);
                        k.Box(p + new Vector3(0, ch + 0.06f, 0), new Vector3(0.82f, 0.12f, 0.82f), cMid);
                        k.Cyl(p + new Vector3(0, ch + 0.12f, 0), 0.13f, 0.11f, 0.28f, 8, cRust);
                    }
                    break;
                case Roofy.Stack:
                {
                    float sh = Rf(d, 5f, 9f);
                    k.Cyl(Vector3.zero, 0.55f, 0.45f, sh, 10, cRust, false);
                    k.Cyl(new Vector3(0, sh - 0.6f, 0), 0.5f, 0.5f, 0.6f, 10, cSoot);
                    k.Cyl(new Vector3(0, sh * 0.4f, 0), 0.58f, 0.56f, 0.15f, 10, cDark, false);
                    break;
                }
                case Roofy.Duct:
                {
                    float len = Rf(d, 3f, 4.6f);
                    k.Box(new Vector3(0, 0.55f, 0), new Vector3(len, 0.6f, 0.6f), cLight);
                    k.Box(new Vector3(-len * 0.4f, 0.12f, 0), new Vector3(0.2f, 0.24f, 0.8f), cDark);
                    k.Box(new Vector3(len * 0.4f, 0.12f, 0), new Vector3(0.2f, 0.24f, 0.8f), cDark);
                    k.Box(new Vector3(len * 0.5f + 0.3f, 0.6f, 0), new Vector3(0.7f, 1.2f, 0.9f), cMid);
                    break;
                }
                case Roofy.Rubble:
                    RubbleHeap(k, d, 1.1f, 0.5f, 8 + d.Next(6));
                    break;
                case Roofy.Skylight:
                    k.Box(new Vector3(0, 0.22f, 0), new Vector3(1.8f, 0.44f, 2.4f), cMid);
                    k.Box(new Vector3(0, 0.46f, 0), new Vector3(1.6f, 0.06f, 2.2f), d.NextDouble() < 0.25 ? cSoot : cGlass);
                    // Glazing bars: three panes.
                    for (int i = -1; i <= 1; i += 2) k.Box(new Vector3(0, 0.5f, i * 0.37f), new Vector3(1.62f, 0.04f, 0.06f), cLight);
                    k.Box(new Vector3(0, 0.5f, 0), new Vector3(0.06f, 0.04f, 2.22f), cLight);
                    break;
                case Roofy.Billboard:
                {
                    float bh = Rf(d, 2.6f, 3.6f);
                    k.Box(new Vector3(-2f, bh * 0.5f + 0.5f, 0.3f), new Vector3(0.16f, bh + 1f, 0.16f), cDark);
                    k.Box(new Vector3(2f, bh * 0.5f + 0.5f, 0.3f), new Vector3(0.16f, bh + 1f, 0.16f), cDark);
                    k.Box(new Vector3(0, bh + 0.2f, 0), new Vector3(6.2f, 2.6f, 0.14f), cWhite);
                    int[] ads = { cRed, cYellow, cBlue, cTarpGreen, cOrange };
                    int ad = ads[d.Next(ads.Length)];
                    k.Box(new Vector3(0, bh + 0.45f, -0.08f), new Vector3(5.9f, 1.7f, 0.04f), ad);
                    k.Box(new Vector3(Rf(d, -1.5f, 1.5f), bh - 0.55f, -0.08f), new Vector3(2.4f, 0.5f, 0.04f), d.NextDouble() < 0.5 ? cBlack : cCream);
                    break;
                }
                case Roofy.Planter:
                    k.Flat(-2f, -1.6f, 2f, 1.6f, 0.04f, cDarkWood);
                    k.Box(new Vector3(-1.4f, 0.25f, 0), new Vector3(0.6f, 0.5f, 2.6f), cWood);
                    k.Box(new Vector3(-1.4f, 0.55f, 0), new Vector3(0.7f, 0.35f, 2.4f), cHedge);
                    k.Box(new Vector3(1.4f, 0.25f, 0.6f), new Vector3(0.6f, 0.5f, 1.2f), cWood);
                    k.Box(new Vector3(1.4f, 0.55f, 0.6f), new Vector3(0.7f, 0.4f, 1.0f), cHedge);
                    break;
            }
        }

        static void AcUnit(Kit k, Vector3 p)
        {
            k.Box(p + new Vector3(0, 0.07f, 0), new Vector3(1.2f, 0.14f, 1.0f), cDark);
            k.Box(p + new Vector3(0, 0.55f, 0), new Vector3(1.1f, 0.85f, 0.9f), cLight);
            // The fan on top: a dark well, a grille ring and a hub.
            k.Cyl(p + new Vector3(0, 0.97f, 0), 0.36f, 0.36f, 0.03f, 12, cDark);
            k.Ring(p + new Vector3(0, 1.005f, 0), 0.36f, 0.05f, 12, cMid);
            k.Box(p + new Vector3(0, 1.005f, 0), new Vector3(0.7f, 0.02f, 0.04f), cMid);
            k.Box(p + new Vector3(0, 1.005f, 0), new Vector3(0.04f, 0.02f, 0.7f), cMid);
            // Louvred side, a service panel and a pipe run down to the roof.
            k.Box(p + new Vector3(0, 0.55f, -0.46f), new Vector3(0.9f, 0.55f, 0.03f), cMid);
            for (int i = 0; i < 4; i++) k.Box(p + new Vector3(0, 0.36f + i * 0.13f, -0.48f), new Vector3(0.86f, 0.03f, 0.02f), cDark);
            k.Box(p + new Vector3(0.56f, 0.6f, 0.2f), new Vector3(0.02f, 0.3f, 0.25f), cMid);
            k.Box(p + new Vector3(0.45f, 0.08f, 0.38f), new Vector3(0.08f, 0.08f, 0.5f), cRust);
        }

        static void RubbleHeap(Kit k, System.Random d, float spread, float tall, int pieces)
        {
            int[] cols = { cConcrete, cMid, cDark, cBrick, cDarkWood, cGravel };
            for (int i = 0; i < pieces; i++)
            {
                float s = Rf(d, 0.15f, 0.55f);
                float x = Rf(d, -spread, spread), z = Rf(d, -spread, spread);
                float edge = 1f - Mathf.Clamp01(Mathf.Sqrt(x * x + z * z) / (spread * 1.3f));
                k.Box(new Vector3(x, s * 0.25f + edge * tall * (float)d.NextDouble(), z), new Vector3(s, s * Rf(d, 0.3f, 0.7f), s * Rf(d, 0.6f, 1.2f)),
                    Quaternion.Euler(Rf(d, -25f, 25f), Rf(d, 0f, 360f), Rf(d, -25f, 25f)), cols[d.Next(cols.Length)]);
            }
        }

        // The tallest roof in the city carries a radar on a lattice tower: a landmark from any distance.
        static void Radar(CityInfo info)
        {
            Building best = null;
            foreach (var b in info.buildings)
                if (b.go != null && b.width > 16f && b.depth > 16f && (best == null || b.height > best.height)) best = b;
            if (best == null) return;
            var d = DressRandom(PassRoofs + 40);
            var k = new Kit();
            float x = (best.width * 0.5f - 4.6f) * (d.NextDouble() < 0.5 ? -1f : 1f), z = (best.depth * 0.5f - 4.6f) * (d.NextDouble() < 0.5 ? -1f : 1f);
            k.M = Matrix4x4.TRS(new Vector3(x, best.height, z), Quaternion.Euler(0, Rf(d, 0, 360), 0), Vector3.one);
            const float th = 4.2f;
            for (int i = 0; i < 4; i++)
            {
                float lx = i % 2 == 0 ? -1.1f : 1.1f, lz = i < 2 ? -1.1f : 1.1f;
                k.Box(new Vector3(lx * 0.8f, th * 0.5f, lz * 0.8f), new Vector3(0.16f, th + 0.2f, 0.16f), Quaternion.Euler(lz * 4f, 0, -lx * 4f), cSteel);
            }
            for (int j = 1; j <= 3; j++)
            {
                float y = j * th / 4f, s = 2f - j * 0.18f;
                k.Box(new Vector3(0, y, -s * 0.5f), new Vector3(s, 0.08f, 0.08f), cSteel);
                k.Box(new Vector3(0, y, s * 0.5f), new Vector3(s, 0.08f, 0.08f), cSteel);
                k.Box(new Vector3(-s * 0.5f, y, 0), new Vector3(0.08f, 0.08f, s), cSteel);
                k.Box(new Vector3(s * 0.5f, y, 0), new Vector3(0.08f, 0.08f, s), cSteel);
            }
            k.Box(new Vector3(0, th + 0.2f, 0), new Vector3(1.6f, 0.4f, 1.6f), cMid);
            Matrix4x4 keep = k.M;
            k.M = keep * Matrix4x4.TRS(new Vector3(0, th + 1.9f, 0), Quaternion.Euler(-62f, 0, 0), Vector3.one);
            k.Cyl(new Vector3(0, -0.6f, 0), 0.25f, 2.6f, 1.0f, 16, cWhite);
            k.Box(new Vector3(0, 0.7f, 0), new Vector3(0.1f, 1.6f, 0.1f), cMid);
            k.M = keep;
            k.Box(new Vector3(0, th + 0.9f, 0), new Vector3(0.35f, 1.4f, 0.35f), cMid);
            k.ToObject("Radar", best.go.transform, PaletteMat());
        }

        // ---- cars --------------------------------------------------------------------------------------------

        static Material sedanBase, vanBase, sedanBurnt, vanBurnt;
        static Material[] sedanPaints, vanPaints;

        // Sedan bodies are painted a dark blue in their texture, so they are repainted in a copy of it; the van is
        // white, so a tint does. Made once a session; a headless bench run, with no GPU to read back, keeps them blue.
        static void CarPaints(List<GameObject> prefabs)
        {
            if (sedanPaints != null || prefabs.Count == 0) return;
            sedanBase = BaseMat(prefabs[0]);
            vanBase = prefabs.Count > 1 ? BaseMat(prefabs[1]) : null;
            var paints = new List<Material>();
            if (sedanBase != null)
            {
                paints.Add(sedanBase);
                var tex = sedanBase.HasProperty("_BaseMap") ? sedanBase.GetTexture("_BaseMap") : null;
                Color32[] colours =
                {
                    new Color32(150, 32, 26, 255), new Color32(196, 196, 190, 255), new Color32(128, 131, 134, 255), new Color32(28, 28, 30, 255),
                    new Color32(44, 74, 50, 255), new Color32(168, 146, 108, 255), new Color32(196, 150, 40, 255), new Color32(110, 40, 36, 255)
                };
                var made = Repaint(tex, colours);
                if (made != null)
                    for (int i = 0; i < made.Length; i++)
                    {
                        var m = new Material(sedanBase) { name = "SedanPaint" + i };
                        m.SetTexture("_BaseMap", made[i]);
                        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", made[i]);
                        m.enableInstancing = true;
                        paints.Add(m);
                    }
                sedanBurnt = Tinted(sedanBase, new Color(0.17f, 0.15f, 0.14f), "SedanBurnt");
            }
            sedanPaints = paints.ToArray();
            var vans = new List<Material>();
            if (vanBase != null)
            {
                vans.Add(vanBase);
                Color[] tints = { new Color(1f, 0.93f, 0.78f), new Color(0.72f, 0.82f, 1f), new Color(0.78f, 0.92f, 0.76f), new Color(1f, 0.56f, 0.5f), new Color(0.62f, 0.62f, 0.64f) };
                for (int i = 0; i < tints.Length; i++) vans.Add(Tinted(vanBase, tints[i], "VanPaint" + i));
                vanBurnt = Tinted(vanBase, new Color(0.17f, 0.15f, 0.14f), "VanBurnt");
            }
            vanPaints = vans.ToArray();
        }

        static Material BaseMat(GameObject pf)
        {
            var r = pf != null ? pf.GetComponentInChildren<MeshRenderer>(true) : null;
            return r != null ? r.sharedMaterial : null;
        }

        static Material Tinted(Material src, Color c, string name)
        {
            var m = new Material(src) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), 0.15f));
            m.enableInstancing = true;
            return m;
        }

        // Reads the sedan texture back from the GPU at 256 square and repaints its blue body in each colour: eight
        // copies at about a third of a megabyte each with their mip levels (a parked car is never more than a few
        // hundred pixels on screen), where 512 square cost eleven.
        static Texture2D[] Repaint(Texture src, Color32[] colours)
        {
            if (src == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode) return null;
            const int S = 256;
            RenderTexture rt = null, prev = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(S, S, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var read = new Texture2D(S, S, TextureFormat.RGBA32, false, false);
                read.ReadPixels(new Rect(0, 0, S, S), 0, 0, false);
                read.Apply(false, false);
                RenderTexture.active = prev;
                var px = read.GetPixels32();
                Object.Destroy(read);
                // The body: blue well above red and green. Its mean brightness sets the scale of the new paint.
                var weight = new float[px.Length];
                float lumSum = 0, wSum = 0;
                for (int i = 0; i < px.Length; i++)
                {
                    var p = px[i];
                    float blue = p.b - Mathf.Max(p.r, p.g);
                    float w = Mathf.Clamp01((blue - 5f) / 9f);
                    weight[i] = w;
                    lumSum += w * (p.r + p.g + p.b) / 3f;
                    wSum += w;
                }
                if (wSum < 25f) return null;
                float mean = Mathf.Max(10f, lumSum / wSum);
                var outs = new Texture2D[colours.Length];
                var buf = new Color32[px.Length];
                for (int c = 0; c < colours.Length; c++)
                {
                    Color32 to = colours[c];
                    for (int i = 0; i < px.Length; i++)
                    {
                        var p = px[i];
                        float w = weight[i];
                        if (w <= 0f) { buf[i] = p; continue; }
                        float lum = (p.r + p.g + p.b) / 3f / mean;
                        float r = Mathf.Min(255f, to.r * lum), g = Mathf.Min(255f, to.g * lum), b = Mathf.Min(255f, to.b * lum);
                        buf[i] = new Color32((byte)(p.r + (r - p.r) * w), (byte)(p.g + (g - p.g) * w), (byte)(p.b + (b - p.b) * w), p.a);
                    }
                    var t = new Texture2D(S, S, TextureFormat.RGBA32, true, false) { name = "SedanPaint" + c, wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 };
                    t.SetPixels32(buf);
                    t.Apply(true, true);
                    outs[c] = t;
                }
                return outs;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("CityDress: car repaint skipped: " + e.Message);
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
            }
        }

        // A parked car's paint, and now and then a burnt shell or one on its roof. Its cells were made Wall by the
        // layout before this runs; only the picture changes.
        static void DressCar(GameObject go, int which, float yaw)
        {
            var d = dressCar;
            float roll = (float)d.NextDouble(), burnRoll = (float)d.NextDouble(), crashRoll = (float)d.NextDouble();
            int paint = d.Next(100);
            float j0 = Rf(d, -1f, 1f), j1 = Rf(d, -1f, 1f), j2 = Rf(d, -1f, 1f);
            bool flip = roll < 1f / 12f;
            bool burnt = flip ? burnRoll < 0.6f : burnRoll < 0.09f;
            bool crashed = !flip && !burnt && crashRoll < 0.12f;
            bool van = which % 2 == 1;
            Material baseMat = van ? vanBase : sedanBase;
            Material[] paints = van ? vanPaints : sedanPaints;
            Material mat = burnt ? (van ? vanBurnt : sedanBurnt) : (paints != null && paints.Length > 0 ? paints[paint % paints.Length] : null);
            if (baseMat != null && mat != null && mat != baseMat)
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    if (r.sharedMaterial == baseMat) r.sharedMaterial = mat;
            if (burnt) scorchSpots.Add(go.transform.position);
            if (!flip && !crashed) return;
            if (flip) go.transform.rotation = Quaternion.Euler(j0 * 3f, yaw + j1 * 4f, 180f + j2 * 7f);
            else go.transform.rotation = Quaternion.Euler(j0 * 3f, yaw + j1 * 7f, j2 * 5f);
            // Sit it back on the ground, whatever its pivot.
            float low = float.MaxValue;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Bounds bb = mf.sharedMesh.bounds;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    low = Mathf.Min(low, m.MultiplyPoint3x4(c).y);
                }
            }
            if (low < float.MaxValue) go.transform.position += Vector3.up * (-low - (crashed ? 0.06f : 0.02f));
        }

        // ---- streets -----------------------------------------------------------------------------------------

        const int Chunks = 4, ParkChunk = Chunks * Chunks, ChunkCount = ParkChunk + 1;

        static bool[] BusyCells(MapGrid grid, CityInfo info)
        {
            const int N = MapGrid.N;
            var busy = new bool[N * N];
            foreach (var go in info.loose)
            {
                if (go == null) continue;
                Vector3 p = go.transform.position;
                int cx = MapGrid.CX(p.x), cy = MapGrid.CY(p.z);
                for (int y = Mathf.Max(0, cy - 1); y <= Mathf.Min(N - 1, cy + 1); y++)
                for (int x = Mathf.Max(0, cx - 1); x <= Mathf.Min(N - 1, cx + 1); x++)
                    busy[y * N + x] = true;
            }
            return busy;
        }

        static void Claim(bool[] busy, int cx, int cy, int r)
        {
            const int N = MapGrid.N;
            for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(N - 1, cy + r); y++)
            for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(N - 1, cx + r); x++)
                busy[y * N + x] = true;
        }

        static void Begin(Kit k, Vector3 pos, float yaw) { k.M = Matrix4x4.TRS(pos, Quaternion.Euler(0, yaw, 0), Vector3.one); }

        static void End(Kit k, int chunk, int v0, int c0, int c1, List<CityDressView.Item> items)
        {
            if (k.Count > v0) items.Add(new CityDressView.Item { chunk = chunk, v0 = v0, v1 = k.Count, c0 = c0, c1 = c1 });
            k.M = Matrix4x4.identity;
        }

        // Furniture and junk on the pavements, one in a dozen cells or so, never two within a few metres, never on
        // a cell a lamp, tree or prop already has. Kerbside things face the road; the rest stand against the wall.
        static void Street(MapGrid grid, bool[] busy, Kit[] kits, List<CityDressView.Item> items)
        {
            const int N = MapGrid.N;
            var d = DressRandom(PassStreet);
            for (int y = 2; y < N - 2; y++)
            for (int x = 2; x < N - 2; x++)
            {
                int c = y * N + x;
                if (grid.ground[c] != MapGrid.Walk || grid.solid[c] != MapGrid.Open || busy[c]) continue;
                int rx = 0, ry = 0, roads = 0;
                if (grid.ground[c + 1] == MapGrid.Road) { rx = 1; roads++; }
                if (grid.ground[c - 1] == MapGrid.Road) { rx = -1; roads++; }
                if (grid.ground[c + N] == MapGrid.Road) { ry = 1; roads++; }
                if (grid.ground[c - N] == MapGrid.Road) { ry = -1; roads++; }
                if (roads != 1) continue;
                var look = LookAt(x, y) ?? Template(Shops);
                if (d.NextDouble() > look.street) continue;
                var kind = (Kerbside)Pick(d, look.kerb);
                bool reserve = x >= 72 && x <= 137 && y >= 12 && y <= 47;
                if (reserve && (kind == Kerbside.BusStop || kind == Kerbside.Bench || kind == Kerbside.Kiosk || kind == Kerbside.Phone || kind == Kerbside.Barricade)) kind = Kerbside.Bin;
                Vector3 fwd = new Vector3(rx, 0, ry);
                float yaw = Mathf.Atan2(rx, ry) * Mathf.Rad2Deg;
                int c1 = -1;
                Vector3 centre = MapGrid.Center(x, y);
                if (kind == Kerbside.BusStop)
                {
                    int ax = ry != 0 ? 1 : 0, ay = rx != 0 ? 1 : 0;
                    int c2 = c + ax + ay * N;
                    if (grid.ground[c2] != MapGrid.Walk || grid.solid[c2] != MapGrid.Open || busy[c2] || grid.ground[c2 + rx + ry * N] != MapGrid.Road) kind = Kerbside.Bin;
                    else { c1 = c2; centre = (centre + MapGrid.Center(c2)) * 0.5f; }
                }
                bool kerb = kind == Kerbside.Hydrant || kind == Kerbside.Bollards || kind == Kerbside.Barricade || kind == Kerbside.Cones || kind == Kerbside.Mailbox
                    || (kind == Kerbside.Bin && d.NextDouble() < 0.5);
                Vector3 pos = centre + fwd * (kerb ? 0.55f : -0.48f);
                int chunk = Mathf.Min(Chunks - 1, x * Chunks / N) + Mathf.Min(Chunks - 1, y * Chunks / N) * Chunks;
                var k = kits[chunk];
                int v0 = k.Count;
                Begin(k, pos, yaw);
                StreetItem(k, kind, d);
                End(k, chunk, v0, c, c1, items);
                Claim(busy, x, y, 2);
            }
        }

        static void StreetItem(Kit k, Kerbside kind, System.Random d)
        {
            switch (kind)
            {
                case Kerbside.Hydrant:
                    k.Cyl(Vector3.zero, 0.17f, 0.17f, 0.06f, 8, cDark);
                    k.Cyl(new Vector3(0, 0.06f, 0), 0.12f, 0.12f, 0.46f, 8, d.NextDouble() < 0.8 ? cRed : cYellow, false);
                    k.Cyl(new Vector3(0, 0.52f, 0), 0.14f, 0.05f, 0.14f, 8, cRed);
                    k.Box(new Vector3(0, 0.36f, 0), new Vector3(0.42f, 0.08f, 0.08f), cMid);
                    k.Box(new Vector3(0, 0.36f, 0.12f), new Vector3(0.1f, 0.1f, 0.12f), cMid);
                    break;
                case Kerbside.Bin:
                    if (d.NextDouble() < 0.5)
                    {
                        k.Cyl(Vector3.zero, 0.27f, 0.29f, 0.82f, 8, d.NextDouble() < 0.5 ? cOlive : cDark, false);
                        k.Cyl(new Vector3(0, 0.82f, 0), 0.31f, 0.27f, 0.06f, 8, cDark);
                        if (d.NextDouble() < 0.5) k.Box(new Vector3(0.38f, 0.12f, 0.1f), new Vector3(0.35f, 0.25f, 0.3f), Quaternion.Euler(0, 30, 10), cBlack);
                    }
                    else
                    {
                        k.Box(new Vector3(0, 0.6f, 0), new Vector3(1.3f, 1.1f, 0.8f), d.NextDouble() < 0.5 ? cTarpGreen : cMid);
                        k.Box(new Vector3(0, 1.2f, -0.05f), new Vector3(1.34f, 0.08f, 0.86f), Quaternion.Euler(-6, 0, 0), cDark);
                        k.Box(new Vector3(-0.5f, 0.05f, 0.3f), new Vector3(0.1f, 0.1f, 0.1f), cBlack);
                        k.Box(new Vector3(0.5f, 0.05f, 0.3f), new Vector3(0.1f, 0.1f, 0.1f), cBlack);
                    }
                    break;
                case Kerbside.Bench:
                {
                    int wood = d.NextDouble() < 0.7 ? cWood : cBlue;
                    k.Box(new Vector3(0, 0.45f, 0.02f), new Vector3(1.7f, 0.06f, 0.42f), wood);
                    k.Box(new Vector3(0, 0.78f, -0.2f), new Vector3(1.7f, 0.34f, 0.05f), Quaternion.Euler(-10, 0, 0), wood);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        k.Box(new Vector3(s * 0.75f, 0.22f, 0.02f), new Vector3(0.06f, 0.44f, 0.42f), cDark);
                        k.Box(new Vector3(s * 0.75f, 0.62f, -0.2f), new Vector3(0.06f, 0.4f, 0.06f), cDark);
                    }
                    break;
                }
                case Kerbside.BusStop:
                    k.Box(new Vector3(0, 2.35f, 0.05f), new Vector3(3.3f, 0.08f, 1.3f), cMid);
                    k.Box(new Vector3(0, 1.3f, -0.55f), new Vector3(3.2f, 1.9f, 0.04f), cGlass);
                    k.Box(new Vector3(-1.6f, 1.3f, 0), new Vector3(0.04f, 1.9f, 1.0f), cGlass);
                    k.Box(new Vector3(1.6f, 1.25f, -0.05f), new Vector3(0.06f, 1.7f, 0.9f), cCream);
                    for (int i = 0; i < 4; i++) k.Box(new Vector3(i % 2 == 0 ? -1.6f : 1.6f, 1.17f, i < 2 ? -0.56f : 0.6f), new Vector3(0.07f, 2.35f, 0.07f), cDark);
                    k.Box(new Vector3(0, 0.45f, -0.35f), new Vector3(2.2f, 0.05f, 0.35f), cMid);
                    k.Cyl(new Vector3(-2.1f, 0, 0.75f), 0.04f, 0.04f, 2.5f, 6, cMid, false);
                    k.Box(new Vector3(-2.1f, 2.45f, 0.75f), new Vector3(0.05f, 0.5f, 0.5f), cBlue);
                    break;
                case Kerbside.Bollards:
                    for (int i = -1; i <= 1; i++)
                    {
                        k.Cyl(new Vector3(i * 0.75f, 0, 0), 0.09f, 0.08f, 0.85f, 6, cDark);
                        k.Cyl(new Vector3(i * 0.75f, 0.62f, 0), 0.095f, 0.095f, 0.1f, 6, cWhite, false);
                    }
                    break;
                case Kerbside.Kiosk:
                {
                    int col = d.NextDouble() < 0.5 ? cBlue : d.NextDouble() < 0.5 ? cRed : cYellow;
                    for (int i = 0; i < 1 + d.Next(3); i++)
                    {
                        float x = (i - 1) * 0.58f;
                        k.Box(new Vector3(x, 0.55f, 0), new Vector3(0.5f, 1.1f, 0.45f), col);
                        k.Box(new Vector3(x, 0.8f, 0.23f), new Vector3(0.36f, 0.3f, 0.02f), cGlass);
                    }
                    break;
                }
                case Kerbside.Phone:
                    k.Box(new Vector3(0, 1.1f, 0), new Vector3(0.95f, 2.2f, 0.95f), cRed);
                    k.Box(new Vector3(0, 1.25f, 0.48f), new Vector3(0.7f, 1.4f, 0.02f), cGlass);
                    k.Box(new Vector3(0.48f, 1.25f, 0), new Vector3(0.02f, 1.4f, 0.7f), cGlass);
                    k.Box(new Vector3(-0.48f, 1.25f, 0), new Vector3(0.02f, 1.4f, 0.7f), cGlass);
                    k.Box(new Vector3(0, 2.27f, 0), new Vector3(1.0f, 0.14f, 1.0f), cRed);
                    break;
                case Kerbside.Barricade:
                {
                    float tilt = Rf(d, -12f, 12f);
                    Matrix4x4 keep = k.M;
                    k.M = keep * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, 90 + tilt, 0), Vector3.one);
                    k.Box(new Vector3(0, 0.85f, 0), new Vector3(2.0f, 0.22f, 0.04f), cWhite);
                    for (int i = 0; i < 4; i++) k.Box(new Vector3(-0.75f + i * 0.5f, 0.85f, 0.025f), new Vector3(0.22f, 0.22f, 0.01f), cRed);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        k.Box(new Vector3(s * 0.85f, 0.45f, -0.16f), new Vector3(0.06f, 0.95f, 0.06f), Quaternion.Euler(-14, 0, 0), cWood);
                        k.Box(new Vector3(s * 0.85f, 0.45f, 0.16f), new Vector3(0.06f, 0.95f, 0.06f), Quaternion.Euler(14, 0, 0), cWood);
                    }
                    k.M = keep;
                    break;
                }
                case Kerbside.Cones:
                    for (int i = 0, m = 2 + d.Next(3); i < m; i++)
                    {
                        Vector3 p = new Vector3(Rf(d, -0.8f, 0.8f), 0, Rf(d, -0.15f, 0.15f));
                        if (d.NextDouble() < 0.2)
                        {
                            k.Box(p + new Vector3(0, 0.17f, 0), new Vector3(0.6f, 0.3f, 0.3f), Quaternion.Euler(0, Rf(d, 0, 360), 0), cOrange);
                            continue;
                        }
                        k.Box(p + new Vector3(0, 0.015f, 0), new Vector3(0.36f, 0.03f, 0.36f), cOrange);
                        k.Cyl(p, 0.16f, 0.03f, 0.62f, 6, cOrange);
                        k.Cyl(p + new Vector3(0, 0.34f, 0), 0.1f, 0.08f, 0.08f, 6, cWhite, false);
                    }
                    break;
                case Kerbside.Planter:
                    k.Box(new Vector3(0, 0.3f, 0), new Vector3(1.3f, 0.6f, 0.55f), cConcrete);
                    k.Box(new Vector3(0, 0.61f, 0), new Vector3(1.2f, 0.04f, 0.45f), cDarkWood);
                    k.Box(new Vector3(-0.25f, 0.82f, 0), new Vector3(0.6f, 0.45f, 0.45f), Quaternion.Euler(0, 20, 0), cHedge);
                    k.Box(new Vector3(0.3f, 0.78f, 0), new Vector3(0.55f, 0.38f, 0.42f), Quaternion.Euler(0, -15, 0), cLeaf);
                    break;
                case Kerbside.Mailbox:
                    k.Box(new Vector3(0, 0.5f, 0), new Vector3(0.08f, 1.0f, 0.08f), cDark);
                    k.Box(new Vector3(0, 1.15f, 0), new Vector3(0.45f, 0.42f, 0.32f), d.NextDouble() < 0.5 ? cBlue : cYellow);
                    break;
                case Kerbside.Rubble:
                    RubbleHeap(k, d, 0.55f, 0.35f, 6 + d.Next(6));
                    break;
                case Kerbside.Papers:
                    for (int i = 0, m = 4 + d.Next(5); i < m; i++)
                    {
                        float x = Rf(d, -0.9f, 0.9f), z = Rf(d, -0.7f, 0.7f), s = Rf(d, 0.12f, 0.26f);
                        Matrix4x4 keep = k.M;
                        k.M = keep * Matrix4x4.TRS(new Vector3(x, 0.02f + i * 0.002f, z), Quaternion.Euler(0, Rf(d, 0, 360), 0), Vector3.one);
                        k.Flat(-s, -s * 0.72f, s, s * 0.72f, 0f, d.NextDouble() < 0.7 ? cPaint : cCream);
                        k.M = keep;
                    }
                    break;
                case Kerbside.Pallets:
                    for (int i = 0, m = 1 + d.Next(3); i < m; i++)
                    {
                        float y = 0.07f + i * 0.14f;
                        Quaternion q = Quaternion.Euler(0, Rf(d, -12f, 12f), 0);
                        k.Box(new Vector3(0, y, 0), new Vector3(1.2f, 0.12f, 0.8f), q, cWood);
                    }
                    if (d.NextDouble() < 0.5) k.Box(new Vector3(0.75f, 0.12f, 0.1f), new Vector3(1.2f, 0.12f, 0.8f), Quaternion.Euler(0, 0, 70), cWood);
                    break;
            }
        }

        // ---- the base parks ----------------------------------------------------------------------------------

        sealed class Flat
        {
            public readonly Kit k = new Kit();
            readonly float tile;
            public Flat(float tileMetres) { tile = tileMetres; }
            Vector2 U(float x, float z) { return new Vector2(x / tile, z / tile); }

            public void Rect(float x0, float z0, float x1, float z1, float y)
            {
                if (x1 - x0 < 0.01f || z1 - z0 < 0.01f) return;
                k.QuadUV(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), U(x0, z0), U(x0, z1), U(x1, z1), U(x1, z0));
            }

            // A rectangular band of width w just inside the rectangle.
            public void Loop(float x0, float z0, float x1, float z1, float w, float y)
            {
                Rect(x0, z0, x1, z0 + w, y);
                Rect(x0, z1 - w, x1, z1, y);
                Rect(x0, z0 + w, x0 + w, z1 - w, y);
                Rect(x1 - w, z0 + w, x1, z1 - w, y);
            }

            public void Disc(Vector3 c, float r, int sides)
            {
                float step = Mathf.PI * 2f / sides;
                for (int i = 0; i < sides; i++)
                {
                    Vector3 a = c + new Vector3(Mathf.Cos(i * step), 0, Mathf.Sin(i * step)) * r;
                    Vector3 b = c + new Vector3(Mathf.Cos((i + 1) * step), 0, Mathf.Sin((i + 1) * step)) * r;
                    k.TriUV(c, b, a, U(c.x, c.z), U(b.x, b.z), U(a.x, a.z));
                }
            }

            public void Create(string name, Transform root, Material mat)
            {
                var go = k.ToObject(name, root, mat, false, true);
                if (go == null) return;
                var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                var tan = new Vector4[mesh.vertexCount];
                for (int i = 0; i < tan.Length; i++) tan[i] = new Vector4(1f, 0f, 0f, -1f);
                mesh.tangents = tan;
                mesh.UploadMeshData(true);
            }
        }

        struct ParkArea { public float x0, z0, x1, z1; public Vector3 C { get { return new Vector3((x0 + x1) * 0.5f, 0, (z0 + z1) * 0.5f); } } }

        static ParkArea ParkRect(int bx, int by)
        {
            return new ParkArea
            {
                x0 = -MapGrid.Half + Blocks[bx][0] * MapGrid.Cell, x1 = -MapGrid.Half + (Blocks[bx][1] + 1) * MapGrid.Cell,
                z0 = -MapGrid.Half + Blocks[by][0] * MapGrid.Cell, z1 = -MapGrid.Half + (Blocks[by][1] + 1) * MapGrid.Cell
            };
        }

        static int CellOf(Vector3 p) { return MapGrid.CY(p.z) * MapGrid.N + MapGrid.CX(p.x); }

        // Each base park gets a dressing of its own per seed: corner gardens, gravel walks or paved corners round the
        // command post; a fountain garden, a sports ground, a car park or a market in the other. Ground paint lies
        // anywhere; anything standing is on the rim, low, never solid, and folds away when you build over it.
        static void Park(MapGrid grid, CityInfo info, Transform root, bool[] busy, Kit[] kits, List<CityDressView.Item> items, Kit paint)
        {
            var parks = new List<ParkArea>();
            for (int by = 0; by < Blocks.Length; by++)
            for (int bx = 0; bx < Blocks.Length; bx++)
                if (IsPark(bx, by)) parks.Add(ParkRect(bx, by));
            if (parks.Count == 0) return;
            var d = DressRandom(PassPark);
            Vector3 hq = MapGrid.Center(info.hqX, info.hqY);
            // A tile a metre across: at three the stones read as cobbles the size of a fist.
            var gravel = new Flat(1f);
            var paving = new Flat(2.5f);
            var tarmac = new Flat(6f);
            var beds = new Flat(2f);
            var k = kits[ParkChunk];
            const float yg = 0.03f, yl = 0.045f;
            foreach (var a in parks)
            {
                bool home = hq.x >= a.x0 && hq.x <= a.x1 && hq.z >= a.z0 && hq.z <= a.z1;
                Vector3 C = a.C;
                System.Func<Vector3, bool> clear = p => (p - hq).magnitude > 26f && !busy[CellOf(p)];
                System.Action<Vector3, float, Kerbside> drop = (p, yaw, kind) =>
                {
                    if (!clear(p)) return;
                    int v0 = k.Count;
                    Begin(k, p, yaw);
                    StreetItem(k, kind, d);
                    End(k, ParkChunk, v0, CellOf(p), -1, items);
                };
                if (home)
                {
                    int style = d.Next(3);
                    for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 corner = new Vector3(sx < 0 ? a.x0 : a.x1, 0, sz < 0 ? a.z0 : a.z1);
                        Vector3 inward = new Vector3(-sx, 0, -sz);
                        float faceIn = Mathf.Atan2(-sx, -sz) * Mathf.Rad2Deg;
                        if (style == 0)
                        {
                            Hedge(k, items, corner + new Vector3(-sx * 4.6f, 0, -sz * 1.3f), 6.4f, true, d, clear);
                            Hedge(k, items, corner + new Vector3(-sx * 1.3f, 0, -sz * 4.6f), 6.4f, false, d, clear);
                            Vector3 bed = corner + inward * 2.6f;
                            beds.Rect(bed.x - 1.4f, bed.z - 1.4f, bed.x + 1.4f, bed.z + 1.4f, yg);
                        }
                        else if (style == 2)
                        {
                            Vector3 sq = corner + inward * 5f;
                            paving.Rect(sq.x - 4.2f, sq.z - 4.2f, sq.x + 4.2f, sq.z + 4.2f, yg);
                            drop(corner + new Vector3(-sx * 1.2f, 0, -sz * 7.6f), sx < 0 ? 90 : 270, Kerbside.Planter);
                            drop(corner + new Vector3(-sx * 7.6f, 0, -sz * 1.2f), sz < 0 ? 0 : 180, Kerbside.Planter);
                        }
                        // On the rim, backs to the street: anything standing stays in the outer metre or two.
                        drop(corner + new Vector3(-sx * 9.5f, 0, -sz * 1.1f), sz < 0 ? 0 : 180, Kerbside.Bench);
                        if (d.NextDouble() < 0.6) drop(corner + new Vector3(-sx * 1.0f, 0, -sz * 9.2f), sx < 0 ? 90 : 270, Kerbside.Bin);
                    }
                    if (style == 1) gravel.Loop(a.x0 + 2.2f, a.z0 + 2.2f, a.x1 - 2.2f, a.z1 - 2.2f, 1.9f, yg);
                    continue;
                }
                int feature = d.Next(4);
                if (feature == 0)
                {
                    // Fountain garden: gravel walks crossing at a paved round with a dry basin let into the ground (flush: the
                    // horde crosses it, so nothing in the middle of the park stands up).
                    gravel.Rect(a.x0 + 1f, C.z - 1.3f, a.x1 - 1f, C.z + 1.3f, yg);
                    gravel.Rect(C.x - 1.3f, a.z0 + 1f, C.x + 1.3f, C.z - 1.3f, yg);
                    gravel.Rect(C.x - 1.3f, C.z + 1.3f, C.x + 1.3f, a.z1 - 1f, yg);
                    gravel.Loop(a.x0 + 3f, a.z0 + 3f, a.x1 - 3f, a.z1 - 3f, 2f, yg - 0.003f);
                    paving.Disc(C + Vector3.up * (yg + 0.004f), 6.8f, 28);
                    if (clear(C))
                    {
                        int v0 = k.Count;
                        Begin(k, C, 0);
                        k.Ring(new Vector3(0, 0.052f, 0), 4.1f, 0.42f, 28, cConcrete);
                        k.Disc(new Vector3(0, 0.048f, 0), 3.9f, 24, cWater);
                        k.Cyl(new Vector3(0, 0.03f, 0), 0.9f, 0.75f, 0.14f, 12, cConcrete);
                        k.Disc(new Vector3(0, 0.172f, 0), 0.7f, 12, cWater);
                        End(k, ParkChunk, v0, CellOf(C), CellOf(C + Vector3.right * 2.5f), items);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        // The benches stand on the rim, facing in.
                        bool alongX = i < 2;
                        Vector3 at = alongX ? new Vector3(C.x + (i == 0 ? -8f : 8f), 0, i == 0 ? a.z0 + 1.1f : a.z1 - 1.1f)
                                            : new Vector3(i == 2 ? a.x0 + 1.1f : a.x1 - 1.1f, 0, C.z + (i == 2 ? 8f : -8f));
                        drop(at, i == 0 ? 0 : i == 1 ? 180 : i == 2 ? 90 : 270, Kerbside.Bench);
                    }
                    int statue = d.Next(4);
                    for (int i = 0; i < 4; i++)
                    {
                        float sx = i % 2 == 0 ? -1 : 1, sz = i < 2 ? -1 : 1;
                        Vector3 corner = new Vector3(sx < 0 ? a.x0 : a.x1, 0, sz < 0 ? a.z0 : a.z1);
                        if (i == statue) Memorial(k, items, corner + new Vector3(-sx * 1.9f, 0, -sz * 1.9f), Mathf.Atan2(-sx, -sz) * Mathf.Rad2Deg, clear);
                        else
                        {
                            Hedge(k, items, corner + new Vector3(-sx * 4.6f, 0, -sz * 1.3f), 6.4f, true, d, clear);
                            Hedge(k, items, corner + new Vector3(-sx * 1.3f, 0, -sz * 4.6f), 6.4f, false, d, clear);
                        }
                    }
                }
                else if (feature == 1)
                {
                    // Sports ground: a cinder track round a marked pitch, goals at the ends, spectators' benches on the rim.
                    float hx = Mathf.Min(19f, (a.x1 - a.x0) * 0.5f - 4f), hz = Mathf.Min(13f, (a.z1 - a.z0) * 0.5f - 7f);
                    paint.Flat(C.x - hx - 3f, C.z - hz - 3f, C.x + hx + 3f, C.z - hz, yg, cTrack);
                    paint.Flat(C.x - hx - 3f, C.z + hz, C.x + hx + 3f, C.z + hz + 3f, yg, cTrack);
                    paint.Flat(C.x - hx - 3f, C.z - hz, C.x - hx, C.z + hz, yg, cTrack);
                    paint.Flat(C.x + hx, C.z - hz, C.x + hx + 3f, C.z + hz, yg, cTrack);
                    float w = 0.12f, ix = hx - 1f, iz = hz - 1f;
                    paint.Flat(C.x - ix, C.z - iz, C.x + ix, C.z - iz + w, yl, cPaint);
                    paint.Flat(C.x - ix, C.z + iz - w, C.x + ix, C.z + iz, yl, cPaint);
                    paint.Flat(C.x - ix, C.z - iz, C.x - ix + w, C.z + iz, yl, cPaint);
                    paint.Flat(C.x + ix - w, C.z - iz, C.x + ix, C.z + iz, yl, cPaint);
                    paint.Flat(C.x - w * 0.5f, C.z - iz, C.x + w * 0.5f, C.z + iz, yl, cPaint);
                    paint.Ring(new Vector3(C.x, yl, C.z), 4.5f, w, 32, cPaint);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float gx = C.x + s * ix, bx = gx - s * 6f;
                        paint.Flat(Mathf.Min(gx, bx), C.z - 7f, Mathf.Max(gx, bx), C.z - 7f + w, yl, cPaint);
                        paint.Flat(Mathf.Min(gx, bx), C.z + 7f - w, Mathf.Max(gx, bx), C.z + 7f, yl, cPaint);
                        paint.Flat(bx - w * 0.5f, C.z - 7f, bx + w * 0.5f, C.z + 7f, yl, cPaint);
                        // (No goal frames: they would stand in the open where the horde walks. The goal mouth is painted.)
                        paint.Flat(Mathf.Min(gx, gx - s * 1.2f), C.z - 3.6f, Mathf.Max(gx, gx - s * 1.2f), C.z - 3.6f + w, yl, cPaint);
                        paint.Flat(Mathf.Min(gx, gx - s * 1.2f), C.z + 3.6f - w, Mathf.Max(gx, gx - s * 1.2f), C.z + 3.6f, yl, cPaint);
                    }
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 st = new Vector3(C.x + Rf(d, -6f, 6f), 0, s < 0 ? a.z0 + 1.5f : a.z1 - 1.5f);
                        if (!clear(st) || d.NextDouble() < 0.25) continue;
                        int v0 = k.Count;
                        Begin(k, st, s < 0 ? 0 : 180);
                        // Two rows of long benches for the crowd that came to watch, no higher than a bench.
                        for (int i = 0; i < 2; i++)
                        {
                            float z = 0.5f - i * 1.1f;
                            k.Box(new Vector3(0, 0.44f, z), new Vector3(10f, 0.07f, 0.4f), i == 0 ? cWood : cDarkWood);
                            for (int j = -2; j <= 2; j++) k.Box(new Vector3(j * 2.4f, 0.21f, z), new Vector3(0.08f, 0.42f, 0.36f), cDark);
                        }
                        End(k, ParkChunk, v0, CellOf(st), CellOf(st + Vector3.right * 4f), items);
                    }
                }
                else if (feature == 2)
                {
                    // Car park: tarmac, marked bays, a ticket machine and its raised barrier, oil where cars stood.
                    tarmac.Rect(a.x0 + 1.5f, a.z0 + 1.5f, a.x1 - 1.5f, a.z1 - 1.5f, yg);
                    float[] rows = { -15.5f, -5.2f, 5.2f, 15.5f };
                    for (int r = 0; r < rows.Length; r++)
                    {
                        float zr = C.z + rows[r];
                        if (zr - 2.6f < a.z0 + 1.5f || zr + 2.6f > a.z1 - 1.5f) continue;
                        for (float x = a.x0 + 4f; x <= a.x1 - 4f; x += 2.6f)
                        {
                            // Worn: some lines gone, some only half there.
                            double wear = d.NextDouble();
                            if (wear >= 0.12)
                            {
                                float cut = wear < 0.3 ? Rf(d, 1.2f, 3f) : 0f;
                                paint.Flat(x - 0.06f, zr - 2.5f + (r % 2 == 0 ? cut : 0f), x + 0.06f, zr + 2.5f - (r % 2 == 1 ? cut : 0f), yl, cPaint);
                            }
                            if (d.NextDouble() < 0.3) oilSpots.Add(new Vector3(x + 1.3f, 0, zr + Rf(d, -1f, 1f)));
                        }
                    }
                    // The park's trees that stand in the tarmac each get a soil pit with a kerb edge round it.
                    foreach (var go in info.loose)
                    {
                        if (go == null) continue;
                        string tn = go.name;
                        if (!(tn.StartsWith("ash") || tn.StartsWith("birch") || tn.StartsWith("oak"))) continue;
                        Vector3 tp = go.transform.position;
                        if (tp.x < a.x0 + 1.5f || tp.x > a.x1 - 1.5f || tp.z < a.z0 + 1.5f || tp.z > a.z1 - 1.5f) continue;
                        // (Flat, the kerb included: a structure may later be built over it, the tree cleared.)
                        paint.Flat(tp.x - 1.2f, tp.z - 1.2f, tp.x + 1.2f, tp.z + 1.2f, yl + 0.003f, cKerb);
                        paint.Flat(tp.x - 1.02f, tp.z - 1.02f, tp.x + 1.02f, tp.z + 1.02f, yl + 0.006f, cDarkWood);
                    }
                    for (int i = 0; i < 6; i++)
                    {
                        float ax = Rf(d, a.x0 + 5f, a.x1 - 5f), az = C.z + (d.NextDouble() < 0.5 ? -10.4f : 10.4f);
                        paint.Flat(ax - 0.1f, az - 1.2f, ax + 0.1f, az + 0.6f, yl, cPaint);
                        paint.Quad(new Vector3(ax - 0.45f, yl, az + 0.6f), new Vector3(ax, yl, az + 1.4f), new Vector3(ax, yl, az + 1.4f), new Vector3(ax + 0.45f, yl, az + 0.6f), cPaint);
                    }
                    // The pay machine on the rim (the barrier arm it had stood up in the aisle the horde crosses).
                    Vector3 booth = new Vector3(d.NextDouble() < 0.5 ? a.x0 + 1.6f : a.x1 - 1.6f, 0, a.z0 + 1.0f);
                    if (clear(booth))
                    {
                        int v0 = k.Count;
                        Begin(k, booth, 0);
                        k.Box(new Vector3(0, 0.6f, 0), new Vector3(0.5f, 1.2f, 0.4f), cCream);
                        k.Box(new Vector3(0, 0.85f, 0.21f), new Vector3(0.3f, 0.25f, 0.02f), cGlass);
                        End(k, ParkChunk, v0, CellOf(booth), -1, items);
                    }
                    for (int i = 0; i < 2; i++) drop(booth + new Vector3((booth.x < C.x ? 1f : -1f) * (2.2f + i * 2.2f), 0, 0.1f), Rf(d, 0, 360), Kerbside.Cones);
                }
                else
                {
                    // Market square: paving and, round the edge, trestle tables and goods on bright tarps laid on the ground.
                    paving.Rect(a.x0 + 1.5f, a.z0 + 1.5f, a.x1 - 1.5f, a.z1 - 1.5f, yg);
                    int[] awn = { cRed, cTarpBlue, cTarpGreen, cCream, cOlive, cTarpGreen };
                    for (int side = 0; side < 4; side++)
                    {
                        bool alongX = side < 2;
                        float lo = (alongX ? a.x0 : a.z0) + 5f, hi = (alongX ? a.x1 : a.z1) - 5f;
                        for (float t = lo; t <= hi; t += 4.2f)
                        {
                            if (d.NextDouble() < 0.3) continue;
                            // The table's back to the street, in the outer metre and a half; the goods on tarps lie inward.
                            Vector3 p = alongX ? new Vector3(t, 0, side == 0 ? a.z0 + 1.3f : a.z1 - 1.3f) : new Vector3(side == 2 ? a.x0 + 1.3f : a.x1 - 1.3f, 0, t);
                            float yaw = side == 0 ? 0 : side == 1 ? 180 : side == 2 ? 90 : 270;
                            if (!clear(p)) continue;
                            int v0 = k.Count;
                            Begin(k, p, yaw);
                            Stall(k, d, awn[d.Next(awn.Length)], awn[d.Next(awn.Length)]);
                            End(k, ParkChunk, v0, CellOf(p), -1, items);
                        }
                    }
                    drop(new Vector3(a.x0 + 1.2f, 0, a.z1 - 3f), 90, Kerbside.Kiosk);
                    drop(new Vector3(a.x1 - 1.2f, 0, a.z0 + 3f), 270, Kerbside.Bin);
                }
            }
            // Grey-buff gravel, not a running track: the photo is a warm sand, fitted down to a muted stone colour.
            gravel.Create("ParkGravel", root, Surf("sandy_gravel_02", Fit("sandy_gravel_02", new Color(0.44f, 0.42f, 0.38f)), 1f));
            paving.Create("ParkPaving", root, EnvLibrary.Surface("concrete_tiles_02", new Color(0.70f, 0.69f, 0.66f), 1f));
            tarmac.Create("ParkTarmac", root, EnvLibrary.Surface("asphalt_02", new Color(0.56f, 0.56f, 0.57f), 1f));
            beds.Create("ParkBeds", root, EnvLibrary.Surface("leafy_grass", new Color(0.42f, 0.46f, 0.33f), 1f));
        }

        // A low planted border, below knee height, so it reads as a flower bed and not as a wall across open ground.
        static void Hedge(Kit k, List<CityDressView.Item> items, Vector3 p, float len, bool alongX, System.Random d, System.Func<Vector3, bool> clear)
        {
            if (!clear(p)) return;
            int v0 = k.Count;
            Begin(k, p, alongX ? 0 : 90);
            k.Box(new Vector3(0, 0.09f, 0), new Vector3(len + 0.2f, 0.18f, 0.9f), cConcrete);
            k.Box(new Vector3(0, 0.24f, 0), new Vector3(len, 0.22f, 0.7f), cHedge);
            for (int i = 0; i < 4; i++) k.Box(new Vector3(Rf(d, -len * 0.42f, len * 0.42f), 0.36f, Rf(d, -0.12f, 0.12f)), new Vector3(Rf(d, 0.6f, 1.4f), 0.14f, 0.5f), i % 2 == 0 ? cLeaf : cHedge);
            Vector3 end = p + (alongX ? Vector3.right : Vector3.forward) * len * 0.45f;
            End(k, ParkChunk, v0, CellOf(p), CellOf(end), items);
        }

        // A memorial stone set low in the grass with a bronze plaque and wreaths: a statue would have to be solid.
        static void Memorial(Kit k, List<CityDressView.Item> items, Vector3 p, float yaw, System.Func<Vector3, bool> clear)
        {
            if (!clear(p)) return;
            int v0 = k.Count;
            Begin(k, p, yaw);
            k.Flat(-1.6f, -1.6f, 1.6f, 1.6f, 0.04f, cGravel);
            k.Box(new Vector3(0, 0.22f, -0.3f), new Vector3(1.8f, 0.44f, 0.9f), Quaternion.Euler(-12, 0, 0), cConcrete);
            k.Box(new Vector3(0, 0.3f, 0.12f), new Vector3(1.1f, 0.4f, 0.02f), Quaternion.Euler(-12, 0, 0), cCopper);
            k.Cyl(new Vector3(-0.75f, 0.04f, 0.65f), 0.3f, 0.26f, 0.12f, 8, cHedge);
            k.Cyl(new Vector3(0.75f, 0.04f, 0.65f), 0.3f, 0.26f, 0.12f, 8, cHedge);
            k.Box(new Vector3(-0.75f, 0.17f, 0.65f), new Vector3(0.2f, 0.04f, 0.2f), cRed);
            k.Box(new Vector3(0.75f, 0.17f, 0.65f), new Vector3(0.2f, 0.04f, 0.2f), cWhite);
            End(k, ParkChunk, v0, CellOf(p), -1, items);
        }

        // A trader's pitch: a trestle table of goods and a bright tarp on the ground in front with more laid out.
        static void Stall(Kit k, System.Random d, int a0, int a1)
        {
            k.Flat(-1.4f, -0.2f, 1.4f, 1.6f, 0.05f, a0);
            k.Flat(-1.2f, 0.1f, -0.2f, 1.3f, 0.055f, a1);
            k.Box(new Vector3(0, 0.74f, -0.6f), new Vector3(2.4f, 0.06f, 0.8f), cWood);
            for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(s * 1.05f, 0.36f, -0.6f), new Vector3(0.06f, 0.72f, 0.7f), cDarkWood);
            for (int i = 0, m = 2 + d.Next(4); i < m; i++)
                k.Box(new Vector3(Rf(d, -1f, 1f), 0.84f, -0.6f + Rf(d, -0.2f, 0.2f)), new Vector3(0.36f, 0.16f, 0.28f), Quaternion.Euler(0, Rf(d, -20, 20), 0), d.NextDouble() < 0.5 ? cWood : d.NextDouble() < 0.5 ? cOrange : cOlive);
            for (int i = 0, m = 2 + d.Next(4); i < m; i++)
                k.Box(new Vector3(Rf(d, -1.1f, 1.1f), 0.12f, Rf(d, 0.2f, 1.3f)), new Vector3(0.4f, 0.18f, 0.3f), Quaternion.Euler(0, Rf(d, 0, 90), 0), d.NextDouble() < 0.5 ? cWood : cCream);
        }

        // ---- the ground: kerbs, oil and scorch -----------------------------------------------------------------

        // A low kerb stone wherever a pavement or park meets a road, merged into runs.
        static void Kerbs(MapGrid grid, Transform root)
        {
            const int N = MapGrid.N;
            var k = new Kit();
            System.Func<int, bool> side = c => grid.ground[c] == MapGrid.Walk || grid.ground[c] == MapGrid.Park;
            const float w = 0.3f, h = 0.07f;
            // Roads to the east (+x) and west (-x) of a cell: runs along y.
            for (int dir = -1; dir <= 1; dir += 2)
            for (int x = 1; x < N - 1; x++)
            {
                int start = -1;
                for (int y = 0; y <= N; y++)
                {
                    bool on = y < N && side(y * N + x) && grid.ground[y * N + x + dir] == MapGrid.Road;
                    if (on && start < 0) start = y;
                    if (on || start < 0) continue;
                    float ex = -MapGrid.Half + (dir > 0 ? x + 1 : x) * MapGrid.Cell - dir * w * 0.5f;
                    float z0 = -MapGrid.Half + start * MapGrid.Cell, z1 = -MapGrid.Half + y * MapGrid.Cell;
                    k.Box(new Vector3(ex, h * 0.5f, (z0 + z1) * 0.5f), new Vector3(w, h, z1 - z0), cKerb);
                    start = -1;
                }
            }
            for (int dir = -1; dir <= 1; dir += 2)
            for (int y = 1; y < N - 1; y++)
            {
                int start = -1;
                for (int x = 0; x <= N; x++)
                {
                    bool on = x < N && side(y * N + x) && grid.ground[(y + dir) * N + x] == MapGrid.Road;
                    if (on && start < 0) start = x;
                    if (on || start < 0) continue;
                    float ez = -MapGrid.Half + (dir > 0 ? y + 1 : y) * MapGrid.Cell - dir * w * 0.5f;
                    float x0 = -MapGrid.Half + start * MapGrid.Cell, x1 = -MapGrid.Half + x * MapGrid.Cell;
                    k.Box(new Vector3((x0 + x1) * 0.5f, h * 0.5f, ez), new Vector3(x1 - x0, h, w), cKerb);
                    start = -1;
                }
            }
            k.ToObject("Kerbs", root, PaletteMat());
        }

        static void Decal(Kit k, Vector3 p, float size, float yaw, float y)
        {
            Quaternion q = Quaternion.Euler(0, yaw, 0);
            float s = size * 0.5f;
            Vector3 a = p + q * new Vector3(-s, 0, -s), b = p + q * new Vector3(-s, 0, s), c = p + q * new Vector3(s, 0, s), e = p + q * new Vector3(s, 0, -s);
            a.y = b.y = c.y = e.y = y;
            k.QuadUV(a, b, c, e, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
        }

        // Oil on the roads and lots, soot under burnt cars and the odd blast mark. Never under a building.
        static void Stains(MapGrid grid, Transform root)
        {
            const int N = MapGrid.N;
            var d = DressRandom(PassStains);
            var oil = new Kit();
            var soot = new Kit();
            for (int i = 0; i < 340; i++)
            {
                int x = d.Next(N), y = d.Next(N);
                float size = Rf(d, 0.7f, 2.4f), yaw = Rf(d, 0, 360);
                int c = y * N + x;
                if (grid.buildingAt[c] >= 0 || grid.ground[c] == MapGrid.Park) continue;
                Decal(oil, MapGrid.Center(x, y) + new Vector3(Rf(d, -0.8f, 0.8f), 0, Rf(d, -0.8f, 0.8f)), size, yaw, 0.026f + (i % 7) * 0.0015f);
            }
            foreach (var p in oilSpots) Decal(oil, p, Rf(d, 0.8f, 1.8f), Rf(d, 0, 360), 0.05f);
            foreach (var p in scorchSpots) Decal(soot, p, Rf(d, 4.2f, 5.4f), Rf(d, 0, 360), 0.03f);
            for (int i = 0; i < 50; i++)
            {
                int x = d.Next(N), y = d.Next(N);
                float size = Rf(d, 2f, 4.6f), yaw = Rf(d, 0, 360);
                int c = y * N + x;
                if (grid.ground[c] != MapGrid.Road || grid.buildingAt[c] >= 0) continue;
                Decal(soot, MapGrid.Center(x, y), size, yaw, 0.033f + (i % 5) * 0.0015f);
            }
            oil.ToObject("Oil", root, Mats.Decal(TexGen.Splatter(211), new Color(0.04f, 0.04f, 0.045f, 0.42f)));
            soot.ToObject("Soot", root, Mats.Decal(TexGen.Splatter(223), new Color(0.03f, 0.026f, 0.022f, 0.78f)));
        }

        // Empty lots: a bare slab reads as unfinished. Painted parking bays (worn), oil, weeds through the cracks and
        // a scatter of flat broken concrete; all of it flat on the ground (nothing stands where the horde walks), from a
        // dressing stream of its own (PassLots), and kept off the base's ground where the player builds.
        static void Lots(MapGrid grid, Transform root)
        {
            const int N = MapGrid.N, BX = 4, BY = 6;
            var d = DressRandom(PassLots);
            var paint = new Kit();
            var bits = new Kit();
            var oil = new Kit();
            var weeds = new Kit();
            bool Bare(int x, int y)
            {
                if (x < 0 || y < 0 || x >= N || y >= N) return false;
                if (x >= 70 && x <= 139 && y >= 10 && y <= 49) return false;
                int c = y * N + x;
                return grid.ground[c] == MapGrid.Lot && grid.solid[c] == MapGrid.Open && grid.buildingAt[c] < 0;
            }
            for (int y0 = 0; y0 + BY <= N; y0 += BY)
            for (int x0 = 0; x0 + BX <= N; x0 += BX)
            {
                bool all = true;
                for (int y = y0; y < y0 + BY && all; y++)
                for (int x = x0; x < x0 + BX && all; x++)
                    all = Bare(x, y);
                if (!all) continue;
                Vector3 lo = MapGrid.Center(x0, y0) - new Vector3(MapGrid.Cell * 0.5f, 0, MapGrid.Cell * 0.5f);
                float w = BX * MapGrid.Cell, h = BY * MapGrid.Cell;
                double roll = d.NextDouble();
                if (roll < 0.45)
                {
                    // A row of bays: 2.6 m wide, 5 m deep, lines 0.12 m, some faded out.
                    bool alongX = d.NextDouble() < 0.5;
                    float span = alongX ? w : h, deep = alongX ? h : w;
                    float z0 = Rf(d, 0.4f, Mathf.Max(0.5f, deep - 5.4f));
                    for (float t = 0.3f; t <= span - 0.3f; t += 2.6f)
                    {
                        if (d.NextDouble() < 0.18) continue;
                        float len = 5f * Rf(d, 0.55f, 1f);
                        if (alongX) paint.Flat(lo.x + t, lo.z + z0, lo.x + t + 0.12f, lo.z + z0 + len, 0.016f, cPaint);
                        else paint.Flat(lo.x + z0, lo.z + t, lo.x + z0 + len, lo.z + t + 0.12f, 0.016f, cPaint);
                    }
                    for (int i = 0; i < 3; i++) Decal(oil, lo + new Vector3(Rf(d, 1f, w - 1f), 0, Rf(d, 1f, h - 1f)), Rf(d, 0.8f, 1.6f), Rf(d, 0, 360), 0.02f + i * 0.001f);
                }
                if (roll >= 0.25)
                {
                    // Weeds in the cracks and along the edges.
                    int n = d.Next(2, 6);
                    for (int i = 0; i < n; i++)
                    {
                        bool edge = d.NextDouble() < 0.6;
                        Vector3 at = lo + new Vector3(edge && d.NextDouble() < 0.5 ? (d.NextDouble() < 0.5 ? 0.5f : w - 0.5f) : Rf(d, 0.5f, w - 0.5f), 0,
                                                      edge ? (d.NextDouble() < 0.5 ? 0.5f : h - 0.5f) : Rf(d, 0.5f, h - 0.5f));
                        Decal(weeds, at, Rf(d, 0.9f, 2.2f), Rf(d, 0, 360), 0.022f + i * 0.0008f);
                    }
                }
                if (roll >= 0.6)
                {
                    // Flat broken concrete and grit, a few centimetres at most.
                    int n = d.Next(3, 9);
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 at = lo + new Vector3(Rf(d, 0.6f, w - 0.6f), 0, Rf(d, 0.6f, h - 0.6f));
                        Begin(bits, at, Rf(d, 0, 360));
                        float a = Rf(d, 0.25f, 0.8f), b = Rf(d, 0.2f, 0.6f);
                        bits.Box(new Vector3(0, 0.025f, 0), new Vector3(a, 0.05f, b), d.NextDouble() < 0.5 ? cConcrete : cGravel);
                        bits.M = Matrix4x4.identity;
                    }
                }
            }
            paint.ToObject("LotPaint", root, PaletteMat());
            bits.ToObject("LotBits", root, PaletteMat());
            oil.ToObject("LotOil", root, Mats.Decal(TexGen.Splatter(211), new Color(0.04f, 0.04f, 0.045f, 0.38f)));
            weeds.ToObject("LotWeeds", root, Mats.Decal(TexGen.Splatter(239), new Color(0.17f, 0.22f, 0.10f, 0.85f)));
        }

        // ---- beyond the edge -----------------------------------------------------------------------------------

        // The city goes on past the map: its roads run out of every gate into more blocks of plain towers, taller the
        // further out, so the world ends in a skyline in the haze instead of a wall and a field. No grid cells, no
        // shadows; one mesh per material.
        static void Skyline(Transform root, Texture2D facA, Texture2D facB, Material roofMat)
        {
            const int N = MapGrid.N, E = 64;
            var d = DressRandom(PassSkyline);
            var spans = new List<int[]>();
            int s = int.MinValue;
            for (int c = -E; c <= N + E; c++)
            {
                bool road = c == N + E || IsRoad(c);
                if (s != int.MinValue && (road || c == 0 || c == N)) { spans.Add(new[] { s, c - 1 }); s = int.MinValue; }
                if (!road && s == int.MinValue) s = c;
            }
            Color[] tints = { new Color(0.80f, 0.75f, 0.70f), new Color(0.66f, 0.68f, 0.70f), new Color(0.78f, 0.70f, 0.62f), new Color(0.58f, 0.56f, 0.55f) };
            var walls = new Kit[8];
            for (int i = 0; i < walls.Length; i++) walls[i] = new Kit();
            var roofs = new Kit();
            var tops = new Kit();
            const float tile = 12.8f;
            foreach (var sx in spans)
            foreach (var sy in spans)
            {
                bool outside = sx[1] < 0 || sx[0] >= N || sy[1] < 0 || sy[0] >= N;
                if (!outside) continue;
                bool south = sy[1] < 0;
                foreach (var lx in SkySplit(sx[0], sx[1], d))
                foreach (var ly in SkySplit(sy[0], sy[1], d))
                {
                    if (d.NextDouble() < 0.1) continue;
                    // A pavement cell on any side that faces a road.
                    int x0 = lx[0] + (IsRoad(lx[0] - 1) ? 1 : 0), x1 = lx[1] - (IsRoad(lx[1] + 1) ? 1 : 0);
                    int y0 = ly[0] + (IsRoad(ly[0] - 1) ? 1 : 0), y1 = ly[1] - (IsRoad(ly[1] + 1) ? 1 : 0);
                    if (x1 - x0 < 2 || y1 - y0 < 2) continue;
                    float wx0 = -MapGrid.Half + x0 * MapGrid.Cell + 0.25f, wx1 = -MapGrid.Half + (x1 + 1) * MapGrid.Cell - 0.25f;
                    float wz0 = -MapGrid.Half + y0 * MapGrid.Cell + 0.25f, wz1 = -MapGrid.Half + (y1 + 1) * MapGrid.Cell - 0.25f;
                    float cxm = (wx0 + wx1) * 0.5f, czm = (wz0 + wz1) * 0.5f;
                    float out_ = Mathf.Max(Mathf.Max(-MapGrid.Half - cxm, cxm - MapGrid.Half), Mathf.Max(-MapGrid.Half - czm, czm - MapGrid.Half));
                    float h = Mathf.Lerp(12f, 42f, Mathf.Clamp01(out_ / (E * MapGrid.Cell))) * Rf(d, 0.6f, 1.3f);
                    if (south) h = Mathf.Min(h, 22f);
                    h = Mathf.Max(6.4f, Mathf.Round(h / 3.2f) * 3.2f);
                    var k = walls[d.Next(2) * 4 + d.Next(4)];
                    bool skipN = y0 >= N, skipS = y1 < 0, skipE = x0 >= N, skipW = x1 < 0;
                    // South, north, west and east faces; UVs in window bays (4 to a tile each way).
                    if (!skipS) k.QuadUV(new Vector3(wx0, 0, wz0), new Vector3(wx0, h, wz0), new Vector3(wx1, h, wz0), new Vector3(wx1, 0, wz0),
                        new Vector2(0, 0), new Vector2(0, h / tile), new Vector2((wx1 - wx0) / tile, h / tile), new Vector2((wx1 - wx0) / tile, 0));
                    if (!skipN) k.QuadUV(new Vector3(wx1, 0, wz1), new Vector3(wx1, h, wz1), new Vector3(wx0, h, wz1), new Vector3(wx0, 0, wz1),
                        new Vector2(0, 0), new Vector2(0, h / tile), new Vector2((wx1 - wx0) / tile, h / tile), new Vector2((wx1 - wx0) / tile, 0));
                    if (!skipW) k.QuadUV(new Vector3(wx0, 0, wz1), new Vector3(wx0, h, wz1), new Vector3(wx0, h, wz0), new Vector3(wx0, 0, wz0),
                        new Vector2(0, 0), new Vector2(0, h / tile), new Vector2((wz1 - wz0) / tile, h / tile), new Vector2((wz1 - wz0) / tile, 0));
                    if (!skipE) k.QuadUV(new Vector3(wx1, 0, wz0), new Vector3(wx1, h, wz0), new Vector3(wx1, h, wz1), new Vector3(wx1, 0, wz1),
                        new Vector2(0, 0), new Vector2(0, h / tile), new Vector2((wz1 - wz0) / tile, h / tile), new Vector2((wz1 - wz0) / tile, 0));
                    roofs.QuadUV(new Vector3(wx0, h, wz0), new Vector3(wx0, h, wz1), new Vector3(wx1, h, wz1), new Vector3(wx1, h, wz0),
                        new Vector2(wx0, wz0) / 8f, new Vector2(wx0, wz1) / 8f, new Vector2(wx1, wz1) / 8f, new Vector2(wx1, wz0) / 8f);
                    // A parapet line and, on some, a roof room or a tank to break the skyline.
                    tops.Box(new Vector3(cxm, h + 0.3f, wz0 + 0.15f), new Vector3(wx1 - wx0, 0.6f, 0.3f), cConcrete);
                    tops.Box(new Vector3(cxm, h + 0.3f, wz1 - 0.15f), new Vector3(wx1 - wx0, 0.6f, 0.3f), cConcrete);
                    tops.Box(new Vector3(wx0 + 0.15f, h + 0.3f, czm), new Vector3(0.3f, 0.6f, wz1 - wz0), cConcrete);
                    tops.Box(new Vector3(wx1 - 0.15f, h + 0.3f, czm), new Vector3(0.3f, 0.6f, wz1 - wz0), cConcrete);
                    double extra = d.NextDouble();
                    float ox = Rf(d, -0.25f, 0.25f) * (wx1 - wx0), oz = Rf(d, -0.25f, 0.25f) * (wz1 - wz0);
                    if (extra < 0.35) tops.Box(new Vector3(cxm + ox, h + 1.3f, czm + oz), new Vector3(3f, 2.6f, 3.4f), cConcrete);
                    else if (extra < 0.55)
                    {
                        tops.Cyl(new Vector3(cxm + ox, h, czm + oz), 1.2f, 1.2f, 3.2f, 8, cWood);
                        tops.Cyl(new Vector3(cxm + ox, h + 3.2f, czm + oz), 1.3f, 0.1f, 0.8f, 8, cDarkWood);
                    }
                    else if (extra < 0.65) tops.Box(new Vector3(cxm + ox, h + 3.5f, czm + oz), new Vector3(0.14f, 7f, 0.14f), cMid);
                }
            }
            for (int i = 0; i < walls.Length; i++)
            {
                var tex = i < 4 ? facA : facB;
                var go = walls[i].ToObject("Skyline", root, Mats.Lit(tints[i % 4], 0.08f, tex));
                if (go != null) go.GetComponent<MeshRenderer>().receiveShadows = false;
            }
            roofs.ToObject("SkylineRoofs", root, roofMat);
            tops.ToObject("SkylineTops", root, PaletteMat());

            // The ground out there: the same roads and lots as inside, so the streets carry on.
            var roadG = new GroundMesh(6f);
            var lotG = new GroundMesh(4f);
            for (int y = -E; y < N + E; y++)
            {
                int start = int.MinValue;
                bool startRoad = false;
                for (int x = -E; x <= N + E; x++)
                {
                    bool inside = x >= 0 && x < N && y >= 0 && y < N;
                    bool any = x < N + E && !inside;
                    bool road = any && (IsRoad(x) || IsRoad(y));
                    if (start != int.MinValue && (!any || road != startRoad))
                    {
                        float x0 = -MapGrid.Half + start * MapGrid.Cell, x1 = -MapGrid.Half + x * MapGrid.Cell;
                        float z0 = -MapGrid.Half + y * MapGrid.Cell, z1 = z0 + MapGrid.Cell;
                        (startRoad ? roadG : lotG).Quad(x0, z0, x1, z1, 0f);
                        start = int.MinValue;
                    }
                    if (any && start == int.MinValue) { start = x; startRoad = road; }
                }
            }
            roadG.Create("OuterRoads", root, EnvLibrary.Surface("asphalt_02", new Color(0.50f, 0.50f, 0.51f), 1f));
            lotG.Create("OuterLots", root, EnvLibrary.Surface("concrete_floor_worn_001", new Color(0.66f, 0.64f, 0.62f), 1f));
        }

        static List<int[]> SkySplit(int a, int b, System.Random d)
        {
            var list = new List<int[]>();
            int len = b - a + 1;
            if (len >= 16)
            {
                int cut = a + Mathf.RoundToInt(len * Rf(d, 0.35f, 0.65f));
                list.Add(new[] { a, cut - 1 });
                list.Add(new[] { cut + 2, b });
            }
            else list.Add(new[] { a, b });
            return list;
        }

        // ---- all of it -------------------------------------------------------------------------------------------

        static void DressCity(MapGrid grid, CityInfo info, Transform root, Texture2D facA, Texture2D facB, Material roofMat)
        {
            try
            {
                var busy = BusyCells(grid, info);
                var kits = new Kit[ChunkCount];
                for (int i = 0; i < kits.Length; i++) kits[i] = new Kit();
                var items = new List<CityDressView.Item>();
                var paint = new Kit();
                Park(grid, info, root, busy, kits, items, paint);
                Street(grid, busy, kits, items);
                paint.ToObject("ParkPaint", root, PaletteMat());
                Kerbs(grid, root);
                Stains(grid, root);
                Lots(grid, root);
                Skyline(root, facA, facB, roofMat);
                Radar(info);

                var holder = new GameObject("Dressing");
                holder.transform.SetParent(root, false);
                var meshes = new Mesh[ChunkCount];
                var verts = new Vector3[ChunkCount][];
                var mat = PaletteMat();
                for (int i = 0; i < ChunkCount; i++)
                {
                    if (kits[i].Count == 0) continue;
                    verts[i] = kits[i].v.ToArray();
                    var go = kits[i].ToObject("Dress " + i, holder.transform, mat, false, true);
                    meshes[i] = go.GetComponent<MeshFilter>().sharedMesh;
                    meshes[i].MarkDynamic();
                }
                holder.AddComponent<CityDressView>().Init(grid, items.ToArray(), meshes, verts);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
