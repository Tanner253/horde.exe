using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Horde
{
    // What the city throws at you, and when. The streets are full of infected asleep on their feet until
    // something wakes them; a wave comes in several pushes from different sides, each announced; some waves have
    // a twist. Between waves there is the city to pick over: buildings to search and survivors to fetch.
    public partial class Game
    {
        public enum Twist { None, Runners, Brutes, Bloaters, Screamers, Encircle, Fog, Night, Rising, Tide }

        static readonly string[] TwistName = { "", "RUNNERS", "BRUTES", "BLOATERS", "SCREAMERS", "ENCIRCLED", "FOG", "NIGHT", "THE DEAD RISE", "THE TIDE" };
        static readonly string[] TwistLine = { "", "runners", "brutes", "bloaters", "screamers", "encircled", "fog", "night", "rising", "tide" };
        static readonly string[] TwistNote =
        {
            "",
            "Most of them sprint. Fewer, but they close fast.",
            "A pack of brutes leads them. Heavy weapons, or fall back.",
            "Bloaters in the crowd. Shoot them before they reach your line.",
            "Screamers drive the rest on. Kill them first.",
            "They come from every side at once.",
            "Fog: everyone sees less. Hold close.",
            "Night: everyone sees less, and they are hungry.",
            "Anyone who falls this wave gets back up.",
            "One enormous slow mass. Do not let it reach you."
        };

        public class Push
        {
            public Vector3 at;
            public readonly List<int> cells = new List<int>();
            public int count, left;
            public float start, rate, carry;
            public string side;
            public bool told;
        }

        public readonly List<Push> pushes = new List<Push>();
        public Twist twist, nextTwist;
        Twist lastTwist;
        public float waveClock;
        public string TwistLabel { get { return TwistName[(int)twist]; } }
        public string NextTwistLabel { get { return TwistName[(int)nextTwist]; } }
        // How far everyone can see: lowered by fog and night.
        public float sight = 1f;

        int WaveSizeOf(int w) { return WaveSizeAt(w, up.horde); }

        // Bodies in a wave: the live table, then 900 more a wave. For the bench, a first wave above 0 swaps the table
        // for a first wave, a step a wave, and a bend that steepens it up to wave 10, after which it goes on rising by
        // the step it had reached there (Game.waveFirst=400, Game.waveStep=300, Game.waveBend=50).
        static readonly int[] WaveSize = { 400, 750, 1250, 2000, 2900, 4000, 5300, 6800 };
        public static float waveFirst, waveStep = 300f, waveBend = 50f;
        // The health of an ordinary infected: a base, so much a wave, and so much a wave squared.
        public static float hpBase = 30f, hpStep = 5f, hpBend = 0.4f;
        public static int bonusBase = 60, bonusStep = 15;

        public static int WaveSizeAt(int w, float hordeMul)
        {
            float n = w <= WaveSize.Length ? WaveSize[w - 1] : 6800 + (w - WaveSize.Length) * 900;
            if (waveFirst > 0)
            {
                float k = Mathf.Min(w - 1, 9);
                n = waveFirst + waveStep * (w - 1) + waveBend * k * k + (w > 10 ? 18f * waveBend * (w - 10) : 0f);
            }
            return Mathf.RoundToInt(n * hordeMul * waveScale);
        }

        // The health of an ordinary infected at a wave, before its class multiplier.
        public static float PlainHealth(int w) { return hpBase + w * hpStep + w * w * hpBend; }
        // Supply paid per kill at a wave: one supply for this many kills.
        public static float KillsPerSupply(int w) { return Mathf.Lerp(payEarly, payLate, Mathf.Clamp01((w - 1) / 7f)); }
        public static int WaveBonusAt(int w) { return bonusBase + w * bonusStep; }
        public static float RunnerShare(int w) { return w >= 3 ? Mathf.Min(0.42f, 0.06f + w * 0.018f) : 0f; }
        public static float BruteShare(int w) { return w >= 4 ? Mathf.Min(0.07f, 0.008f + w * 0.0045f) : 0f; }
        public int SleeperGoal { get { return web ? SleepersWeb : SleepersDesktop; } }

        // Twists come from the wave's own dice; the bench can turn them off or use one fixed order for every seed.
        Twist PickTwist(int w, System.Random r)
        {
            if (w < 3 || Bench.On || Bench.TwistMode == "off") return Twist.None;
            if (Bench.TwistMode == "fixed") r = new System.Random(Rng.Mix(20261128, Rng.TwistStream, w));
            if (w == 3) return r.Value() < 0.5f ? Twist.Runners : Twist.None;
            if (r.Value() < 0.25f) return Twist.None;
            var deck = new List<Twist> { Twist.Runners, Twist.Bloaters, Twist.Screamers, Twist.Fog, Twist.Encircle };
            if (w >= 4) { deck.Add(Twist.Brutes); deck.Add(Twist.Night); }
            if (w >= 5) { deck.Add(Twist.Rising); deck.Add(Twist.Tide); }
            deck.Remove(lastTwist);
            return deck[r.Range(0, deck.Count)];
        }

        // ---- planning ---------------------------------------------------------------------------

        static string SideOf(Vector3 to)
        {
            if (to.z > Mathf.Abs(to.x) * 0.9f) return "NORTH";
            if (to.z < -Mathf.Abs(to.x) * 0.9f) return "SOUTH";
            return to.x > 0 ? "EAST" : "WEST";
        }

        void PlanWave()
        {
            int next = wave + 1;
            var r = Rng.For(Rng.DirectorStream, next);
            nextTwist = PickTwist(next, r);
            pushes.Clear();
            gates.Clear();
            // Roads just beyond sight, by the side they are on. More sides open as the waves go on.
            var bySide = new Dictionary<string, List<int>>();
            for (int y = 2; y < MapGrid.N - 2; y++)
            for (int x = 2; x < MapGrid.N - 2; x++)
            {
                int c = y * MapGrid.N + x;
                if (grid.ground[c] != MapGrid.Road || grid.solid[c] != MapGrid.Open) continue;
                Vector3 to = MapGrid.Center(x, y) - hq.pos;
                float d = to.magnitude;
                if (d < 125f || d > 165f) continue;
                string s = SideOf(to);
                bool open = s == "NORTH" || (s == "EAST" && next >= 2) || (s == "WEST" && next >= 3) || (s == "SOUTH" && next >= 6) || nextTwist == Twist.Encircle;
                if (!open) continue;
                if (!bySide.TryGetValue(s, out var list)) bySide[s] = list = new List<int>();
                list.Add(c);
            }
            if (bySide.Count == 0) bySide["NORTH"] = new List<int>(city.spawnNorth);
            var sides = new List<string>(bySide.Keys);
            int n = nextTwist == Twist.Encircle ? sides.Count : nextTwist == Twist.Tide ? Mathf.Min(2, sides.Count) : Mathf.Clamp(1 + next / 3 + (next >= 7 ? 1 : 0), 1, 4);
            int total = WaveSizeOf(next);
            if (nextTwist == Twist.Runners) total = Mathf.RoundToInt(total * 0.8f);
            if (nextTwist == Twist.Tide) total = Mathf.RoundToInt(total * 1.5f);
            if (nextTwist == Twist.Encircle) total = Mathf.RoundToInt(total * 1.1f);
            float[] weight = new float[n];
            float sum = 0;
            for (int i = 0; i < n; i++) { weight[i] = (i == 0 && n > 1 ? 0.6f : 1f) * r.Range(0.75f, 1.25f) + (i == n - 1 ? 0.3f : 0f); sum += weight[i]; }
            float t = 0;
            for (int i = 0; i < n; i++)
            {
                string side = sides[i % sides.Count];
                if (i < sides.Count && nextTwist != Twist.Encircle) { int j = r.Range(i, sides.Count); (sides[i], sides[j]) = (sides[j], sides[i]); side = sides[i]; }
                var cand = bySide[side];
                int pick = cand[r.Range(0, cand.Count)];
                var p = new Push { side = side, at = MapGrid.Center(pick) };
                foreach (int c in cand)
                    if (Mathf.Abs(c % MapGrid.N - pick % MapGrid.N) + Mathf.Abs(c / MapGrid.N - pick / MapGrid.N) < 6) p.cells.Add(c);
                p.count = p.left = Mathf.Max(10, Mathf.RoundToInt(total * weight[i] / sum));
                p.start = t;
                // A push pours in over a short window so it arrives as a block.
                p.rate = p.count / Mathf.Clamp(6f + p.count / 110f, 6f, 26f);
                if (nextTwist == Twist.Tide) p.rate *= 0.6f;
                t += nextTwist == Twist.Encircle || nextTwist == Twist.Tide ? r.Range(0f, 3f) : r.Range(14f, 22f);
                pushes.Add(p);
                gates.Add(p.at);
            }
            var plan = new System.Text.StringBuilder("plan w" + next + " twist=" + nextTwist + " pushes=");
            foreach (var p in pushes) plan.Append(p.side).Append(':').Append(p.count).Append('@').Append(Mathf.RoundToInt(p.start)).Append('(').Append(MapGrid.CX(p.at.x)).Append(',').Append(MapGrid.CY(p.at.z)).Append(") ");
            planLog.Add(plan.ToString().TrimEnd());
        }

        void BeginWave()
        {
            wave++;
            if (pushes.Count == 0) { wave--; PlanWave(); wave++; }
            twist = nextTwist;
            lastTwist = twist;
            waveActive = true;
            waveClock = 0;
            if (ledger.current != null) ledger.current.waveStart = elapsed;
            toSpawn = 0;
            foreach (var p in pushes) { toSpawn += p.count; p.told = p.start < 1f; }
            sinceSpawn = 0;
            waveTotal = toSpawn;
            sfx.Ui(sfx.horn, 0.7f);
            sfx.Say(twist != Twist.None ? TwistLine[(int)twist] : "incoming", 0f);
            var first = new List<string>();
            foreach (var p in pushes) if (p.start < 1f && !first.Contains(p.side)) first.Add(p.side);
            string from = (first.Count > 0 ? "First from the " + string.Join(" and ", first) : "Coming") + (pushes.Count > first.Count ? ", more to follow." : ".");
            string title = "WAVE " + wave + (twist != Twist.None ? "  ·  " + TwistName[(int)twist] : "");
            hud.Banner(title, toSpawn.ToString("N0") + " hostiles. " + from + (twist != Twist.None ? "  " + TwistNote[(int)twist] : ""), Palette.Danger, 4.5f);
        }

        void EndWave()
        {
            waveActive = false;
            int bonus = WaveBonusAt(wave);
            Earn(bonus, Source.WaveBonus);
            CloseLedger();
            ledger.Open(wave + 1, supply, elapsed);
            OweOffer(true);
            waveTimer = BreakTime;
            rush = 1f;
            twist = Twist.None;
            PlanWave();
            sfx.Say("cleared", 0f);
            string next = nextTwist != Twist.None ? "  Next: " + TwistName[(int)nextTwist] + "." : "";
            hud.Banner("WAVE " + wave + " REPELLED", "+" + bonus + " supply. Choose an upgrade." + next, Palette.Good, 3.2f);
            if (wave >= 1 && rescue == null && Rng.Field.Value() < 0.8f) StartRescue();
        }

        // The wave's main body is gone (or no wave is on): whoever is still awake is a straggler or a stray. They charge
        // the nearest troops instead of the buildings, and doze off again after a while (ZombieHorde.HuntFor).
        public bool Straggling { get { return !waveActive || toSpawn == 0 && horde.awake < waveTotal * 0.2f; } }

        void TickWaves(float dt)
        {
            TickMood(dt);
            TickRisen(dt);
            TickCity(dt);
            if (!waveActive)
            {
                waveTimer -= dt;
                if (waveTimer <= 0) BeginWave();
                return;
            }
            waveClock += dt;
            sinceSpawn += dt;
            rush = Straggling ? 2.2f : 1f;
            foreach (var p in pushes)
            {
                if (!p.told && waveClock >= p.start - 10f)
                {
                    p.told = true;
                    hud.Toast("Horde from the " + p.side + " in 10 seconds");
                    sfx.Ui(sfx.alert, 0.5f);
                    sfx.Say(p.side.ToLowerInvariant(), 4f);
                }
                if (waveClock < p.start || p.left <= 0) continue;
                p.carry = Mathf.Min(p.carry + p.rate * dt, 40f);
                while (p.carry >= 1f && p.left > 0 && horde.count < HordeCap)
                {
                    p.carry -= 1f;
                    horde.tagWave = true;
                    bool spawned = SpawnZombie(p);
                    horde.tagWave = false;
                    if (spawned) { p.left--; toSpawn--; sinceSpawn = 0; }
                }
            }
            if (toSpawn == 0 && (horde.awake <= Mathf.Max(10, waveTotal / 14) || sinceSpawn > 120f)) EndWave();
        }

        bool SpawnZombie(Push push)
        {
            Vector3 p = MapGrid.Center(push.cells[Random.Range(0, push.cells.Count)]) + new Vector3(Random.Range(-0.9f, 0.9f), 0, Random.Range(-0.9f, 0.9f));
            float speed = Random.Range(2.0f, 2.5f);
            float runners = twist == Twist.Runners ? 0.65f : RunnerShare(wave);
            if (twist == Twist.Tide) runners = 0f;
            if (Random.value < runners) speed = Random.Range(3.6f, 4.6f);
            if (twist == Twist.Tide) speed = Random.Range(1.6f, 2.0f);
            float health = PlainHealth(wave), body = 1f;
            float brutes = twist == Twist.Brutes ? 0.09f : BruteShare(wave);
            if (Random.value < brutes)
            {
                // Brute: slow, huge, soaks fire and tears through barricades.
                health *= 16f;
                speed = 1.7f;
                body = 1.65f;
            }
            int what = ZombieHorde.Plain;
            float roll = Random.value;
            if (body < 1.3f)
            {
                float bloat = twist == Twist.Bloaters ? 0.12f : wave >= 2 ? 0.018f + wave * 0.002f : 0f;
                float scream = twist == Twist.Screamers ? 0.035f : wave >= 3 ? 0.006f + wave * 0.0006f : 0f;
                if (roll < bloat) { what = ZombieHorde.Bloater; health *= 3f; }
                else if (roll > 1f - scream) { what = ZombieHorde.Screamer; health *= 2.5f; }
                else if (wave >= 3 && roll > 0.7f && roll < 0.72f + wave * 0.001f) { what = ZombieHorde.Thrower; health *= 2f; }
                else if (wave >= 4 && roll > 0.4f && roll < 0.4f + Mathf.Min(0.16f, 0.03f + wave * 0.01f)) { what = ZombieHorde.Armoured; health *= 1.6f; }
            }
            if (twist == Twist.Night) speed *= 1.1f;
            return horde.Spawn(p.x, p.z, health, speed, body, what);
        }

        // ---- noise ------------------------------------------------------------------------------

        // Gunfire and blasts carry. Sleeping infected within earshot wake and come.
        public readonly List<Vector4> noise = new List<Vector4>();

        public void Noise(Vector3 p, float radius)
        {
            for (int i = 0; i < noise.Count; i++)
            {
                var n = noise[i];
                if ((n.x - p.x) * (n.x - p.x) + (n.y - p.z) * (n.y - p.z) < 64f) { if (radius > n.z) noise[i] = new Vector4(n.x, n.y, radius, 0); return; }
            }
            if (noise.Count < 32) noise.Add(new Vector4(p.x, p.z, radius, 0));
        }

        // One of your buildings within r: new sleepers are not put down beside your base.
        bool NearBase(Vector3 p, float r)
        {
            foreach (var s in structures)
                if (s.works != null && !s.dead && (s.pos - p).sqrMagnitude < r * r) return true;
            return false;
        }

        public bool AnyUnitWithin(float x, float z, float r)
        {
            float r2 = r * r;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.dead || u.Sheltered) continue;
                Vector3 p = u.transform.position;
                if ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < r2) return true;
            }
            return false;
        }

        // ---- the city ---------------------------------------------------------------------------

        float cityT;
        int cityGoal;

        // At the start of a run: infected scattered through the streets, buildings with something worth taking,
        // and some with something waiting inside.
        void SeedCity()
        {
            // Drawn from the City stream, straight after the layout, so one seed gives one city to pick over.
            var r = Rng.City;
            cityGoal = SleeperGoal;
            for (int k = 0; k < 400 && horde.dormant < cityGoal; k++) Cluster(55f, 210f, r);
            var loot = new System.Text.StringBuilder("city seed=" + seed + " hash=" + CityHash() + " buildings=" + city.buildings.Count + " sleepers=" + horde.dormant + " loot=");
            foreach (var b in city.buildings)
            {
                if (b.destroyed) continue;
                float d = (b.center - hq.pos).magnitude;
                DoorOf(b, hq.pos, out _);
                b.searched = d < 40f;
                b.search = 0;
                b.loot = Mathf.RoundToInt(r.Range(50f, 130f) * (1f + d / 220f) / 10f) * 10;
                b.infested = d > 60f && r.Value() < 0.35f ? r.Range(5, 15) : 0;
                b.cache = d > 70f && r.Value() < 0.12f;
                loot.Append(b.id).Append(':').Append(b.loot).Append(b.infested > 0 ? "i" + b.infested : "").Append(b.cache ? "c" : "").Append(' ');
            }
            planLog.Add(loot.ToString().TrimEnd());
        }

        // A few sleepers somewhere in the streets, away from your men.
        // Where they stand comes from r when given (the opening scatter), else from UnityEngine.Random.
        bool Cluster(float near, float far, System.Random r = null)
        {
            int c = r != null ? r.Range(0, MapGrid.N * MapGrid.N) : Random.Range(0, MapGrid.N * MapGrid.N);
            if (grid.solid[c] != MapGrid.Open || grid.ground[c] == MapGrid.Park && (r != null ? r.Value() : Random.value) < 0.6f) return false;
            Vector3 p = MapGrid.Center(c);
            float d = (p - hq.pos).magnitude;
            if (d < near || d > far || AnyUnitWithin(p.x, p.z, 45f) || NearBase(p, 45f)) return false;
            int n = r != null ? r.Range(3, 12) : Random.Range(3, 12);
            for (int i = 0; i < n; i++)
            {
                Vector3 q = p + (r != null ? new Vector3(r.Range(-4f, 4f), 0, r.Range(-4f, 4f)) : new Vector3(Random.Range(-4f, 4f), 0, Random.Range(-4f, 4f)));
                if (grid.solid[MapGrid.CY(q.z) * MapGrid.N + MapGrid.CX(q.x)] != MapGrid.Open) continue;
                horde.SpawnSleeper(q.x, q.z, 30f + wave * 5f + wave * wave * 0.4f);
            }
            return true;
        }

        void TickCity(float dt)
        {
            if ((cityT -= dt) > 0) return;
            cityT = 0.25f;
            // The streets fill up again between waves.
            if (!waveActive && horde.dormant < cityGoal + wave * 25 && horde.count < HordeCap - 200) Cluster(80f, 220f);
            foreach (var b in city.buildings)
            {
                if (b.destroyed) continue;
                // Whatever was inside comes out at the first man at the door.
                if (b.infested > 0 && b.doorCell >= 0)
                {
                    Vector3 door = MapGrid.Center(b.doorCell);
                    if (AnyUnitWithin(door.x, door.z, 9f))
                    {
                        for (int i = 0; i < b.infested; i++)
                            horde.Spawn(door.x + Random.Range(-1.5f, 1.5f), door.z + Random.Range(-1.5f, 1.5f), 30f + wave * 5f, Random.Range(3.2f, 4.2f));
                        b.infested = 0;
                        hud.Toast("Infected inside! They are coming out");
                        sfx.Say("inside", 6f);
                        Raise(door, "INFECTED");
                        sfx.Scream(door);
                    }
                }
                if (b.garrison.Count == 0 || b.searched) continue;
                int inside = 0;
                foreach (var u in b.garrison) if (u.Sheltered) inside++;
                if (inside == 0) continue;
                b.search += 0.25f * (0.5f + 0.15f * Mathf.Min(inside, 6)) / 16f;
                if (b.search < 1f) continue;
                b.searched = true;
                Earn(b.loot, Source.Loot);
                sfx.Ui(sfx.buy, 0.7f, 1.1f);
                if (b.cache)
                {
                    OweOffer(false);
                    hud.Toast("Searched: +" + b.loot + " supply and a weapons cache. Pick an upgrade");
                    sfx.Say("cache", 3f);
                }
                else { hud.Toast("Searched: +" + b.loot + " supply"); sfx.Say("searched", 5f); }
            }
            TickRescue(0.25f);
        }

        // ---- survivors --------------------------------------------------------------------------

        public class Rescue { public Building house; public float life; public int people; public float flare; }
        public Rescue rescue;

        void StartRescue()
        {
            Building best = null;
            for (int k = 0; k < 40 && best == null; k++)
            {
                var b = city.buildings[Rng.Field.Range(0, city.buildings.Count)];
                float d = (b.center - hq.pos).magnitude;
                if (b.destroyed || b.Charged || b.garrison.Count > 0 || b.doorCell < 0 || d < 55f || d > 125f) continue;
                best = b;
            }
            if (best == null) return;
            rescue = new Rescue { house = best, life = 100f, people = Rng.Field.Range(3, 6) };
            best.infested = 0;
            Vector3 door = MapGrid.Center(best.doorCell);
            for (int k = 0; k < 6; k++) Cluster(0f, 1e4f);
            for (int i = 0; i < 18; i++)
            {
                Vector3 q = door + new Vector3(Random.Range(-14f, 14f), 0, Random.Range(-14f, 14f));
                if ((q - door).magnitude > 6f && grid.solid[MapGrid.CY(q.z) * MapGrid.N + MapGrid.CX(q.x)] == MapGrid.Open) horde.SpawnSleeper(q.x, q.z, 30f + wave * 5f);
            }
            hud.Toast("Survivors signalling from a building. Send men in to bring them back");
            sfx.Ui(sfx.alert, 0.5f);
            sfx.Say("survivors", 0f);
        }

        void TickRescue(float dt)
        {
            if (rescue == null) return;
            var b = rescue.house;
            rescue.life -= dt;
            Vector3 roof = b.center + Vector3.up * (b.height + 0.5f);
            if ((rescue.flare -= dt) <= 0)
            {
                rescue.flare = 0.5f;
                fx.Smoke(roof + Vector3.up * 2f, Random.Range(2.5f, 3.5f), 4f);
                fx.Glow(roof + Vector3.up * 1.5f, new Color(1f, 0.25f, 0.15f), 60f, 26f, 0.6f);
            }
            int inside = 0;
            foreach (var u in b.garrison) if (u.Sheltered) inside++;
            if (inside > 0)
            {
                Vector3 door = MapGrid.Center(b.doorCell);
                int joined = 0;
                for (int i = 0; i < rescue.people; i++)
                {
                    if (Population + 1 > PopCap) break;
                    var u = SpawnUnit(UnitType.Rifle, door + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f)));
                    u.MoveTo(ArrivalPoint() + new Vector3(Random.Range(-4f, 4f), 0, Random.Range(2f, 6f)));
                    joined++;
                }
                int paid = (rescue.people - joined) * 60;
                Earn(paid, Source.Survivors);
                hud.Toast(joined > 0 ? joined + " survivors join your force" + (paid > 0 ? ", the rest bring +" + paid + " supply" : "") : "Survivors rescued: +" + paid + " supply");
                sfx.Say("saved", 0f);
                rescue = null;
                return;
            }
            if (rescue.life <= 0 || b.destroyed)
            {
                hud.Toast("The survivors were overrun");
                sfx.Say("lost", 0f);
                rescue = null;
            }
        }

        // ---- the fallen -------------------------------------------------------------------------

        readonly List<Vector4> risen = new List<Vector4>();

        void Fallen(Unit u)
        {
            if (!u.Infantry || u.Sheltered) return;
            if (twist != Twist.Rising && !(wave >= 6 && Random.value < 0.2f)) return;
            Vector3 p = u.transform.position;
            risen.Add(new Vector4(p.x, p.z, 4f, 0));
        }

        void TickRisen(float dt)
        {
            for (int i = risen.Count - 1; i >= 0; i--)
            {
                var r = risen[i];
                r.z -= dt;
                if (r.z > 0) { risen[i] = r; continue; }
                risen.RemoveAt(i);
                horde.Spawn(r.x, r.y, (30f + wave * 5f) * 2f, Random.Range(3.4f, 4.2f));
                hud.Toast("A fallen soldier has risen");
                sfx.Say("turned", 10f);
                Raise(new Vector3(r.x, 0, r.y), "RISEN");
            }
        }

        // ---- fog and night ----------------------------------------------------------------------

        float dark, mist;
        bool moodSaved;
        // How much of the fog is drawn: 1 normally, less while the AC-130 looks down through it from high up.
        public float fogScale = 1f;
        float fogApplied = 1f;
        float fogWas, sunWas, skyExpWas;
        Color skyWas, equatorWas, groundWas, fogColWas;
        Light sunLight;

        // Right now, between steps too (the gunner leaving after the run has ended).
        public void ApplyMood() { TickMood(0f); }

        void TickMood(float dt)
        {
            // The clear-day values are taken before anything here has changed them.
            if (!moodSaved)
            {
                moodSaved = true;
                fogWas = RenderSettings.fogDensity;
                fogColWas = RenderSettings.fogColor;
                skyWas = RenderSettings.ambientSkyColor;
                equatorWas = RenderSettings.ambientEquatorColor;
                groundWas = RenderSettings.ambientGroundColor;
                sunLight = RenderSettings.sun;
                sunWas = sunLight != null ? sunLight.intensity : 1f;
                skyExpWas = RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure") ? RenderSettings.skybox.GetFloat("_Exposure") : 1f;
            }
            float wantDark = twist == Twist.Night ? 1f : 0f, wantMist = twist == Twist.Fog ? 1f : 0f;
            if (Mathf.Approximately(dark, wantDark) && Mathf.Approximately(mist, wantMist) && fogScale == fogApplied) return;
            fogApplied = fogScale;
            dark = Mathf.MoveTowards(dark, wantDark, dt / 5f);
            mist = Mathf.MoveTowards(mist, wantMist, dt / 5f);
            float light = Mathf.Lerp(1f, 0.32f, dark);
            RenderSettings.ambientSkyColor = skyWas * Mathf.Lerp(1f, 0.38f, dark);
            RenderSettings.ambientEquatorColor = equatorWas * Mathf.Lerp(1f, 0.32f, dark);
            RenderSettings.ambientGroundColor = groundWas * Mathf.Lerp(1f, 0.3f, dark);
            Shader.SetGlobalColor("_HordeSky", RenderSettings.ambientSkyColor);
            Shader.SetGlobalColor("_HordeEquator", RenderSettings.ambientEquatorColor);
            Shader.SetGlobalColor("_HordeGround", RenderSettings.ambientGroundColor);
            if (sunLight != null) { sunLight.intensity = sunWas * light; sunLight.color = Color.Lerp(new Color(1f, 0.94f, 0.87f), new Color(0.62f, 0.72f, 1f), dark); }
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure")) RenderSettings.skybox.SetFloat("_Exposure", skyExpWas * Mathf.Lerp(1f, 0.18f, dark));
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(fogColWas, new Color(0.08f, 0.09f, 0.12f), dark), new Color(0.6f, 0.6f, 0.6f), mist * (1f - dark));
            RenderSettings.fogDensity = fogWas * (1f + 3.2f * mist + 1.2f * dark) * fogScale;
            cam.backgroundColor = RenderSettings.fogColor;
            sight = 1f - 0.25f * mist - 0.18f * dark;
        }
    }
}
