using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // What each building that trains or holds your force is. Footprints are in 2 m cells, front (the door) at local +z,
    // and include the strip beside the body where an add-on will stand.
    public class SiteSpec
    {
        public StructType type;
        public string name, role, line;
        public int w, d, body, cost, force;
        public float hp, time, height;
        public bool door;
        public UnitType[] trains = new UnitType[0];

        public static readonly SiteSpec[] All =
        {
            new SiteSpec { type = StructType.HQ, name = "Command Post", w = 5, d = 3, body = 5, force = 20, hp = 4000, height = 5f, door = true,
                trains = new[] { UnitType.Rifle }, line = "Trains Riflemen. Force +20." },
            new SiteSpec { type = StructType.Depot, name = "Depot", role = "Force +8", w = 4, d = 4, body = 4, cost = 100, time = 20, force = 8, hp = 1200, height = 5.4f,
                line = "Force +8: room for eight more men. Low and solid, a good piece of wall." },
            new SiteSpec { type = StructType.Barracks, name = "Barracks", role = "Trains troops", w = 10, d = 6, body = 7, cost = 150, time = 35, hp = 2000, height = 4.8f, door = true,
                trains = new[] { UnitType.Rifle, UnitType.Assault, UnitType.Medic }, line = "Trains Riflemen, Assault troopers and Medics. The strip beside it is kept for an add-on." },
        };

        public static SiteSpec Of(StructType t)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].type == t) return All[i];
            return null;
        }

        // The ones the player can put down.
        public static bool Placeable(StructType t) { return t == StructType.Depot || t == StructType.Barracks; }

        public bool Trains(UnitType t) { for (int i = 0; i < trains.Length; i++) if (trains[i] == t) return true; return false; }
    }

    // A building of yours: where it stands, how far its building has got, what it is training and where they go.
    public class Works
    {
        public SiteSpec spec;
        public int x0, y0, w, h, rot, door = -1;
        public float built = 1f, placed, train, hitT;
        // The open strip kept for the add-on: walkable, but nothing else may be put there.
        public readonly List<int> pad = new List<int>();
        public readonly List<UnitType> queue = new List<UnitType>();
        public readonly List<int> queuePaid = new List<int>();
        public bool rallied;
        public Vector3 rally;
        public Building rallyHouse;
        public Unit rallyUnit;
        public readonly int[] squadOf = new int[UnitSpec.Count];
        public Transform body, scaffold;
        public bool Done { get { return built >= 1f; } }
        public Vector3 Front { get { return Quaternion.Euler(0, rot * 90f, 0) * Vector3.forward; } }

        // Seconds until the queue is empty.
        public float Busy
        {
            get
            {
                float n = -train;
                for (int i = 0; i < queue.Count; i++) n += UnitSpec.Of(queue[i]).train;
                return Mathf.Max(0, n);
            }
        }
    }

    // Placing, raising and running the buildings that make your force, the way an RTS does it.
    public partial class Game
    {
        public const int MaxSites = 30, QueueMax = 5;
        public const float ReachPost = 40f, ReachMen = 25f, ReachFar = 110f, FreeCancel = 5f;

        // The headless bench and the autopilot still buy whole squads at once and use the old force limit, until they learn to build.
        public bool Classic { get { return Bench.Running || autopilot; } }

        public int didTrain, didSite;

        public int ForceUsed
        {
            get
            {
                int n = 0;
                for (int i = 0; i < units.Count; i++) if (!units[i].dead) n += units[i].spec.force;
                foreach (var s in structures)
                    if (s.works != null) foreach (var t in s.works.queue) n += UnitSpec.Of(t).force;
                return n;
            }
        }

        public int DepotsDone
        {
            get
            {
                int n = 0;
                foreach (var s in structures) if (s.type == StructType.Depot && !s.dead && s.works.Done) n++;
                return n;
            }
        }

        public int SiteCount
        {
            get
            {
                int n = 0;
                foreach (var s in structures) if (s.works != null && s != hq) n++;
                return n;
            }
        }

        // Force: 20 from the post, 8 a depot, at most 120 from buildings, plus the cards.
        public int ForceCap { get { return Mathf.Min(120, 20 + 8 * DepotsDone) + up.pop; } }

        public int ManPrice(UnitType t) { return Mathf.RoundToInt(UnitSpec.Of(t).price * up.cost); }

        // ---- the footprint ----------------------------------------------------------------------

        // The world rectangle a footprint covers when turned rot quarter-turns and centred on a cell.
        public static void SiteRect(SiteSpec s, int cx, int cy, int rot, out int x0, out int y0, out int w, out int h)
        {
            w = (rot & 1) == 0 ? s.w : s.d;
            h = (rot & 1) == 0 ? s.d : s.w;
            x0 = cx - w / 2;
            y0 = cy - h / 2;
        }

        // A local cell (i across, j from back to front) in the world.
        public static Vector2Int SiteCell(SiteSpec s, int x0, int y0, int rot, int i, int j)
        {
            switch (rot & 3)
            {
                case 0: return new Vector2Int(x0 + i, y0 + j);
                case 1: return new Vector2Int(x0 + j, y0 + s.w - 1 - i);
                case 2: return new Vector2Int(x0 + s.w - 1 - i, y0 + s.d - 1 - j);
                default: return new Vector2Int(x0 + s.d - 1 - j, y0 + i);
            }
        }

        // The box of cells the body itself stands on (the add-on strip left out).
        public static RectInt SiteBody(SiteSpec s, int x0, int y0, int rot)
        {
            var a = SiteCell(s, x0, y0, rot, 0, 0);
            var b = SiteCell(s, x0, y0, rot, s.body - 1, s.d - 1);
            return new RectInt(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Abs(a.x - b.x) + 1, Mathf.Abs(a.y - b.y) + 1);
        }

        public static int SiteDoor(SiteSpec s, int x0, int y0, int rot)
        {
            if (!s.door) return -1;
            var c = SiteCell(s, x0, y0, rot, s.body / 2, s.d);
            return MapGrid.In(c.x, c.y) ? c.y * MapGrid.N + c.x : -1;
        }

        public static Vector3 SiteCentre(int x0, int y0, int w, int h)
        {
            return (MapGrid.Center(x0, y0) + MapGrid.Center(x0 + w - 1, y0 + h - 1)) * 0.5f;
        }

        // ---- may it stand here ------------------------------------------------------------------

        string CellProblem(int x, int y, out int rank)
        {
            rank = 1;
            if (x < 3 || y < 3 || x > MapGrid.N - 4 || y > MapGrid.N - 9) return "Too close to the edge of the map";
            int c = y * MapGrid.N + x;
            var st = grid.structAt[c];
            if (st != null) { rank = 4; return st.works != null ? "Too close to your " + st.works.spec.name : "Your defences are in the way"; }
            if (grid.solid[c] != MapGrid.Open)
            {
                int id = grid.buildingAt[c];
                if (id >= 0)
                {
                    rank = 5;
                    var cb = city.buildings[id];
                    return cb.Charged ? "Charges set: open ground in " + Mathf.CeilToInt(cb.fuse + 3f) + " s" : cb.destroyed ? "Still coming down" : "Blocked by a building: demolish it to build here";
                }
                rank = 3;
                return "A wreck is in the way: try another spot";
            }
            if (grid.crowd[c] > 0) { rank = 2; return "Infected in the way"; }
            return null;
        }

        // Why a building cannot go here, or null. The cells that are fine and the ones that are not go into the lists.
        public string SiteProblem(SiteSpec s, int cx, int cy, int rot, List<int> good, List<int> bad, out bool poor)
        {
            poor = supply < s.cost;
            SiteRect(s, cx, cy, rot, out int x0, out int y0, out int w, out int h);
            string why = null;
            int worst = 0;
            for (int j = 0; j < s.d; j++)
            for (int i = 0; i < s.w; i++)
            {
                var p = SiteCell(s, x0, y0, rot, i, j);
                string r = CellProblem(p.x, p.y, out int rank);
                int c = MapGrid.In(p.x, p.y) ? p.y * MapGrid.N + p.x : -1;
                if (r == null) { if (good != null && c >= 0) good.Add(c); continue; }
                if (bad != null && c >= 0) bad.Add(c);
                if (rank > worst) { worst = rank; why = r; }
            }
            if (why != null) return why;
            if (SiteCount >= MaxSites) return "At most " + MaxSites + " buildings: demolish one first";
            if (!InReach(SiteCentre(x0, y0, w, h))) return "Too far from your base: build inside the outline";
            if (!Reachable(SiteBody(s, x0, y0, rot), SiteDoor(s, x0, y0, rot), s.door)) return "Would wall in your post or a door: leave a way through";
            return null;
        }

        // Within 40 m of the post or a finished building, or 25 m of your men on the ground, and never more than 110 m out.
        public bool InReach(Vector3 p)
        {
            p.y = 0;
            float far = (p - hq.pos).sqrMagnitude;
            if (far > ReachFar * ReachFar) return false;
            if (far <= ReachPost * ReachPost) return true;
            foreach (var s in structures)
                if (s.works != null && !s.dead && s.works.Done && (s.pos - p).sqrMagnitude <= ReachPost * ReachPost) return true;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.dead || u.Air) continue;
                Vector3 q = u.transform.position;
                if ((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z) <= ReachMen * ReachMen) return true;
            }
            return false;
        }

        // Where a building may go, cell by cell, for the outline drawn while one is being placed.
        public RectInt ReachCells(bool[] mask)
        {
            int r = Mathf.CeilToInt(ReachFar / MapGrid.Cell), hx = MapGrid.CX(hq.pos.x), hy = MapGrid.CY(hq.pos.z);
            var area = new RectInt(Mathf.Max(1, hx - r), Mathf.Max(1, hy - r), 0, 0);
            area.xMax = Mathf.Min(MapGrid.N - 2, hx + r);
            area.yMax = Mathf.Min(MapGrid.N - 2, hy + r);
            for (int y = area.yMin - 1; y <= area.yMax + 1; y++)
            for (int x = area.xMin - 1; x <= area.xMax + 1; x++)
                if (MapGrid.In(x, y)) mask[y * MapGrid.N + x] = false;
            Stamp(mask, area, hq.pos, ReachPost);
            foreach (var s in structures) if (s.works != null && !s.dead && s.works.Done) Stamp(mask, area, s.pos, ReachPost);
            for (int i = 0; i < units.Count; i++) if (!units[i].dead && !units[i].Air) Stamp(mask, area, units[i].transform.position, ReachMen);
            return area;
        }

        void Stamp(bool[] mask, RectInt area, Vector3 p, float radius)
        {
            int cx = MapGrid.CX(p.x), cy = MapGrid.CY(p.z), r = Mathf.CeilToInt(radius / MapGrid.Cell);
            float far = ReachFar * ReachFar, near = radius * radius;
            for (int y = Mathf.Max(area.yMin, cy - r); y <= Mathf.Min(area.yMax, cy + r); y++)
            for (int x = Mathf.Max(area.xMin, cx - r); x <= Mathf.Min(area.xMax, cx + r); x++)
            {
                Vector3 c = MapGrid.Center(x, y);
                float dx = c.x - p.x, dz = c.z - p.z, hx = c.x - hq.pos.x, hz = c.z - hq.pos.z;
                if (dx * dx + dz * dz <= near && hx * hx + hz * hz <= far) mask[y * MapGrid.N + x] = true;
            }
        }

        readonly List<int> doorGoals = new List<int>();

        // With this body standing, can a man still walk from the post out into the city, to the new door, and to the
        // door of every other building of yours? A Depot has no door, but it can still shut the post in or block a Barracks.
        bool Reachable(RectInt body, int door, bool hasDoor)
        {
            int from = OpenBeside(hq.works, body);
            if (from < 0) return false;
            doorGoals.Clear();
            if (hasDoor) doorGoals.Add(DoorGoal(body, door, body));
            foreach (var s in structures)
            {
                var w = s.works;
                if (w == null || s.dead || s == hq || w.door < 0) continue;
                doorGoals.Add(DoorGoal(new RectInt(w.x0, w.y0, w.w, w.h), w.door, body));
            }
            // Past the furthest any building can stand, nothing of yours can be closing it in.
            int far = Mathf.CeilToInt(ReachFar / MapGrid.Cell) + 8;
            if (grid.Reaches(from, doorGoals, body, far)) return true;
            // Shut in already, before this one (a closed ring of sandbags, say): then it is not this building's fault,
            // and all it needs is a way from the post to its own door.
            var none = new RectInt(0, 0, 0, 0);
            if (hasDoor) doorGoals.RemoveAt(0);
            if (grid.Reaches(OpenBeside(hq.works, none), doorGoals, none, far)) return false;
            if (!hasDoor) return true;
            doorGoals.Clear();
            doorGoals.Add(DoorGoal(body, door, body));
            return grid.Reaches(from, doorGoals, body, 0);
        }

        // The door cell if it is open, or the open cell beside the building nearest to it.
        int DoorGoal(RectInt box, int door, RectInt avoid)
        {
            if (door >= 0 && grid.solid[door] == MapGrid.Open && !avoid.Contains(new Vector2Int(door % MapGrid.N, door / MapGrid.N))) return door;
            return OpenBeside(box, door, avoid);
        }

        int OpenBeside(Works w, RectInt avoid)
        {
            if (w.door >= 0 && grid.solid[w.door] == MapGrid.Open && !avoid.Contains(new Vector2Int(w.door % MapGrid.N, w.door / MapGrid.N))) return w.door;
            return OpenBeside(new RectInt(w.x0, w.y0, w.w, w.h), w.door, avoid);
        }

        // The open cell on the ring round a box nearest to a cell, outside another box.
        int OpenBeside(RectInt box, int near, RectInt avoid)
        {
            int best = -1;
            float bd = float.MaxValue;
            Vector3 to = near >= 0 ? MapGrid.Center(near) : MapGrid.Center(box.x, box.y);
            for (int y = box.yMin - 1; y <= box.yMax; y++)
            for (int x = box.xMin - 1; x <= box.xMax; x++)
            {
                if (x >= box.xMin && x < box.xMax && y >= box.yMin && y < box.yMax) continue;
                if (!grid.Walkable(x, y) || avoid.Contains(new Vector2Int(x, y))) continue;
                float d = (MapGrid.Center(x, y) - to).sqrMagnitude;
                if (d < bd) { bd = d; best = y * MapGrid.N + x; }
            }
            return best;
        }

        // ---- putting one down -------------------------------------------------------------------

        public Structure PlaceSite(StructType t, int cx, int cy, int rot)
        {
            var s = SiteSpec.Of(t);
            if (state != GameState.Playing || s == null) return null;
            string why = SiteProblem(s, cx, cy, rot, null, null, out bool poor);
            if (why != null)
            {
                sfx.Ui(sfx.deny, 0.5f);
                hud.Toast(why);
                return null;
            }
            if (!Spend(s.cost, Sink.Buildings)) return null;
            SiteRect(s, cx, cy, rot, out int x0, out int y0, out int w, out int h);
            var st = new Structure { type = t, pos = SiteCentre(x0, y0, w, h), yaw = rot * 90f, x = cx, y = cy, maxHp = s.hp, hp = s.hp * 0.25f };
            var wk = new Works { spec = s, x0 = x0, y0 = y0, w = w, h = h, rot = rot, built = 0, placed = elapsed, door = SiteDoor(s, x0, y0, rot) };
            st.works = wk;
            for (int j = 0; j < s.d; j++)
            for (int i = 0; i < s.w; i++)
            {
                var p = SiteCell(s, x0, y0, rot, i, j);
                int c = p.y * MapGrid.N + p.x;
                grid.structAt[c] = st;
                if (i < s.body) { st.cells.Add(c); grid.solid[c] = MapGrid.Built; }
                else wk.pad.Add(c);
            }
            structures.Add(st);
            flowTimer = 0;
            ClearLoose(x0, y0, w, h);
            LotsUnder(st, true);
            StepAside(st);
            SiteModels.Dress(this, st, world);
            fx.Dust(st.pos + Vector3.up * 0.3f, Mathf.Max(w, h) * 0.6f, 10, 3f, 1.6f);
            sfx.Play(sfx.place, st.pos, 0.9f, 0.8f);
            didSite++;
            return st;
        }

        // Trees, bins and lamps under a new building are cleared away.
        void ClearLoose(int x0, int y0, int w, int h)
        {
            float ax = -MapGrid.Half + x0 * MapGrid.Cell - 0.4f, az = -MapGrid.Half + y0 * MapGrid.Cell - 0.4f;
            float bx = ax + w * MapGrid.Cell + 0.8f, bz = az + h * MapGrid.Cell + 0.8f;
            foreach (var go in city.loose)
            {
                if (go == null || !go.activeSelf) continue;
                Vector3 p = go.transform.position;
                if (p.x > ax && p.x < bx && p.z > az && p.z < bz) go.SetActive(false);
            }
        }

        // Your own men standing where the walls go up walk out of the way.
        void StepAside(Structure st)
        {
            foreach (var u in units)
            {
                if (u.dead || u.Air || u.Sheltered) continue;
                Vector3 p = u.transform.position;
                int c = MapGrid.CY(p.z) * MapGrid.N + MapGrid.CX(p.x);
                if (grid.structAt[c] != st || grid.solid[c] == MapGrid.Open) continue;
                int to = grid.NearestOpen(c % MapGrid.N, c / MapGrid.N, 12);
                if (to >= 0) u.MoveTo(MapGrid.Center(to));
            }
        }

        // ---- every step: building work and training ----------------------------------------------

        float siteDustT;

        void TickSites(float dt)
        {
            siteDustT -= dt;
            bool dust = siteDustT <= 0;
            if (dust) siteDustT = 0.45f;
            for (int i = structures.Count - 1; i >= 0; i--)
            {
                if (i >= structures.Count) continue;
                var s = structures[i];
                var w = s.works;
                if (w == null || s.dead) continue;
                if (w.hitT > 0) w.hitT -= dt;
                if (!w.Done)
                {
                    float step = dt / Mathf.Max(0.1f, w.spec.time);
                    w.built = Mathf.Min(1f, w.built + step);
                    s.hp = Mathf.Min(s.maxHp, s.hp + s.maxHp * 0.75f * step);
                    SiteModels.Rise(w);
                    if (dust)
                    {
                        Vector3 edge = s.pos + new Vector3(Random.Range(-0.5f, 0.5f) * w.w * MapGrid.Cell, 0.3f, Random.Range(-0.5f, 0.5f) * w.h * MapGrid.Cell);
                        fx.Dust(edge, 1.2f, 2, 2f, 1.2f);
                        if (Random.value < 0.35f) sfx.Play(sfx.place, s.pos, 0.35f, Random.Range(0.7f, 1.2f), 0.2f);
                    }
                    if (w.Done) SiteDone(s);
                    continue;
                }
                if (w.queue.Count == 0) { w.train = 0; continue; }
                w.train += dt;
                if (w.train < UnitSpec.Of(w.queue[0]).train) continue;
                var t = w.queue[0];
                w.queue.RemoveAt(0);
                w.queuePaid.RemoveAt(0);
                w.train = 0;
                TrainOut(s, t);
            }
        }

        void SiteDone(Structure s)
        {
            var w = s.works;
            SiteModels.Finish(w);
            fx.Dust(s.pos + Vector3.up * 0.4f, Mathf.Max(w.w, w.h) * 0.8f, 14, 3.5f, 2f);
            sfx.Play(sfx.place, s.pos, 1f, 0.75f);
            sfx.Ui(sfx.buy, 0.5f, 1.2f);
            sfx.Say("built", 4f, false);
            if (s.type == StructType.Depot) hud.Toast("Depot ready: force limit " + PopCap);
            else hud.Toast(w.spec.name + " ready: it can train now");
        }

        // A man out of the door, into his squad, and off to the rally point.
        void TrainOut(Structure s, UnitType t)
        {
            var w = s.works;
            var spec = UnitSpec.Of(t);
            int sq = w.squadOf[(int)t], n = 0;
            if (sq > 0) foreach (var o in units) if (!o.dead && o.squad == sq) n++;
            if (sq == 0 || n >= spec.squad) { sq = ++squads; n = 0; w.squadOf[(int)t] = sq; }
            Vector3 at = DoorPoint(w);
            var u = SpawnUnit(t, at + new Vector3(Random.Range(-0.4f, 0.4f), 0, Random.Range(-0.4f, 0.4f)), sq);
            u.transform.rotation = Quaternion.LookRotation(w.Front);
            sfx.Play(sfx.click, at, 0.4f, 0.8f, 0.1f);
            var house = RallyFrom(s).rallyHouse;
            if (house != null && !house.destroyed && u.Infantry && u.Garrison(house)) return;
            Vector3 dest = RallyPoint(s);
            Vector3 f = w.Front, r = new Vector3(f.z, 0, -f.x);
            u.MoveTo(dest + r * ((n % 2) * 1.8f - 0.9f) - f * ((n / 2) * 1.8f));
        }

        public Vector3 DoorPoint(Works w)
        {
            if (w.door >= 0 && grid.solid[w.door] == MapGrid.Open) return MapGrid.Center(w.door);
            int c = OpenBeside(new RectInt(w.x0, w.y0, w.w, w.h), w.door, new RectInt(0, 0, 0, 0));
            return c >= 0 ? MapGrid.Center(c) : MapGrid.Center(w.x0 + w.w / 2, w.y0 + w.h / 2);
        }

        // Whose rally a building follows: its own, or else the post's, which is the base rally for every building.
        Works RallyFrom(Structure s)
        {
            var w = s.works;
            return w.rallied || hq.works == null || !hq.works.rallied ? w : hq.works;
        }

        // Its own rally point, or the one set at the post, or the ground in front of its door.
        public Vector3 RallyPoint(Structure s)
        {
            var w = s.works;
            var r = RallyFrom(s);
            if (r.rallyUnit != null && !r.rallyUnit.dead) return r.rallyUnit.transform.position;
            if (r.rallied) return r.rally;
            if (hasRally) return rally;
            return DoorPoint(w) + w.Front * 6f;
        }

        public void SetRally(Structure s, Vector3 p, Building house, Unit unit)
        {
            var w = s.works;
            if (w == null) return;
            w.rallied = true;
            w.rally = house != null ? house.center : unit != null ? unit.transform.position : p;
            w.rallyHouse = house;
            w.rallyUnit = unit;
            if (s == hq) { rally = w.rally; hasRally = true; }
            hud.Toast(house != null ? "New men will go into that building" : unit != null ? "New men will join that soldier" : s == hq ? "Rally point set for every building without its own" : "Rally point set");
            sfx.Ui(sfx.click, 0.6f);
            fx.Ping(w.rally);
        }

        // ---- training ----------------------------------------------------------------------------

        const string NotYet = " (not in the game yet: coming in a later update)";

        // What is missing before this kind of soldier can be trained, or null.
        public string Needs(UnitType t, bool brief)
        {
            if (BestTrainer(t) != null) return null;
            foreach (var s in structures)
                if (s.works != null && !s.dead && !s.works.Done && s.works.spec.Trains(t))
                    return brief ? "BUILDING" : s.works.spec.name + " still being built: " + Mathf.CeilToInt((1f - s.works.built) * s.works.spec.time) + " s";
            switch (t)
            {
                case UnitType.Rifle: return brief ? "POST" : "Needs the Command Post";
                case UnitType.Assault: case UnitType.Medic: return brief ? "BARRACKS" : "Needs a Barracks";
                // These buildings come in later steps; until then the lock says so, so nobody hunts for them.
                case UnitType.Breacher: case UnitType.Gunner: case UnitType.Sniper: return brief ? "ANNEX" : "Needs a Barracks with a Tech Annex" + NotYet;
                case UnitType.Grenadier: case UnitType.Flamer: return brief ? "ARMORY" : "Needs a Barracks with a Tech Annex, and an Armory" + NotYet;
                case UnitType.Humvee: return brief ? "MOTOR POOL" : "Needs a Motor Pool" + NotYet;
                default: return brief ? "HELIPAD" : "Needs a Helipad" + NotYet;
            }
        }

        // The least busy finished building that trains this kind.
        public Structure BestTrainer(UnitType t)
        {
            Structure best = null;
            float bd = float.MaxValue;
            foreach (var s in structures)
            {
                var w = s.works;
                if (w == null || s.dead || !w.Done || !w.spec.Trains(t)) continue;
                float d = w.queue.Count >= QueueMax ? 1e6f + w.Busy : w.Busy;
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }

        public int Queued(UnitType t)
        {
            int n = 0;
            foreach (var s in structures) if (s.works != null) foreach (var q in s.works.queue) if (q == t) n++;
            return n;
        }

        void Refuse(string why)
        {
            sfx.Ui(sfx.deny, 0.5f);
            hud.Toast(why);
        }

        // From the troops deck: trains at whichever building that makes them is least busy.
        public bool Train(UnitType t)
        {
            if (state != GameState.Playing) return false;
            if (Classic) { Buy(t); return true; }
            var at = BestTrainer(t);
            if (at == null) { Refuse(Needs(t, false)); return false; }
            return TrainAt(at, t);
        }

        public bool TrainAt(Structure s, UnitType t)
        {
            var w = s.works;
            if (state != GameState.Playing || w == null || s.dead) return false;
            if (!w.Done) { Refuse(w.spec.name + " is still being built"); return false; }
            if (!w.spec.Trains(t)) { Refuse(Needs(t, false) ?? "Not trained here"); return false; }
            if (w.queue.Count >= QueueMax) { Refuse("Queue full: five at a time"); return false; }
            if (Population + UnitSpec.Of(t).force > PopCap)
            {
                Refuse("Force limit reached: build a Depot");
                sfx.Say("force", 6f);
                return false;
            }
            int price = ManPrice(t);
            if (!Spend(price, Sink.Units)) return false;
            w.queue.Add(t);
            w.queuePaid.Add(price);
            didTrain++;
            sfx.Ui(sfx.buy, 0.5f, 1.1f);
            return true;
        }

        // A man still in the queue, back out for everything paid.
        public void CancelQueue(Structure s, int i)
        {
            var w = s.works;
            if (w == null || i < 0 || i >= w.queue.Count) return;
            Earn(w.queuePaid[i], Source.Refund);
            w.queue.RemoveAt(i);
            w.queuePaid.RemoveAt(i);
            if (i == 0) w.train = 0;
            sfx.Ui(sfx.click, 0.5f, 0.8f);
        }

        void RefundQueue(Works w)
        {
            for (int i = 0; i < w.queuePaid.Count; i++) Earn(w.queuePaid[i], Source.Refund);
            w.queue.Clear();
            w.queuePaid.Clear();
        }

        // ---- taking one away ---------------------------------------------------------------------

        public int CancelRefund(Structure s)
        {
            var w = s.works;
            return elapsed - w.placed <= FreeCancel ? w.spec.cost : Mathf.FloorToInt(w.spec.cost * 0.75f);
        }

        public int SellRefund(Structure s) { return Mathf.FloorToInt(s.works.spec.cost * 0.5f); }

        // Stop building: everything back in the first five seconds (a slip of the finger costs nothing), three quarters after.
        public void CancelSite(Structure s)
        {
            if (s == null || s.dead || s.works == null || s.works.Done || s == hq) return;
            Earn(CancelRefund(s), Source.Refund);
            RemoveSite(s);
            hud.Toast(s.works.spec.name + " cancelled");
        }

        // Demolish one of your own: half back, and the ground is free at once.
        public void SellSite(Structure s)
        {
            if (s == null || s.dead || s.works == null || !s.works.Done || s == hq) return;
            Earn(SellRefund(s), Source.Refund);
            RefundQueue(s.works);
            RemoveSite(s);
            fx.Explosion(s.pos + Vector3.up, 2.5f);
            hud.Toast(s.works.spec.name + " demolished: +" + SellRefund(s));
        }

        void RemoveSite(Structure s)
        {
            s.dead = true;
            foreach (int c in s.cells) { grid.solid[c] = MapGrid.Open; grid.structAt[c] = null; }
            foreach (int c in s.works.pad) grid.structAt[c] = null;
            structures.Remove(s);
            flowTimer = 0;
            LotsUnder(s, false);
            fx.Dust(s.pos + Vector3.up * 0.5f, Mathf.Max(s.works.w, s.works.h) * 0.7f, 14, 3f, 2f);
            sfx.Play(sfx.collapse ?? sfx.place, s.pos, 0.6f, 1.3f);
            if (s.go != null) Destroy(s.go);
        }

        // Broken by the horde: men waiting to be trained are refunded, and what it gave is gone until it is rebuilt.
        void SiteLost(Structure s)
        {
            foreach (int c in s.works.pad) grid.structAt[c] = null;
            LotsUnder(s, false);
            RefundQueue(s.works);
            fx.Explosion(s.pos + Vector3.up * 2f, 5f);
            fx.Dust(s.pos, 4f, 16, 4f, 2.5f);
            hud.Toast(s.works.spec.name + " destroyed");
            Raise(s.pos, s.works.spec.name.ToUpperInvariant() + " LOST");
            sfx.Ui(sfx.deny, 0.7f, 0.7f);
        }

        // The building of yours the pointer is over, judged on its whole height, not only where the ground is.
        public Structure SiteUnder(Ray ray)
        {
            Structure best = null;
            float bd = float.MaxValue;
            foreach (var s in structures)
            {
                var w = s.works;
                if (w == null || s.dead) continue;
                float h = Mathf.Max(1.5f, w.spec.height * Mathf.Max(0.15f, w.built));
                var b = new Bounds(s.pos + Vector3.up * h * 0.5f, new Vector3(w.w * MapGrid.Cell, h, w.h * MapGrid.Cell));
                if (b.IntersectRay(ray, out float d) && d < bd) { bd = d; best = s; }
            }
            return best;
        }
    }
}
