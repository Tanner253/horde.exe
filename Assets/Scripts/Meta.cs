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
            new Perk { key = "stock", name = L.N("Stockpile"), text = L.N("+50 supply at the start"), max = 4, price = 8 },
            new Perk { key = "vets", name = L.N("Veterans"), text = L.N("All troops hit 3% harder"), max = 4, price = 12 },
            new Perk { key = "kit", name = L.N("Better Plates"), text = L.N("All troops have 5% more health"), max = 3, price = 10 },
            new Perk { key = "beds", name = L.N("Barracks"), text = L.N("+2 places in the force"), max = 4, price = 10 },
            new Perk { key = "quarter", name = L.N("Quartermaster"), text = L.N("Recruits cost 4% less"), max = 3, price = 12 },
            new Perk { key = "look", name = L.N("Second Look"), text = L.N("One free reroll in each draft"), max = 2, price = 25 }
        };

        public static int Purse { get { return PlayerPrefs.GetInt("commendations", 0); } private set { PlayerPrefs.SetInt("commendations", value); } }
        public static int BestWave { get { return PlayerPrefs.GetInt("bestWave", 0); } }
        static int Rank(string key) { return PlayerPrefs.GetInt("perk_" + key, 0); }
        public static int FreeRerolls { get { return Bench.Running ? 0 : Rank("look"); } }

        // The ranks a run starts with, one digit a perk in the order above ("-" when none apply), for its run line:
        // with the seed they decide how the run begins.
        public static string Ranks()
        {
            if (Bench.Running) return "-";
            var s = new System.Text.StringBuilder(Perks.Length);
            foreach (var p in Perks) s.Append(p.Rank);
            return s.ToString();
        }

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
            g.Earn(50 * Rank("stock"), Source.Start);
            g.up.pop += 2 * Rank("beds");
            g.up.health *= 1f + 0.05f * Rank("kit");
            g.up.cost *= 1f - 0.04f * Rank("quarter");
            for (int i = 0; i < g.up.damage.Length; i++) g.up.damage[i] *= 1f + 0.03f * Rank("vets");
        }

        // Two for every wave reached and one for every five hundred killed.
        public static int Worth(Game g) { return Bench.Running || g.autopilot ? 0 : g.wave * 2 + g.horde.kills / 500; }

        public static int Award(Game g)
        {
            // A replay is the server's check of someone else's run: nothing of it is kept here.
            if (Bench.Running || g.autopilot || g.mode == Mode.Replay) return 0;
            int n = Worth(g);
            Purse += n;
            if (g.wave > BestWave) PlayerPrefs.SetInt("bestWave", g.wave);
            PlayerPrefs.Save();
            return n;
        }
    }
}
