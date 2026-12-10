using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // How the autopilot plays: the old rules, the post alone, a full build in the order the NEXT line teaches, or a
    // careful human's wall game (Game.Skilled.cs).
    public enum BotPlan { Classic, Post, Build, Skilled }

    // The autopilot under the building rules: it puts buildings down, adds add-ons, researches and trains through
    // queues the way a player does, so the bench measures the game people play.
    public partial class Game
    {
        // Set by the bench (-policy classic|post|build); F10 in a run uses the full build.
        public static BotPlan botPlan = BotPlan.Build;
        // Supply the bot is saving for its next building or research; troops and calls leave it alone.
        int botReserve;
        float botSiteWait;
        int botFails;
        readonly List<Structure> botFix = new List<Structure>();
        readonly int[] botHave = new int[UnitSpec.Count];
        static List<Vector2Int> botRing;

        // Waves fully behind us: during a wave it is the one before.
        int Cleared { get { return waveActive ? wave - 1 : wave; } }

        // How much of each kind the full build wants, in the order of UnitType (rifle, assault, breacher, gunner,
        // sniper, grenadier, flamer, medic, truck, helicopter). The kind furthest below its share is trained next.
        public static readonly float[] BotMix = { 10, 3, 2, 3, 1, 2, 4, 2, 2, 3 };

        int BotCount(StructType t)
        {
            int n = 0;
            foreach (var s in structures) if (s.type == t && !s.dead && s.works != null) n++;
            return n;
        }

        // The first finished one of a kind, preferring one with nothing on its pad when asked.
        Structure BotFirst(StructType t, bool bare = false)
        {
            Structure any = null;
            foreach (var s in structures)
            {
                if (s.type != t || s.dead || s.works == null || !s.works.Done) continue;
                if (!bare) return s;
                if (s.works.addon == AddOn.None) return s;
                if (any == null) any = s;
            }
            return bare ? null : any;
        }

        bool BotHasAddon(StructType on, AddOn a)
        {
            foreach (var s in structures) if (s.type == on && !s.dead && s.works != null && s.works.addon == a) return true;
            return false;
        }

        // For the run log: what stands, by kind.
        string BotSites()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var sp in SiteSpec.All)
            {
                if (sp.type == StructType.HQ) continue;
                int n = BotCount(sp.type);
                if (n > 0) sb.Append(sp.Tag[0]).Append(sp.Tag.Length > 1 ? char.ToLowerInvariant(sp.Tag[1]) : ' ').Append(n);
            }
            int annex = 0, bay = 0;
            foreach (var s in structures) if (s.works != null && !s.dead) { if (s.works.addon == AddOn.Annex) annex++; if (s.works.addon == AddOn.Bay) bay++; }
            sb.Append(" an").Append(annex).Append(" bay").Append(bay).Append(" wpn").Append(Level(Tech.Weapons)).Append(" arm").Append(Level(Tech.Armour));
            return sb.ToString();
        }

        void BotLog(string what) { runLog.Add("t=" + (int)elapsed + " w" + wave + (waveActive ? "" : "b") + " " + what + " supply=" + supply + " force=" + Population + "/" + PopCap); }

        void BotBase(int lineY, int x0, int x1)
        {
            bool build = botPlan == BotPlan.Build;
            botSiteWait -= 1f;
            botReserve = 0;
            // A Depot whenever the force is within 4 of the limit, one at a time, until depots stop adding force.
            if (Population >= PopCap - 4 && Rising(StructType.Depot) < 0 && 20 + 8 * DepotsDone < 120) botReserve = BotSite(StructType.Depot);
            if (build && botReserve == 0) botReserve = BotSteps();
            if (build) BotSpareResearch();
            BotRepair();
            BotTrain(build);
            BotFortify(lineY, x0, x1);
        }

        // The NEXT order (BASE_BUILDING 4.9), each step from the wave the spec puts it at. Returns what is being saved for.
        int BotSteps()
        {
            int c = Cleared;
            if (BotCount(StructType.Barracks) == 0) return BotSite(StructType.Barracks);
            var bar = BotFirst(StructType.Barracks);
            if (c >= 1 && bar != null && !BotHasAddon(StructType.Barracks, AddOn.Annex)) return BotAddon(BotFirst(StructType.Barracks, true) ?? bar, AddOn.Annex);
            if (c >= 2 && BotCount(StructType.Armory) == 0) return BotSite(StructType.Armory);
            var arm = BotFirst(StructType.Armory);
            if (arm != null && startedTech[(int)Tech.Weapons] == 0) return BotResearch(arm, Tech.Weapons);
            // The first levels of weapons and armour pay for themselves fastest: saved for before the next building.
            if (c >= 3 && arm != null && startedTech[(int)Tech.Armour] == 0) return BotResearch(arm, Tech.Armour);
            if (c >= 4 && arm != null && startedTech[(int)Tech.Weapons] < 2) return BotResearch(arm, Tech.Weapons);
            if (c >= 5 && BotCount(StructType.Comms) == 0) return BotSite(StructType.Comms);
            if (c >= 5 && BotCount(StructType.Motor) == 0) return BotSite(StructType.Motor);
            var comms = BotFirst(StructType.Comms);
            if (c >= 6 && comms != null && !Researched(Tech.Gunship) && ResearchingAt(Tech.Gunship) == null) return BotResearch(comms, Tech.Gunship);
            if (c >= 6 && !BotHasAddon(StructType.Barracks, AddOn.Bay))
            {
                var bare = BotFirst(StructType.Barracks, true);
                if (bare != null) return BotAddon(bare, AddOn.Bay);
                if (BotCount(StructType.Barracks) < 2) return BotSite(StructType.Barracks);
            }
            var motor = BotFirst(StructType.Motor);
            if (c >= 6 && motor != null && motor.works.addon == AddOn.None) return BotAddon(motor, AddOn.Annex);
            if (c >= 8 && BotCount(StructType.Helipad) == 0) return BotSite(StructType.Helipad);
            return 0;
        }

        // Put one down near the post, or say what is being saved for. Clears a house when there is no room left.
        int BotSite(StructType t)
        {
            var s = SiteSpec.Of(t);
            if (SiteNeeds(t, true) != null) return 0;
            if (supply < s.cost || botSiteWait > 0) return s.cost;
            if (BotSpot(s, out int cx, out int cy, out int rot) && OrderSite(t, cx, cy, rot))
            {
                botFails = 0;
                BotLog("placed " + s.name);
                return 0;
            }
            botSiteWait = 5f;
            if (++botFails >= 3) { BotClearHouse(); botFails = 0; }
            return s.cost;
        }

        int BotAddon(Structure s, AddOn a)
        {
            if (s == null || AddonProblem(s, a) != null) return 0;
            int cost = AddOnSpec.Of(a).cost;
            if (supply < cost) return cost;
            if (Do(Op.Addon, s.id, (int)a)) BotLog("added " + AddOnSpec.Of(a).name + " to " + s.works.spec.name);
            return 0;
        }

        int BotResearch(Structure s, Tech t)
        {
            if (s == null || ResearchProblem(s, t, true) != null) return 0;
            int cost = NextCost(t);
            if (supply < cost) return cost;
            if (Do(Op.Research, s.id, (int)t)) BotLog("research " + TechName(t, s.works.researchLevel));
            return 0;
        }

        // Research beyond the NEXT line, from money left over: the cheapest next level first, the special rounds once
        // armoured infected and brutes are about, and the truck research once a Motor Pool has its Tech Annex.
        void BotSpareResearch()
        {
            int c = Cleared;
            foreach (var s in structures)
            {
                var w = s.works;
                if (w == null || s.dead || !w.Done || w.Researching) continue;
                Tech best = Tech.None;
                int bestCost = int.MaxValue;
                foreach (var t in TechSpec.At(s.type))
                {
                    if (t == Tech.Spectre || ResearchProblem(s, t, true) != null) continue;
                    if (t == Tech.Piercing && c < 3 || t == Tech.Incendiary && c < 4 || t == Tech.Gunship && c < 5) continue;
                    int cost = NextCost(t);
                    if (cost < bestCost) { bestCost = cost; best = t; }
                }
                if (best == Tech.None || supply - bestCost < botReserve + 40) continue;
                if (Do(Op.Research, s.id, (int)best)) BotLog("research " + TechName(best, w.researchLevel));
            }
        }

        // Between waves, mend what is badly hurt.
        void BotRepair()
        {
            if (waveActive) return;
            botFix.Clear();
            foreach (var s in structures)
                if (s.works != null && !s.dead && s.works.Done && s.hp < s.maxHp * 0.6f) botFix.Add(s);
            if (botFix.Count > 0 && supply >= RepairPrice(botFix) + botReserve) OrderPieces(Op.Repair, botFix);
        }

        // Keep every queue two deep with the kind most wanted that it can make. The post alone makes riflemen.
        void BotTrain(bool build)
        {
            var have = botHave;
            System.Array.Clear(have, 0, have.Length);
            foreach (var u in units) if (!u.dead) have[(int)u.type]++;
            for (int t = 0; t < have.Length; t++) have[t] += Queued((UnitType)t);
            // How far behind its share the most wanted kind anyone can train is.
            float worst = float.MaxValue;
            if (build)
                for (int t = 0; t < have.Length; t++)
                    if (BotMix[t] > 0 && BestTrainer((UnitType)t) != null) worst = Mathf.Min(worst, have[t] / BotMix[t]);
            foreach (var s in structures)
            {
                var w = s.works;
                if (w == null || s.dead || !w.Done || w.spec.trains.Length == 0 || w.queue.Count >= 2) continue;
                if (!build && s != hq) continue;
                int pick = -1;
                float lack = float.MaxValue;
                foreach (var t in w.spec.trains)
                {
                    if (!Allowed(w, t) || !build && t != UnitType.Rifle || build && BotMix[(int)t] <= 0) continue;
                    float r = have[(int)t] / BotMix[(int)t];
                    if (r < lack) { lack = r; pick = (int)t; }
                }
                // The post's riflemen only while riflemen are not far ahead of what the other buildings make.
                if (pick < 0 || build && s == hq && lack > worst * 1.4f + 0.3f) continue;
                var ut = (UnitType)pick;
                if (Population + UnitSpec.Of(ut).force > PopCap) continue;
                int price = ManPrice(ut) * OrderSize(s, ut);
                bool must = Population < 14;
                if (supply - price < (must ? 0 : botReserve)) continue;
                if (OrderTrain(s, ut)) have[pick] += OrderSize(s, ut);
            }
        }

        // The sandbag line and the guns behind it, from money nothing else wants.
        void BotFortify(int lineY, int x0, int x1)
        {
            bool manned = Population >= Mathf.Min(PopCap - 4, 14 + wave * 7);
            if (!manned) return;
            for (int x = x0; x <= x1 && supply >= CostSandbag + 150 + botReserve; x++) TryPlaceQuiet(StructType.Sandbag, x, lineY);
            int nests = 0;
            foreach (var st in structures) if (st.type == StructType.Nest && !st.dead) nests++;
            if (nests < Mathf.Min(7, 2 + wave / 2) && supply >= CostNest + botReserve + 100)
                TryPlaceQuiet(StructType.Nest, x0 + 3 + (nests * 5) % (x1 - x0 - 4), lineY - 1);
        }

        // A spot for a building near the post: closest first, the south and the sides before the north where the line
        // stands, and never across the strip the troops hold behind the sandbags.
        bool BotSpot(SiteSpec s, out int bx, out int by, out int brot)
        {
            bx = by = brot = 0;
            int hx = city.hqX, hy = city.hqY;
            if (botRing == null)
            {
                botRing = new List<Vector2Int>();
                for (int dy = -22; dy <= 22; dy++)
                for (int dx = -22; dx <= 22; dx++)
                    if (dx * dx + dy * dy <= 22 * 22 && (dx * dx + dy * dy) >= 9) botRing.Add(new Vector2Int(dx, dy));
                botRing.Sort((a, b) => { int c = Score(a).CompareTo(Score(b)); return c != 0 ? c : a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x); });
            }
            var band = new RectInt(hx - 17, hy + 6, 35, 10);
            int tries = 0;
            foreach (var o in botRing)
            {
                int cx = hx + o.x, cy = hy + o.y;
                for (int r = 0; r < 4; r++)
                {
                    int rot = r == 3 ? 2 : r == 2 ? 3 : r;
                    SiteRect(s, cx, cy, rot, out int x0, out int y0, out int w, out int h);
                    if (new RectInt(x0, y0, w, h).Overlaps(band)) continue;
                    if (++tries > 2500) return false;
                    if (SiteProblem(s, cx, cy, rot, null, null, out bool poor) != null) continue;
                    bx = cx; by = cy; brot = rot;
                    return true;
                }
            }
            return false;
        }

        static float Score(Vector2Int o) { return Mathf.Sqrt(o.x * o.x + o.y * o.y) + (o.y > 3 ? 10f : 0f); }

        // No room: the standing house nearest the post comes down.
        void BotClearHouse()
        {
            Building best = null;
            float bd = 70f * 70f;
            foreach (var b in city.buildings)
            {
                if (b.destroyed || b.rubble || b.Charged || ChargeProblem(b) != null) continue;
                float d = (b.center - hq.pos).sqrMagnitude;
                if (d < bd) { bd = d; best = b; }
            }
            if (best != null && Do(Op.Charge, best.id)) BotLog("demolished a house " + (int)Mathf.Sqrt(bd) + " m out");
        }
    }
}
