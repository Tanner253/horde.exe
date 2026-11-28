using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // The draft after every wave: three offers, take one. Everything they change is a number here.
    public class Upgrades
    {
        public class Offer
        {
            public string name, text;
            public int icon, max = 1, rare;   // 0 common, 1 rare, 2 elite, 3 a bargain: something given, something taken
            public Action<Upgrades> take;
            public Func<Upgrades, bool> when;
        }

        public readonly float[] damage = new float[16], reach = new float[16];
        public float reload = 1f, health = 1f, speed = 1f, cost = 1f, killPay = 1f, bags = 1f, blast = 1f, strikeCd = 1f, door = 1f, regen, fire = 1f;
        public int pop, riflePierce, strikes = 8;
        public bool slugs, tracers, safe, chain, lastMan;
        public float station = 40f, slug25 = 1f, bofors = 1f, autoload = 1f, spectreCost = 1f, horde = 1f, income, roof = 1f, guns = 1f, strikeCost = 1f;
        readonly Dictionary<string, int> taken = new Dictionary<string, int>();
        public readonly List<string> list = new List<string>();

        public Upgrades()
        {
            for (int i = 0; i < damage.Length; i++) damage[i] = reach[i] = 1f;
        }

        void Dmg(float k, params UnitType[] ts) { foreach (var t in ts) damage[(int)t] *= k; }

        void DmgAll(float k) { for (int i = 0; i < damage.Length; i++) damage[i] *= k; }

        static readonly Offer[] All =
        {
            new Offer { name = "Match Ammunition", text = "Rifle rounds hit 40% harder.", icon = 0, max = 2, take = u => u.Dmg(1.4f, UnitType.Rifle) },
            new Offer { name = "Penetrators", text = "Rifle rounds go through one more body.", icon = 0, max = 2, take = u => u.riflePierce++ },
            new Offer { name = "Extended Magazines", text = "Everyone reloads a third faster.", icon = 1, max = 2, take = u => u.reload *= 0.67f },
            new Offer { name = "Adrenaline", text = "All troops move 25% faster.", icon = 1, take = u => u.speed *= 1.25f },
            new Offer { name = "Dragon's Breath", text = "Shotgun shells set what they hit alight.", icon = 2, take = u => u.slugs = true },
            new Offer { name = "Choke Tubes", text = "Breachers reach 4 m further and hit 25% harder.", icon = 2, take = u => { u.reach[(int)UnitType.Breacher] *= 1.4f; u.Dmg(1.25f, UnitType.Breacher); } },
            new Offer { name = "Belt Feed", text = "Machine gunners and trucks hit 35% harder.", icon = 3, max = 2, take = u => u.Dmg(1.35f, UnitType.Gunner, UnitType.Humvee) },
            new Offer { name = "Raufoss Rounds", text = "Sniper rounds burst where they land.", icon = 4, take = u => u.tracers = true },
            new Offer { name = "Spotters", text = "Snipers see 30% further.", icon = 4, take = u => u.reach[(int)UnitType.Sniper] *= 1.3f },
            new Offer { name = "High Explosive", text = "Grenades and shells blast 35% wider.", icon = 5, max = 2, take = u => u.blast *= 1.35f },
            new Offer { name = "Thickened Fuel", text = "Flamethrowers reach 4 m further and burn longer.", icon = 6, take = u => { u.reach[(int)UnitType.Flamer] *= 1.38f; u.fire *= 1.6f; } },
            new Offer { name = "Ceramic Plates", text = "All troops have 35% more health.", icon = 7, max = 2, take = u => u.health *= 1.35f },
            new Offer { name = "Field Dressings", text = "Troops slowly heal when nothing is near.", icon = 7, take = u => u.regen += 4f },
            new Offer { name = "Conscription", text = "Ten more places in the force.", icon = 16, max = 4, take = u => u.pop += 10 },
            new Offer { name = "Supply Line", text = "Recruits cost 20% less.", icon = 15, max = 2, take = u => u.cost *= 0.8f },
            new Offer { name = "Bounty", text = "Kills pay half as much again.", icon = 15, max = 2, take = u => u.killPay *= 1.5f },
            new Offer { name = "Reinforced Sandbags", text = "Barricades, wire and nests take twice the punishment.", icon = 9, max = 2, take = u => u.bags *= 0.5f },
            new Offer { name = "Barred Doors", text = "Doors of buildings you hold last twice as long.", icon = 14, take = u => u.door *= 0.5f },
            new Offer { name = "Forward Air Controller", text = "Airstrikes and gunships return 40% sooner.", icon = 12, take = u => u.strikeCd *= 0.6f },
            new Offer { name = "Carpet", text = "Airstrikes drop five more bombs.", icon = 12, take = u => u.strikes += 5 },
            new Offer { name = "Salvage Crews", text = "One more supply every second.", icon = 15, max = 3, take = u => u.income += 1f },
            new Offer { name = "Heavy Barrels", text = "Nests and base guns hit 50% harder.", icon = 10, max = 2, take = u => u.guns *= 1.5f },
            new Offer { name = "Door Gunner", text = "Helicopters hit 45% harder.", icon = 18, max = 2, take = u => u.Dmg(1.45f, UnitType.Heli) },
            new Offer { name = "Submachine Drills", text = "Assault teams hit 35% harder.", icon = 1, max = 2, take = u => u.Dmg(1.35f, UnitType.Assault) },
            // rare
            new Offer { name = "Loiter Tanks", text = "The AC-130 stays 20 seconds longer.", icon = 20, rare = 1, max = 2, take = u => u.station += 20f },
            new Offer { name = "Autoloader", text = "The AC-130 reloads its 105 nearly twice as fast.", icon = 20, rare = 1, take = u => u.autoload *= 0.55f },
            new Offer { name = "Twin Bofors", text = "AC-130: twice the 40 mm shells, fired faster.", icon = 20, rare = 1, take = u => u.bofors *= 2f },
            new Offer { name = "Depleted Uranium", text = "AC-130: 25 mm hits 45% harder and wider.", icon = 20, rare = 1, take = u => u.slug25 *= 1.45f },
            new Offer { name = "Overwatch", text = "Men on roofs hit 50% harder and see 25% further.", icon = 13, rare = 1, take = u => u.roof *= 1.5f },
            new Offer { name = "Deep Reserves", text = "Twenty more places in the force.", icon = 16, rare = 1, max = 2, take = u => u.pop += 20 },
            new Offer { name = "Fuel Contract", text = "Calling the AC-130 costs half.", icon = 20, rare = 1, take = u => u.spectreCost *= 0.5f },
            // elite
            new Offer { name = "Danger Close", text = "Your own bombs and shells no longer hurt your men.", icon = 12, rare = 2, take = u => u.safe = true },
            new Offer { name = "Chain Reaction", text = "One kill in thirty bursts and takes its neighbours with it.", icon = 6, rare = 2, take = u => u.chain = true },
            new Offer { name = "Last Stand", text = "With ten soldiers or fewer left, everyone hits twice as hard.", icon = 0, rare = 2, take = u => u.lastMan = true },
            new Offer { name = "Elite Training", text = "Everyone hits 25% harder.", icon = 0, rare = 2, max = 2, take = u => u.DmgAll(1.25f) },
            // bargains
            new Offer { name = "Glass Cannons", text = "Everyone hits 60% harder. Everyone has 40% less health.", icon = 3, rare = 3, take = u => { u.DmgAll(1.6f); u.health *= 0.6f; } },
            new Offer { name = "Blood Money", text = "Kills pay double. Waves are 25% larger, for good.", icon = 15, rare = 3, take = u => { u.killPay *= 2f; u.horde *= 1.25f; } },
            new Offer { name = "Air War", text = "Every call-in returns twice as fast. All of them cost 40% more.", icon = 19, rare = 3, take = u => { u.strikeCd *= 0.5f; u.strikeCost *= 1.4f; } },
            new Offer { name = "Skeleton Crew", text = "Recruits cost half. Fifteen fewer places in the force.", icon = 16, rare = 3, take = u => { u.cost *= 0.5f; u.pop -= 15; } }
        };

        public List<Offer> Draw(int n)
        {
            var pool = new List<Offer>();
            foreach (var o in All)
                if ((!taken.TryGetValue(o.name, out int k) || k < o.max) && (o.when == null || o.when(this))) pool.Add(o);
            var pick = new List<Offer>();
            while (pick.Count < n && pool.Count > 0)
            {
                // Six in ten common, a quarter rare, the rest elites and bargains.
                float roll = UnityEngine.Random.value;
                int rare = roll < 0.58f ? 0 : roll < 0.83f ? 1 : roll < 0.91f ? 2 : 3;
                var of = pool.FindAll(o => o.rare == rare);
                if (of.Count == 0) of = pool;
                int i = pool.IndexOf(of[UnityEngine.Random.Range(0, of.Count)]);
                pick.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return pick;
        }

        public void Take(Offer o)
        {
            taken.TryGetValue(o.name, out int k);
            taken[o.name] = k + 1;
            list.Add(o.name);
            o.take(this);
        }
    }
}
