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
            public int icon, max = 1;
            public Action<Upgrades> take;
            public Func<Upgrades, bool> when;
        }

        public readonly float[] damage = new float[16], reach = new float[16];
        public float reload = 1f, health = 1f, speed = 1f, cost = 1f, killPay = 1f, bags = 1f, blast = 1f, strikeCd = 1f, door = 1f, regen, fire = 1f;
        public int pop, riflePierce, strikes = 8;
        public bool slugs, tracers;
        readonly Dictionary<string, int> taken = new Dictionary<string, int>();
        public readonly List<string> list = new List<string>();

        public Upgrades()
        {
            for (int i = 0; i < damage.Length; i++) damage[i] = reach[i] = 1f;
        }

        void Dmg(float k, params UnitType[] ts) { foreach (var t in ts) damage[(int)t] *= k; }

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
            new Offer { name = "Carpet", text = "Airstrikes drop five more bombs.", icon = 12, take = u => u.strikes += 5 }
        };

        public List<Offer> Draw(int n)
        {
            var pool = new List<Offer>();
            foreach (var o in All)
                if ((!taken.TryGetValue(o.name, out int k) || k < o.max) && (o.when == null || o.when(this))) pool.Add(o);
            var pick = new List<Offer>();
            while (pick.Count < n && pool.Count > 0)
            {
                int i = UnityEngine.Random.Range(0, pool.Count);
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
