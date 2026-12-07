using UnityEngine;

namespace Horde
{
    // What carries over from one run to the next: commendations earned by how far it got, spent between runs on
    // small permanent advantages.
    public static class Meta
    {
        public class Perk
        {
            public string key, name, text;
            public int max, price;
            public int Rank { get { return PlayerPrefs.GetInt("perk_" + key, 0); } }
            public int Cost { get { return price * (Rank + 1); } }
            public bool Full { get { return Rank >= max; } }
        }

        public static readonly Perk[] Perks =
        {
            new Perk { key = "stock", name = "Stockpile", text = "+100 supply at the start", max = 4, price = 8 },
            new Perk { key = "vets", name = "Veterans", text = "All troops hit 5% harder", max = 4, price = 12 },
            new Perk { key = "kit", name = "Better Plates", text = "All troops have 8% more health", max = 3, price = 10 },
            new Perk { key = "beds", name = "Barracks", text = "+4 places in the force", max = 4, price = 10 },
            new Perk { key = "quarter", name = "Quartermaster", text = "Recruits cost 4% less", max = 3, price = 12 },
            new Perk { key = "look", name = "Second Look", text = "One free reroll in each draft", max = 2, price = 25 }
        };

        public static int Purse { get { return PlayerPrefs.GetInt("commendations", 0); } private set { PlayerPrefs.SetInt("commendations", value); } }
        public static int BestWave { get { return PlayerPrefs.GetInt("bestWave", 0); } }
        static int Rank(string key) { return PlayerPrefs.GetInt("perk_" + key, 0); }
        public static int FreeRerolls { get { return Bench.Running ? 0 : Rank("look"); } }

        public static bool Buy(Perk p)
        {
            if (p.Full || Purse < p.Cost) return false;
            Purse -= p.Cost;
            PlayerPrefs.SetInt("perk_" + p.key, p.Rank + 1);
            PlayerPrefs.Save();
            return true;
        }

        public static void Apply(Game g)
        {
            // Balance runs measure the game as a new player meets it.
            if (Bench.Running) return;
            g.Earn(100 * Rank("stock"), Source.Start);
            g.up.pop += 4 * Rank("beds");
            g.up.health *= 1f + 0.08f * Rank("kit");
            g.up.cost *= 1f - 0.04f * Rank("quarter");
            for (int i = 0; i < g.up.damage.Length; i++) g.up.damage[i] *= 1f + 0.05f * Rank("vets");
        }

        // Two for every wave reached and one for every five hundred killed.
        public static int Award(Game g)
        {
            if (Bench.Running || g.autopilot) return 0;
            int n = g.wave * 2 + g.horde.kills / 500;
            Purse += n;
            if (g.wave > BestWave) PlayerPrefs.SetInt("bestWave", g.wave);
            PlayerPrefs.Save();
            return n;
        }
    }
}
