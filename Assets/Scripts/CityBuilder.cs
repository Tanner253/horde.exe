using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    public class Building
    {
        public int id, x0, y0, x1, y1;
        public float height;
        public GameObject go;
        public bool destroyed, secured, snipers, rubble;
        public float sniperCooldown;
        public Structure fob;
        public Vector3 center;
        public float width, depth;
        public float Radius { get { return Mathf.Sqrt(width * width + depth * depth) * 0.5f; } }
    }

    public enum StructType { Sandbag, Wire, HQ, Nest, Fob }

    public class Structure
    {
        public StructType type;
        public float hp, maxHp, cooldown;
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
        public int hqX = 90, hqY = 30;
    }

    // Lays out the district: a road grid, blocks of buildings split by alleys, two open parks in
    // the south where the cordon is held, parked cars, street lamps, and one painted ground texture.
    public static class CityBuilder
    {
        static readonly int[][] Blocks = MakeBlocks();

        // Roads every 30 cells; full blocks between them and half-depth blocks along the map edge.
        static int[][] MakeBlocks()
        {
            var list = new List<int[]> { new[] { 0, 11 } };
            for (int s = 18; s + 23 < MapGrid.N - 12; s += 30) list.Add(new[] { s, s + 23 });
            list.Add(new[] { MapGrid.N - 12, MapGrid.N - 1 });
            return list.ToArray();
        }

        static Texture2D[] photoFacades;
        static readonly Color[] FacadeTints = { Color.white, new Color(0.84f, 0.84f, 0.86f), new Color(1f, 0.95f, 0.9f), new Color(0.9f, 0.93f, 0.97f) };

        public static int RoadLocal(int c) { return ((c - 12) % 30 + 30) % 30; }
        public static bool IsRoad(int c) { return RoadLocal(c) < 6; }

        static bool IsPark(int bx, int by) { return by == 1 && (bx == 3 || bx == 4); }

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
            Texture roofTex = Resources.Load<Texture2D>("Tex/roof");
            var roofMat = roofTex ? Mats.Lit(new Color(0.8f, 0.8f, 0.82f), 0.05f, roofTex) : Mats.Lit(Palette.Roof, 0.05f, TexGen.Roof(5));
            photoFacades = new[] { Resources.Load<Texture2D>("Tex/facade_brick"), Resources.Load<Texture2D>("Tex/facade_concrete"), Resources.Load<Texture2D>("Tex/facade_stone") };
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
                    if (by == 0 || (by == 1 && Mathf.Abs(bx - 3.5f) < 2)) h = Mathf.Min(h, 13f);
                    h = Mathf.Max(6.4f, Mathf.Round(h / 3.2f) * 3.2f);
                    AddBuilding(grid, info, root, a[0], b[0], a[1], b[1], h, rnd, facA, glowA, facB, glowB, roofMat, propMat);
                }
            }

            // Spawn gates: where roads meet the north, east and west edges.
            for (int c = 0; c < N; c++)
            {
                if (!IsRoad(c)) continue;
                info.spawnNorth.Add((N - 2) * N + c);
                if (c >= N / 3)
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
            Material facade;
            var photo = photoFacades != null ? photoFacades[rnd.Next(photoFacades.Length)] : null;
            if (photo != null) facade = Mats.Lit(FacadeTints[rnd.Next(FacadeTints.Length)], 0.06f, photo);
            else facade = Mats.Emissive(Palette.Facade[ci], Palette.WindowLit, 0.9f, office ? facA : facB, office ? glowA : glowB);

            b.go = new GameObject("Building " + b.id);
            b.go.transform.SetParent(root, false);
            b.go.transform.position = b.center;
            b.go.isStatic = true;
            var mf = b.go.AddComponent<MeshFilter>();
            mf.sharedMesh = MeshGen.Building(b.width, h, b.depth, 0f);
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
            // Depth on the shell: cornice, a band over the ground floor, a plinth, fire escapes,
            // window units, awnings and a roof tank. Submesh 0 masonry, 1 dark metal, 2 awning cloth.
            mb.Box(new Vector3(0, 1f, 0), new Vector3(0.1f, 0.1f, 0.1f), 1);
            mb.Box(new Vector3(0, 1f, 0), new Vector3(0.1f, 0.1f, 0.1f), 2);
            foreach (float by in new[] { h - 0.25f, 3.45f, 0.3f })
            {
                float o = by < 1f ? 0.14f : 0.3f, th = by < 1f ? 0.6f : 0.35f;
                mb.Box(new Vector3(0, by, -hd - o * 0.5f), new Vector3(b.width + o * 2, th, o));
                mb.Box(new Vector3(0, by, hd + o * 0.5f), new Vector3(b.width + o * 2, th, o));
                mb.Box(new Vector3(-hw - o * 0.5f, by, 0), new Vector3(o, th, b.depth));
                mb.Box(new Vector3(hw + o * 0.5f, by, 0), new Vector3(o, th, b.depth));
            }
            int floors = Mathf.RoundToInt(h / 3.2f);
            if (rnd.NextDouble() < 0.6 && floors >= 3)
            {
                // Fire escape down one face: a landing per floor, rails and a zig-zag of stairs.
                bool onX = rnd.NextDouble() < 0.5;
                float side = rnd.NextDouble() < 0.5 ? -1f : 1f;
                float along = ((float)rnd.NextDouble() - 0.5f) * ((onX ? b.depth : b.width) - 6f);
                for (int f = 1; f < floors; f++)
                {
                    float y = f * 3.2f + 0.1f;
                    Vector3 c = onX ? new Vector3(side * (hw + 0.6f), y, along) : new Vector3(along, y, side * (hd + 0.6f));
                    Vector3 plat = onX ? new Vector3(1.1f, 0.08f, 3.2f) : new Vector3(3.2f, 0.08f, 1.1f);
                    mb.Box(c, plat, 1);
                    Vector3 rail = onX ? new Vector3(0.05f, 0.9f, 3.2f) : new Vector3(3.2f, 0.9f, 0.05f);
                    Vector3 railOff = onX ? new Vector3(side * 0.55f, 0.5f, 0) : new Vector3(0, 0.5f, side * 0.55f);
                    mb.Box(c + railOff, rail, 1);
                    Vector3 stair = onX ? new Vector3(0.7f, 0.08f, 3.6f) : new Vector3(3.6f, 0.08f, 0.7f);
                    Quaternion tilt = onX ? Quaternion.Euler((f % 2 == 0 ? 1 : -1) * 52f, 0, 0) : Quaternion.Euler(0, 0, (f % 2 == 0 ? 1 : -1) * 52f);
                    if (f > 1) mb.Box(c + new Vector3(0, -1.6f, 0) + (onX ? new Vector3(side * 0.1f, 0, 0) : new Vector3(0, 0, side * 0.1f)), stair, tilt, 1);
                }
            }
            int units = rnd.Next(2, 9);
            for (int i = 0; i < units; i++)
            {
                // Window air-conditioners stuck on the facade grid.
                bool onX = rnd.NextDouble() < 0.5;
                float side = rnd.NextDouble() < 0.5 ? -1f : 1f;
                float span = onX ? b.depth : b.width;
                float along = (Mathf.Floor((float)rnd.NextDouble() * (span / 3.2f)) + 0.5f) * 3.2f - span * 0.5f;
                float y = (rnd.Next(1, Mathf.Max(2, floors)) + 0.32f) * 3.2f;
                if (Mathf.Abs(along) > span * 0.5f - 1f || y > h - 1f) continue;
                Vector3 c = onX ? new Vector3(side * (hw + 0.22f), y, along) : new Vector3(along, y, side * (hd + 0.22f));
                mb.Box(c, onX ? new Vector3(0.45f, 0.42f, 0.7f) : new Vector3(0.7f, 0.42f, 0.45f), 1);
            }
            if (rnd.NextDouble() < 0.45)
            {
                // Shop awning over the ground floor.
                bool onX = rnd.NextDouble() < 0.5;
                float side = rnd.NextDouble() < 0.5 ? -1f : 1f;
                float span = (onX ? b.depth : b.width) * (0.35f + (float)rnd.NextDouble() * 0.4f);
                Vector3 c = onX ? new Vector3(side * (hw + 0.75f), 2.85f, 0) : new Vector3(0, 2.85f, side * (hd + 0.75f));
                Quaternion tilt = onX ? Quaternion.Euler(0, 0, -side * 18f) : Quaternion.Euler(side * 18f, 0, 0);
                mb.Box(c, onX ? new Vector3(1.6f, 0.08f, span) : new Vector3(span, 0.08f, 1.6f), tilt, 2);
            }
            if (rnd.NextDouble() < 0.4 && b.width > 12 && b.depth > 12)
            {
                // Roof water tank on legs.
                float tx = ((float)rnd.NextDouble() - 0.5f) * (b.width - 7f), tz = ((float)rnd.NextDouble() - 0.5f) * (b.depth - 7f);
                mb.Box(new Vector3(tx, h + 3.1f, tz), new Vector3(2.6f, 2.6f, 2.6f), Quaternion.Euler(0, 45, 0), 1);
                mb.Box(new Vector3(tx, h + 3.1f, tz), new Vector3(2.6f, 2.6f, 2.6f), 1);
                foreach (float lx in new[] { -1f, 1f })
                foreach (float lz in new[] { -1f, 1f })
                    mb.Box(new Vector3(tx + lx, h + 0.9f, tz + lz), new Vector3(0.14f, 1.8f, 0.14f), 1);
            }
            var pgo = new GameObject("Roof");
            pgo.transform.SetParent(b.go.transform, false);
            pgo.AddComponent<MeshFilter>().sharedMesh = mb.Build("RoofProps");
            Color[] cloth = { new Color(0.42f, 0.16f, 0.14f), new Color(0.16f, 0.27f, 0.2f), new Color(0.2f, 0.24f, 0.34f), new Color(0.5f, 0.45f, 0.32f) };
            pgo.AddComponent<MeshRenderer>().sharedMaterials = new[] { propMat, Mats.Lit(Palette.Gear, 0.35f), Mats.Lit(cloth[rnd.Next(cloth.Length)], 0.05f) };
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
            var carPrefabs = new List<GameObject>();
            foreach (string n in new[] { "Prefabs/Sedan", "Prefabs/Van" })
            {
                var pf = Resources.Load<GameObject>(n);
                if (pf != null) carPrefabs.Add(pf);
            }
            for (int i = 0; i < 120; i++)
            {
                bool vertical = rnd.NextDouble() < 0.5;
                int lane = 12 + rnd.Next(7) * 30 + (rnd.NextDouble() < 0.5 ? 0 : 5);
                int along = 2 + rnd.Next(N - 5);
                int x = vertical ? lane : along, y = vertical ? along : lane;
                int x2 = vertical ? x : x + 1, y2 = vertical ? y + 1 : y;
                if (IsRoad(vertical ? y : x) || IsRoad(vertical ? y2 : x2)) continue;
                if (IsRoad(vertical ? y - 2 : x - 2) || IsRoad(vertical ? y2 + 2 : x2 + 2)) continue;
                if (grid.solid[y * N + x] != 0 || grid.solid[y2 * N + x2] != 0) continue;
                // Keep the approaches to the cordon clear.
                if (y < 46 && x > 74 && x < 136) continue;
                grid.solid[y * N + x] = MapGrid.Wall;
                grid.solid[y2 * N + x2] = MapGrid.Wall;
                var carPrefab = carPrefabs.Count > 0 ? carPrefabs[rnd.Next(carPrefabs.Count)] : null;
                var go = carPrefab != null ? Object.Instantiate(carPrefab, root) : new GameObject("Car");
                go.transform.SetParent(root, false);
                go.transform.position = (MapGrid.Center(x, y) + MapGrid.Center(x2, y2)) * 0.5f;
                go.transform.rotation = Quaternion.Euler(0, (vertical ? 0 : 90) + (float)rnd.NextDouble() * 10 - 5 + (rnd.NextDouble() < 0.5 ? 180 : 0), 0);
                if (carPrefab == null)
                {
                    go.AddComponent<MeshFilter>().sharedMesh = carMesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = new[] { paints[rnd.Next(paints.Length)], dark };
                }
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
            var treePrefab = Resources.Load<GameObject>("Prefabs/Tree");
            for (int i = 0; i < 70; i++)
            {
                int x = 78 + rnd.Next(54), y = 18 + rnd.Next(24);
                if (grid.ground[y * MapGrid.N + x] != MapGrid.Park) continue;
                Vector3 p = MapGrid.Center(x, y) + new Vector3((float)rnd.NextDouble() - 0.5f, 0, (float)rnd.NextDouble() - 0.5f);
                if ((p - hq).magnitude < 16f) continue;
                bool edge = x < 81 || x > 128 || y < 21 || y > 38 || (x > 98 && x < 111);
                if (!edge && rnd.NextDouble() < 0.7) continue;
                var go = treePrefab != null ? Object.Instantiate(treePrefab, root) : new GameObject("Tree");
                go.transform.SetParent(root, false);
                go.transform.position = p;
                float s = 0.8f + (float)rnd.NextDouble() * 0.7f;
                go.transform.localScale = new Vector3(s, s * (0.9f + (float)rnd.NextDouble() * 0.4f), s);
                go.transform.rotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360, 0);
                if (treePrefab == null)
                {
                    go.AddComponent<MeshFilter>().sharedMesh = tree;
                    go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                }
            }
        }

        // The ground is four flat meshes (road, pavement, grass, back lots), each with a tiled photo
        // texture in world-space UVs so it stays sharp at any zoom, plus painted road markings.
        static void BuildGround(MapGrid grid, CityInfo info, Transform root)
        {
            const int N = MapGrid.N;
            var builders = new GroundMesh[4];
            float[] tile = { 7f, 4f, 9f, 5f };
            for (int i = 0; i < 4; i++) builders[i] = new GroundMesh(tile[i]);
            for (int y = 0; y < N; y++)
            {
                int start = 0;
                for (int x = 1; x <= N; x++)
                {
                    if (x < N && grid.ground[y * N + x] == grid.ground[y * N + start]) continue;
                    byte g = grid.ground[y * N + start];
                    float x0 = -MapGrid.Half + start * MapGrid.Cell, x1 = -MapGrid.Half + x * MapGrid.Cell;
                    float z0 = -MapGrid.Half + y * MapGrid.Cell, z1 = z0 + MapGrid.Cell;
                    builders[g].Quad(x0, z0, x1, z1, 0f);
                    start = x;
                }
            }
            var asphalt = Resources.Load<Texture2D>("Tex/asphalt");
            var pavement = Resources.Load<Texture2D>("Tex/pavement");
            var grass = Resources.Load<Texture2D>("Tex/grass");
            Material[] mats =
            {
                asphalt ? Mats.Lit(new Color(0.72f, 0.72f, 0.74f), 0.1f, asphalt) : Mats.Lit(Palette.Asphalt, 0.1f),
                pavement ? Mats.Lit(new Color(0.9f, 0.9f, 0.88f), 0.08f, pavement) : Mats.Lit(Palette.Sidewalk, 0.08f),
                grass ? Mats.Lit(new Color(0.85f, 0.9f, 0.8f), 0.02f, grass) : Mats.Lit(Palette.Grass, 0.02f),
                asphalt ? Mats.Lit(new Color(0.95f, 0.93f, 0.9f), 0.06f, asphalt) : Mats.Lit(Color.Lerp(Palette.Asphalt, Palette.Sidewalk, 0.35f), 0.06f)
            };
            string[] names = { "Roads", "Pavement", "Grass", "Lots" };
            for (int i = 0; i < 4; i++) builders[i].Create(names[i], root, mats[i]);

            // Road markings: dashed centre lines and zebra crossings, skipped inside intersections.
            var marks = new GroundMesh(1f);
            for (int r = 0; r < 7; r++)
            {
                float centre = -MapGrid.Half + (12 + r * 30 + 3) * MapGrid.Cell;
                for (int c = 0; c < N; c++)
                {
                    if (IsRoad(c)) continue;
                    float a0 = -MapGrid.Half + c * MapGrid.Cell;
                    if (c % 4 < 2)
                    {
                        marks.Quad(centre - 0.08f, a0, centre + 0.08f, a0 + MapGrid.Cell, 0.012f);
                        marks.Quad(a0, centre - 0.08f, a0 + MapGrid.Cell, centre + 0.08f, 0.012f);
                    }
                    bool nearCrossing = IsRoad(c + 1) || IsRoad(c - 1);
                    if (!nearCrossing) continue;
                    for (int k = 0; k < 10; k++)
                    {
                        float o = centre - 5.4f + k * 1.2f;
                        marks.Quad(o, a0 + 0.3f, o + 0.55f, a0 + 1.7f, 0.012f);
                        marks.Quad(a0 + 0.3f, o, a0 + 1.7f, o + 0.55f, 0.012f);
                    }
                }
            }
            marks.Create("Markings", root, Mats.Lit(Palette.RoadLine, 0.15f));

            // Scattered paper and rubbish on the roads.
            var litter = new GroundMesh(1f);
            var lr = new System.Random(99);
            for (int i = 0; i < 5200; i++)
            {
                int lx = lr.Next(N), ly = lr.Next(N);
                if (grid.ground[ly * N + lx] == MapGrid.Park || grid.solid[ly * N + lx] == MapGrid.Wall) continue;
                Vector3 c = MapGrid.Center(lx, ly) + new Vector3((float)lr.NextDouble() * 2f - 1f, 0, (float)lr.NextDouble() * 2f - 1f);
                float w = 0.12f + (float)lr.NextDouble() * 0.22f, h = 0.1f + (float)lr.NextDouble() * 0.2f;
                litter.Quad(c.x - w, c.z - h, c.x + w, c.z + h, 0.014f);
            }
            litter.Create("Litter", root, Mats.Lit(Palette.Tent, 0.05f));

            // Apron so the map edge falls into haze instead of the void.
            var apron = new GameObject("Apron");
            apron.transform.SetParent(root, false);
            apron.transform.position = new Vector3(0, -0.05f, 0);
            apron.AddComponent<MeshFilter>().sharedMesh = MeshGen.GroundQuad(1400f);
            var apronR = apron.AddComponent<MeshRenderer>();
            apronR.sharedMaterial = Mats.Lit(Palette.Grass * 0.8f, 0f);
            apronR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        class GroundMesh
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();
            readonly float tile;

            public GroundMesh(float tileMetres) { tile = tileMetres; }

            public void Quad(float x0, float z0, float x1, float z1, float y)
            {
                int b = v.Count;
                v.Add(new Vector3(x0, y, z0)); v.Add(new Vector3(x0, y, z1)); v.Add(new Vector3(x1, y, z1)); v.Add(new Vector3(x1, y, z0));
                for (int i = 0; i < 4; i++) n.Add(Vector3.up);
                uv.Add(new Vector2(x0 / tile, z0 / tile)); uv.Add(new Vector2(x0 / tile, z1 / tile));
                uv.Add(new Vector2(x1 / tile, z1 / tile)); uv.Add(new Vector2(x1 / tile, z0 / tile));
                t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
            }

            public void Create(string name, Transform root, Material mat)
            {
                if (v.Count == 0) return;
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
