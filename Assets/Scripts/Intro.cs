using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Horde
{
    // The opening: the camera comes in over the park while jets clear the last of a horde off it, the transport
    // bringing the first squads in is hit and goes down hard by the command post, and the men climb out of the wreck
    // while the sergeant says what to do. About eighteen seconds; any key, click or touch skips it. It plays by itself
    // on the first run only; the settings can turn it back on.
    // What the film does to the fight (its bombs, the landing, the men getting out, its end) happens in the game's
    // tick (Tick, called first in every tick while the film is up), on the film's own clock t. The frame draws: the
    // camera, the transport between ticks, the words, and the hold-to-skip ring.
    public class Intro : MonoBehaviour
    {
        public static bool Running { get; private set; }
        // While the briefing is being spoken nothing else is said over it.
        public static bool Talking { get; private set; }
        public static bool Wanted { get { return PlayerPrefs.GetInt("introSeen", 0) == 0 || PlayerPrefs.GetInt("intro", 0) == 1; } }

        const float Length = 18.3f;
        Game game;
        float t;
        Transform heli, heliView, frame, disc, tailDisc;
        Smooth smooth;
        Vector3 landAt, heliFrom;
        float heliYaw, heliSpin, burnT, outAt;
        bool hit, down, out1, struck1, struck2, mopped, skipAsked;
        CinemachineBrain brain;
        float oldFov;
        Canvas canvas;
        TextMeshProUGUI subtitle, skip;
        Image ring, ringBack;
        float held;
        RectTransform barTop, barBottom;
        Image fade;
        AudioSource rotor;
        bool filmOver;

        // The briefing is one take (Audio/Announcer/briefing), so it sounds like one man talking; these are where
        // each sentence starts in it, measured from its pauses.
        const float Voice = 0.4f;
        static readonly (float at, string text)[] Lines =
        {
            (0.0f, L.N("Command, this is Sergeant Hale. The city's gone. We are the last cordon.")),
            (5.9f, L.N("Air support is clearing the park. We're taking fire. Brace, brace, brace!")),
            (11.6f, L.N("Alright, we're down. That tent is your command post. Lose it and it's over.")),
            (17.7f, L.N("Recruit squads from the panel below. Drag to select them, right-click to move.")),
            (23.7f, L.N("Take buildings, search them for supplies, and grab the drops in the streets.")),
            (29.0f, L.N("They come in waves, louder every time. Hold the cordon!")),
            (34.0f, "")
        };
        AudioSource voice;
        bool voiceHeld;
        int line = -1;

        public static void Play(Game g)
        {
            var go = new GameObject("Intro");
            var i = go.AddComponent<Intro>();
            i.game = g;
            g.film = i;
            i.Begin();
        }

        void Begin()
        {
            Running = true;
            PlayerPrefs.SetInt("introSeen", 1);
            PlayerPrefs.Save();
            Vector3 h = game.hq.pos;
            landAt = h + new Vector3(-17f, 0, 24f);
            // The men are on the transport, not on the ground yet.
            foreach (var u in game.units.ToArray()) u.Discharge();
            game.units.RemoveAll(u => u.dead);
            // The last of a horde in the park. The film kills them, not the player: the run starts with no kills and
            // the supply it was given (Finish turns the counting back on).
            game.horde.uncounted = true;
            for (int k = 0; k < 160; k++)
            {
                Vector3 p = h + new Vector3(Rng.Sim.Range(-45f, 45f), 0, Rng.Sim.Range(8f, 70f));
                if (game.grid.solid[MapGrid.CY(p.z) * MapGrid.N + MapGrid.CX(p.x)] == MapGrid.Open) game.horde.Spawn(p.x, p.z, 120f, Rng.Sim.Range(1.6f, 2.4f));
            }
            game.waveTimer += Length + 6f;
            game.rig.inputEnabled = false;
            game.hud.ShowHud(false);
            brain = game.cam.GetComponent<CinemachineBrain>();
            if (brain != null) brain.enabled = false;
            oldFov = game.cam.fieldOfView;
            BuildHeli();
            BuildScreen();
        }

        void BuildHeli()
        {
            heliFrom = landAt + new Vector3(-170f, 52f, -150f);
            heli = new GameObject("Transport").transform;
            heli.position = heliFrom;
            // heli is where the film's clock has it; what is drawn hangs under heliView, blended between ticks.
            heliView = new GameObject("View").transform;
            heliView.SetParent(heli, false);
            smooth = new Smooth(heli, heliView);
            frame = new GameObject("Frame").transform;
            frame.SetParent(heliView, false);
            var model = new GameObject("Model").transform;
            model.SetParent(frame, false);
            model.localScale = Vector3.one * 0.62f;
            model.localRotation = Quaternion.Euler(0, 180f, 0);
            model.localPosition = new Vector3(0, -2.7f, 0);
            var pf = EnvLibrary.Model("heli_body");
            if (pf != null) Instantiate(pf, model);
            disc = HeliBody.Rotor(model, new Vector3(0f, 6.29f, 0f), 9.6f, 4, Vector3.up);
            tailDisc = HeliBody.Rotor(model, new Vector3(1.05f, 6.85f, 16.02f), 2.3f, 4, Vector3.right);
            Vector3 to = landAt - heliFrom;
            heliYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            if (game.sfx.rotor != null)
            {
                rotor = gameObject.AddComponent<AudioSource>();
                rotor.clip = game.sfx.rotor;
                rotor.loop = true;
                rotor.volume = 0f;
                rotor.Play();
            }
        }

        RectTransform Box(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color c)
        {
            var rt = (RectTransform)new GameObject("Box", typeof(RectTransform)).transform;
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

        TextMeshProUGUI Text(Transform parent, float size, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var rt = (RectTransform)new GameObject("Text", typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var x = rt.gameObject.AddComponent<TextMeshProUGUI>();
            var f = Resources.Load<TMP_FontAsset>("Fonts/Roboto-Bold SDF");
            LangFonts.Tmp(f);
            if (f != null) x.font = f;
            x.fontSize = size;
            x.alignment = TextAlignmentOptions.Center;
            x.color = new Color(0.92f, 0.89f, 0.8f);
            x.raycastTarget = false;
            return x;
        }

        void BuildScreen()
        {
            var go = new GameObject("IntroScreen", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 1f;
            var root = (RectTransform)go.transform;
            barTop = Box(root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(8000, 110), Color.black);
            barBottom = Box(root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(8000, 150), Color.black);
            subtitle = Text(root, 30, new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(1500, 80));
            // Hold to skip, with a ring that fills: a tap never throws the film away by accident.
            skip = Text(root, 17, new Vector2(0.5f, 0), new Vector2(14, 14), new Vector2(420, 30));
            skip.color = new Color(0.66f, 0.64f, 0.57f);
            skip.text = L.T("HOLD SPACE TO SKIP");
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1.5f - Mathf.Abs(d - 27f))));
            }
            tex.Apply();
            var ringSprite = Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
            var back = Box(root, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(-96, 29), new Vector2(26, 26), new Color(1, 1, 1, 0.18f)).GetComponent<Image>();
            back.sprite = ringSprite;
            ring = Box(root, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(-96, 29), new Vector2(26, 26), new Color(0.94f, 0.68f, 0.26f)).GetComponent<Image>();
            ring.sprite = ringSprite;
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillAmount = 0;
            ringBack = back;
            fade = Box(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8000, 8000), Color.black).GetComponent<Image>();
        }

        // ---- the shot ---------------------------------------------------------------------------

        // A tick of the film: its clock, and everything it does to the fight.
        public void Tick(float dt)
        {
            t += dt;
            if (filmOver) return;
            if (skipAsked) { Skip(); return; }
            Strikes(dt);
            FlyHeli(dt);
            if (down && !out1 && t >= outAt) Disembark();
            // Nothing the film does wakes the city.
            game.noise.Clear();
            if (t >= Length) Finish();
        }

        void LateUpdate()
        {
            if (game == null) return;
            // The briefing waits out a pause with the subtitles (they run on the film's clock), and follows the Voice
            // and Master levels as they are moved, in the pause's SETTINGS too.
            bool paused = game.state == GameState.Paused;
            if (voice != null && paused && voice.isPlaying) { voice.Pause(); voiceHeld = true; }
            else if (voice != null && !paused && voiceHeld) { voice.UnPause(); voiceHeld = false; }
            if (voice != null) voice.volume = Sfx.Speech;
            if (paused) return;
            if (voice == null && t >= Voice)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.clip = Resources.Load<AudioClip>("Audio/Announcer/briefing");
                voice.volume = Sfx.Speech;
                if (voice.clip != null) voice.Play();
            }
            Talking = voice != null && voice.isPlaying;
            while (line + 1 < Lines.Length && t - Voice >= Lines[line + 1].at)
            {
                line++;
                if (subtitle != null) subtitle.text = L.T(Lines[line].text);
            }
            if (filmOver)
            {
                // The film is over: the last of the briefing plays while you already have control.
                if (line >= Lines.Length - 1) Destroy(gameObject);
                return;
            }
            Skippable();
            // The film as it is at this frame's moment: part of a tick behind where the last tick has it.
            float now = Mathf.Max(0f, t - (1f - game.Alpha) * Game.TickDt);
            fade.color = new Color(0, 0, 0, Mathf.Clamp01(1f - now / 1.2f));
            DrawHeli(now);
            Camera(now, Mathf.Min(Time.deltaTime, 0.05f));
        }

        float fitFor = -1f;

        // On a phone the words are sized in the interface's units and sit above the home bar; a browser on a phone
        // reports a keyboard too, so the prompt goes by Ui.Touch rather than by which devices exist.
        void FitWords()
        {
            float key = Screen.height * 7919f + Ui.Scale * 31f + Ui.Safe.w + (Ui.Compact ? 0.5f : 0f) + (Ui.Touch ? 0.25f : 0f);
            if (key == fitFor || skip == null) return;
            fitFor = key;
            skip.text = Ui.Touch ? L.T("HOLD ANYWHERE TO SKIP") : L.T("HOLD SPACE TO SKIP");
            if (!Ui.Compact)
            {
                skip.fontSize = 17; subtitle.fontSize = 30;
                skip.rectTransform.anchoredPosition = new Vector2(14, 14);
                subtitle.rectTransform.anchoredPosition = new Vector2(0, 52);
                ring.rectTransform.anchoredPosition = ringBack.rectTransform.anchoredPosition = new Vector2(Ui.Touch ? -122 : -96, 29);
                ring.rectTransform.sizeDelta = ringBack.rectTransform.sizeDelta = new Vector2(26, 26);
                return;
            }
            float f = Ui.Scale * 1080f / Mathf.Max(1, Screen.height), low = (Ui.Safe.w + 8f) * f;
            skip.fontSize = 12f * f;
            subtitle.fontSize = 14f * f;
            skip.rectTransform.sizeDelta = new Vector2(240f * f, 18f * f);
            skip.rectTransform.anchoredPosition = new Vector2(12f * f, low);
            subtitle.rectTransform.sizeDelta = new Vector2(1500, 34f * f);
            subtitle.rectTransform.anchoredPosition = new Vector2(0, low + 17f * f);
            ring.rectTransform.anchoredPosition = ringBack.rectTransform.anchoredPosition = new Vector2(-84f * f, low + 9f * f);
            ring.rectTransform.sizeDelta = ringBack.rectTransform.sizeDelta = new Vector2(20f * f, 20f * f);
        }

        void Skippable()
        {
            FitWords();
            var k = Keyboard.current;
            var m = Mouse.current;
            var s = Touchscreen.current;
            bool hold = (k != null && k.spaceKey.isPressed) || (m != null && m.leftButton.isPressed) || (s != null && s.primaryTouch.press.isPressed);
            held = hold ? held + Time.unscaledDeltaTime : Mathf.Max(0, held - Time.unscaledDeltaTime * 3f);
            ring.fillAmount = Mathf.Clamp01(held / 0.8f);
            skip.color = hold ? new Color(0.92f, 0.89f, 0.8f) : new Color(0.66f, 0.64f, 0.57f);
            // The next tick ends the film.
            if (held >= 0.8f) skipAsked = true;
        }

        // Jump to the end of it: horde gone, men on the ground.
        void Skip()
        {
            struck1 = struck2 = true;
            passes.Clear();
            if (!down) Land(false);
            MopUp();
            if (!out1) Disembark();
            Finish();
        }

        // One pass of the jets: ten bombs along a line, the first 0.9 s after the jets are heard, then 0.09 s apart.
        class Pass { public Vector3 start, dir; public float wait; public int k; }
        readonly List<Pass> passes = new List<Pass>();

        void Jets(Vector3 start, Vector3 dir)
        {
            game.sfx.Ui(game.sfx.jet, 0.7f);
            passes.Add(new Pass { start = start, dir = dir, wait = 0.9f });
        }

        void Strikes(float dt)
        {
            Vector3 h = game.hq.pos;
            if (!struck1 && t > 4.0f) { struck1 = true; Jets(h + new Vector3(-40f, 0, 40f), new Vector3(1f, 0, 0.15f).normalized); }
            if (!struck2 && t > 6.8f) { struck2 = true; Jets(h + new Vector3(8f, 0, 52f), new Vector3(0.2f, 0, -1f).normalized); }
            for (int i = passes.Count - 1; i >= 0; i--)
            {
                var s = passes[i];
                s.wait -= dt;
                for (; s.wait <= 0 && s.k < 10; s.k++, s.wait += 0.09f)
                {
                    Vector3 p = s.start + s.dir * (s.k * 8.5f) + new Vector3(Rng.Sim.Range(-2f, 2f), 0, Rng.Sim.Range(-2f, 2f));
                    if ((p - landAt).magnitude <= 12f) continue;
                    game.Blast(p + Vector3.up, 6.5f);
                    game.horde.DamageRadius(p.x, p.z, 10f, 2000f, 4f);
                }
                if (s.k >= 10) passes.RemoveAt(i);
            }
            if (!mopped && t > 12.2f) MopUp();
        }

        // Whatever the jets left, the door gunners finish off as they come down.
        void MopUp()
        {
            mopped = true;
            Vector3 h = game.hq.pos;
            for (int k = 0; k < 6; k++)
            {
                int z = game.horde.FindNearest(h.x, h.z + 30f, 60f, false);
                if (z < 0) break;
                game.Blast(new Vector3(game.horde.px[z], 1f, game.horde.pz[z]), 2.5f);
            }
            game.horde.DamageRadius(h.x, h.z + 30f, 62f, 1e5f);
            game.horde.SleepAll();
        }

        // The transport on the screen at the film's moment `now`: between ticks, rotors turning, rocking.
        void DrawHeli(float now)
        {
            if (heli == null || down) return;
            smooth.Draw(game.Alpha);
            float spin = now * (hit ? 900f : 1100f);
            if (disc != null) disc.localRotation = Quaternion.Euler(0, spin, 0);
            if (tailDisc != null) tailDisc.localRotation = Quaternion.Euler(0, spin * 1.7f, 0);
            if (rotor != null) rotor.volume = Sfx.World * 0.35f * Mathf.Clamp01((now - 1.5f) / 2f);
            if (hit) frame.localRotation = Quaternion.Euler(12f + Mathf.Sin(now * 6f) * 6f, 0, Mathf.Sin(now * 4.3f) * 14f);
            else frame.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 6f, Mathf.Clamp01((now - 1.5f) / 7.8f)), 0, Mathf.Sin(now * 1.3f) * 3f);
        }

        // Where the transport is: its flight in, the hit, the fall, and the moment it is down.
        void FlyHeli(float dt)
        {
            if (heli == null || down) return;
            smooth.Keep();
            Vector3 p = heli.position;
            if (!hit)
            {
                // Coming in low and fast, nose down.
                float k = Mathf.Clamp01((t - 1.5f) / 7.8f);
                Vector3 target = Vector3.Lerp(heliFrom, landAt + new Vector3(-20f, 34f, -16f), k * k * (3f - 2f * k));
                heli.position = target;
                heli.rotation = Quaternion.Euler(0, heliYaw, 0);
                if (t > 8.9f)
                {
                    hit = true;
                    heliSpin = 80f;
                    game.Blast(heli.position + heli.forward * -5f + Vector3.up * 2f, 3f);
                    game.sfx.Play(game.sfx.explosion, heli.position, 1f, 1.1f);
                    game.rig.Shake(0.5f, heli.position);
                }
                return;
            }
            // Hit in the tail: spinning round its mast and coming down onto the park.
            heliSpin = Mathf.MoveTowards(heliSpin, 420f, 260f * dt);
            heliYaw += heliSpin * dt;
            Vector3 to = landAt - p;
            float left = Mathf.Max(0.01f, 11.9f - t);
            p += new Vector3(to.x, 0, to.z) * Mathf.Min(1f, dt / left * 1.4f);
            p.y = Mathf.MoveTowards(p.y, landAt.y + 2.2f, Mathf.Max(4f, p.y / left) * dt);
            heli.position = p;
            heli.rotation = Quaternion.Euler(0, heliYaw, 0);
            if ((burnT -= dt) <= 0)
            {
                burnT = 0.05f;
                game.fx.Smoke(p + Vector3.up, Random.Range(2f, 3f), 3.5f);
                if (Random.value < 0.6f) game.fx.Flame(p + Vector3.up * 0.8f, 1.6f);
            }
            if (p.y <= landAt.y + 2.4f || t > 11.9f) Land(true);
        }

        void Land(bool show)
        {
            if (down) return;
            down = true;
            heli.position = landAt + Vector3.up * 1.6f;
            smooth.Rest();
            frame.localRotation = Quaternion.Euler(8f, 0, 21f);
            if (disc != null) disc.gameObject.SetActive(false);
            if (tailDisc != null) tailDisc.gameObject.SetActive(false);
            if (rotor != null) rotor.Stop();
            if (show)
            {
                game.Blast(landAt + Vector3.up, 3.5f);
                game.fx.Dust(landAt, 6f, 24, 5f, 3f);
                game.rig.Shake(1.1f, landAt);
            }
            // Burnt: its own textures darkened to a quarter and greyed (flat black read as holes cut in the road).
            if (!WorksView.Char(heli.gameObject, 0.25f))
            {
                var wreck = Mats.Lit(Palette.Scorch, 0.12f);
                foreach (var r in heli.GetComponentsInChildren<MeshRenderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++) arr[i] = wreck;
                    r.sharedMaterials = arr;
                }
            }
            game.fireZones.Add(new FireZone { pos = landAt + new Vector3(0, 0, -4f), radius = 3f, life = 18f });
            // The wreck burns a while, then is cleared away.
            heli.gameObject.AddComponent<Wreck>().game = game;
            // The men are out a moment after it is down.
            outAt = t + (show ? 0.9f : 0f);
        }

        void Disembark()
        {
            if (out1) return;
            out1 = true;
            Vector3 h = game.hq.pos, door = landAt + new Vector3(-3.5f, 0, -1.5f);
            for (int i = 0; i < 8; i++)
            {
                var u = game.SpawnUnit(UnitType.Rifle, door + new Vector3(Rng.Sim.Range(-1.2f, 1.2f), 0, Rng.Sim.Range(-1.2f, 1.2f)), 1 + i / 4);
                u.MoveTo(h + new Vector3(-9f + (i / 4) * 9f + (i % 2) * 1.9f, 0, 9f + (i % 4 / 2) * 1.9f));
            }
            // The truck came by road.
            var truck = game.SpawnUnit(UnitType.Humvee, h + new Vector3(30f, 0, -6f));
            truck.MoveTo(h + new Vector3(9f, 0, 8f));
        }

        // t: the film's moment being drawn. dt: the frame, for how fast the camera follows.
        void Camera(float t, float dt)
        {
            Vector3 h = game.hq.pos;
            // Three moves: in high over the park, down with the transport, then round to where play starts.
            Vector3 pos, look;
            if (t < 8.8f)
            {
                float k = Mathf.SmoothStep(0, 1, t / 8.8f);
                pos = Vector3.Lerp(h + new Vector3(-150f, 120f, -150f), h + new Vector3(-75f, 55f, -60f), k);
                look = Vector3.Lerp(h + new Vector3(0, 0, 40f), heli != null ? heliView.position : h, k * 0.6f);
            }
            else if (t < 13f)
            {
                float k = Mathf.SmoothStep(0, 1, (t - 8.8f) / 4.2f);
                pos = Vector3.Lerp(h + new Vector3(-75f, 55f, -60f), landAt + new Vector3(-26f, 16f, -24f), k);
                look = heli != null ? heliView.position : landAt;
            }
            else
            {
                float k = Mathf.SmoothStep(0, 1, (t - 13f) / (Length - 13f));
                pos = Vector3.Lerp(landAt + new Vector3(-26f, 16f, -24f), h + Quaternion.Euler(0, game.rig.yaw, 0) * new Vector3(0, 0, -1f) * 70f + Vector3.up * 105f, k);
                look = Vector3.Lerp(landAt, h + new Vector3(0, 0, 6f), k);
            }
            var c = game.cam.transform;
            c.position = Vector3.Lerp(c.position, pos, t < 0.1f ? 1f : 1f - Mathf.Exp(-dt * 3f));
            c.rotation = Quaternion.Slerp(c.rotation, Quaternion.LookRotation(look - c.position), t < 0.1f ? 1f : 1f - Mathf.Exp(-dt * 4f));
            game.cam.fieldOfView = Mathf.Lerp(game.cam.fieldOfView, 38f, 1f - Mathf.Exp(-dt * 2f));
        }

        void Finish()
        {
            if (filmOver) return;
            filmOver = true;
            bool skipped = t < Length - 0.5f;
            if (skipped || voice == null) { Destroy(canvas.gameObject); canvas = null; subtitle = null; }
            else
            {
                Destroy(barTop.gameObject);
                Destroy(barBottom.gameObject);
                Destroy(skip.gameObject);
                Destroy(ring.gameObject);
                Destroy(ringBack.gameObject);
                Destroy(fade.gameObject);
                var r = subtitle.rectTransform;
                // Above the middle of the field, clear of the NEXT line under the top bar that comes up now.
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = new Vector2(0, 170f);
                subtitle.fontSize = 24;
                subtitle.fontStyle = FontStyles.Bold;
                subtitle.outlineWidth = 0.18f;
                subtitle.outlineColor = new Color32(0, 0, 0, 220);
            }
            if (rotor != null && !down) rotor.Stop();
            if (heli != null && !down) Land(false);
            if (!out1) Disembark();
            game.cam.fieldOfView = oldFov;
            if (brain != null) brain.enabled = true;
            // The same view a run starts with when there is no film: on a phone closer in, the post mid-field.
            game.rig.Focus(game.hq.pos + new Vector3(0, 0, 4f), Ui.Compact ? 72f : 118f);
            game.StreetPref();
            game.rig.inputEnabled = game.state == GameState.Playing;
            game.hud.ShowHud(true);
            game.hq.hp = game.hq.maxHp;
            game.horde.uncounted = false;
            Running = false;
            // Skipped: no more talking.
            if (skipped) { if (voice != null) voice.Stop(); Talking = false; Destroy(gameObject); }
        }

        void OnDestroy() { Running = false; Talking = false; if (game != null && game.horde != null) game.horde.uncounted = false; }
    }

    // A burnt-out airframe: smoke for a while, then it sinks away.
    public class Wreck : MonoBehaviour
    {
        public Game game;
        float t, puff;

        void Update()
        {
            if (game == null || game.state == GameState.Paused) return;
            t += Time.deltaTime;
            if ((puff -= Time.deltaTime) <= 0 && t < 40f)
            {
                puff = 0.4f;
                game.fx.Smoke(transform.position + Vector3.up * 2f, Random.Range(3f, 5f), 6f);
            }
            if (t > 70f) transform.position += Vector3.down * Time.deltaTime * 0.5f;
            if (t > 76f) Destroy(gameObject);
        }
    }
}
