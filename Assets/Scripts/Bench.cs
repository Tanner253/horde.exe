using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Horde
{
    // Measures what each purchase is worth, outside the Editor:
    //   HORDE.exe -batchmode -nographics -bench out.csv     equal supply of each type against the same rising horde
    //   HORDE.exe -batchmode -nographics -auto out.txt [n]  the autopilot plays n runs
    // Time steps are fixed, so the result does not depend on how fast the machine renders.
    public class Bench : MonoBehaviour
    {
        public static bool On, Blind, Running;

        struct Trial { public string name; public UnitType[] mix; public int budget, seed; public bool hard; public string call; }

        const int Budget = 900;
        int only;
        readonly List<Trial> trials = new List<Trial>();
        Game game;
        string file;
        int at = -1, runs, spawned, bought, killsAt, killsTrial;
        float t, carry, killTime;
        bool auto, called;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
            {
                if (a[i] != "-bench" && a[i] != "-auto") continue;
                var b = new GameObject("Bench").AddComponent<Bench>();
                DontDestroyOnLoad(b.gameObject);
                b.file = a[i + 1];
                b.auto = a[i] == "-auto";
                b.runs = 1;
                if (b.auto && i + 2 < a.Length && int.TryParse(a[i + 2], out int n)) b.runs = b.only = n;
                if (!b.auto && i + 2 < a.Length && int.TryParse(a[i + 2], out int sd)) b.only = sd;
                // Numbers to try without rebuilding: lines like  Sniper.damage=220  or  Nest.cost=160
                for (int j = 0; j < a.Length - 1; j++)
                {
                    if (a[j] == "-tune") b.Tune(File.ReadAllLines(a[j + 1]));
                    if (a[j] == "-trials") b.names = a[j + 1];
                }
                b.Plan();
                return;
            }
        }

        string names;

        void Tune(string[] lines)
        {
            foreach (var l in lines)
            {
                var p = l.Split('.', '=');
                if (p.Length < 3) continue;
                float v = float.Parse(l.Substring(l.IndexOf('=') + 1), System.Globalization.CultureInfo.InvariantCulture);
                if (p[0] == "Game") { typeof(Game).GetField(p[1]).SetValue(null, v); continue; }
                if (p[0] == "Nest") { if (p[1] == "cost") Game.CostNest = (int)v; else Game.nestDamage = v; continue; }
                var spec = UnitSpec.Of((UnitType)System.Enum.Parse(typeof(UnitType), p[0]));
                var f = typeof(UnitSpec).GetField(p[1]);
                f.SetValue(spec, f.FieldType == typeof(int) ? (object)(int)v : v);
            }
        }

        void Plan()
        {
            Running = true;
            AudioListener.volume = 0;
            QualitySettings.vSyncCount = 0;
            On = !auto;
            Blind = Application.isBatchMode;
            if (auto) return;
            foreach (bool hard in new[] { false, true })
            for (int seed = 1; seed <= 3; seed++)
            {
                if (only > 0 && seed != only) continue;
                for (int u = 0; u < UnitSpec.Count; u++)
                    if ((UnitType)u != UnitType.Medic) trials.Add(new Trial { name = UnitSpec.All[u].name, mix = new[] { (UnitType)u }, budget = Budget, seed = seed, hard = hard });
                trials.Add(new Trial { name = "Rifles + medics", mix = new[] { UnitType.Rifle, UnitType.Rifle, UnitType.Rifle, UnitType.Rifle, UnitType.Medic }, budget = Budget, seed = seed, hard = hard });
                trials.Add(new Trial { name = "Nests", mix = new UnitType[0], budget = Budget, seed = seed, hard = hard, call = "nest" });
            }
            foreach (var c in new[] { "strike", "gunship", "ac130" })
            for (int seed = 1; seed <= 3; seed++) if (only == 0 || seed == only) trials.Add(new Trial { name = c, mix = new UnitType[0], seed = seed, call = c });
            if (names != null) trials.RemoveAll(x => System.Array.IndexOf(names.Split(','), x.name) < 0);
            File.WriteAllText(file, "trial,hard,seed,spent,units,kills,seconds,kills_per_100_supply,kills_per_unit\n");
        }

        void Update()
        {
            Application.targetFrameRate = -1;
            Time.captureDeltaTime = 1f / 30f;
            if (game == null) game = FindFirstObjectByType<Game>();
            if (game == null) return;
            if (auto) Auto(); else Run();
        }

        void Auto()
        {
            if (game.state == GameState.Title)
            {
                Random.InitState(1000 + runs);
                game.StartRun();
                game.autopilot = true;
            }
            if (game.state == GameState.Playing && game.offers.Count > 0) game.TakeOffer(Random.Range(0, 3));
            if (game.state != GameState.Ended && game.elapsed < 3600f) return;
            File.AppendAllText(file, string.Join("\n", game.runLog) + "\n--- end of run, wave " + game.wave + " at " + (int)game.elapsed + " s\n");
            if (--runs <= 0) { Quit(); return; }
            game = null;
            UnityEngine.SceneManagement.SceneManager.LoadScene(0);
        }

        void Quit()
        {
            enabled = false;
            Application.Quit();
        }

        void Run()
        {
            game.waveTimer = 1e6f;
            game.hq.hp = game.hq.maxHp;
            if (at < 0)
            {
                if (game.state == GameState.Title) game.StartRun();
                Next();
                return;
            }
            float dt = Time.deltaTime;
            t += dt;
            var tr = trials[at];
            Vector3 h = game.hq.pos;
            if (tr.budget == 0)
            {
                // A support call onto a crowd crossing the park, nobody else shooting.
                if (!called && t > 4f)
                {
                    called = true;
                    killsTrial = game.horde.kills;
                    game.supply = 100000;
                    game.airstrikeReady = game.gunshipReady = game.spectreReady = 0;
                    Vector3 spot = h + new Vector3(0, 0, 45f);
                    game.Thickest(spot, 0, 25f, out spot);
                    if (tr.call == "strike") game.CallAirstrike(spot, false);
                    else if (tr.call == "gunship") game.CallGunship(spot);
                    else game.CallSpectre(spot);
                }
                Flow(dt, 30f, h, tr.hard);
                if (t > (tr.call == "strike" ? 24f : 52f))
                {
                    int cost = tr.call == "strike" ? Game.CostAirstrike : tr.call == "gunship" ? Game.CostGunship : Game.CostSpectre;
                    Log(tr, cost, 0);
                    Next();
                }
                return;
            }
            // Pressure rises until the line breaks.
            Flow(dt, 6f + t * 0.55f, h, tr.hard);
            if (t < 0.2f) return;
            int alive = 0;
            foreach (var u in game.units) if (!u.dead) alive++;
            if (tr.call == "nest") foreach (var s in game.structures) if (s.type == StructType.Nest && !s.dead) alive++;
            bool through = false;
            int inside = 0;
            for (int i = 0; i < game.horde.count && !through; i++)
                if (game.horde.pz[i] < h.z + 5f && Mathf.Abs(game.horde.px[i] - h.x) < 30f && ++inside > 40) through = true;
            if (alive > 0 && !through && t < 300f) return;
            Log(tr, bought, spawned);
            Next();
        }

        void Flow(float dt, float rate, Vector3 h, bool hard)
        {
            carry += rate * dt;
            while (carry >= 1f)
            {
                carry -= 1f;
                float roll = Random.value, hp = 58f;
                int what = ZombieHorde.Plain;
                float size = 1f, sp = Random.Range(2.2f, 4.6f);
                if (hard)
                {
                    if (roll < 0.14f) { what = ZombieHorde.Armoured; hp *= 1.6f; }
                    else if (roll < 0.17f) { what = ZombieHorde.Bloater; hp *= 3f; }
                    else if (roll < 0.185f) { what = ZombieHorde.Screamer; hp *= 2.5f; }
                    else if (roll < 0.215f) { what = ZombieHorde.Thrower; hp *= 2f; }
                    else if (roll < 0.225f) { size = 1.65f; hp *= 16f; sp = 1.7f; }
                }
                game.horde.Spawn(h.x + Random.Range(-18f, 18f), h.z + Random.Range(58f, 64f), hp, sp, size, what);
            }
        }

        void Log(Trial tr, int cost, int n)
        {
            int k = game.horde.kills - killsTrial;
            File.AppendAllText(file, tr.name + "," + (tr.hard ? 1 : 0) + "," + tr.seed + "," + cost + "," + n + "," + k + "," + t.ToString("F1") + "," + (k * 100f / Mathf.Max(1, cost)).ToString("F1") + "," + (n > 0 ? (k / (float)n).ToString("F1") : "") + "\n");
        }

        void Next()
        {
            at++;
            if (game.spectre != null) game.spectre.End();
            foreach (var g in FindObjectsByType<Gunship>(FindObjectsSortMode.None)) Destroy(g.gameObject);
            if (at >= trials.Count) { Quit(); return; }
            var tr = trials[at];
            Random.InitState(7919 * tr.seed);
            foreach (var u in game.units.ToArray()) u.Discharge();
            game.units.Clear();
            game.horde.Wipe();
            foreach (var s in game.structures.ToArray()) if (s != game.hq) game.DamageStructure(s, 1e7f);
            t = 0; carry = 0; spawned = 0; bought = 0; called = false;
            Vector3 h = game.hq.pos;
            if (tr.call == "nest")
            {
                int n = tr.budget / Game.CostNest;
                game.supply = 100000;
                for (int i = 0; i < n; i++)
                    if (game.TryPlace(StructType.Nest, MapGrid.CX(h.x) + (i - n / 2) * 2, MapGrid.CY(h.z) + 8)) { spawned++; bought += Game.CostNest; }
            }
            else if (tr.mix.Length > 0)
            {
                // Share the budget over the mix, whole squads only; what was really spent is what is divided by.
                var list = new List<UnitType>();
                float share = tr.budget / (float)tr.mix.Length;
                var want = new Dictionary<UnitType, float>();
                foreach (var m in tr.mix) want[m] = (want.TryGetValue(m, out float v) ? v : 0) + share;
                foreach (var kv in want)
                {
                    var sp = UnitSpec.Of(kv.Key);
                    int squads = Mathf.Max(1, Mathf.RoundToInt(kv.Value / sp.cost));
                    bought += squads * sp.cost;
                    for (int i = 0; i < squads * sp.squad; i++) list.Add(kv.Key);
                }
                for (int i = 0; i < list.Count; i++)
                {
                    bool big = list[i] >= UnitType.Humvee;
                    int row = big ? 4 : 14;
                    float gap = big ? 6f : 1.9f;
                    Vector3 p = h + new Vector3((i % row - (Mathf.Min(row, list.Count) - 1) * 0.5f) * gap, 0, 18f - i / row * (list[i] == UnitType.Medic ? 4f : 1.8f));
                    var u = game.SpawnUnit(list[i], p);
                    u.MoveTo(p, 0f);
                }
                spawned = list.Count;
            }
            killsTrial = game.horde.kills;
        }
    }
}
