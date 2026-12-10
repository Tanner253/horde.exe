using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // What each kind of defence is: one row of numbers per type, read by everything that needs them.
    public class StructSpec
    {
        public StructType type;
        public string name, plural, text, upName, upText;
        public int cost, upCost, icon;
        public float hp, upHp = 2f, range;
        public bool wall, solid = true;

        public static readonly StructSpec[] All =
        {
            new StructSpec { type = StructType.Sandbag, name = "Sandbags", plural = "Sandbag wall", cost = 16, upCost = 20, hp = 300, upHp = 2f, icon = 8, wall = true, text = "A wall the horde must chew through. Your troops fire over it. Drag to draw a line.", upName = "Stack higher", upText = "Twice as strong" },
            new StructSpec { type = StructType.Barrier, name = "Barrier", plural = "Concrete barrier", cost = 45, upCost = 0, hp = 1100, icon = 22, wall = true, text = "Concrete blocks. Nearly four times as strong as sandbags, and what holds a brute. Needs an Armory. Drag to draw a line." },
            new StructSpec { type = StructType.Wire, name = "Razor wire", plural = "Razor wire", cost = 18, upCost = 16, hp = 280, upHp = 2.2f, icon = 9, wall = true, solid = false, text = "Slows and cuts whatever walks through it, and wears out under a crowd. Lay it in front of your guns.", upName = "Double coil", upText = "Lasts twice as long, slows more" },
            new StructSpec { type = StructType.Barrel, name = "Fuel barrel", plural = "Fuel barrels", cost = 35, upCost = 0, hp = 60, icon = 21, text = "A trap. Goes off under the first crowd to reach it and leaves the street burning. Keep your own men away." },
            new StructSpec { type = StructType.Nest, name = "MG nest", plural = "MG nest", cost = 220, upCost = 180, hp = 700, upHp = 1.5f, range = 30f, icon = 10, text = "A dug-in machine gun and its crew of two: takes 2 force. Fires on its own at anything it can see. Needs a Barracks.", upName = "Twin guns", upText = "Fires twice as fast, and tougher" },
            new StructSpec { type = StructType.Mortar, name = "Mortar pit", plural = "Mortar pit", cost = 240, upCost = 160, hp = 500, upHp = 1.5f, range = 62f, icon = 5, text = "Lobs shells over buildings into the thickest of the crowd, a long way off; the further, the wider they land. Cannot hit anything close. Its crew of two takes 2 force. Needs an Armory.", upName = "Second tube", upText = "Fires half as fast again, and tougher" },
            new StructSpec { type = StructType.Fob, name = "Forward base", plural = "Forward base", cost = Game.CostFob, upCost = 300, hp = 2500, upHp = 1.8f, range = 30f, icon = 14, text = "Needs open ground or rubble. Its own gun, heals and rearms everyone near, +6 force, +2 supply a second. Takes over if the command post falls.", upName = "Fortify", upText = "Nearly twice as strong, second gun" },
            new StructSpec { type = StructType.HQ, name = "Command post", plural = "Command post", cost = 600, upCost = 500, hp = 4000, upHp = 1.6f, range = 30f, icon = 14, text = "", upName = "Fortify", upText = "Much stronger, second gun" },
            new StructSpec { type = StructType.Depot, name = "Depot", plural = "Depot", cost = 100, upCost = 0, hp = 1200, icon = 13, text = "" },
            new StructSpec { type = StructType.Barracks, name = "Barracks", plural = "Barracks", cost = 150, upCost = 0, hp = 2000, icon = 14, text = "" },
            new StructSpec { type = StructType.Armory, name = "Armory", plural = "Armory", cost = 175, upCost = 0, hp = 2000, icon = 14, text = "" },
            new StructSpec { type = StructType.Comms, name = "Comms Tower", plural = "Comms Tower", cost = 150, upCost = 0, hp = 1200, icon = 14, text = "" },
            new StructSpec { type = StructType.Motor, name = "Motor Pool", plural = "Motor Pool", cost = 225, upCost = 0, hp = 2500, icon = 14, text = "" },
            new StructSpec { type = StructType.Helipad, name = "Helipad", plural = "Helipad", cost = 250, upCost = 0, hp = 2000, icon = 14, text = "" }
        };

        static readonly Dictionary<StructType, StructSpec> map = new Dictionary<StructType, StructSpec>();
        public static StructSpec Of(StructType t)
        {
            if (map.Count == 0) foreach (var s in All) map[s.type] = s;
            return map[t];
        }
    }

    // Everything you build: laying it, dressing it, improving it, mending it and taking it back.
    public partial class Game
    {
        public struct Plan { public StructType type; public int x, y, level; public float yaw; }

        // Defences lost to the horde, so they can be put back with one press.
        public readonly List<Plan> lostWorks = new List<Plan>();
        readonly List<Structure> lastBuilt = new List<Structure>();
        public bool hasRally;
        public Vector3 rally;

        public static int PriceOf(StructType t)
        {
            switch (t)
            {
                case StructType.Nest: return CostNest;
                case StructType.Fob: return CostFob;
                case StructType.Sandbag: return CostSandbag;
                case StructType.Wire: return CostWire;
                default: return StructSpec.Of(t).cost;
            }
        }

        public bool CanPlace(StructType t, int cx, int cy)
        {
            if (!MapGrid.In(cx, cy) || cy > MapGrid.N - 8 || cx < 2 || cy < 2) return false;
            int c = cy * MapGrid.N + cx;
            return grid.solid[c] == MapGrid.Open && grid.slow[c] <= 0 && grid.structAt[c] == null;
        }

        public bool TryPlace(StructType t, int cx, int cy, float yaw = float.NaN)
        {
            if (state != GameState.Playing || !CanPlace(t, cx, cy)) return false;
            if (SiteNeeds(t, false) != null) { hud.Toast(SiteNeeds(t, false)); return false; }
            if (!Spend(PriceOf(t), Sink.Fortifications)) return false;
            didFortify = true;
            lastBuilt.Clear();
            lastBuilt.Add(Put(t, cx, cy, yaw, 1));
            return true;
        }

        // A whole run of pieces at once; stops where the money does. Returns how many went up.
        public int PlaceRun(StructType t, List<Vector2Int> cells, List<float> yaws)
        {
            if (state != GameState.Playing) return 0;
            int price = PriceOf(t), n = 0;
            lastBuilt.Clear();
            for (int i = 0; i < cells.Count; i++)
            {
                if (!CanPlace(t, cells[i].x, cells[i].y)) continue;
                if (supply < price) { hud.Toast("Not enough supply"); break; }
                string need = SiteNeeds(t, false);
                if (need != null) { hud.Toast(need); break; }
                Debit(price, Sink.Fortifications);
                lastBuilt.Add(Put(t, cells[i].x, cells[i].y, yaws[i], 1, n * 0.025f));
                n++;
            }
            if (n > 0) didFortify = true;
            else sfx.Ui(sfx.deny, 0.4f);
            return n;
        }

        public bool CanUndo { get { return lastBuilt.Count > 0; } }

        // Take back the last thing placed, at full price, as long as nothing has touched it. Returns how many pieces went.
        public int Undo()
        {
            int n = 0;
            foreach (var s in lastBuilt)
            {
                if (s.dead || s.hp < s.maxHp * 0.99f || s.level > 1) continue;
                Earn(PriceOf(s.type), Source.Refund);
                Clear(s);
                n++;
            }
            lastBuilt.Clear();
            if (n > 0) sfx.Ui(sfx.place, 0.6f, 0.7f);
            return n;
        }

        Structure Put(StructType t, int cx, int cy, float yaw, int level, float delay = 0)
        {
            var spec = StructSpec.Of(t);
            int c = cy * MapGrid.N + cx;
            if (float.IsNaN(yaw)) yaw = IsLike(cx, cy + 1, t) || IsLike(cx, cy - 1, t) ? 90f : 0f;
            var s = new Structure { id = ++structIds, type = t, pos = MapGrid.Center(cx, cy), yaw = yaw, level = level, x = cx, y = cy };
            s.cells.Add(c);
            s.maxHp = s.hp = spec.hp * (level > 1 ? spec.upHp : 1f);
            grid.structAt[c] = s;
            if (spec.solid) grid.solid[c] = MapGrid.Built;
            else grid.slow[c] = level > 1 ? 0.22f : 0.32f;
            structures.Add(s);
            Dress(s, delay);
            flowTimer = 0;
            for (int i = lostWorks.Count - 1; i >= 0; i--) if (lostWorks[i].x == cx && lostWorks[i].y == cy) lostWorks.RemoveAt(i);
            return s;
        }

        GameObject Prop(string model, Transform parent, Vector3 at, float turn, float size)
        {
            var pf = EnvLibrary.Model(model);
            if (pf == null) return null;
            var o = Instantiate(pf, parent);
            o.transform.localPosition = at;
            o.transform.localRotation = Quaternion.Euler(0, turn, 0);
            o.transform.localScale = Vector3.one * size;
            return o;
        }

        void Dress(Structure s, float delay)
        {
            if (s.go != null) Destroy(s.go);
            var go = new GameObject(s.type.ToString());
            go.transform.SetParent(world, false);
            go.transform.position = s.pos;
            go.transform.rotation = Quaternion.Euler(0, s.yaw, 0);
            s.go = go;
            // A piece laid corner to corner has further to reach.
            float stretch = Mathf.Abs(Mathf.Repeat(s.yaw, 90f) - 45f) < 10f ? 1.4f : 1f;
            var bags = Resources.Load<GameObject>("Prefabs/Sandbags");
            System.Action<Vector3, float, float> bag = (at, turn, len) =>
            {
                var o = bags != null ? Instantiate(bags, go.transform) : new GameObject("Bags");
                o.transform.SetParent(go.transform, false);
                if (bags == null) { o.AddComponent<MeshFilter>().sharedMesh = meshSandbag; o.AddComponent<MeshRenderer>().sharedMaterial = sandbagMat; }
                o.transform.localPosition = at;
                o.transform.localRotation = Quaternion.Euler(0, turn, 0);
                o.transform.localScale = new Vector3(len, 1, 1);
            };
            switch (s.type)
            {
                case StructType.Sandbag:
                    bag(Vector3.zero, 0, stretch);
                    if (s.level > 1) bag(new Vector3(0, 0.62f, 0), 0, stretch * 0.96f);
                    break;
                case StructType.Barrier:
                {
                    var size = EnvLibrary.ModelSize("concrete_road_barrier");
                    float len = Mathf.Max(0.1f, Mathf.Max(size.x, size.z));
                    Prop("concrete_road_barrier", go.transform, Vector3.zero, size.x >= size.z ? 0 : 90, 2f / len * 1.02f * stretch);
                    break;
                }
                case StructType.Wire:
                    for (int i = 0; i < s.level; i++)
                    {
                        var o = new GameObject("Coil");
                        o.transform.SetParent(go.transform, false);
                        o.transform.localPosition = new Vector3(0, i * 0.5f, 0);
                        o.transform.localScale = new Vector3(stretch, 1, 1);
                        o.AddComponent<MeshFilter>().sharedMesh = meshWire;
                        o.AddComponent<MeshRenderer>().sharedMaterial = wireMat;
                    }
                    break;
                case StructType.Barrel:
                    Prop("barrel_03", go.transform, new Vector3(-0.28f, 0, 0.1f), 20, 1.15f);
                    Prop("barrel_03", go.transform, new Vector3(0.4f, 0, 0.25f), 110, 1.15f);
                    Prop("propane_tank", go.transform, new Vector3(0.1f, 0, -0.5f), 0, 1.1f);
                    break;
                case StructType.Nest:
                {
                    bag(Vector3.zero, 0, 1f);
                    bag(Vector3.zero, 90, 1f);
                    var prefab = Resources.Load<GameObject>("Prefabs/Rifle");
                    var holder = new GameObject("Gun").transform;
                    holder.SetParent(go.transform, false);
                    holder.localPosition = new Vector3(0, 1.0f, 0);
                    for (int i = 0; i < s.level; i++)
                    {
                        var gun = prefab != null ? Instantiate(prefab, holder) : new GameObject("Barrel");
                        gun.transform.SetParent(holder, false);
                        gun.transform.localPosition = new Vector3(s.level > 1 ? i * 0.5f - 0.25f : 0, 0, 0);
                        gun.transform.localScale = Vector3.one * (prefab != null ? 1.9f : 1f);
                        if (prefab == null) { gun.AddComponent<MeshFilter>().sharedMesh = meshTurret; gun.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(Palette.Gear, 0.3f); }
                    }
                    break;
                }
                case StructType.Mortar:
                {
                    for (int i = 0; i < 4; i++) bag(Quaternion.Euler(0, i * 90, 0) * new Vector3(0, 0, 0.75f), i * 90, 0.8f);
                    for (int i = 0; i < s.level; i++)
                    {
                        var mb = new MeshBuilder();
                        float x = s.level > 1 ? i * 0.56f - 0.28f : 0;
                        mb.Box(new Vector3(x, 0.06f, -0.1f), new Vector3(0.5f, 0.1f, 0.5f));
                        mb.Box(new Vector3(x, 0.72f, 0.16f), new Vector3(0.2f, 1.35f, 0.2f), Quaternion.Euler(24, 0, 0));
                        mb.Box(new Vector3(x - 0.16f, 0.45f, 0.5f), new Vector3(0.05f, 0.95f, 0.05f), Quaternion.Euler(-28, 0, 12));
                        mb.Box(new Vector3(x + 0.16f, 0.45f, 0.5f), new Vector3(0.05f, 0.95f, 0.05f), Quaternion.Euler(-28, 0, -12));
                        var tube = new GameObject("Tube");
                        tube.transform.SetParent(go.transform, false);
                        tube.AddComponent<MeshFilter>().sharedMesh = mb.Build("Mortar");
                        tube.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(Palette.Gear, 0.35f);
                    }
                    Prop("weapons_case", go.transform, new Vector3(0.5f, 0, -0.5f), 30, 0.6f);
                    break;
                }
            }
            if (delay > 0) go.transform.localScale = new Vector3(1, 0.01f, 1);
            StartCoroutine(Rise(go, s.pos, delay));
        }

        System.Collections.IEnumerator Rise(GameObject go, Vector3 at, float delay)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            if (go == null) yield break;
            fx.Dust(at + Vector3.up * 0.2f, 0.8f, 3, 1.1f, 0.6f);
            sfx.Play(sfx.place, at, 0.7f, Random.Range(0.9f, 1.1f), 0.03f);
            yield return Ease.Tween(0.18f, k => { if (go != null) go.transform.localScale = new Vector3(1, k, 1); }, Ease.OutBack);
        }

        bool IsLike(int cx, int cy, StructType t)
        {
            if (!MapGrid.In(cx, cy)) return false;
            var s = grid.structAt[cy * MapGrid.N + cx];
            return s != null && s.type == t;
        }

        // Out of the world, with no drama and nothing remembered.
        void Clear(Structure s)
        {
            s.dead = true;
            foreach (int c in s.cells)
            {
                grid.solid[c] = MapGrid.Open;
                grid.slow[c] = 0;
                grid.structAt[c] = null;
            }
            structures.Remove(s);
            if (s.go != null) Destroy(s.go);
            flowTimer = 0;
        }

        // A run of wall is one thing to the player: every piece of the same kind touching this one.
        public List<Structure> Run(Structure s)
        {
            var found = new List<Structure> { s };
            if (!StructSpec.Of(s.type).wall) return found;
            var seen = new HashSet<Structure> { s };
            for (int i = 0; i < found.Count && found.Count < 400; i++)
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = found[i].x + dx, y = found[i].y + dy;
                    if (!MapGrid.In(x, y)) continue;
                    var o = grid.structAt[y * MapGrid.N + x];
                    if (o != null && o.type == s.type && !o.dead && seen.Add(o)) found.Add(o);
                }
            return found;
        }

        public Structure StructureAt(Vector3 p)
        {
            return grid.structAt[MapGrid.CY(p.z) * MapGrid.N + MapGrid.CX(p.x)];
        }

        int Worth(StructType t, int level) { return PriceOf(t) + (level > 1 ? StructSpec.Of(t).upCost : 0); }

        public int RepairPrice(Structure s)
        {
            // A building of yours: one supply for every 8 health, once it is finished.
            if (s.works != null && s != hq) return !s.works.Done || s.hp >= s.maxHp - 1f ? 0 : Mathf.CeilToInt((s.maxHp - s.hp) / 8f);
            float gone = 1f - Mathf.Clamp01(s.hp / s.maxHp);
            return gone < 0.02f ? 0 : Mathf.Max(1, Mathf.CeilToInt(gone * Worth(s.type, s.level) * 0.5f));
        }

        public int RepairPrice(List<Structure> run) { int n = 0; foreach (var s in run) if (!s.dead) n += RepairPrice(s); return n; }
        public int UpgradePrice(List<Structure> run) { int n = 0; foreach (var s in run) if (!s.dead && s.level < 2) n += StructSpec.Of(s.type).upCost; return n; }
        public int SalvageValue(List<Structure> run)
        {
            float n = 0;
            foreach (var s in run) if (!s.dead) n += Worth(s.type, s.level) * 0.6f * Mathf.Clamp01(s.hp / s.maxHp);
            return Mathf.FloorToInt(n);
        }

        // What a press of Repair or of the improvement on a run buys with the supply at hand: Repair and Upgrade below
        // go piece by piece and stop at the first they cannot pay for. The price, how many pieces, and out of how many.
        readonly List<Structure> nowRun = new List<Structure>();
        // The most damaged first; of two equally damaged, the older (so the order never hangs on how the sort breaks a tie).
        static readonly System.Comparison<Structure> WorstFirst = (a, b) => { int c = (a.hp / a.maxHp).CompareTo(b.hp / b.maxHp); return c != 0 ? c : a.id.CompareTo(b.id); };
        public int RepairNow(List<Structure> run, out int count, out int of)
        {
            nowRun.Clear();
            nowRun.AddRange(run);
            nowRun.Sort(WorstFirst);
            int cost = 0;
            bool stop = false;
            count = of = 0;
            foreach (var s in nowRun)
            {
                int p = s.dead ? 0 : RepairPrice(s);
                if (p == 0) continue;
                of++;
                if (stop || supply - cost < p) { stop = true; continue; }
                cost += p;
                count++;
            }
            return cost;
        }

        public int UpgradeNow(List<Structure> run, out int count, out int of)
        {
            int cost = 0;
            bool stop = false;
            count = of = 0;
            foreach (var s in run)
            {
                int c = StructSpec.Of(s.type).upCost;
                if (s.dead || s.level > 1 || c <= 0) continue;
                of++;
                if (stop || supply - cost < c) { stop = true; continue; }
                cost += c;
                count++;
            }
            return cost;
        }

        public bool Repair(List<Structure> run)
        {
            int done = 0;
            run.Sort(WorstFirst);
            foreach (var s in run)
            {
                int p = s.dead ? 0 : RepairPrice(s);
                if (p == 0) continue;
                if (supply < p) { if (done == 0) Spend(p, Sink.Repairs); break; }
                Debit(p, Sink.Repairs);
                s.hp = s.maxHp;
                fx.Dust(s.pos + Vector3.up * 0.2f, 0.6f, 2, 1f, 0.6f);
                done++;
            }
            if (done > 0) sfx.Ui(sfx.place, 0.8f);
            return done > 0;
        }

        public bool Upgrade(List<Structure> run)
        {
            int done = 0;
            foreach (var s in run)
            {
                var spec = StructSpec.Of(s.type);
                if (s.dead || s.level > 1 || spec.upCost <= 0) continue;
                if (supply < spec.upCost) { if (done == 0) Spend(spec.upCost, Sink.Fortifications); break; }
                Debit(spec.upCost, Sink.Fortifications);
                float share = s.hp / s.maxHp;
                s.level = 2;
                s.maxHp = (s == hq ? Mathf.Max(s.maxHp, 4000f) : spec.hp) * spec.upHp;
                s.hp = s.maxHp * Mathf.Max(share, 0.5f);
                if (s.type == StructType.Wire) grid.slow[s.cells[0]] = 0.22f;
                if (s.type != StructType.Fob && s.type != StructType.HQ) Dress(s, done * 0.02f);
                else fx.Dust(s.pos, 3f, 10, 2.4f, 1.4f);
                done++;
            }
            if (done > 0) sfx.Ui(sfx.buy, 0.8f, 0.85f);
            return done > 0;
        }

        public void Salvage(List<Structure> run)
        {
            Earn(SalvageValue(run), Source.Refund);
            foreach (var s in run.ToArray()) if (!s.dead && s.type != StructType.HQ && s.type != StructType.Fob && s.works == null) { Abandoned(s); Clear(s); }
            sfx.Ui(sfx.buy, 0.6f, 0.7f);
        }

        // ---- put everything back: mends what is hurt and rebuilds what was lost ----------------

        public int RestorePrice()
        {
            int n = 0;
            foreach (var s in structures) n += RepairPrice(s);
            foreach (var l in lostWorks) n += Worth(l.type, l.level);
            return n;
        }

        public void Restore()
        {
            // All or nothing: a press that could not pay for everything used to spend the whole bank on part of it.
            int price = RestorePrice();
            if (supply < price) { hud.Toast("Needs " + price + " supply to put everything back. Lay or repair pieces one by one meanwhile"); sfx.Ui(sfx.deny, 0.5f); return; }
            int before = supply;
            var all = new List<Structure>(structures);
            foreach (var l in lostWorks.ToArray())
            {
                int p = Worth(l.type, l.level);
                if (supply < p) break;
                if (!CanPlace(l.type, l.x, l.y) || grid.crowd[l.y * MapGrid.N + l.x] > 0) continue;
                // A Mortar pit is not put back while there is no Armory.
                if (SiteNeeds(l.type, false) != null) continue;
                Debit(p, Sink.Fortifications);
                Put(l.type, l.x, l.y, l.yaw, l.level);
            }
            all.Sort(WorstFirst);
            foreach (var s in all)
            {
                int p = RepairPrice(s);
                if (p == 0 || supply < p) continue;
                Debit(p, Sink.Repairs);
                s.hp = s.maxHp;
            }
            if (supply < before) { hud.Toast("Defences restored for " + (before - supply) + " supply"); sfx.Ui(sfx.place, 0.8f); }
            else { hud.Toast("Not enough supply"); sfx.Ui(sfx.deny, 0.5f); }
        }

        void Remember(Structure s)
        {
            if (s.cells.Count != 1 || lostWorks.Count > 240) return;
            lostWorks.Add(new Plan { type = s.type, x = s.x, y = s.y, yaw = s.yaw, level = s.level });
        }

        // ---- the ones that act -----------------------------------------------------------------

        // A barrel going up. Public for the horde, which holds back the ones set off inside its own step.
        public void Explode(Vector3 p)
        {
            Blast(p + Vector3.up * 0.6f, 5f);
            int was = horde.src, mark = KillMark;
            horde.src = SrcBarrel;
            horde.DamageRadius(p.x, p.z, 7.5f, 520f, 4f);
            horde.src = was;
            Multi(mark, p);
            HurtUnits(p, 5.5f, 60f);
            fireZones.Add(new FireZone { pos = p, radius = 4.5f, life = Rng.Sim.Range(5f, 7f), src = SrcBarrel });
            foreach (var o in structures.ToArray())
                if (o.type == StructType.Barrel && !o.dead && (o.pos - p).sqrMagnitude < 36f) DamageStructure(o, 1000f);
        }

        float trapT;

        void TickWorks(float dt)
        {
            trapT -= dt;
            bool traps = trapT <= 0;
            if (traps) trapT = 0.15f;
            for (int i = structures.Count - 1; i >= 0; i--)
            {
                if (i >= structures.Count) continue;
                var s = structures[i];
                if (s.dead) continue;
                if (s.type == StructType.Barrel && traps)
                {
                    int n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (MapGrid.In(s.x + dx, s.y + dy)) n += grid.crowd[(s.y + dy) * MapGrid.N + s.x + dx];
                    if (n >= 6) DamageStructure(s, 1000f);
                }
                else if (s.type == StructType.Mortar)
                {
                    s.cooldown -= dt;
                    if (s.cooldown > 0) continue;
                    if (!Thickest(s.pos, 15f, StructSpec.Of(s.type).range, out Vector3 at)) { s.cooldown = 0.4f; continue; }
                    s.cooldown = (s.level > 1 ? 1.5f : 2.4f) * Rng.Sim.Range(0.9f, 1.1f);
                    Vector3 from = s.pos + Vector3.up * 1.6f;
                    float d = (at - from).magnitude, dur = 1.1f + d * 0.02f;
                    // The further out, the wider the shells fall: a pit is a gun for the crowd at the wall, not a way to empty the street.
                    Vector2 off = Rng.Sim.InCircle() * d * mortarSpread;
                    Lob("w_frag", from, Lead(at, dur) + new Vector3(off.x, 0, off.y), dur, 14f + d * 0.16f, mortarBlast, 230f * up.guns, 3f, true, 1.8f, 2);
                    fx.Muzzle(from, 1.2f, Vector3.up);
                    fx.Dust(s.pos + Vector3.up * 0.4f, 0.7f, 3, 1.2f, 0.7f);
                    sfx.Play(sfx.heavy ?? sfx.shot, s.pos, 0.45f, Random.Range(0.6f, 0.7f), 0.08f);
                }
            }
        }

        // ---- where trouble is, for the marks at the edge of the screen --------------------------

        // A pin at the edge of the screen; one about a building of yours opens its card when pressed.
        // A minor one (a wall, a gun or men lost) gives up its place when the four are taken and something else calls.
        public class Alarm { public Vector3 pos; public float life; public string text; public Structure site; public bool minor; }
        public readonly List<Alarm> alarms = new List<Alarm>();

        public void Raise(Vector3 p, string text, Structure site = null) { Raise(p, text, site, false); }

        void Raise(Vector3 p, string text, Structure site, bool minor)
        {
            foreach (var a in alarms)
                if ((a.pos - p).sqrMagnitude < 400f) { a.life = 6f; a.text = text; a.site = site; a.minor = minor; return; }
            if (alarms.Count >= 4)
            {
                // Four at most. The post, a building or a door is never left without its pin for a broken sandbag:
                // the minor pin with least time left goes.
                int old = -1;
                for (int i = 0; i < alarms.Count && !minor; i++)
                    if (alarms[i].minor && (old < 0 || alarms[i].life < alarms[old].life)) old = i;
                if (old < 0) return;
                alarms.RemoveAt(old);
            }
            alarms.Add(new Alarm { pos = p, life = 6f, text = text, site = site, minor = minor });
        }

        // A wall or a gun broken, or men dying, where the player may not be looking: a red pin there each time (it shows
        // on the minimap too), and a line and the alert sound at most once in ten seconds for each kind. A pin already
        // standing there keeps its own words. Nothing when the player's own charges did it, and nothing in the bench.
        float wallAlarmAt = -99f, gunAlarmAt = -99f, troopAlarmAt = -99f;
        bool ownHand;
        bool AlarmsOff { get { return Bench.Running || autopilot || ownHand || state != GameState.Playing; } }

        void RaiseBeside(Vector3 p, string text)
        {
            foreach (var a in alarms)
                if ((a.pos - p).sqrMagnitude < 400f) { if (a.text == text) a.life = 6f; return; }
            Raise(p, text, null, true);
        }

        void WorksLost(Structure s)
        {
            if (AlarmsOff) return;
            bool gun = s.type == StructType.Nest || s.type == StructType.Mortar;
            // Wire wears out and barrels are there to go up: neither is news.
            if (!gun && s.type != StructType.Sandbag && s.type != StructType.Barrier) return;
            RaiseBeside(s.pos, gun ? "GUN LOST" : "WALL BREACHED");
            if (elapsed < (gun ? gunAlarmAt : wallAlarmAt)) return;
            if (gun) gunAlarmAt = elapsed + 10f; else wallAlarmAt = elapsed + 10f;
            hud.Toast((gun ? StructSpec.Of(s.type).name + " lost" : "Wall breached") + ": the red pin shows where");
            sfx.Ui(sfx.alert, 0.6f, 0.8f);
        }

        void TroopsLost(Unit u)
        {
            if (AlarmsOff) return;
            string set = ctrl.LastOf(u);
            // A helicopter going down raises its own pin and says so itself.
            if (!u.Air) RaiseBeside(u.transform.position, "TROOPS UNDER ATTACK");
            else if (set == null) return;
            if (set == null && elapsed < troopAlarmAt) return;
            troopAlarmAt = elapsed + 10f;
            hud.Toast(set ?? "Troops under attack: the red pin shows where");
            sfx.Ui(sfx.alert, 0.6f, set != null ? 0.7f : 0.8f);
        }

        // One of your buildings bitten: a red pin over it for as long as it is being hit (pressing it goes there and
        // opens its card, where Repair is), and a call and a sound at most once in ten seconds for each building.
        void BaseHit(Structure s)
        {
            var w = s.works;
            Raise(s.pos, w.spec.Tag + " UNDER ATTACK", s);
            if (w.alarm > 0 || Bench.Running) return;
            w.alarm = 10f;
            hud.Toast(w.spec.name + " under attack" + (w.Done ? ": press the red pin to go there" : ""));
            sfx.Say("base", 12f, false);
            sfx.Ui(sfx.alert, 0.6f, 0.8f);
            hud.Tip("attack", "A red pin at the screen's edge points to a building under attack. Press it to go there; REPAIR on its card mends it, 1 supply for 8 health.");
        }

        // The nearest squad not already indoors.
        public List<Unit> NearestSquad(Vector3 p, bool footOnly)
        {
            Unit best = null;
            float bd = float.MaxValue;
            foreach (var u in units)
            {
                if (u.dead || u.house != null || footOnly && !u.Infantry) continue;
                float d = (u.transform.position - p).sqrMagnitude;
                if (d < bd) { bd = d; best = u; }
            }
            var squad = new List<Unit>();
            if (best != null) foreach (var u in units) if (!u.dead && u.squad == best.squad) squad.Add(u);
            return squad;
        }

        public Building NearestBuilding(Vector3 p, int room)
        {
            Building best = null;
            float bd = 90f * 90f;
            foreach (var b in city.buildings)
            {
                if (b.destroyed || Building.MaxGarrison - b.garrison.Count < room) continue;
                float d = (b.center - p).sqrMagnitude;
                if (d < bd) { bd = d; best = b; }
            }
            return best;
        }

        // Back to whichever base is closest.
        public Vector3 NearestBase(Vector3 p)
        {
            var best = hq;
            foreach (var s in structures)
                if (s.type == StructType.Fob && !s.dead && (s.pos - p).sqrMagnitude < (best.pos - p).sqrMagnitude) best = s;
            return best.pos;
        }
    }
}
