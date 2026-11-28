using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    public class Building
    {
        public int id, x0, y0, x1, y1;
        public float height;
        public GameObject go;
        public bool destroyed;
        public Vector3 center;
        public float width, depth;
        public float Radius { get { return Mathf.Sqrt(width * width + depth * depth) * 0.5f; } }
    }

    public enum StructType { Sandbag, Wire, HQ }

    public class Structure
    {
        public StructType type;
        public float hp, maxHp;
        public readonly List<int> cells = new List<int>();
        public GameObject go;
        public bool dead;
        public Vector3 pos;
    }

    public class CityInfo
    {
        public readonly List<Building> buildings = new List<Building>();
        public readonly List<int> spawnNorth = new List<int>(), spawnEast = new List<int>(), spawnWest = new List<int>();
        public readonly List<Vector3> lamps = new List<Vector3>();
        public int hqX = 60, hqY = 30;
    }

    // Lays out the district: a road grid, blocks of buildings split by alleys, two open parks in
    // the south where the cordon is held, parked cars, street lamps, and one painted ground texture.
    public static class CityBuilder
    {
        static readonly int[][] Blocks = { new[] { 0, 11 }, new[] { 18, 41 }, new[] { 48, 71 }, new[] { 78, 101 }, new[] { 108, 131 }, new[] { 138, 149 } };

        public static int RoadLocal(int c) { return ((c - 12) % 30 + 30) % 30; }
        public static bool IsRoad(int c) { return RoadLocal(c) < 6; }

        static bool IsPark(int bx, int by) { return by == 1 && (bx == 2 || bx == 3); }

        public static CityInfo Build(MapGrid grid, Transform root, System.Random rnd)
        {
            var info = new CityInfo();
            const int N = MapGrid.N;

            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                grid.ground[y * N + x] = (IsRoad(x) || IsRoad(y)) ? MapGrid.Road : MapGrid.Lot;

            Texture2D glowA, glowB;
            var facA = TexGen.Facade(11, true, out glowA);
            var facB = TexGen.Facade(23, false, out glowB);
            var roofTex = TexGen.Roof(5);
            var roofMat = Mats.Lit(Palette.Roof, 0.05f, roofTex);
            var propMat = Mats.Lit(Palette.RoofProp, 0.2f);

            for (int by = 0; by < Blocks.Length; by++)
            for (int bx = 0; bx < Blocks.Length; bx++)
            {
                int x0 = Blocks[bx][0], x1 = Blocks[bx][1], y0 = Blocks[by][0], y1 = Blocks[by][1];
                if (IsPark(bx, by))
                {
                    for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        grid.ground[y * N + x] = MapGrid.Park;
                    continue;
                }
                bool edgeX = x1 - x0 < 20, edgeY = y1 - y0 < 20;
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    bool ring = (x == x0 && x0 > 0) || (x == x1 && x1 < N - 1) || (y == y0 && y0 > 0) || (y == y1 && y1 < N - 1);
                    if (ring) grid.ground[y * N + x] = MapGrid.Walk;
                }
                int ix0 = x0 > 0 ? x0 + 1 : x0, ix1 = x1 < N - 1 ? x1 - 1 : x1;
                int iy0 = y0 > 0 ? y0 + 1 : y0, iy1 = y1 < N - 1 ? y1 - 1 : y1;
                var sx = Split(ix0, ix1, rnd);
                var sy = Split(iy0, iy1, rnd);
                foreach (var a in sx)
                foreach (var b in sy)
                {
                    if (rnd.NextDouble() < 0.06 && !edgeX && !edgeY) continue;
                    float north = (b[0] + b[1]) * 0.5f / N;
                    float h = Mathf.Lerp(8f, 30f, north) * (0.6f + (float)rnd.NextDouble() * 0.9f);
                    if (edgeX || edgeY) h *= 0.75f;
                    if (by == 0 || (by == 1 && Mathf.Abs(bx - 2.5f) < 2)) h = Mathf.Min(h, 13f);
                    h = Mathf.Max(6.4f, Mathf.Round(h / 3.2f) * 3.2f);
                    AddBuilding(grid, info, root, a[0], b[0], a[1], b[1], h, rnd, facA, glowA, facB, glowB, roofMat, propMat);
                }
            }

            // Spawn gates: where roads meet the north, east and west edges.
            for (int c = 0; c < N; c++)
            {
                if (!IsRoad(c)) continue;
                info.spawnNorth.Add((N - 2) * N + c);
                if (c >= 70)
                {
                    info.spawnEast.Add(c * N + N - 2);
                    info.spawnWest.Add(c * N + 1);
                }
            }

            PlaceCars(grid, root, rnd);
            PlaceLamps(grid, info, root, rnd);
            PlaceTrees(grid, info, root, rnd);
            BuildGround(grid, info, root);
            return info;
        }

        static List<int[]> Split(int a, int b, System.Random rnd)
        {
            var list = new List<int[]>();
            int len = b - a + 1;
            if (len >= 20 && rnd.NextDouble() < 0.78)
            {
                int first = (len - 2) / 2;
                list.Add(new[] { a, a + first - 1 });
                list.Add(new[] { a + first + 2, b });
            }
            else list.Add(new[] { a, b });
            return list;
        }

        static void AddBuilding(MapGrid grid, CityInfo info, Transform root, int x0, int y0, int x1, int y1, float h, System.Random rnd,
            Texture2D facA, Texture2D glowA, Texture2D facB, Texture2D glowB, Material roofMat, Material propMat)
        {
            const int N = MapGrid.N;
            var b = new Building { id = info.buildings.Count, x0 = x0, y0 = y0, x1 = x1, y1 = y1, height = h };
            b.width = (x1 - x0 + 1) * MapGrid.Cell - 0.5f;
            b.depth = (y1 - y0 + 1) * MapGrid.Cell - 0.5f;
            b.center = (MapGrid.Center(x0, y0) + MapGrid.Center(x1, y1)) * 0.5f;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                grid.solid[y * N + x] = MapGrid.Wall;
                grid.buildingAt[y * N + x] = b.id;
            }
            int ci = rnd.Next(Palette.Facade.Length);
            bool office = rnd.NextDouble() < 0.5;
            var facade = Mats.Emissive(Palette.Facade[ci], Palette.WindowLit, 0.9f, office ? facA : facB, office ? glowA : glowB);

            b.go = new GameObject("Building " + b.id);
            b.go.transform.SetParent(root, false);
            b.go.transform.position = b.center;
            b.go.isStatic = true;
            var mf = b.go.AddComponent<MeshFilter>();
            mf.sharedMesh = MeshGen.Building(b.width, h, b.depth, (float)rnd.NextDouble());
            var mr = b.go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { facade, roofMat };

            // Parapet and rooftop clutter.
            var mb = new MeshBuilder();
            float hw = b.width * 0.5f, hd = b.depth * 0.5f;
            mb.Box(new Vector3(0, h + 0.3f, -hd + 0.15f), new Vector3(b.width, 0.6f, 0.3f));
            mb.Box(new Vector3(0, h + 0.3f, hd - 0.15f), new Vector3(b.width, 0.6f, 0.3f));
            mb.Box(new Vector3(-hw + 0.15f, h + 0.3f, 0), new Vector3(0.3f, 0.6f, b.depth));
            mb.Box(new Vector3(hw - 0.15f, h + 0.3f, 0), new Vector3(0.3f, 0.6f, b.depth));
            int props = 1 + rnd.Next(4);
            for (int i = 0; i < props; i++)
            {
                float pw = 1.2f + (float)rnd.NextDouble() * 3f, pd = 1.2f + (float)rnd.NextDouble() * 3f, ph = 0.8f + (float)rnd.NextDouble() * 2.2f;
                float px = ((float)rnd.NextDouble() - 0.5f) * (b.width - pw - 1.5f), pz = ((float)rnd.NextDouble() - 0.5f) * (b.depth - pd - 1.5f);
                mb.Box(new Vector3(px, h + ph * 0.5f, pz), new Vector3(pw, ph, pd));
            }
            var pgo = new GameObject("Roof");
            pgo.transform.SetParent(b.go.transform, false);
            pgo.AddComponent<MeshFilter>().sharedMesh = mb.Build("RoofProps");
            pgo.AddComponent<MeshRenderer>().sharedMaterial = propMat;
            info.buildings.Add(b);
        }

        public static GameObject BuildRubble(Building b, Transform root, System.Random rnd)
        {
            var mb = new MeshBuilder();
            int count = Mathf.Clamp((int)(b.width * b.depth / 3.5f), 30, 160);
            for (int i = 0; i < count; i++)
            {
                float s = 0.7f + (float)rnd.NextDouble() * 2.1f;
                float px = ((float)rnd.NextDouble() - 0.5f) * (b.width + 3f), pz = ((float)rnd.NextDouble() - 0.5f) * (b.depth + 3f);
                float edge = Mathf.Max(Mathf.Abs(px) / (b.width * 0.5f + 1.5f), Mathf.Abs(pz) / (b.depth * 0.5f + 1.5f));
                float y = (1f - edge) * 2.4f * (float)rnd.NextDouble();
                mb.Box(new Vector3(px, y, pz), new Vector3(s, s * (0.3f + (float)rnd.NextDouble() * 0.5f), s * (0.5f + (float)rnd.NextDouble() * 0.7f)),
                    Quaternion.Euler((float)rnd.NextDouble() * 40 - 20, (float)rnd.NextDouble() * 360, (float)rnd.NextDouble() * 40 - 20));
            }
            var go = new GameObject("Rubble " + b.id);
            go.transform.SetParent(root, false);
            go.transform.position = b.center;
            go.AddComponent<MeshFilter>().sharedMesh = mb.Build("Rubble");
            go.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(Palette.Rubble, 0.05f);
            return go;
        }

        static void PlaceCars(MapGrid grid, Transform root, System.Random rnd)
        {
            const int N = MapGrid.N;
            var carMesh = MeshGen.Vehicle(1.8f, 4.3f, 1.45f, false);
            var dark = Mats.Lit(Palette.CarDark, 0.5f);
            var paints = new[] { Mats.Lit(Palette.CarDark, 0.55f), Mats.Lit(Palette.CarPale, 0.5f), Mats.Lit(Palette.Metal, 0.5f), Mats.Lit(Palette.Facade[3], 0.5f) };
            for (int i = 0; i < 70; i++)
            {
                bool vertical = rnd.NextDouble() < 0.5;
                int lane = 12 + rnd.Next(5) * 30 + (rnd.NextDouble() < 0.5 ? 0 : 5);
                int along = 2 + rnd.Next(N - 5);
                int x = vertical ? lane : along, y = vertical ? along : lane;
                int x2 = vertical ? x : x + 1, y2 = vertical ? y + 1 : y;
                if (IsRoad(vertical ? y : x) || IsRoad(vertical ? y2 : x2)) continue;
                if (IsRoad(vertical ? y - 2 : x - 2) || IsRoad(vertical ? y2 + 2 : x2 + 2)) continue;
                if (grid.solid[y * N + x] != 0 || grid.solid[y2 * N + x2] != 0) continue;
                // Keep the approaches to the cordon clear.
                if (y < 46 && x > 44 && x < 106) continue;
                grid.solid[y * N + x] = MapGrid.Wall;
                grid.solid[y2 * N + x2] = MapGrid.Wall;
                var go = new GameObject("Car");
                go.transform.SetParent(root, false);
                go.transform.position = (MapGrid.Center(x, y) + MapGrid.Center(x2, y2)) * 0.5f;
                go.transform.rotation = Quaternion.Euler(0, (vertical ? 0 : 90) + (float)rnd.NextDouble() * 10 - 5 + (rnd.NextDouble() < 0.5 ? 180 : 0), 0);
                go.AddComponent<MeshFilter>().sharedMesh = carMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { paints[rnd.Next(paints.Length)], dark };
            }
        }

        static void PlaceLamps(MapGrid grid, CityInfo info, Transform root, System.Random rnd)
        {
            var mb = new MeshBuilder();
            mb.Box(new Vector3(0, 3.2f, 0), new Vector3(0.16f, 6.4f, 0.16f));
            mb.Box(new Vector3(0.7f, 6.35f, 0), new Vector3(1.5f, 0.1f, 0.1f));
            var pole = mb.Build("Lamp");
            var head = MeshGen.Cube();
            var poleMat = Mats.Lit(Palette.Metal, 0.3f);
            var on = Mats.Emissive(Palette.WindowLit, Palette.WindowLit, 5f);
            var off = Mats.Lit(Palette.WindowDark, 0.4f);
            // One lamp on each corner of every block, facing its intersection.
            for (int by = 1; by < Blocks.Length - 1; by++)
            for (int bx = 1; bx < Blocks.Length - 1; bx++)
            {
                for (int corner = 0; corner < 4; corner++)
                {
                    if (rnd.NextDouble() < 0.35) continue;
                    int cx = corner % 2 == 0 ? Blocks[bx][0] : Blocks[bx][1];
                    int cy = corner < 2 ? Blocks[by][0] : Blocks[by][1];
                    Vector3 p = MapGrid.Center(cx, cy);
                    bool lit = false; // daylight: lamps are off
                    var go = new GameObject("Lamp");
                    go.transform.SetParent(root, false);
                    go.transform.position = p;
                    float yaw = corner == 0 ? 225 : corner == 1 ? 315 : corner == 2 ? 135 : 45;
                    go.transform.rotation = Quaternion.Euler(0, -yaw, 0);
                    go.AddComponent<MeshFilter>().sharedMesh = pole;
                    go.AddComponent<MeshRenderer>().sharedMaterial = poleMat;
                    var h = new GameObject("Head");
                    h.transform.SetParent(go.transform, false);
                    h.transform.localPosition = new Vector3(1.35f, 6.25f, 0);
                    h.transform.localScale = new Vector3(0.55f, 0.14f, 0.3f);
                    h.AddComponent<MeshFilter>().sharedMesh = head;
                    var hr = h.AddComponent<MeshRenderer>();
                    hr.sharedMaterial = lit ? on : off;
                    hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (lit) info.lamps.Add(h.transform.position);
                }
            }
        }

        static void PlaceTrees(MapGrid grid, CityInfo info, Transform root, System.Random rnd)
        {
            var mb = new MeshBuilder();
            mb.Box(new Vector3(0, 1.2f, 0), new Vector3(0.35f, 2.4f, 0.35f), 0);
            mb.Box(new Vector3(0, 3.6f, 0), new Vector3(3.0f, 2.6f, 3.0f), Quaternion.Euler(0, 20, 0), 1);
            mb.Box(new Vector3(0.3f, 4.9f, -0.2f), new Vector3(2.0f, 1.8f, 2.0f), Quaternion.Euler(8, 50, 6), 1);
            mb.Box(new Vector3(-0.5f, 3.0f, 0.6f), new Vector3(1.8f, 1.6f, 1.8f), Quaternion.Euler(-6, 70, 10), 1);
            var tree = mb.Build("Tree");
            var mats = new[] { Mats.Lit(Palette.Trunk, 0.05f), Mats.Lit(Palette.Tree, 0.05f) };
            Vector3 hq = MapGrid.Center(info.hqX, info.hqY);
            for (int i = 0; i < 46; i++)
            {
                int x = 48 + rnd.Next(54), y = 18 + rnd.Next(24);
                if (grid.ground[y * MapGrid.N + x] != MapGrid.Park) continue;
                Vector3 p = MapGrid.Center(x, y) + new Vector3((float)rnd.NextDouble() - 0.5f, 0, (float)rnd.NextDouble() - 0.5f);
                if ((p - hq).magnitude < 16f) continue;
                bool edge = x < 51 || x > 98 || y < 21 || y > 38 || (x > 68 && x < 81);
                if (!edge && rnd.NextDouble() < 0.7) continue;
                var go = new GameObject("Tree");
                go.transform.SetParent(root, false);
                go.transform.position = p;
                float s = 0.8f + (float)rnd.NextDouble() * 0.7f;
                go.transform.localScale = new Vector3(s, s * (0.9f + (float)rnd.NextDouble() * 0.4f), s);
                go.transform.rotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360, 0);
                go.AddComponent<MeshFilter>().sharedMesh = tree;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            }
        }

        static void BuildGround(MapGrid grid, CityInfo info, Transform root)
        {
            const int S = 2048, N = MapGrid.N;
            const int T = 256;
            var tile = new float[T * T];
            for (int y = 0; y < T; y++)
            for (int x = 0; x < T; x++)
                tile[y * T + x] = TexGen.Fbm(x * 0.11f, y * 0.11f, 3) * 0.7f + TexGen.Hash(x, y, 8) * 0.3f;

            var px = new Color32[S * S];
            Color asphalt = Palette.Asphalt, line = Palette.RoadLine, walk = Palette.Sidewalk, grass = Palette.Grass, dirt = Palette.Dirt;
            Color lot = Color.Lerp(Palette.Asphalt, Palette.Sidewalk, 0.35f);
            float cellPx = S / (float)N;
            for (int y = 0; y < S; y++)
            {
                float cyf = y / cellPx;
                int cy = Mathf.Min(N - 1, (int)cyf);
                float ry = ((cyf - 12f) % 30f + 30f) % 30f;
                bool roadH = ry < 6f;
                for (int x = 0; x < S; x++)
                {
                    float cxf = x / cellPx;
                    int cx = Mathf.Min(N - 1, (int)cxf);
                    float rx = ((cxf - 12f) % 30f + 30f) % 30f;
                    bool roadV = rx < 6f;
                    float fine = tile[(y & 255) * T + (x & 255)];
                    float blot = tile[((y >> 3) & 255) * T + ((x >> 3) & 255)];
                    float big = tile[((y >> 5) & 255) * T + ((x >> 5) & 255)];
                    Color c;
                    if (roadV || roadH)
                    {
                        c = asphalt * (0.72f + fine * 0.35f + blot * 0.3f);
                        bool cross = roadV && roadH;
                        if (!cross)
                        {
                            float r = roadV ? rx : ry;       // across the road, 0..6 cells
                            float a = roadV ? cyf : cxf;     // along the road
                            float ar = roadV ? ry : rx;      // along, relative to the next crossing
                            float paint = 0f;
                            if (Mathf.Abs(r - 3f) < 0.05f && (a % 4f) < 2f) paint = 0.75f;
                            if (Mathf.Abs(r - 0.12f) < 0.04f || Mathf.Abs(r - 5.88f) < 0.04f) paint = 0.45f;
                            bool nearCross = (ar > 28.4f && ar < 29.5f) || (ar > 6.5f && ar < 7.6f);
                            if (nearCross && r > 0.4f && r < 5.6f && (r * 2f % 1f) < 0.5f) paint = 0.8f;
                            paint *= Mathf.Clamp01(0.25f + blot * 1.3f);
                            c = Color.Lerp(c, line, paint);
                        }
                    }
                    else
                    {
                        byte g = grid.ground[cy * N + cx];
                        float fx = cxf - cx, fy = cyf - cy;
                        if (g == MapGrid.Walk)
                        {
                            c = walk * (0.75f + fine * 0.3f + blot * 0.25f);
                            if (fx < 0.03f || fy < 0.03f || Mathf.Abs(fx - 0.5f) < 0.015f || Mathf.Abs(fy - 0.5f) < 0.015f) c *= 0.72f;
                            // Kerb: a dark edge wherever the pavement meets the road.
                            if ((IsRoad(cx - 1) && fx < 0.12f) || (IsRoad(cx + 1) && fx > 0.88f) || (IsRoad(cy - 1) && fy < 0.12f) || (IsRoad(cy + 1) && fy > 0.88f))
                                c *= 0.5f;
                        }
                        else if (g == MapGrid.Park)
                        {
                            c = Color.Lerp(grass, dirt, Mathf.Clamp01((big - 0.62f) * 4f)) * (0.6f + fine * 0.55f + blot * 0.35f);
                        }
                        else
                        {
                            c = lot * (0.7f + fine * 0.3f + blot * 0.3f);
                        }
                    }
                    px[y * S + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), 255);
                }
            }

            // Pools of sodium light under the lamps that still work.
            float mPx = S / (MapGrid.Half * 2f);
            Color pool = Palette.WindowLit;
            foreach (var lamp in info.lamps)
            {
                int lx = (int)((lamp.x + MapGrid.Half) * mPx), ly = (int)((lamp.z + MapGrid.Half) * mPx);
                int rad = (int)(10f * mPx);
                for (int y = Mathf.Max(0, ly - rad); y < Mathf.Min(S, ly + rad); y++)
                for (int x = Mathf.Max(0, lx - rad); x < Mathf.Min(S, lx + rad); x++)
                {
                    float d = Mathf.Sqrt((x - lx) * (x - lx) + (y - ly) * (y - ly)) / rad;
                    if (d >= 1f) continue;
                    float k = (1f - d) * (1f - d) * 0.85f;
                    Color32 p = px[y * S + x];
                    float lum = (p.r + p.g + p.b) / 765f;
                    px[y * S + x] = new Color32(
                        (byte)Mathf.Min(255, p.r + pool.r * k * (70 + lum * 420)),
                        (byte)Mathf.Min(255, p.g + pool.g * k * (70 + lum * 420)),
                        (byte)Mathf.Min(255, p.b + pool.b * k * (70 + lum * 420)), 255);
                }
            }

            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 8, filterMode = FilterMode.Trilinear };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            var go = new GameObject("Ground");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshGen.GroundQuad(MapGrid.Half * 2f);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Lit(Color.white, 0.08f, tex);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Dark apron so the map edge falls into fog instead of the void.
            var apron = new GameObject("Apron");
            apron.transform.SetParent(root, false);
            apron.transform.position = new Vector3(0, -0.05f, 0);
            apron.AddComponent<MeshFilter>().sharedMesh = MeshGen.GroundQuad(1400f);
            var apronR = apron.AddComponent<MeshRenderer>();
            apronR.sharedMaterial = Mats.Lit(Palette.Grass * 0.8f, 0f);
            apronR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
