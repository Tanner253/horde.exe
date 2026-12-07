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
    public class Intro : MonoBehaviour
    {
        public static bool Running { get; private set; }
        public static bool Wanted { get { return PlayerPrefs.GetInt("introSeen", 0) == 0 || PlayerPrefs.GetInt("intro", 0) == 1; } }

        const float Length = 18f;
        Game game;
        float t;
        Transform heli, frame, disc, tailDisc;
        Vector3 landAt, heliFrom, heliVel;
        float heliYaw, heliSpin, burnT;
        bool hit, down, out1, struck1, struck2, mopped;
        CinemachineBrain brain;
        float oldFov;
        Canvas canvas;
        TextMeshProUGUI subtitle, skip;
        RectTransform barTop, barBottom;
        Image fade;
        AudioSource rotor;
        readonly List<string> said = new List<string>();

        static readonly (float at, string key, string text)[] Lines =
        {
            (0.6f, "intro1", "Command, this is Sergeant Hale. The city's gone. We are the last cordon."),
            (5.2f, "intro2", "Air support is clearing the park. We're taking fire. Brace, brace, brace!"),
            (11.2f, "intro3", "Alright, we're down. That tent is your command post. Lose it and it's over."),
            (15.6f, "intro4", "Recruit squads from the panel below. Drag to select them, right-click to move."),
            (21.0f, "intro5", "Take buildings, search them for supplies, and grab the drops in the streets."),
            (26.0f, "intro6", "They come in waves, louder every time. Hold the cordon!")
        };

        public static void Play(Game g)
        {
            var go = new GameObject("Intro");
            var i = go.AddComponent<Intro>();
            i.game = g;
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
            // The last of a horde in the park.
            for (int k = 0; k < 160; k++)
            {
                Vector3 p = h + new Vector3(Random.Range(-45f, 45f), 0, Random.Range(8f, 70f));
                if (game.grid.solid[MapGrid.CY(p.z) * MapGrid.N + MapGrid.CX(p.x)] == MapGrid.Open) game.horde.Spawn(p.x, p.z, 120f, Random.Range(1.6f, 2.4f));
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
            frame = new GameObject("Frame").transform;
            frame.SetParent(heli, false);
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
            skip = Text(root, 18, new Vector2(1, 0), new Vector2(-60, 22), new Vector2(500, 30));
            skip.alignment = TextAlignmentOptions.Right;
            skip.color = new Color(0.66f, 0.64f, 0.57f);
            skip.text = "Any key to skip";
            fade = Box(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8000, 8000), Color.black).GetComponent<Image>();
        }

        // ---- the shot ---------------------------------------------------------------------------

        void LateUpdate()
        {
            if (game == null) return;
            if (game.state == GameState.Paused) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            t += dt;
            foreach (var l in Lines)
                if (t >= l.at && !said.Contains(l.key))
                {
                    said.Add(l.key);
                    game.sfx.Say(l.key, 0f);
                    if (canvas != null) subtitle.text = l.text;
                }
            if (canvas != null) game.noise.Clear();
            if (canvas == null)
            {
                // The film is over: the last tips play while you already have control.
                if (said.Count >= Lines.Length && t > 30f) Destroy(gameObject);
                return;
            }
            Skippable();
            fade.color = new Color(0, 0, 0, Mathf.Clamp01(1f - t / 1.2f));
            Strikes();
            FlyHeli(dt);
            Camera(dt);
            if (t >= Length) Finish();
        }

        void Skippable()
        {
            if (t < 0.6f) return;
            var k = Keyboard.current;
            var m = Mouse.current;
            var s = Touchscreen.current;
            bool any = (k != null && k.anyKey.wasPressedThisFrame) || (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame))
                || (s != null && s.primaryTouch.press.wasPressedThisFrame);
            if (!any) return;
            // Jump to the end of it: horde gone, men on the ground.
            struck1 = struck2 = true;
            if (!down) Land(false);
            MopUp();
            if (!out1) Disembark();
            Finish();
        }

        void Strikes()
        {
            Vector3 h = game.hq.pos;
            if (!struck1 && t > 4.0f) { struck1 = true; game.StartCoroutine(Run(h + new Vector3(-40f, 0, 40f), new Vector3(1f, 0, 0.15f).normalized)); }
            if (!struck2 && t > 6.2f) { struck2 = true; game.StartCoroutine(Run(h + new Vector3(8f, 0, 52f), new Vector3(0.2f, 0, -1f).normalized)); }
            if (!mopped && t > 11f) MopUp();
        }

        System.Collections.IEnumerator Run(Vector3 start, Vector3 dir)
        {
            game.sfx.Ui(game.sfx.jet, 0.7f);
            yield return new WaitForSeconds(0.9f);
            for (int k = 0; k < 10; k++)
            {
                Vector3 p = start + dir * (k * 8.5f) + new Vector3(Random.Range(-2f, 2f), 0, Random.Range(-2f, 2f));
                if ((p - landAt).magnitude > 12f)
                {
                    game.fx.Explosion(p + Vector3.up, 6.5f);
                    game.horde.DamageRadius(p.x, p.z, 10f, 2000f, 4f);
                }
                yield return new WaitForSeconds(0.09f);
            }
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
                game.fx.Explosion(new Vector3(game.horde.px[z], 1f, game.horde.pz[z]), 2.5f);
            }
            game.horde.DamageRadius(h.x, h.z + 30f, 62f, 1e5f);
            game.horde.SleepAll();
        }

        void FlyHeli(float dt)
        {
            if (heli == null || down) return;
            float spin = t * (hit ? 900f : 1100f);
            if (disc != null) disc.localRotation = Quaternion.Euler(0, spin, 0);
            if (tailDisc != null) tailDisc.localRotation = Quaternion.Euler(0, spin * 1.7f, 0);
            if (rotor != null) rotor.volume = Sfx.Master * 0.7f * Mathf.Clamp01((t - 1.5f) / 2f);
            Vector3 p = heli.position;
            if (!hit)
            {
                // Coming in low and fast, nose down.
                float k = Mathf.Clamp01((t - 1.5f) / 6.5f);
                Vector3 target = Vector3.Lerp(heliFrom, landAt + new Vector3(-20f, 34f, -16f), k * k * (3f - 2f * k));
                heliVel = (target - p) / Mathf.Max(dt, 0.001f);
                heli.position = target;
                heli.rotation = Quaternion.Euler(0, heliYaw, 0);
                frame.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 6f, k), 0, Mathf.Sin(t * 1.3f) * 3f);
                if (t > 7.6f)
                {
                    hit = true;
                    heliSpin = 80f;
                    game.fx.Explosion(heli.position + heli.forward * -5f + Vector3.up * 2f, 3f);
                    game.sfx.Play(game.sfx.explosion, heli.position, 1f, 1.1f);
                    game.rig.Shake(0.5f, heli.position);
                }
                return;
            }
            // Hit in the tail: spinning round its mast and coming down onto the park.
            heliSpin = Mathf.MoveTowards(heliSpin, 420f, 260f * dt);
            heliYaw += heliSpin * dt;
            Vector3 to = landAt - p;
            float left = Mathf.Max(0.01f, 10.6f - t);
            p += new Vector3(to.x, 0, to.z) * Mathf.Min(1f, dt / left * 1.4f);
            p.y = Mathf.MoveTowards(p.y, landAt.y + 2.2f, Mathf.Max(4f, p.y / left) * dt);
            heli.position = p;
            heli.rotation = Quaternion.Euler(0, heliYaw, 0);
            frame.localRotation = Quaternion.Euler(12f + Mathf.Sin(t * 6f) * 6f, 0, Mathf.Sin(t * 4.3f) * 14f);
            if ((burnT -= dt) <= 0)
            {
                burnT = 0.05f;
                game.fx.Smoke(p + Vector3.up, Random.Range(2f, 3f), 3.5f);
                if (Random.value < 0.6f) game.fx.Flame(p + Vector3.up * 0.8f, 1.6f);
            }
            if (p.y <= landAt.y + 2.4f || t > 10.6f) Land(true);
        }

        void Land(bool show)
        {
            if (down) return;
            down = true;
            heli.position = landAt + Vector3.up * 1.6f;
            frame.localRotation = Quaternion.Euler(8f, 0, 21f);
            if (disc != null) disc.gameObject.SetActive(false);
            if (tailDisc != null) tailDisc.gameObject.SetActive(false);
            if (rotor != null) rotor.Stop();
            if (show)
            {
                game.fx.Explosion(landAt + Vector3.up, 3.5f);
                game.fx.Dust(landAt, 6f, 24, 5f, 3f);
                game.rig.Shake(1.1f, landAt);
            }
            var wreck = Mats.Lit(Palette.Scorch, 0.12f);
            foreach (var r in heli.GetComponentsInChildren<MeshRenderer>())
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++) arr[i] = wreck;
                r.sharedMaterials = arr;
            }
            game.fireZones.Add(new FireZone { pos = landAt + new Vector3(0, 0, -4f), radius = 3f, life = 18f });
            // The wreck burns a while, then is cleared away.
            heli.gameObject.AddComponent<Wreck>().game = game;
            if (!out1) Invoke(nameof(Disembark), show ? 0.9f : 0f);
        }

        void Disembark()
        {
            if (out1) return;
            out1 = true;
            Vector3 h = game.hq.pos, door = landAt + new Vector3(-3.5f, 0, -1.5f);
            for (int i = 0; i < 8; i++)
            {
                var u = game.SpawnUnit(UnitType.Rifle, door + new Vector3(Random.Range(-1.2f, 1.2f), 0, Random.Range(-1.2f, 1.2f)), 1 + i / 4);
                u.MoveTo(h + new Vector3(-9f + (i / 4) * 9f + (i % 2) * 1.9f, 0, 9f + (i % 4 / 2) * 1.9f));
            }
            // The truck came by road.
            var truck = game.SpawnUnit(UnitType.Humvee, h + new Vector3(30f, 0, -6f));
            truck.MoveTo(h + new Vector3(9f, 0, 8f));
        }

        void Camera(float dt)
        {
            Vector3 h = game.hq.pos;
            // Three moves: in high over the park, down with the transport, then round to where play starts.
            Vector3 pos, look;
            if (t < 7.5f)
            {
                float k = Mathf.SmoothStep(0, 1, t / 7.5f);
                pos = Vector3.Lerp(h + new Vector3(-150f, 120f, -150f), h + new Vector3(-75f, 55f, -60f), k);
                look = Vector3.Lerp(h + new Vector3(0, 0, 40f), heli != null ? heli.position : h, k * 0.6f);
            }
            else if (t < 12f)
            {
                float k = Mathf.SmoothStep(0, 1, (t - 7.5f) / 4.5f);
                pos = Vector3.Lerp(h + new Vector3(-75f, 55f, -60f), landAt + new Vector3(-26f, 16f, -24f), k);
                look = heli != null ? heli.position : landAt;
            }
            else
            {
                float k = Mathf.SmoothStep(0, 1, (t - 12f) / (Length - 12f));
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
            if (canvas == null) return;
            Destroy(canvas.gameObject);
            canvas = null;
            if (rotor != null && !down) rotor.Stop();
            if (heli != null && !down) Land(false);
            game.cam.fieldOfView = oldFov;
            if (brain != null) brain.enabled = true;
            game.rig.Focus(game.hq.pos + new Vector3(0, 0, Ui.Compact ? 12f : 4f), Ui.Compact ? 96f : 118f);
            game.rig.inputEnabled = game.state == GameState.Playing;
            game.hud.ShowHud(true);
            game.hq.hp = game.hq.maxHp;
            Running = false;
            // Skipped: no more talking.
            if (t < Length - 0.5f) { said.Clear(); foreach (var l in Lines) said.Add(l.key); Destroy(gameObject); }
        }

        void OnDestroy() { Running = false; }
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
