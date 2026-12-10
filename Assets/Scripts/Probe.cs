using System.Globalization;
using UnityEngine;

namespace Horde
{
    // Measures the web build from inside a real browser. Only there when the address ends in ?probe; the page
    // then drives it with unityInstance.SendMessage("Probe", ...) and reads the [probe] lines in the console.
    public class Probe : MonoBehaviour
    {
        Game game;
        float worst, sum, tick, draw, step, since;
        int frames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer || !Application.absoluteURL.Contains("?probe")) return;
            DontDestroyOnLoad(new GameObject("Probe", typeof(Probe)));
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Exception) Say("EXCEPTION " + m + " " + s.Replace("\n", " | ")); };
            Say("ready " + SystemInfo.graphicsDeviceName + " " + SystemInfo.graphicsDeviceVersion + " halfFloat " + SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf) + " instancing " + SystemInfo.supportsInstancing);
        }

        static void Say(string s) { Debug.Log("[probe] " + s); }

        void Update()
        {
            if (game == null) game = FindFirstObjectByType<Game>();
            float dt = Time.unscaledDeltaTime;
            if (game == null) return;
            // Not in a ranked run or a replay: what it can do (supply, health, waves) is not for those.
            if (game.mode == Mode.Ranked || game.mode == Mode.Replay) { Say("off: " + game.mode); Destroy(gameObject); return; }
            frames++;
            sum += dt;
            worst = Mathf.Max(worst, dt);
            tick += game.horde.msTick;
            draw += game.horde.msDraw;
            step += game.msStep;
        }

        public void Begin()
        {
            game.StartRun();
            game.waveTimer = 1e6f;
            game.Earn(20000 - game.supply, Source.Debug);
            foreach (var u in game.units) u.hp = u.maxHp = 1e6f;
            game.hq.hp = game.hq.maxHp = 1e7f;
            Say("began, units " + game.units.Count);
        }

        public void Cap(string n) { Game.HordeCap = int.Parse(n, CultureInfo.InvariantCulture); }

        // A crowd with health enough to last while it is measured.
        public void Spawn(string n)
        {
            int want = int.Parse(n, CultureInfo.InvariantCulture), made = 0;
            Vector3 h = game.hq.pos;
            for (int k = 0; k < want * 6 && made < want; k++)
            {
                Vector3 p = h + new Vector3(Rng.Sim.Range(-60f, 60f), 0, Rng.Sim.Range(26f, 95f));
                if (game.grid.solid[MapGrid.CY(p.z) * MapGrid.N + MapGrid.CX(p.x)] != MapGrid.Open) continue;
                if (game.horde.Spawn(p.x, p.z, 1e5f, Rng.Sim.Range(2.2f, 4f))) made++;
            }
            Say("spawned " + made + ", horde " + game.horde.count);
        }

        public void Wipe() { game.horde.Wipe(); }
        public void View(string d) { float f = float.Parse(d, CultureInfo.InvariantCulture); game.rig.Focus(game.hq.pos + new Vector3(0, 0, 24f), f); game.rig.distance = f; }
        public void Buy(string t) { game.Buy((UnitType)System.Enum.Parse(typeof(UnitType), t)); Say("units " + game.units.Count); }
        public void Spectre() { game.Earn(5000, Source.Debug); game.spectreReady = 0; Say("ac130 " + game.CallSpectre(game.hq.pos + new Vector3(0, 0, 34f), game.rig.yaw)); }
        public void Boom() { game.Blast(game.hq.pos + new Vector3(0, 0.5f, 26f), 6f); }
        // Settings by name, so one build can be measured many ways:  cascades=1  distance=120  scale=0.75  msaa=1  post=0
        public void Set(string kv)
        {
            var p = kv.Split('=');
            float v = float.Parse(p[1], CultureInfo.InvariantCulture);
            var urp = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (p[0] == "cascades") urp.shadowCascadeCount = (int)v;
            else if (p[0] == "distance") urp.shadowDistance = v;
            else if (p[0] == "scale") urp.renderScale = v;
            else if (p[0] == "msaa") urp.msaaSampleCount = (int)v;
            else if (p[0] == "post") UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(game.cam).renderPostProcessing = v > 0;
            else if (p[0] == "crowd") game.horde.hidden = v <= 0;
            else if (p[0] == "crowdshadows") game.horde.shadows = v > 0;
            else if (p[0] == "city") foreach (var b in game.city.buildings) { if (b.go != null) b.go.SetActive(v > 0); }
            Say("set " + kv);
        }

        public void Supply(string n) { game.Earn(int.Parse(n), Source.Debug); }
        public void Draft() { game.offersOwed++; game.offers = game.up.Draw(3, Rng.For(Rng.DraftStream, game.wave, 98 * 64 + game.offersOwed)); game.OpenDraft(true); }
        // For checking that two browsers (or a browser and the bench) are in the same state: the run seed, the tick
        // and the state hash. Seed starts the scene again on a given seed.
        public void Hash() { Say("hash seed " + game.seed + " tick " + game.Tick + " " + game.Hash().ToString("x16")); }
        public void Seed(string n) { Game.nextSeed = int.Parse(n, CultureInfo.InvariantCulture); game.Restart(); }
        public void Wave() { game.waveTimer = 0.01f; }
        public void Lose() { game.DamageStructure(game.hq, 1e7f); }
        public void Where(string type)
        {
            // Where the first of a kind is on the page, for a test to click.
            foreach (var u in game.units)
                if (u.type.ToString() == type) { Vector3 p = game.cam.WorldToScreenPoint(u.Drawn + Vector3.up); Say("at " + (int)p.x + "," + (int)(Screen.height - p.y) + " of " + Screen.width + "x" + Screen.height + " scale " + Ui.Scale); return; }
        }
        public void State() { Say("state " + game.state + " sel " + game.ctrl.selected.Count + " mode " + game.ctrl.mode + " structs " + game.structures.Count + " supply " + game.supply + " house " + (game.ctrl.house != null) + " picked " + game.ctrl.picked.Count + " touch " + Ui.Touch + " compact " + Ui.Compact + " size " + Ui.Size + " draft " + game.Drafting + " garrisoned " + game.units.FindAll(u => u.house != null).Count + " moving " + game.units.FindAll(u => u.Moving).Count + " rig " + game.rig.transform.position + " dist " + game.rig.distance); }

        public void Auto() { game.StartRun(); game.autopilot = true; Say("autopilot"); }

        public void Report()
        {
            int n = Mathf.Max(1, frames);
            Say("fps " + (n / Mathf.Max(0.001f, sum)).ToString("F1") + " worst " + (worst * 1000f).ToString("F0") + "ms | step " + (step / n).ToString("F1") + "ms tick " + (tick / n).ToString("F1") + " draw " + (draw / n).ToString("F1")
                + " | horde " + game.horde.count + " units " + game.units.Count + " kills " + game.horde.kills + " wave " + game.wave + " " + game.state + " | lods " + game.horde.drawn0 + "/" + game.horde.drawn1 + "/" + game.horde.drawn2
                + " | " + Screen.width + "x" + Screen.height + " mem " + (System.GC.GetTotalMemory(false) >> 20) + "MB");
            frames = 0; sum = worst = tick = draw = step = 0;
        }
    }
}
