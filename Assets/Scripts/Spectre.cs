using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Horde
{
    // The AC-130. For a while the player is its gunner: the camera circles high over the target in thermal,
    // the mouse lays the sight, and three guns have their own ammunition, cooling, reticle and lens.
    // The orbit, the time on station, the guns and their shells run in the game's tick (Tick, from Game.TickAir).
    // The frame reads the gunner's hands (where the sight is, whether the trigger is held), which the tick samples
    // once each, and draws the camera and the screen.
    public class Spectre : MonoBehaviour
    {
        class Gun
        {
            public string name;
            public int clip, left;
            public float rate, reload, flight, radius, damage, show, lens, wait, loading;
        }

        class Round { public Vector3 from, to; public float t, flight; public Gun gun; public bool roof; }

        readonly Gun[] guns =
        {
            new Gun { name = L.N("25 MM"), clip = 120, rate = 0.07f, reload = 4f, flight = 0.45f, radius = 2.0f, damage = 150f, show = 0f, lens = 22f },
            new Gun { name = L.N("40 MM"), clip = 8, rate = 0.42f, reload = 4.5f, flight = 0.75f, radius = 5f, damage = 360f, show = 2.2f, lens = 26f },
            new Gun { name = L.N("105 MM"), clip = 1, rate = 0.5f, reload = 5.5f, flight = 1.1f, radius = 11f, damage = 1600f, show = 6f, lens = 32f }
        };

        const float Orbit = 200f, Altitude = 270f;
        // Lenses in degrees: the first sortie opens at 34 (about 365 m of street across a 16:9 screen), 60 shows the whole city.
        public const float Opening = 26f, Wide = 60f, Narrow = 5f;
        // The gunner's zoom is his own: kept across gun changes and into the next sortie.
        public static float kept = Opening;
        const int Friends = 70;
        float stay;
        readonly List<Round> rounds = new List<Round>();
        Game game;
        Vector3 came, centre, look, glide, recoil;
        Vector2 sight;
        float t, angle, fov = 40f, zoom = Opening, flash = 1f, chainT, hitT, dangerAt = -99f, shout;
        int pick, kills, chain, best, hurt;
        bool black, ending;
        CinemachineBrain brain;
        float oldFov;
        VolumeProfile profile;
        float satWas, expWas, conWas, grainWas, vigWas, tempWas;

        Canvas canvas;
        RawImage snow, lines, negative;
        RectTransform cross;
        CanvasScaler scaler;
        readonly RectTransform[] ticks = new RectTransform[4], corners = new RectTransform[8], hit = new RectTransform[4];
        TextMeshProUGUI chainText, sightText;
        string voice = "";
        // The trigger as the last frame read it, and whether it was pulled at all since the last tick (a quick tap
        // between two ticks still fires).
        bool holding, trigger, pulled;
        readonly Hud.SightState panel = new Hud.SightState();
        readonly RectTransform[] friend = new RectTransform[Friends];
        AudioSource drone;

        static readonly string[] Good = { L.N("Good effect on target."), L.N("That cleared the street."), L.N("Solid hit. Keep it there."), L.N("They are going down."), L.N("Right on top of them.") };
        static readonly string[] Great = { L.N("Nothing left standing down there."), L.N("Whole block just went quiet."), L.N("Ground says thank you."), L.N("Put another one right beside it.") };

        public static Spectre Call(Game g, Vector3 at, float yaw)
        {
            var s = new GameObject("Spectre").AddComponent<Spectre>();
            s.game = g;
            s.centre = s.look = new Vector3(at.x, 0, at.z);
            s.Begin(yaw);
            return s;
        }

        void Begin(float yaw)
        {
            var up = game.up;
            stay = up.station;
            zoom = Mathf.Clamp(kept, Narrow, Wide);
            fov = Mathf.Min(Wide, zoom * 1.4f);
            guns[0].radius *= up.slug25; guns[0].damage *= up.slug25;
            guns[1].clip = Mathf.RoundToInt(guns[1].clip * up.bofors); guns[1].rate /= Mathf.Sqrt(up.bofors);
            guns[2].reload *= up.autoload;
            foreach (var g in guns) { g.left = g.clip; g.radius *= Mathf.Sqrt(up.blast); }
            // North up to begin with, as the player was looking; the view is given back afterwards. The yaw comes with
            // the order, not from the camera, because the orbit is simulation state.
            float facing = yaw * Mathf.Deg2Rad;
            angle = Mathf.Atan2(-Mathf.Cos(facing), -Mathf.Sin(facing));
            came = game.rig.transform.position;
            game.ctrl.Cancel();
            game.rig.inputEnabled = false;
            // Registered before the HUD swaps, so the gunner's sight is the screen that comes up.
            game.spectre = this;
            game.hud.ShowHud(false);
            game.hud.onGun = Choose;
            game.hud.onSwap = Swap;
            game.hud.onLeave = Leave;
            brain = game.cam.GetComponent<CinemachineBrain>();
            if (brain != null) brain.enabled = false;
            oldFov = game.cam.fieldOfView;
            var vol = FindFirstObjectByType<Volume>();
            if (vol != null)
            {
                profile = vol.profile;
                if (profile.TryGet<ColorAdjustments>(out var ca)) { satWas = ca.saturation.value; expWas = ca.postExposure.value; conWas = ca.contrast.value; ca.saturation.Override(-100f); ca.postExposure.Override(0.35f); ca.contrast.Override(18f); }
                if (profile.TryGet<FilmGrain>(out var gr)) { grainWas = gr.intensity.value; gr.intensity.Override(0f); }
                if (profile.TryGet<Vignette>(out var v)) { vigWas = v.intensity.value; v.intensity.Override(0.36f); }
                if (profile.TryGet<WhiteBalance>(out var w)) { tempWas = w.temperature.value; w.temperature.Override(0f); }
            }
            Shader.SetGlobalFloat("_HordeThermal", 1f);
            Thin();
            BuildSight();
            Last();
            sight = new Vector2(Screen.width, Screen.height) * 0.5f;
            drone = gameObject.AddComponent<AudioSource>();
            drone.clip = game.sfx.drone;
            drone.loop = true;
            drone.volume = 0f;
            drone.Play();
            Say(L.T("On station. Cleared to engage."));
        }

        // ---- the gunner's screen ---------------------------------------------------------------

        RectTransform Bar(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color c)
        {
            var rt = (RectTransform)new GameObject("Bar", typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var i = rt.gameObject.AddComponent<Image>();
            i.color = c;
            i.raycastTarget = false;
            return rt;
        }

        TextMeshProUGUI Text(Transform parent, string s, float size, TextAlignmentOptions align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var rt = (RectTransform)new GameObject("Text", typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            var f = Resources.Load<TMP_FontAsset>("Fonts/Roboto-Bold SDF");
            LangFonts.Tmp(f);
            if (f != null) t.font = f;
            t.text = s;
            t.fontSize = size;
            t.alignment = align;
            t.color = new Color(1, 1, 1, 0.92f);
            t.raycastTarget = false;
            return t;
        }

        RawImage Sheet(Transform parent, Texture tex, Color c)
        {
            var rt = (RectTransform)new GameObject("Sheet", typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var i = rt.gameObject.AddComponent<RawImage>();
            i.texture = tex;
            i.color = c;
            i.raycastTarget = false;
            return i;
        }

        void BuildSight()
        {
            var go = new GameObject("SpectreHud", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            sc.scaleFactor = Ui.Scale * 0.8f;
            scaler = sc;
            var root = (RectTransform)go.transform;
            var white = new Color(1, 1, 1, 0.9f);
            Vector2 c = new Vector2(0.5f, 0.5f), bl = Vector2.zero, tc = new Vector2(0.5f, 1), bc = new Vector2(0.5f, 0);

            var sh = Resources.Load<Shader>("ThermalInvert");
            if (sh != null)
            {
                negative = Sheet(root, null, Color.white);
                negative.material = new Material(sh);
                negative.gameObject.SetActive(false);
            }
            // Sensor noise and the scan of the tube.
            var nt = new Texture2D(256, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            var px = new Color32[256 * 256];
            for (int i = 0; i < px.Length; i++) { byte v = (byte)(Random.value < 0.5f ? 0 : 255); float e = Random.value; px[i] = new Color32(v, v, v, (byte)(255 * e * e)); }
            nt.SetPixels32(px);
            nt.Apply();
            snow = Sheet(root, nt, new Color(1, 1, 1, 0.07f));
            var lt = new Texture2D(1, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            for (int y = 0; y < 4; y++) lt.SetPixel(0, y, new Color(0, 0, 0, y < 2 ? 1f : 0f));
            lt.Apply();
            lines = Sheet(root, lt, new Color(1, 1, 1, 0.08f));

            // Own troops: a small open box on each.
            var ft = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int ex = Mathf.Min(x, 15 - x), ey = Mathf.Min(y, 15 - y);
                bool edge = Mathf.Min(ex, ey) < 2 && Mathf.Max(ex, ey) < 6;
                ft.SetPixel(x, y, new Color(1, 1, 1, edge ? 1 : 0));
            }
            ft.Apply();
            var fs = Sprite.Create(ft, new Rect(0, 0, 16, 16), c);
            for (int i = 0; i < Friends; i++)
            {
                friend[i] = Bar(root, bl, c, Vector2.zero, new Vector2(24, 24), new Color(1, 1, 1, 0.85f));
                friend[i].GetComponent<Image>().sprite = fs;
                friend[i].gameObject.SetActive(false);
            }

            cross = (RectTransform)new GameObject("Cross", typeof(RectTransform)).transform;
            cross.SetParent(root, false);
            cross.anchorMin = cross.anchorMax = bl;
            ticks[0] = Bar(cross, c, new Vector2(1, 0.5f), Vector2.zero, new Vector2(60, 2), white);
            ticks[1] = Bar(cross, c, new Vector2(0, 0.5f), Vector2.zero, new Vector2(60, 2), white);
            ticks[2] = Bar(cross, c, new Vector2(0.5f, 0), Vector2.zero, new Vector2(2, 60), white);
            ticks[3] = Bar(cross, c, new Vector2(0.5f, 1), Vector2.zero, new Vector2(2, 60), white);
            for (int i = 0; i < 4; i++)
            {
                var q = new Vector2(i % 2, i / 2);
                corners[i * 2] = Bar(cross, c, q, Vector2.zero, new Vector2(26, 2), white);
                corners[i * 2 + 1] = Bar(cross, c, q, Vector2.zero, new Vector2(2, 26), white);
                hit[i] = Bar(cross, c, new Vector2(0.5f, -0.6f), Vector2.zero, new Vector2(3, 16), white);
                hit[i].localRotation = Quaternion.Euler(0, 0, 45 + i * 90);
            }
            Bar(cross, c, c, Vector2.zero, new Vector2(4, 4), white);
            sightText = Text(cross, "", 18, TextAlignmentOptions.Center, c, new Vector2(0, -150), new Vector2(400, 26));
            chainText = Text(cross, "", 54, TextAlignmentOptions.Center, c, new Vector2(0, 130), new Vector2(500, 70));
        }

        void Last() { if (negative != null) negative.transform.SetAsLastSibling(); }

        // Subtitled always; spoken too when there is a recorded line for it.
        void Say(string s, string key = null)
        {
            voice = s;
            shout = 2.6f;
            if (key != null) game.sfx.Say(key, 10f, false);
        }

        // The fog is drawn thinner from 270 m up, thinnest in a Fog wave, so the street does not white out.
        // The director owns the fog; this only sets how much of it is drawn.
        void Thin()
        {
            game.fogScale = game.twist == Game.Twist.Fog ? 0.2f : 0.35f;
            game.ApplyMood();
        }

        // ---- flying and shooting ----------------------------------------------------------------

        void LateUpdate()
        {
            if (game == null || ending) return;
            if (game.state == GameState.Ended) { End(); return; }
            // The controller's keys are off while the gunner flies, so P pauses and resumes from here, and Esc resumes.
            var kb = Keyboard.current;
            if (kb != null && (kb.pKey.wasPressedThisFrame && !kb.ctrlKey.isPressed || game.state == GameState.Paused && kb.escapeKey.wasPressedThisFrame))
            {
                trigger = pulled = false;
                game.AskPause();
                return;
            }
            bool run = game.state == GameState.Playing;
            // Hands are only read while the fight runs, so a trigger held into a pause is let go: after it the first
            // ticks would otherwise fire at the old aim before the next read.
            if (!run || Game.Covered) trigger = pulled = false;
            float real = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (!run) Cursor.visible = true;
            else if (Ui.Touch) Cursor.visible = false;
            drone.volume = run ? Sfx.World * 0.5f * Mathf.Clamp01(t * 0.8f) * Mathf.Clamp01((stay - t) * 0.8f) : 0f;
            if (run && !Game.Covered) Hands(real);
            if (ending) return;
            game.fogScale = game.twist == Game.Twist.Fog ? 0.2f : 0.35f;

            // The aircraft as it is at this frame's moment: part of a tick behind where the last tick has it.
            float back = (1f - game.Alpha) * Game.TickDt, now = t - back, at = angle - back * Turn;
            Vector3 orbit = look + new Vector3(Mathf.Cos(at) * Orbit, Altitude, Mathf.Sin(at) * Orbit);
            recoil = Vector3.Lerp(recoil, Vector3.zero, 1f - Mathf.Exp(-real * 6f));
            Vector3 shake = new Vector3(Mathf.PerlinNoise(now * 3f, 0) - 0.5f, Mathf.PerlinNoise(0, now * 3f) - 0.5f, Mathf.PerlinNoise(now * 0.4f, 7f) * 2f - 1f) * 0.3f + recoil;
            fov = Mathf.Lerp(fov, zoom, 1f - Mathf.Exp(-real * 9f));
            game.cam.transform.SetPositionAndRotation(orbit, Quaternion.LookRotation(look - orbit) * Quaternion.Euler(shake));
            game.cam.fieldOfView = fov;
            game.rig.transform.position = look;
            if (!run) return;
            // What the gunner gives the simulation: where his sight lies on the picture just drawn. The next ticks
            // shoot there; they never look through the camera themselves.
            aimOk = Aim(out aimAt, out aimRoof, out aimGround);
            Ask();
            Streaks(back);
            Show(real);
        }

        // The sortie's part of the state hash: its clock, its guns and the shells in the air. Where the gunner is
        // looking and aiming is his input, not state.
        public void Hash(ref Fnv f)
        {
            f.Add(t); f.Add(angle); f.Add(stay); f.Add(ending); f.Add(lastGun); f.Add(lastShot);
            for (int i = 0; i < guns.Length; i++) { f.Add(guns[i].left); f.Add(guns[i].wait); f.Add(guns[i].loading); }
            f.Add(rounds.Count);
            for (int i = 0; i < rounds.Count; i++) { f.Add(rounds[i].to); f.Add(rounds[i].t); f.Add(rounds[i].flight); f.Add(rounds[i].roof); }
        }

        // The gunner's aim as the last frame left it (with the trigger and the gun in hand, his orders to the tick):
        // where the sight lands (aimAt, on a roof when aimRoof) and the street point under it (aimGround).
        bool aimOk, aimRoof;
        Vector3 aimAt, aimGround;
        // The gun that fired last and the tick it did, in the simulation: one round a tick, and a change of gun takes
        // the hands SwapTicks, as pressing another key does.
        int lastGun, lastShot = -100000;
        const int SwapTicks = 9;

        // How fast it circles, radians a second.
        const float Turn = 0.055f;

        // A tick of the sortie: the orbit, the time on station, the guns cooling and loading, a shot if the trigger
        // is down and the gun in hand is ready, and the shells in the air landing.
        public void Tick(float dt)
        {
            if (ending) return;
            t += dt;
            angle += dt * Turn;
            if (t > stay) { End(); return; }
            // The trials' own gunner (-bench) shoots from here; a player's shots come as orders (Fire).
            bool fire = false;
            if (Bench.On && game.Thickest(look, 0, 45f, out Vector3 aim))
            {
                // The trial's gunner: the biggest gun that is ready, on the thickest of it.
                pick = guns[2].loading <= 0 ? 2 : guns[1].loading <= 0 ? 1 : 0;
                aimAt = game.Lead(aim, guns[pick].flight);
                // He sights from the aircraft where the tick has it, so a roof in the way takes the round as it
                // would for a player.
                aimRoof = Sight(Eye(look), ref aimAt);
                aimOk = fire = true;
            }
            for (int i = 0; i < guns.Length; i++)
            {
                var g = guns[i];
                g.wait -= dt;
                if (g.loading > 0 && (g.loading -= dt) <= 0)
                {
                    g.left = g.clip;
                    game.sfx.Ui(game.sfx.place, 0.7f, i == 2 ? 0.6f : 1f);
                    if (i == 2) Say(L.T("105 up."));
                }
            }
            var gun = guns[pick];
            // The aim is the gunner's: where the sight lay on the picture he last saw.
            if (fire && gun.wait <= 0 && gun.loading <= 0 && aimOk) Shoot(gun, aimAt, aimRoof);
            for (int i = rounds.Count - 1; i >= 0; i--)
            {
                var q = rounds[i];
                q.t += dt;
                if (q.t < q.flight) continue;
                rounds.RemoveAt(i);
                Land(q);
            }
        }

        // The trigger down and the gun in hand ready by the last tick: one shot asked for, at most once a tick (and in
        // co-op, where it comes back a few turns later, no faster than the gun fires). Asked after each frame, and by
        // the game between the ticks of a frame that runs more than one, so a gun that comes ready in one tick fires
        // in the next however the frames fall.
        int askedTick = -1;
        float askedAt = -9f;

        public void Ask()
        {
            bool want = trigger || pulled;
            if (!want || !aimOk || Bench.On || game.mode == Mode.Replay || askedTick == game.Tick) { pulled = false; return; }
            var g = guns[pick];
            if (g.wait > 0 || g.loading > 0) { pulled = false; return; }
            // Still changing guns: a tap is kept and fires when the hands are free.
            if (!Ready(pick, game.Tick + 1)) return;
            pulled = false;
            if (game.mode == Mode.Coop && Time.unscaledTime - askedAt < Mathf.Max(g.rate, 0.12f)) return;
            askedTick = game.Tick;
            askedAt = Time.unscaledTime;
            game.Do(new Order(Op.Shot, Game.Mm(aimGround.x), Game.Mm(aimGround.z), pick, Game.Mm(look.x)).Add(Game.Mm(look.z)));
        }

        // A gun may fire at this tick: cooled, loaded, nothing fired yet this tick, and the hands on it.
        bool Ready(int gun, int tick)
        {
            var g = guns[gun];
            return g.wait <= 0 && g.loading <= 0 && tick != lastShot && (gun == lastGun || tick - lastShot >= SwapTicks);
        }

        // The aircraft at this tick's place in its orbit round a view centred on c.
        Vector3 Eye(Vector3 c) { return new Vector3(c.x, 0, c.z) + new Vector3(Mathf.Cos(angle) * Orbit, Altitude, Mathf.Sin(angle) * Orbit); }

        // From the aircraft to a street point: the first roof in the way takes the round (at moves onto it).
        bool Sight(Vector3 eye, ref Vector3 at)
        {
            var ray = new Ray(eye, at - eye);
            var b = game.BuildingUnder(ray, true);
            if (b == null || !new Bounds(b.center + Vector3.up * b.height * 0.5f, new Vector3(b.width, b.height, b.depth)).IntersectRay(ray, out float d)) return false;
            at = ray.GetPoint(d);
            return true;
        }

        // An order from the gunner: one round from that gun at a street point, sighted from over the view he had (view).
        // Whether a roof takes it is worked out here, never taken from the order.
        public bool Fire(Vector3 street, int gun, Vector3 view)
        {
            if (ending || gun < 0 || gun >= guns.Length || !Ready(gun, game.Tick)) return false;
            // The view stays where the gunner's slew can take it (Hands).
            float lim = MapGrid.Half - 20f;
            view = new Vector3(Mathf.Clamp(view.x, -lim, lim), 0, Mathf.Clamp(view.z, -lim, lim));
            street.y = 0;
            bool roof = Sight(Eye(view), ref street);
            Shoot(guns[gun], street, roof);
            lastGun = gun;
            lastShot = game.Tick;
            return true;
        }

        // A burning streak down the line of fire for each shell in the air, drawn every frame.
        void Streaks(float back)
        {
            if (Bench.On) return;
            for (int i = 0; i < rounds.Count; i++)
            {
                var q = rounds[i];
                float a = Mathf.Clamp01((q.t - back) / q.flight);
                game.fx.Tracer(Vector3.Lerp(q.from, q.to, Mathf.Max(0.05f, a - (q.gun == guns[0] ? 0.05f : 0.10f))), Vector3.Lerp(q.from, q.to, a));
            }
        }

        void Swap() { black = !black; flash = 0.4f; game.sfx.Ui(game.sfx.click, 0.5f, 1.3f); }

        // Esc and LEAVE ask once: the seconds left on station were paid for and do not come back. A second press
        // within three seconds goes.
        float leaveAsked = -9f;

        void Leave()
        {
            if (Time.unscaledTime - leaveAsked < 3f) { game.Do(Op.Leave); leaveAsked = -9f; return; }
            leaveAsked = Time.unscaledTime;
            game.sfx.Ui(game.sfx.click, 0.5f, 0.7f);
            Say(Ui.Touch ? L.T("Leave station? Press LEAVE again. The time left is lost.") : L.T("Leave station? Esc again. The time left is lost."));
        }

        // A new gun keeps the zoom; its lens is only shown as a mark on the zoom bar.
        void Choose(int i)
        {
            if (i == pick) return;
            pick = i;
            flash = Mathf.Max(flash, 0.35f);
            game.sfx.Ui(game.sfx.click, 0.6f, 0.8f + i * 0.1f);
        }

        // The gunner's hands, every frame: which gun, where the sight lies, the zoom, the slew, and the trigger.
        void Hands(float real)
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            trigger = false;
            Vector3 move = Vector3.zero;
            Vector3 f = game.cam.transform.forward, r = game.cam.transform.right;
            f.y = 0; r.y = 0;
            f.Normalize(); r.Normalize();
            if (k != null)
            {
                if (k.digit1Key.wasPressedThisFrame) Choose(0);
                if (k.digit2Key.wasPressedThisFrame) Choose(1);
                if (k.digit3Key.wasPressedThisFrame) Choose(2);
                if (k.eKey.wasPressedThisFrame) Choose((pick + 1) % 3);
                if (k.qKey.wasPressedThisFrame) Choose((pick + 2) % 3);
                if (k.tKey.wasPressedThisFrame) Swap();
                if (k.escapeKey.wasPressedThisFrame) { Leave(); if (ending) return; }
                if (k.wKey.isPressed) move += f;
                if (k.sKey.isPressed) move -= f;
                if (k.dKey.isPressed) move += r;
                if (k.aKey.isPressed) move -= r;
            }
            holding = false;
            if (Ui.Touch) trigger = Fingers();
            else if (m != null)
            {
                sight = m.position.ReadValue();
                bool inside = sight.x >= 0 && sight.y >= 0 && sight.x <= Screen.width && sight.y <= Screen.height;
                sight = new Vector2(Mathf.Clamp(sight.x, 0, Screen.width), Mathf.Clamp(sight.y, 0, Screen.height));
                float s = m.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f) zoom = Mathf.Clamp(zoom * (s > 0 ? 0.85f : 1.18f), Narrow, Wide);
                trigger = m.leftButton.isPressed && !Ui.Over(sight);
                // Near the edge of the glass the whole sight slews.
                if (Application.isFocused && inside)
                {
                    float ex = sight.x / Screen.width * 2f - 1f, ey = sight.y / Screen.height * 2f - 1f;
                    move += r * Mathf.Sign(ex) * Mathf.InverseLerp(0.82f, 1f, Mathf.Abs(ex)) + f * Mathf.Sign(ey) * Mathf.InverseLerp(0.82f, 1f, Mathf.Abs(ey));
                }
                Cursor.visible = Ui.Over(sight);
            }
            glide = Vector3.Lerp(glide, Vector3.ClampMagnitude(move, 1f) * (30f + fov * 2.5f), 1f - Mathf.Exp(-real * 5f));
            look += glide * real;
            // It covers the whole city.
            float lim = MapGrid.Half - 20f;
            look = new Vector3(Mathf.Clamp(look.x, -lim, lim), 0, Mathf.Clamp(look.z, -lim, lim));
            pulled |= trigger;
            // A dry click on a gun that is still loading.
            if (trigger && guns[pick].loading > 0 && guns[pick].wait <= 0 && m != null && m.leftButton.wasPressedThisFrame) game.sfx.Ui(game.sfx.click, 0.5f, 0.6f);
        }

        // One thumb drags the ground under the sight, two fingers zoom, and the other thumb holds the trigger.
        readonly Dictionary<int, int> role = new Dictionary<int, int>();
        readonly List<Vector2> was = new List<Vector2>(), now = new List<Vector2>();

        bool Fingers()
        {
            sight = new Vector2(Screen.width, Screen.height) * 0.5f;
            var ts = Touchscreen.current;
            bool fire = false;
            was.Clear();
            now.Clear();
            if (ts == null) return false;
            foreach (var t in ts.touches)
            {
                int id = t.touchId.ReadValue();
                if (!t.press.isPressed) { role.Remove(id); continue; }
                Vector2 p = t.position.ReadValue();
                if (!role.TryGetValue(id, out int what))
                {
                    var e = Ui.Under(p);
                    role[id] = what = game.hud.IsFire(e) ? 1 : Ui.Over(p) ? 2 : 0;
                }
                if (what == 1) fire = true;
                else if (what == 0) { now.Add(p); was.Add(p - t.delta.ReadValue()); }
            }
            if (now.Count >= 2)
            {
                float a = (was[0] - was[1]).magnitude, b = (now[0] - now[1]).magnitude;
                if (a > 1f && b > 1f) zoom = fov = Mathf.Clamp(zoom * a / b, Narrow, Wide);
            }
            else if (now.Count == 1 && game.GroundPoint(was[0], out Vector3 p0) && game.GroundPoint(now[0], out Vector3 p1))
                look += new Vector3(p0.x - p1.x, 0, p0.z - p1.z);
            holding = fire;
            return fire;
        }

        // Where the sight falls: the street, or the roof in the way.
        bool Aim(out Vector3 at, out bool roof, out Vector3 ground)
        {
            roof = false;
            bool on = game.GroundPoint(sight, out at);
            ground = at;
            if (!on) return false;
            Ray ray = game.cam.ScreenPointToRay(sight);
            var b = game.BuildingUnder(ray);
            if (b == null) return true;
            var box = new Bounds(b.center + Vector3.up * b.height * 0.5f, new Vector3(b.width, b.height, b.depth));
            if (box.IntersectRay(ray, out float d)) { at = ray.GetPoint(d); roof = true; }
            return true;
        }

        void Shoot(Gun g, Vector3 at, bool roof)
        {
            g.wait = g.rate;
            if (--g.left <= 0) g.loading = g.reload;
            float scatter = g.radius * (g == guns[0] ? 0.9f : 0.35f);
            at += new Vector3(Rng.Sim.Range(-scatter, scatter), 0, Rng.Sim.Range(-scatter, scatter));
            var cam = game.cam.transform;
            Vector3 from = cam.position + cam.right * 7f - cam.up * 5f;
            rounds.Add(new Round { from = from, to = at, flight = g.flight, gun = g, roof = roof });
            float kick = g == guns[2] ? 1.1f : g == guns[1] ? 0.34f : 0.06f;
            recoil += new Vector3(-kick, Random.Range(-kick, kick) * 0.5f, 0);
            if (g == guns[2])
            {
                flash = 0.75f;
                game.sfx.Ui(game.sfx.boom, 1f, 1f);
                game.sfx.Ui(game.sfx.heavy ?? game.sfx.shot, 0.9f, 0.42f);
            }
            else if (g == guns[1]) game.sfx.Ui(game.sfx.heavy ?? game.sfx.shot, 0.65f, Random.Range(0.72f, 0.78f));
            else game.sfx.Ui(game.sfx.mg, 0.34f, Random.Range(0.62f, 0.68f));
            // A round on a roof does not reach the street, so only street hits warn.
            if (roof || game.up.safe || Time.unscaledTime - dangerAt < 10f) return;
            foreach (var u in game.units)
                if (!u.dead && !u.Air && !u.OnRoof && (u.transform.position - at).sqrMagnitude < g.radius * g.radius * 0.64f + 9f)
                {
                    dangerAt = Time.unscaledTime;
                    Say(L.T("Danger close."), "dangerclose");
                    break;
                }
        }

        void Land(Round r)
        {
            var g = r.gun;
            Vector3 p = r.to + Vector3.up * 0.4f;
            int before = game.horde.kills, mark = game.KillMark;
            if (g == guns[2])
            {
                game.Blast(p, g.show);
                game.fx.Heat(p, g.radius * 1.15f, 9f);
                game.fx.ShockRing(r.to, g.radius * 1.6f);
                recoil += Random.insideUnitSphere * 0.9f;
            }
            else if (g == guns[1])
            {
                game.Blast(p, g.show);
                game.fx.Heat(p, g.radius * 0.9f, 5f);
                recoil += Random.insideUnitSphere * 0.25f;
            }
            else
            {
                game.fx.Spark(r.to);
                game.fx.Heat(p, 1.1f, 1.4f);
                if (!r.roof && Random.value < 0.35f) game.fx.Scorch(r.to, 0.5f);
            }
            if (r.roof)
            {
                // The roof takes it. Only the heavy shell is felt in the street below.
                if (g == guns[2]) game.horde.DamageRadius(r.to.x, r.to.z, g.radius * 0.6f, g.damage * 0.4f);
            }
            else
            {
                game.horde.DamageRadius(r.to.x, r.to.z, g.radius, g.damage);
                game.HurtAt(r.to, g.radius * 0.8f, g.damage * 0.15f);
                foreach (var u in game.units) if (!u.dead && !u.Air && !u.OnRoof && (u.transform.position - r.to).sqrMagnitude < g.radius * g.radius * 0.64f) hurt++;
            }
            game.Multi(mark, r.to);
            int n = game.horde.kills - before;
            if (n <= 0) return;
            kills += n;
            best = Mathf.Max(best, n);
            chain = chainT > 0 ? chain + n : n;
            chainT = 1.6f;
            hitT = 0.22f;
            chainText.transform.localScale = Vector3.one * Mathf.Min(1.9f, 1.25f + n * 0.02f);
            if (shout <= 0.4f && n >= 12) Say(L.T(n >= 35 ? Great[Random.Range(0, Great.Length)] : Good[Random.Range(0, Good.Length)]));
        }

        void Show(float real)
        {
            chainT -= real; hitT -= real; shout -= real;
            flash = Mathf.Max(0, flash - real * 2.2f);
            // The heavy gun's white-out, held to a faint one with Reduce motion and flashing. Its kick is kept: the
            // sight moves with it, so taking it away would steady the aim.
            snow.color = new Color(1, 1, 1, 0.02f + (Ui.Calm ? Mathf.Min(flash, 0.2f) : flash) * 0.5f);
            snow.uvRect = new Rect(Random.value, Random.value, Screen.width / 384f, Screen.height / 384f);
            lines.uvRect = new Rect(0, Time.unscaledTime * 0.6f, 1, Screen.height / 4f);
            if (negative != null && negative.gameObject.activeSelf != black) negative.gameObject.SetActive(black);
            panel.mode = black ? L.T("BLK HOT") : L.T("WHT HOT");
            panel.time = stay - t;
            panel.kills = kills;
            panel.voice = voice;
            panel.voiceA = Mathf.Clamp01(shout * 2f);
            panel.pick = pick;
            panel.firing = holding;
            panel.leaving = Time.unscaledTime - leaveAsked < 3f;
            panel.post = game.PostHit;
            for (int i = 0; i < 3; i++)
            {
                var g = guns[i];
                panel.name[i] = L.T(g.name);
                panel.left[i] = g.loading > 0 ? L.T("LOADING") : g.left.ToString();
                panel.fill[i] = Mathf.Clamp01(g.loading > 0 ? 1f - g.loading / g.reload : g.left / (float)g.clip);
            }

            scaler.scaleFactor = Ui.Scale * 0.8f;
            float sf = canvas.scaleFactor;
            cross.anchoredPosition = sight / sf;
            bool valid = Aim(out Vector3 at, out bool roof, out _);
            var gun = guns[pick];
            float gap = 12f;
            if (valid)
            {
                Vector3 edge = game.cam.WorldToScreenPoint(at + game.cam.transform.right * gun.radius), mid = game.cam.WorldToScreenPoint(at);
                gap = Mathf.Max(10f, Mathf.Abs(edge.x - mid.x)) / sf;
            }
            // The reticle of the gun in hand, drawn to the size of its blast; it closes as the gun comes ready.
            float open = gun.loading > 0 ? 1f + 0.35f * gun.loading / gun.reload : 1f;
            gap *= open;
            float len = pick == 0 ? 24f : pick == 1 ? 46f : 90f;
            for (int i = 0; i < 4; i++)
            {
                ticks[i].sizeDelta = i < 2 ? new Vector2(len, 2) : new Vector2(2, len);
                ticks[i].anchoredPosition = (i == 0 ? Vector2.left : i == 1 ? Vector2.right : i == 2 ? Vector2.up : Vector2.down) * gap;
                ticks[i].GetComponent<Image>().color = new Color(1, 1, 1, gun.loading > 0 ? 0.35f : 0.9f);
                bool box = pick > 0;
                var q = new Vector2(i % 2 * 2 - 1, i / 2 * 2 - 1) * gap * 0.78f;
                for (int j = 0; j < 2; j++)
                {
                    var b = corners[i * 2 + j];
                    if (b.gameObject.activeSelf != box) b.gameObject.SetActive(box);
                    b.anchoredPosition = q;
                }
                hit[i].gameObject.SetActive(hitT > 0);
            }
            sightText.rectTransform.anchoredPosition = new Vector2(0, -gap - len - 22f);
            sightText.text = gun.loading > 0 ? L.F("LOADING  {0}", gun.loading.ToString("0.0")) : roof ? L.T("ROOF") : "";
            chainText.rectTransform.anchoredPosition = new Vector2(0, Mathf.Max(90f, gap + len + 30f));
            chainText.text = chain > 3 && chainT > 0 ? "x" + chain : "";
            chainText.alpha = Mathf.Clamp01(chainT * 2f);
            chainText.transform.localScale = Vector3.Lerp(chainText.transform.localScale, Vector3.one, 1f - Mathf.Exp(-real * 10f));

            bool danger = false;
            int n = 0;
            foreach (var u in game.units)
            {
                if (u.dead) continue;
                Vector3 up = u.Drawn, d = up - at;
                d.y = 0;
                if (valid && !u.Air && !u.OnRoof && d.magnitude < gun.radius * 0.8f + 3f) danger = true;
                if (n >= Friends) continue;
                Vector3 sp = game.cam.WorldToScreenPoint(up + Vector3.up * 0.9f);
                if (sp.z < 0 || sp.x < 0 || sp.y < 0 || sp.x > Screen.width || sp.y > Screen.height) continue;
                var box = friend[n++];
                if (!box.gameObject.activeSelf) box.gameObject.SetActive(true);
                box.anchoredPosition = new Vector2(sp.x, sp.y) / sf;
                box.sizeDelta = Vector2.one * Mathf.Max(Mathf.Clamp((u.Infantry ? 300f : 760f) / fov, 14f, 110f), 10f / sf);
            }
            for (int i = n; i < Friends; i++) if (friend[i].gameObject.activeSelf) friend[i].gameObject.SetActive(false);
            panel.dangerA = danger && !game.up.safe ? (Mathf.Repeat(Time.unscaledTime, 0.4f) < 0.25f ? 1f : 0.25f) : 0f;

            Vector3 cp = game.cam.transform.position;
            float head = game.cam.transform.eulerAngles.y, slant = (at - cp).magnitude, el = -Mathf.Asin((cp.y - at.y) / Mathf.Max(1f, slant)) * Mathf.Rad2Deg;
            panel.data = L.F("ALT  {0} FT\nRNG  {1} M\nEL  {2}\nGRID  {3} {4}\nLENS  {5}x", Mathf.RoundToInt(cp.y * 32.8f), Mathf.RoundToInt(slant * 10f), el.ToString("0.0"),
                Mathf.RoundToInt(5000 + at.x * 10).ToString("0000"), Mathf.RoundToInt(5000 + at.z * 10).ToString("0000"), (Opening / fov).ToString("0.0"));
            panel.zoom = Zoom01(fov);
            panel.lens = Zoom01(gun.lens);
            panel.head = head;
            game.hud.ShowSight(panel);
        }

        // Where a lens sits on the zoom bar: 0 at the narrowest, 1 at the widest.
        static float Zoom01(float lens) { return Mathf.Clamp01(Mathf.Log(lens / Narrow) / Mathf.Log(Wide / Narrow)); }

        void Restore()
        {
            Shader.SetGlobalFloat("_HordeThermal", 0f);
            Cursor.visible = true;
            if (profile == null) return;
            if (profile.TryGet<ColorAdjustments>(out var ca)) { ca.saturation.Override(satWas); ca.postExposure.Override(expWas); ca.contrast.Override(conWas); }
            if (profile.TryGet<FilmGrain>(out var gr)) gr.intensity.Override(grainWas);
            if (profile.TryGet<Vignette>(out var v)) v.intensity.Override(vigWas);
            if (profile.TryGet<WhiteBalance>(out var w)) w.temperature.Override(tempWas);
            profile = null;
        }

        public void End()
        {
            if (ending) return;
            ending = true;
            kept = zoom;
            int was = game.horde.src;
            game.horde.src = Game.SrcSpectre;
            foreach (var r in rounds) Land(r);
            game.horde.src = was;
            rounds.Clear();
            Restore();
            game.cam.fieldOfView = oldFov;
            if (brain != null) brain.enabled = true;
            game.rig.MoveTo(came);
            game.rig.inputEnabled = game.state == GameState.Playing;
            game.hud.ShowHud(true);
            if (game.state == GameState.Playing)
                game.hud.Banner(L.P(kills, "{0} KILL", "{0} KILLS"), hurt > 0 ? L.F("AC-130 off station. Best shell {0}. Friendly hits {1}.", best, hurt) : L.F("AC-130 off station. Best shell {0}.", best), Palette.Accent, 3.5f);
            game.SpectreOver();
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            Restore();
        }
    }
}
