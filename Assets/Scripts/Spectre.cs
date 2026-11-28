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
            new Gun { name = "25 MM", clip = 120, rate = 0.07f, reload = 4f, flight = 0.45f, radius = 2.0f, damage = 150f, show = 0f, lens = 12f },
            new Gun { name = "40 MM", clip = 8, rate = 0.42f, reload = 4.5f, flight = 0.75f, radius = 5f, damage = 360f, show = 2.2f, lens = 15f },
            new Gun { name = "105 MM", clip = 1, rate = 0.5f, reload = 5.5f, flight = 1.1f, radius = 11f, damage = 1600f, show = 6f, lens = 20f }
        };

        const float Orbit = 118f, Altitude = 165f;
        const int Friends = 70;
        float stay;
        readonly List<Round> rounds = new List<Round>();
        Game game;
        Vector3 centre, look, glide, recoil;
        Vector2 sight;
        float t, angle, fov = 26f, zoom = 15f, flash = 1f, chainT, hitT, dangerT, shout;
        int pick, kills, chain, best, hurt;
        bool black, ending;
        CinemachineBrain brain;
        float oldFov;
        VolumeProfile profile;
        float satWas, expWas, conWas, grainWas, vigWas, tempWas;

        Canvas canvas;
        RawImage snow, lines, negative;
        RectTransform cross, tape;
        readonly RectTransform[] ticks = new RectTransform[4], corners = new RectTransform[8], hit = new RectTransform[4];
        TextMeshProUGUI timeText, killText, chainText, dangerText, dataText, sightText, modeText, voice;
        readonly TextMeshProUGUI[] gunText = new TextMeshProUGUI[3], tapeText = new TextMeshProUGUI[9];
        readonly Image[] gunBar = new Image[3];
        readonly RectTransform[] friend = new RectTransform[Friends];
        AudioSource drone;

        static readonly string[] Good = { "Good effect on target.", "That cleared the street.", "Solid hit. Keep it there.", "They are going down.", "Right on top of them." };
        static readonly string[] Great = { "Nothing left standing down there.", "Whole block just went quiet.", "Ground says thank you.", "Put another one right beside it." };

        public static Spectre Call(Game g, Vector3 at)
        {
            var s = new GameObject("Spectre").AddComponent<Spectre>();
            s.game = g;
            s.centre = s.look = new Vector3(at.x, 0, at.z);
            s.Begin();
            return s;
        }

        void Begin()
        {
            var up = game.up;
            stay = up.station;
            zoom = 15f;
            guns[0].radius *= up.slug25; guns[0].damage *= up.slug25;
            guns[1].clip = Mathf.RoundToInt(guns[1].clip * up.bofors); guns[1].rate /= Mathf.Sqrt(up.bofors);
            guns[2].reload *= up.autoload;
            foreach (var g in guns) { g.left = g.clip; g.radius *= Mathf.Sqrt(up.blast); }
            angle = Random.value * 6.283f;
            game.ctrl.Cancel();
            game.rig.inputEnabled = false;
            game.hud.ShowHud(false);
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
            BuildSight();
            Last();
            sight = new Vector2(Screen.width, Screen.height) * 0.5f;
            drone = gameObject.AddComponent<AudioSource>();
            drone.clip = game.sfx.drone;
            drone.loop = true;
            drone.volume = 0f;
            drone.Play();
            Say("On station. Cleared to engage.");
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
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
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

            foreach (var a in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
            {
                var off = new Vector2(a.x < 0.5f ? 60 : -60, a.y < 0.5f ? 50 : -50);
                Bar(root, a, a, off, new Vector2(120, 3), white);
                Bar(root, a, a, off, new Vector2(3, 80), white);
            }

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
            dangerText = Text(root, "DANGER CLOSE", 40, TextAlignmentOptions.Center, c, new Vector2(0, -250), new Vector2(600, 56));

            for (int i = 0; i < 3; i++)
            {
                gunText[i] = Text(root, "", 30, TextAlignmentOptions.Left, bl, new Vector2(110, 250 - i * 66), new Vector2(420, 40));
                Bar(root, bl, bl, new Vector2(110, 238 - i * 66), new Vector2(240, 6), new Color(1, 1, 1, 0.22f));
                gunBar[i] = Bar(root, bl, bl, new Vector2(110, 238 - i * 66), new Vector2(240, 6), white).GetComponent<Image>();
            }
            timeText = Text(root, "", 40, TextAlignmentOptions.Right, new Vector2(1, 1), new Vector2(-110, -90), new Vector2(400, 50));
            killText = Text(root, "", 30, TextAlignmentOptions.Right, new Vector2(1, 1), new Vector2(-110, -140), new Vector2(400, 40));
            modeText = Text(root, "WHT HOT", 24, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(110, -90), new Vector2(300, 34));
            dataText = Text(root, "", 20, TextAlignmentOptions.BottomRight, new Vector2(1, 0), new Vector2(-110, 96), new Vector2(420, 150));
            voice = Text(root, "", 24, TextAlignmentOptions.Center, bc, new Vector2(0, 108), new Vector2(1100, 34));
            // The heading tape.
            tape = (RectTransform)new GameObject("Tape", typeof(RectTransform)).transform;
            tape.SetParent(root, false);
            tape.anchorMin = tape.anchorMax = tc;
            tape.anchoredPosition = new Vector2(0, -70);
            for (int i = 0; i < 9; i++) tapeText[i] = Text(tape, "", 20, TextAlignmentOptions.Center, c, Vector2.zero, new Vector2(80, 26));
            Bar(root, tc, tc, new Vector2(0, -96), new Vector2(3, 14), white);
            Text(root, "Hold left mouse to fire     1 2 3 or Q E: change gun     Wheel: zoom     W A S D or screen edge: move     T: polarity     Esc: leave", 18, TextAlignmentOptions.Center, bc, new Vector2(0, 56), new Vector2(1500, 30));
        }

        void Last() { if (negative != null) negative.transform.SetAsLastSibling(); }

        void Say(string s)
        {
            voice.text = s;
            shout = 2.6f;
        }

        // ---- flying and shooting ----------------------------------------------------------------

        void LateUpdate()
        {
            if (game == null || ending) return;
            if (game.state == GameState.Ended) { End(); return; }
            bool run = game.state == GameState.Playing;
            float dt = Mathf.Min(Time.deltaTime, 0.05f), real = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Cursor.visible = !run;
            drone.volume = run ? Sfx.Master * 0.5f * Mathf.Clamp01(t * 0.8f) * Mathf.Clamp01((stay - t) * 0.8f) : 0f;
            if (run) Work(dt, real);
            if (ending) return;

            Vector3 orbit = look + new Vector3(Mathf.Cos(angle) * Orbit, Altitude, Mathf.Sin(angle) * Orbit);
            recoil = Vector3.Lerp(recoil, Vector3.zero, 1f - Mathf.Exp(-real * 6f));
            Vector3 shake = new Vector3(Mathf.PerlinNoise(t * 3f, 0) - 0.5f, Mathf.PerlinNoise(0, t * 3f) - 0.5f, Mathf.PerlinNoise(t * 0.4f, 7f) * 2f - 1f) * 0.3f + recoil;
            fov = Mathf.Lerp(fov, zoom, 1f - Mathf.Exp(-real * 9f));
            game.cam.transform.SetPositionAndRotation(orbit, Quaternion.LookRotation(look - orbit) * Quaternion.Euler(shake));
            game.cam.fieldOfView = fov;
            game.rig.transform.position = look;
            if (run) Show(real);
        }

        void Choose(int i)
        {
            if (i == pick) return;
            pick = i;
            zoom = guns[i].lens;
            flash = Mathf.Max(flash, 0.35f);
            game.sfx.Ui(game.sfx.click, 0.6f, 0.8f + i * 0.1f);
        }

        void Work(float dt, float real)
        {
            t += dt;
            angle += dt * 0.055f;
            if (t > stay) { End(); return; }
            var k = Keyboard.current;
            var m = Mouse.current;
            bool trigger = false;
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
                if (k.tKey.wasPressedThisFrame) { black = !black; flash = 0.4f; game.sfx.Ui(game.sfx.click, 0.5f, 1.3f); }
                if (k.escapeKey.wasPressedThisFrame) { End(); return; }
                if (k.wKey.isPressed) move += f;
                if (k.sKey.isPressed) move -= f;
                if (k.dKey.isPressed) move += r;
                if (k.aKey.isPressed) move -= r;
            }
            if (m != null)
            {
                sight = m.position.ReadValue();
                bool inside = sight.x >= 0 && sight.y >= 0 && sight.x <= Screen.width && sight.y <= Screen.height;
                sight = new Vector2(Mathf.Clamp(sight.x, 0, Screen.width), Mathf.Clamp(sight.y, 0, Screen.height));
                float s = m.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f) zoom = Mathf.Clamp(zoom * (s > 0 ? 0.85f : 1.18f), 6f, 26f);
                trigger = m.leftButton.isPressed;
                // Near the edge of the glass the whole sight slews.
                if (Application.isFocused && inside)
                {
                    float ex = sight.x / Screen.width * 2f - 1f, ey = sight.y / Screen.height * 2f - 1f;
                    move += r * Mathf.Sign(ex) * Mathf.InverseLerp(0.82f, 1f, Mathf.Abs(ex)) + f * Mathf.Sign(ey) * Mathf.InverseLerp(0.82f, 1f, Mathf.Abs(ey));
                }
            }
            glide = Vector3.Lerp(glide, Vector3.ClampMagnitude(move, 1f) * (14f + fov * 1.5f), 1f - Mathf.Exp(-real * 5f));
            look += glide * real;
            // It covers the ground it was called to, and some way round it.
            Vector3 away = Vector3.ClampMagnitude(look - centre, 110f);
            look = centre + away;
            float lim = MapGrid.Half - 20f;
            look = new Vector3(Mathf.Clamp(look.x, -lim, lim), 0, Mathf.Clamp(look.z, -lim, lim));

            if (Bench.On && game.Thickest(look, 0, 45f, out Vector3 aim))
            {
                // The trial's gunner: the biggest gun that is ready, on the thickest of it.
                pick = guns[2].loading <= 0 ? 2 : guns[1].loading <= 0 ? 1 : 0;
                sight = game.cam.WorldToScreenPoint(game.Lead(aim, guns[pick].flight));
                trigger = true;
            }
            for (int i = 0; i < guns.Length; i++)
            {
                var g = guns[i];
                g.wait -= dt;
                if (g.loading > 0 && (g.loading -= dt) <= 0)
                {
                    g.left = g.clip;
                    game.sfx.Ui(game.sfx.place, 0.7f, i == 2 ? 0.6f : 1f);
                    if (i == 2) Say("105 up.");
                }
            }
            var gun = guns[pick];
            if (trigger && gun.wait <= 0)
            {
                if (gun.loading <= 0) { if (Aim(out Vector3 at, out bool roof)) Shoot(gun, at, roof); }
                else if (m != null && m.leftButton.wasPressedThisFrame) game.sfx.Ui(game.sfx.click, 0.5f, 0.6f);
            }
            for (int i = rounds.Count - 1; i >= 0; i--)
            {
                var q = rounds[i];
                q.t += dt;
                if (q.t < q.flight)
                {
                    // A burning streak down the line of fire.
                    float a = q.t / q.flight;
                    Vector3 head = Vector3.Lerp(q.from, q.to, a);
                    if (!Bench.On) game.fx.Tracer(Vector3.Lerp(q.from, q.to, Mathf.Max(0.05f, a - (q.gun == guns[0] ? 0.05f : 0.10f))), head);
                    continue;
                }
                rounds.RemoveAt(i);
                Land(q);
            }
        }

        // Where the sight falls: the street, or the roof in the way.
        bool Aim(out Vector3 at, out bool roof)
        {
            roof = false;
            if (!game.GroundPoint(sight, out at)) return false;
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
            at += new Vector3(Random.Range(-scatter, scatter), 0, Random.Range(-scatter, scatter));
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
        }

        void Land(Round r)
        {
            var g = r.gun;
            Vector3 p = r.to + Vector3.up * 0.4f;
            int before = game.horde.kills;
            if (g == guns[2])
            {
                game.fx.Explosion(p, g.show);
                game.fx.Heat(p, g.radius * 1.15f, 9f);
                game.fx.ShockRing(r.to, g.radius * 1.6f);
                recoil += Random.insideUnitSphere * 0.9f;
            }
            else if (g == guns[1])
            {
                game.fx.Explosion(p, g.show);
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
            int n = game.horde.kills - before;
            if (n <= 0) return;
            kills += n;
            best = Mathf.Max(best, n);
            chain = chainT > 0 ? chain + n : n;
            chainT = 1.6f;
            hitT = 0.22f;
            chainText.transform.localScale = Vector3.one * Mathf.Min(1.9f, 1.25f + n * 0.02f);
            if (shout <= 0.4f && n >= 12) Say(n >= 35 ? Great[Random.Range(0, Great.Length)] : Good[Random.Range(0, Good.Length)]);
        }

        void Show(float real)
        {
            chainT -= real; hitT -= real; shout -= real;
            flash = Mathf.Max(0, flash - real * 2.2f);
            snow.color = new Color(1, 1, 1, 0.02f + flash * 0.5f);
            snow.uvRect = new Rect(Random.value, Random.value, Screen.width / 384f, Screen.height / 384f);
            lines.uvRect = new Rect(0, Time.unscaledTime * 0.6f, 1, Screen.height / 4f);
            if (negative != null && negative.gameObject.activeSelf != black) negative.gameObject.SetActive(black);
            modeText.text = black ? "BLK HOT" : "WHT HOT";

            float left = stay - t;
            timeText.text = "STATION  " + Mathf.CeilToInt(left) + " s";
            timeText.alpha = left < 8f && Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.2f ? 0.3f : 0.95f;
            killText.text = "KILLS  " + kills;
            voice.alpha = Mathf.Clamp01(shout * 2f);

            for (int i = 0; i < 3; i++)
            {
                var g = guns[i];
                bool on = i == pick;
                gunText[i].text = (i + 1) + "   " + g.name + "    " + (g.loading > 0 ? "LOADING" : g.left.ToString());
                gunText[i].color = new Color(1, 1, 1, on ? 1f : 0.45f);
                float v = g.loading > 0 ? 1f - g.loading / g.reload : g.left / (float)g.clip;
                gunBar[i].rectTransform.sizeDelta = new Vector2(240f * Mathf.Clamp01(v), on ? 8 : 5);
            }

            float sf = canvas.scaleFactor;
            cross.anchoredPosition = sight / sf;
            bool valid = Aim(out Vector3 at, out bool roof);
            var gun = guns[pick];
            float gap = 12f;
            if (valid)
            {
                Vector3 edge = game.cam.WorldToScreenPoint(at + game.cam.transform.right * gun.radius), mid = game.cam.WorldToScreenPoint(at);
                gap = Mathf.Max(10f, Mathf.Abs(edge.x - mid.x) / sf);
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
            sightText.text = gun.loading > 0 ? "LOADING  " + gun.loading.ToString("0.0") : roof ? "ROOF" : "";
            chainText.rectTransform.anchoredPosition = new Vector2(0, Mathf.Max(90f, gap + len + 30f));
            chainText.text = chain > 3 && chainT > 0 ? "x" + chain : "";
            chainText.alpha = Mathf.Clamp01(chainT * 2f);
            chainText.transform.localScale = Vector3.Lerp(chainText.transform.localScale, Vector3.one, 1f - Mathf.Exp(-real * 10f));

            bool danger = false;
            int n = 0;
            foreach (var u in game.units)
            {
                if (u.dead) continue;
                Vector3 up = u.transform.position, d = up - at;
                d.y = 0;
                if (valid && !u.Air && !u.OnRoof && d.magnitude < gun.radius * 0.8f + 3f) danger = true;
                if (n >= Friends) continue;
                Vector3 sp = game.cam.WorldToScreenPoint(up + Vector3.up * 0.9f);
                if (sp.z < 0 || sp.x < 0 || sp.y < 0 || sp.x > Screen.width || sp.y > Screen.height) continue;
                var box = friend[n++];
                if (!box.gameObject.activeSelf) box.gameObject.SetActive(true);
                box.anchoredPosition = new Vector2(sp.x, sp.y) / sf;
                box.sizeDelta = Vector2.one * Mathf.Clamp((u.Infantry ? 300f : 760f) / fov, 14f, 110f);
            }
            for (int i = n; i < Friends; i++) if (friend[i].gameObject.activeSelf) friend[i].gameObject.SetActive(false);
            dangerText.alpha = danger && !game.up.safe ? (Mathf.Repeat(Time.unscaledTime, 0.4f) < 0.25f ? 1f : 0.25f) : 0f;

            Vector3 cp = game.cam.transform.position;
            float head = game.cam.transform.eulerAngles.y, slant = (at - cp).magnitude, el = -Mathf.Asin((cp.y - at.y) / Mathf.Max(1f, slant)) * Mathf.Rad2Deg;
            dataText.text = "ALT  " + Mathf.RoundToInt(cp.y * 32.8f) + " FT\nRNG  " + Mathf.RoundToInt(slant * 10f) + " M\nEL  " + el.ToString("0.0") +
                "\nGRID  " + Mathf.RoundToInt(5000 + at.x * 10).ToString("0000") + " " + Mathf.RoundToInt(5000 + at.z * 10).ToString("0000") + "\nLENS  " + (26f / fov).ToString("0.0") + "x";
            for (int i = 0; i < tapeText.Length; i++)
            {
                float d = Mathf.Round(head / 10f) * 10f + (i - 4) * 10f;
                tapeText[i].rectTransform.anchoredPosition = new Vector2((d - head) * 8f, 0);
                tapeText[i].text = Mathf.RoundToInt(Mathf.Repeat(d, 360f)).ToString("000");
                tapeText[i].alpha = 0.9f - Mathf.Abs(d - head) * 0.017f;
            }
        }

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
            foreach (var r in rounds) Land(r);
            rounds.Clear();
            Restore();
            game.cam.fieldOfView = oldFov;
            if (brain != null) brain.enabled = true;
            game.rig.MoveTo(look);
            game.rig.inputEnabled = game.state == GameState.Playing;
            game.hud.ShowHud(true);
            if (game.state == GameState.Playing)
                game.hud.Banner(kills + " KILLS", "AC-130 off station. Best shell " + best + (hurt > 0 ? ". Friendly hits " + hurt : "") + ".", Palette.Accent, 3.5f);
            game.spectre = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            Restore();
        }
    }
}
