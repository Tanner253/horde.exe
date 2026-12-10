using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    public enum Tech { None = -1, Weapons, Armour, Incendiary, Piercing, Plating, TwinGun, Gunship, Spectre }

    // One line of research: which building does it, what it costs, and what it does, in words.
    public class TechSpec
    {
        public Tech id;
        public StructType at;
        // Needs the building's Tech Annex (the truck research at a Motor Pool).
        public bool annex;
        // Weapons and armour go up a level at a time to Game.resTop; the rest are done once.
        public bool levels;
        // Another building that has to stand before it can start (the AC-130: a Helipad).
        public StructType needs = StructType.HQ;
        public string name, tag, line, gain;
        public int cost, icon;
        public float time;

        public static readonly TechSpec[] All =
        {
            new TechSpec { id = Tech.Weapons, at = StructType.Armory, levels = true, name = "Infantry Weapons", tag = "WEAPONS", icon = 0, gain = "+dmg",
                line = "Every soldier on foot does more damage: +12% a level to III, then +8% a level, up to X. Dearer each level past IV." },
            new TechSpec { id = Tech.Armour, at = StructType.Armory, levels = true, name = "Body Armour", tag = "ARMOUR", icon = 16, gain = "+health",
                line = "Every soldier on foot has more health: +12% a level to III, then +8% a level, up to X. Dearer each level past IV." },
            new TechSpec { id = Tech.Incendiary, at = StructType.Armory, name = "Incendiary Rounds", tag = "INCENDIARY", cost = 200, time = 50, icon = 6, gain = "burn",
                line = "Rifle and machine-gun hits set the infected burning for a second." },
            new TechSpec { id = Tech.Piercing, at = StructType.Armory, name = "Armour-Piercing Rounds", tag = "AP ROUNDS", cost = 200, time = 50, icon = 4, gain = "vs armour",
                line = "Rifle, machine-gun and sniper rounds go through armour: full damage to the armoured infected, and 25% more to brutes." },
            new TechSpec { id = Tech.Plating, at = StructType.Motor, annex = true, name = "Armour Plating", tag = "PLATING", cost = 150, time = 40, icon = 7, gain = "+40% hp",
                line = "Gun Trucks have 40% more health." },
            new TechSpec { id = Tech.TwinGun, at = StructType.Motor, annex = true, name = "Twin Gun", tag = "TWIN GUN", cost = 175, time = 45, icon = 3, gain = "+50% fire",
                line = "Gun Trucks fire 50% faster." },
            new TechSpec { id = Tech.Gunship, at = StructType.Comms, name = "Gunship Support", tag = "GUNSHIP", cost = 200, time = 45, icon = 19, gain = "call",
                line = "Unlocks the Gunship call on the SUPPORT tab: a helicopter hunts an area for half a minute." },
            new TechSpec { id = Tech.Spectre, at = StructType.Comms, needs = StructType.Helipad, name = "AC-130 Support", tag = "AC-130", cost = 300, time = 60, icon = 20, gain = "call",
                line = "Unlocks the AC-130 call on the SUPPORT tab: you take the gunner's seat for forty seconds." },
        };

        public static TechSpec Of(Tech t) { return All[(int)t]; }

        static readonly Dictionary<StructType, Tech[]> byPlace = new Dictionary<StructType, Tech[]>();

        // The research done at a kind of building, in the order its card shows them.
        public static Tech[] At(StructType t)
        {
            if (byPlace.TryGetValue(t, out Tech[] list)) return list;
            var l = new List<Tech>();
            foreach (var s in All) if (s.at == t) l.Add(s.id);
            return byPlace[t] = l.ToArray();
        }

        // I, II, III ... for the level a research reaches.
        static readonly string[] Roman = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
        public static string Numeral(int n) { return n >= 0 && n < Roman.Length ? Roman[n] : n.ToString(); }
    }

    // Research at your buildings: one at a time each, paid when started, cancelled for everything back.
    // What it has done applies to every unit at once, those already out and those still to come.
    public partial class Game
    {
        public readonly int[] techLevel = new int[8];
        public int didResearch;
        // Researches started this run, by kind (the NEXT line waits for Infantry Weapons I).
        public readonly int[] startedTech = new int[8];

        public int Level(Tech t) { return techLevel[(int)t]; }
        public bool Researched(Tech t) { return techLevel[(int)t] > 0; }

        static readonly int[] LevelCost = { 100, 175, 250 };
        static readonly float[] LevelTime = { 40, 55, 70 };
        // Weapons and armour stop at level resTop (0: no top), and from level V each costs resGrow times the one before
        // (0: the old 100 more a level). With a top every term on the player's side is bounded, so the horde's
        // compounding health must pass it (RUNS_MUST_END 6.4, item 3). Bots reach III today.
        public static int resTop = 10;
        public static float resGrow = 1.35f;

        // The price and time of the research that takes this line to a level (1 for the first).
        public int TechCost(Tech t, int level)
        {
            var sp = TechSpec.Of(t);
            if (!sp.levels) return sp.cost;
            if (level <= 3) return LevelCost[Mathf.Max(0, level - 1)];
            if (resGrow <= 0 || level <= 4) return 350 + 100 * (level - 4);
            return Mathf.RoundToInt(350f * Mathf.Pow(resGrow, level - 4) / 25f) * 25;
        }

        public bool AtTop(Tech t) { return TechSpec.Of(t).levels && resTop > 0 && techLevel[(int)t] >= resTop; }

        public float TechTime(Tech t, int level)
        {
            var sp = TechSpec.Of(t);
            if (!sp.levels) return sp.time;
            return level <= 3 ? LevelTime[Mathf.Max(0, level - 1)] : 80f;
        }

        // What the next press of this research buys: its level, price and time.
        public int NextLevel(Tech t) { return techLevel[(int)t] + 1; }
        public int NextCost(Tech t) { return TechCost(t, NextLevel(t)); }

        // Its name as a button says it: "WEAPONS II", or "INCENDIARY".
        public string TechLabel(Tech t, int level)
        {
            var sp = TechSpec.Of(t);
            return sp.levels ? sp.tag + " " + TechSpec.Numeral(level) : sp.tag;
        }

        public string TechName(Tech t, int level)
        {
            var sp = TechSpec.Of(t);
            return sp.levels ? sp.name + " " + TechSpec.Numeral(level) : sp.name;
        }

        // +12% a level to III, +8% a level after: 1.12, 1.24, 1.36, 1.44, 1.52 ...
        public static float Step(int level) { return 1f + 0.12f * Mathf.Min(level, 3) + 0.08f * Mathf.Max(0, level - 3); }

        // What the research done so far does to the numbers.
        public float WeaponMult { get { return Step(techLevel[(int)Tech.Weapons]); } }
        public float ArmourMult { get { return Step(techLevel[(int)Tech.Armour]); } }
        public float TruckHealth { get { return techLevel[(int)Tech.Plating] > 0 ? 1.4f : 1f; } }
        public float TruckFire { get { return techLevel[(int)Tech.TwinGun] > 0 ? 1.5f : 1f; } }
        public bool Incendiary { get { return techLevel[(int)Tech.Incendiary] > 0; } }
        public bool Piercing { get { return techLevel[(int)Tech.Piercing] > 0; } }

        // What one more level would do, in a few words for a button (its name says what goes up: "WEAPONS II").
        public string TechGain(Tech t)
        {
            var sp = TechSpec.Of(t);
            if (!sp.levels) return sp.gain;
            int now = Level(t);
            return "+" + Mathf.RoundToInt((Step(now + 1) - Step(now)) * 100f) + "%";
        }

        // The building where this line is being researched now, or null.
        public Structure ResearchingAt(Tech t)
        {
            foreach (var s in structures)
                if (s.works != null && !s.dead && s.works.research == t) return s;
            return null;
        }

        public float ResearchLeft(Works w)
        {
            return w.Researching ? Mathf.Max(0f, TechTime(w.research, w.researchLevel) - w.researchT) : 0f;
        }

        // Why this building cannot start this research now, or null. Supply is left to the button.
        public string ResearchProblem(Structure s, Tech t, bool brief)
        {
            var w = s.works;
            var sp = TechSpec.Of(t);
            if (w == null || s.dead || s.type != sp.at) return brief ? "NO" : "Not researched here";
            if (!w.Done) return brief ? "BUILDING" : w.spec.name + " is still being built";
            if (!sp.levels && Researched(t)) return brief ? "DONE" : sp.name + " is done";
            if (AtTop(t)) return brief ? "TOP" : sp.name + " is at its top level";
            if (w.research == t) return brief ? Mathf.CeilToInt(ResearchLeft(w)) + " s" : TechName(t, w.researchLevel) + ": " + Mathf.CeilToInt(ResearchLeft(w)) + " s to go";
            var other = ResearchingAt(t);
            if (other != null) return brief ? "ELSEWHERE" : sp.name + " is being researched at your other " + other.works.spec.name;
            if (sp.annex && !w.Has(AddOn.Annex))
            {
                if (w.addon == AddOn.Annex && w.AddonRising) return brief ? "ANNEX " + Mathf.CeilToInt((1f - w.addonBuilt) * AddOnSpec.Annex.time) + "s" : "Tech Annex still being built: " + Mathf.CeilToInt((1f - w.addonBuilt) * AddOnSpec.Annex.time) + " s";
                if (brief) return "ANNEX";
                return w.addon == AddOn.Bay ? "Needs a Tech Annex: this one has a Double Bay (swap it on this card)" : "Needs a Tech Annex: add one on this card";
            }
            if (sp.needs != StructType.HQ && !Done(sp.needs))
                return brief ? MissingSite(sp.needs, true) : Way(sp.needs);
            if (w.Researching) return brief ? "BUSY" : "One research at a time here: " + TechName(w.research, w.researchLevel) + " has " + Mathf.CeilToInt(ResearchLeft(w)) + " s to go";
            return null;
        }

        public bool StartResearch(Structure s, Tech t)
        {
            if (state != GameState.Playing || s == null || s.works == null) return false;
            string why = ResearchProblem(s, t, false);
            if (why != null) { Refuse(why); return false; }
            int level = NextLevel(t), price = TechCost(t, level);
            if (!Spend(price, Sink.Research)) return false;
            var w = s.works;
            w.research = t;
            w.researchLevel = level;
            w.researchT = 0;
            w.researchPaid = price;
            didResearch++;
            startedTech[(int)t]++;
            sfx.Ui(sfx.buy, 0.5f, 1.05f);
            hud.Toast("Researching " + TechName(t, level) + ": " + Mathf.RoundToInt(TechTime(t, level)) + " s");
            return true;
        }

        // Stop it: everything paid comes back.
        public void CancelResearch(Structure s)
        {
            var w = s != null ? s.works : null;
            if (w == null || !w.Researching) return;
            string name = TechName(w.research, w.researchLevel);
            Earn(w.researchPaid, Source.Refund);
            w.research = Tech.None;
            w.researchT = 0;
            w.researchPaid = 0;
            sfx.Ui(sfx.click, 0.5f, 0.8f);
            hud.Toast(name + " cancelled: " + "all back");
        }

        // The building is lost, sold or its Annex swapped: what was paid for research there comes back.
        void RefundResearch(Structure s, bool say)
        {
            var w = s.works;
            if (w == null || !w.Researching) return;
            string name = TechName(w.research, w.researchLevel);
            Earn(w.researchPaid, Source.Refund);
            w.research = Tech.None;
            w.researchT = 0;
            w.researchPaid = 0;
            if (say) hud.Toast(name + " research stopped, all back: it needs the Tech Annex");
        }

        void TickResearch(Structure s, float dt)
        {
            var w = s.works;
            w.researchT += dt;
            if (w.researchT < TechTime(w.research, w.researchLevel)) return;
            var t = w.research;
            int level = w.researchLevel;
            techLevel[(int)t] = Mathf.Max(techLevel[(int)t], level);
            w.research = Tech.None;
            w.researchT = 0;
            w.researchPaid = 0;
            sfx.Ui(sfx.buy, 0.55f, 1.3f);
            hud.Toast("Research complete: " + TechName(t, level) + ". " + TechDone(t));
            sfx.Say("researched", 4f, false);
            hud.Unlocked(s);
        }

        // What a finished research has done, as the toast says it.
        string TechDone(Tech t)
        {
            switch (t)
            {
                case Tech.Weapons: return "Soldiers on foot +" + Mathf.RoundToInt((WeaponMult - 1f) * 100f) + "% damage";
                case Tech.Armour: return "Soldiers on foot +" + Mathf.RoundToInt((ArmourMult - 1f) * 100f) + "% health";
                case Tech.Gunship: return "The Gunship call is on the SUPPORT tab";
                case Tech.Spectre: return "The AC-130 call is on the SUPPORT tab";
            }
            return TechSpec.Of(t).line;
        }

        // ---- the support calls: what each one waits for -------------------------------------------

        // Why a call cannot be made yet, or null. The Airstrike needs a Comms Tower standing; the Gunship and the
        // AC-130 its research as well (done research is kept, but the tower must stand to call it in).
        public string CallNeeds(OrderMode m, bool brief)
        {
            if (Classic) return null;
            Tech t = m == OrderMode.Gunship ? Tech.Gunship : m == OrderMode.Spectre ? Tech.Spectre : Tech.None;
            bool comms = Done(StructType.Comms);
            if (t == Tech.None) return comms ? null : brief ? MissingSite(StructType.Comms, true) : Way(StructType.Comms);
            var sp = TechSpec.Of(t);
            if (!comms)
            {
                if (brief) return MissingSite(StructType.Comms, true);
                if (Researched(t)) return Way(StructType.Comms);
                return "Needs " + Missing(StructType.Comms, t == Tech.Spectre ? StructType.Helipad : StructType.Comms) + ", then " + sp.name + " research at the tower"
                    + (!Done(StructType.Barracks) ? ". A Comms Tower needs a Barracks first"
                    : t == Tech.Spectre && !Done(StructType.Motor) && !Done(StructType.Helipad) ? ". A Helipad needs a Motor Pool first" : "");
            }
            if (Researched(t)) return null;
            var at = ResearchingAt(t);
            if (at != null)
            {
                int left = Mathf.CeilToInt(ResearchLeft(at.works));
                return brief ? "RES " + left + "s" : sp.name + " research: " + left + " s to go";
            }
            if (t == Tech.Spectre && !Done(StructType.Helipad))
                return brief ? MissingSite(StructType.Helipad, true) : Way(StructType.Helipad) + ", then AC-130 Support research at the Comms Tower";
            return brief ? "RESEARCH" : "Research " + sp.name + " at the Comms Tower (" + sp.cost + " supply, " + Mathf.RoundToInt(sp.time) + " s)";
        }

        // "a Comms Tower and a Helipad (going up)": the ones of these not yet standing, with how they stand.
        string Missing(StructType a, StructType b)
        {
            var parts = new List<string>();
            foreach (var t in a == b ? new[] { a } : new[] { a, b })
            {
                if (Done(t)) continue;
                string n = SiteSpec.Of(t).name;
                parts.Add((n.StartsWith("A") ? "an " : "a ") + n + (Rising(t) >= 0 ? " (going up)" : lostKind.Contains(t) ? " (yours was destroyed)" : ""));
            }
            return string.Join(" and ", parts);
        }

        // A finished building of a kind that does research and is idle, nearest the post, or else any of that kind.
        public Structure ResearchSite(StructType t)
        {
            Structure any = null;
            foreach (var s in structures)
            {
                if (s.type != t || s.dead || s.works == null || !s.works.Done) continue;
                if (!s.works.Researching) return s;
                if (any == null) any = s;
            }
            return any;
        }
    }
}
