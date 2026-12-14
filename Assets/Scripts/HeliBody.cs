using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // The light helicopter's airframe: flies to where it is told, leaning to accelerate and to stop, rotors blurred.
    // It flies and falls in the game's tick (Fly from its unit, Fall from the game once it is shot down); Draw puts
    // the lean and the rotors on the screen every frame.
    public class HeliBody : MonoBehaviour
    {
        Vector3 vel, acc;
        float yawRate, pitch, roll, t, pitchWas, rollWas;
        public float yaw;
        Transform disc, tailDisc, frame;
        AudioSource voice;
        Game game;
        public Unit unit;

        // view: the unit's drawn child, which the airframe hangs under.
        public static HeliBody Create(Game g, Unit unit, Transform view)
        {
            var h = unit.gameObject.AddComponent<HeliBody>();
            h.game = g;
            h.unit = unit;
            h.Build(view);
            return h;
        }

        void Build(Transform view)
        {
            frame = new GameObject("Frame").transform;
            frame.SetParent(view, false);
            var f = new GameObject("Model").transform;
            f.SetParent(frame, false);
            f.localRotation = Quaternion.Euler(0, 180f, 0);
            f.localPosition = new Vector3(0, -1.6f, 0);
            f.localScale = Vector3.one * 0.95f;
            foreach (var n in new[] { "bird_body" })
            {
                var pf = EnvLibrary.Model(n);
                if (pf != null) Instantiate(pf, f);
            }
            disc = Rotor(f, new Vector3(0.04f, 2.6f, 0.32f), 3.8f, 5, Vector3.up);
            tailDisc = Rotor(f, new Vector3(0.16f, 1.79f, 4.44f), 0.65f, 4, Vector3.right);
            yaw = transform.eulerAngles.y;
            if (game.sfx.rotor != null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.clip = game.sfx.rotor;
                voice.loop = true;
                voice.pitch = 1.25f;
                voice.volume = 0;
                voice.Play();
            }
        }

        // Blades turning too fast to follow: smeared arcs, dense near the tips.
        public static Transform Rotor(Transform parent, Vector3 at, float radius, int blades, Vector3 axis)
        {
            const int n = 192;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "RotorSmear" };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                // Each blade leaves a tail that thins behind it.
                float a01 = Mathf.Repeat(Mathf.Atan2(v, u) / 6.2832f * blades, 1f);
                float smear = Mathf.Pow(a01, 3.5f);
                float a = r > 1f ? 0f : Mathf.Clamp01((1f - r) * 30f) * (0.16f + 0.55f * smear) * Mathf.Clamp01(r * 6f);
                float tip = r > 0.93f ? 0.35f : 0.06f;
                tex.SetPixel(x, y, new Color(tip, tip, tip * 0.9f, a));
            }
            tex.Apply();
            var go = new GameObject("Rotor");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            var mb = new GameObject("Disc");
            mb.transform.SetParent(go.transform, false);
            mb.AddComponent<MeshFilter>().sharedMesh = MeshGen.GroundQuad(radius * 2f);
            var mr = mb.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Alpha(tex, new Color(0.5f, 0.5f, 0.5f, 0.5f));
            mr.shadowCastingMode = ShadowCastingMode.Off;
            // Seen from underneath and edge on as well, and the blades themselves, half there.
            var under = new GameObject("Under");
            under.transform.SetParent(mb.transform, false);
            under.transform.localRotation = Quaternion.Euler(180f, 0, 0);
            under.AddComponent<MeshFilter>().sharedMesh = mb.GetComponent<MeshFilter>().sharedMesh;
            var ur = under.AddComponent<MeshRenderer>();
            ur.sharedMaterial = mr.sharedMaterial;
            ur.shadowCastingMode = ShadowCastingMode.Off;
            var bl = new MeshBuilder();
            for (int i = 0; i < blades; i++)
            {
                var q = Quaternion.Euler(0, i * 360f / blades, 0);
                bl.Box(q * new Vector3(0, 0, radius * 0.5f), new Vector3(radius * 0.045f, radius * 0.008f, radius), q);
            }
            var bg = new GameObject("Blades");
            bg.transform.SetParent(mb.transform, false);
            bg.AddComponent<MeshFilter>().sharedMesh = bl.Build("Blades");
            var br = bg.AddComponent<MeshRenderer>();
            br.sharedMaterial = Mats.Alpha(null, new Color(0.05f, 0.05f, 0.05f, 0.3f));
            br.shadowCastingMode = ShadowCastingMode.On;
            var hub = new GameObject("Hub");
            hub.transform.SetParent(go.transform, false);
            hub.transform.localScale = new Vector3(radius * 0.09f, radius * 0.06f, radius * 0.09f);
            hub.AddComponent<MeshFilter>().sharedMesh = MeshGen.Cube();
            hub.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(Palette.Gear, 0.3f);
            return mb.transform;
        }

        public void Fly(float dt, Vector3 goal, bool look, Vector3 lookAt, float speed)
        {
            if (crashing) return;
            t += dt;
            Vector3 p = transform.position, to = goal - p;
            to.y = 0;
            float d = to.magnitude;
            Vector3 want = d < 0.5f ? Vector3.zero : to / d * Mathf.Min(speed, Mathf.Sqrt(2f * 7f * d));
            Vector3 dv = Vector3.ClampMagnitude((want - vel) * 1.6f, 10f);
            acc = Vector3.Lerp(acc, dv, 1f - Mathf.Exp(-dt * 4f));
            vel += acc * dt;
            p += vel * dt;
            // Over the roofs, whatever stands below.
            float clear = 20f;
            for (int i = 0; i < 2; i++)
            {
                Vector3 q = p + vel * i * 0.8f;
                int id = game.grid.buildingAt[MapGrid.CY(q.z) * MapGrid.N + MapGrid.CX(q.x)];
                if (id >= 0 && !game.city.buildings[id].destroyed) clear = Mathf.Max(clear, game.city.buildings[id].height + 8f);
            }
            p.y = Mathf.Lerp(p.y, clear + Mathf.Sin(t * 1.4f) * 0.3f, 1f - Mathf.Exp(-dt * 1.5f));
            float lim = MapGrid.Half - 4f;
            p.x = Mathf.Clamp(p.x, -lim, lim);
            p.z = Mathf.Clamp(p.z, -lim, lim);
            transform.position = p;

            float wantYaw = yaw;
            if (look) wantYaw = Mathf.Atan2(lookAt.x - p.x, lookAt.z - p.z) * Mathf.Rad2Deg;
            else if (vel.magnitude > 2f) wantYaw = Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg;
            yawRate += (Mathf.Clamp(Mathf.DeltaAngle(yaw, wantYaw) * 3f, -140f, 140f) - yawRate) * (1f - Mathf.Exp(-dt * 5f));
            yaw += yawRate * dt;
            Quaternion h = Quaternion.Euler(0, yaw, 0);
            Vector3 la = Quaternion.Inverse(h) * acc, lv = Quaternion.Inverse(h) * vel;
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(la.z * 2.4f + lv.z * 0.5f, -22f, 24f), 1f - Mathf.Exp(-dt * 4f));
            roll = Mathf.Lerp(roll, Mathf.Clamp(-la.x * 3f - lv.x * 0.7f - yawRate * 0.08f, -32f, 32f), 1f - Mathf.Exp(-dt * 4f));
            transform.rotation = h;
            if (Random.value < dt * 14f && p.y < 24f)
            {
                float a = Random.value * 6.283f;
                Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                game.fx.Wash(new Vector3(p.x, 0.3f, p.z) + o * 3f, o);
            }
            if (voice != null)
            {
                float far = (p - game.rig.transform.position).magnitude;
                voice.volume = Sfx.Master * 0.225f * Mathf.Clamp01(1.1f - far / 130f);
            }
        }

        public void Kick(float k) { pitch -= k; }

        // The airframe's part of the state hash.
        public void Hash(ref Fnv f)
        {
            f.Add(transform.position); f.Add(vel); f.Add(acc); f.Add(yaw); f.Add(yawRate); f.Add(pitch); f.Add(roll); f.Add(t);
            f.Add(crashing); f.Add(down); f.Add(vy); f.Add(spinRate);
        }
        public bool Down { get { return down; } }

        // The start of a tick: the lean as it stands, to draw from.
        public void Keep() { pitchWas = pitch; rollWas = roll; }

        // A frame, a of the way through the last tick: the lean, and the rotors turned by the clock of the same moment.
        public void Draw(float a)
        {
            frame.localRotation = Quaternion.Euler(Mathf.Lerp(pitchWas, pitch, a), 0, Mathf.Lerp(rollWas, roll, a));
            if (!looked) Look();
            if (down) { Wreck(); return; }
            float now = t - (1f - a) * Game.TickDt;
            // Above BlurFrom of full speed the blades are a pale, see-through disc; below it (run down after a hit) the
            // rotor's own blades are seen turning.
            bool blur = !crashing || rotorRate > 1130f * BlurFrom;
            if (blur != blurOn) Blur(blur);
            // Turned by what has passed on the game's clock since the last frame, at the rate of the moment: a rotor
            // running down then slows smoothly instead of jumping about as its rate changes.
            float step = Mathf.Clamp(now - drawnNow, 0f, 0.1f);
            drawnNow = now;
            spinAngle = Mathf.Repeat(spinAngle + step * (crashing ? rotorRate : 1130f), 360f);
            if (disc != null) disc.localRotation = Quaternion.Euler(0, spinAngle, 0);
            if (tailDisc != null && !crashing) tailDisc.localRotation = Quaternion.Euler(0, now * 600f, 0);
        }

        // ---- the rotors and the wreck as they are seen (drawn only; nothing here is part of the flight or the hash) ----
        const float BlurFrom = 0.6f;
        bool looked, blurOn, wrecked;
        float drawnNow, spinAngle;
        Renderer[] mainDisc;
        Renderer mainBlades, tailBlades;
        Transform slowRotor;
        static Texture2D blurTex;

        // A rotor at speed as the eye sees it: a light grey, mostly clear disc, a faint sweep in it and a brighter rim
        // where the tips run, about a fifth opaque on the whole. Made once and shared.
        static Texture2D BlurTexture()
        {
            if (blurTex != null) return blurTex;
            const int n = 128;
            blurTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "RotorBlur" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                float sweep = Mathf.Pow(Mathf.Repeat(Mathf.Atan2(v, u) / 6.2832f * 2f, 1f), 6f);
                float a = r > 1f ? 0f : Mathf.Clamp01((1f - r) * 24f) * Mathf.Clamp01((r - 0.08f) * 8f) * (0.15f + 0.09f * sweep + (r > 0.9f ? 0.06f * Mathf.Clamp01((r - 0.9f) * 12f) : 0f));
                float g = r > 0.9f ? 0.7f : 0.62f;
                px[y * n + x] = new Color(g, g, g * 0.97f, a);
            }
            blurTex.SetPixels32(px);
            blurTex.Apply();
            return blurTex;
        }

        // Once, at the first frame: the discs take the light blur, and the turning blades for slow speed are made ready.
        void Look()
        {
            looked = true;
            Parts(disc, out mainDisc, out mainBlades);
            Parts(tailDisc, out _, out tailBlades);
            // The main rotor's modelled blades, sized to this airframe's disc (the model is 19.2 m across).
            var pf = EnvLibrary.Model("heli_rotor");
            if (pf != null && disc != null)
            {
                slowRotor = Instantiate(pf, disc).transform;
                slowRotor.localPosition = Vector3.zero;
                slowRotor.localRotation = Quaternion.identity;
                slowRotor.localScale = Vector3.one * (3.8f * 2f / 19.2f);
                slowRotor.gameObject.SetActive(false);
            }
            Blur(true);
        }

        // A rotor from Rotor: its disc, top and underside (one material of its own, which takes the blur texture), and
        // its box blades, which no longer throw a shadow.
        static void Parts(Transform d, out Renderer[] discs, out Renderer blades)
        {
            discs = new Renderer[0];
            blades = null;
            if (d == null) return;
            var top = d.GetComponent<Renderer>();
            var under = d.Find("Under");
            var ur = under != null ? under.GetComponent<Renderer>() : null;
            if (top != null)
            {
                // Rotor() made a texture of its own for this disc; the blur replaces it, so free it rather than leak one
                // per rotor per helicopter.
                var made = top.sharedMaterial.mainTexture;
                var blur = BlurTexture();
                if (made != null && made != blur && made.name == "RotorSmear") Object.Destroy(made);
                top.sharedMaterial.mainTexture = blur;
            }
            discs = top != null && ur != null ? new[] { top, ur } : top != null ? new[] { top } : new Renderer[0];
            var bl = d.Find("Blades");
            blades = bl != null ? bl.GetComponent<Renderer>() : null;
            if (blades != null) blades.shadowCastingMode = ShadowCastingMode.Off;
        }

        void Blur(bool on)
        {
            blurOn = on;
            // At speed: the discs only. Run down: the main rotor's modelled blades (or, without the model, the box blades
            // over the disc). The tail rotor has no model; once the tail has gone its disc simply stops turning.
            bool model = !on && slowRotor != null;
            foreach (var r in mainDisc) r.enabled = !model;
            if (mainBlades != null) mainBlades.enabled = !on && !model;
            if (slowRotor != null) slowRotor.gameObject.SetActive(model);
            if (tailBlades != null) tailBlades.enabled = false;
        }

        // Down: a burnt-out wreck in its place (heli_wreck, sized to this airframe), lying level where it came down.
        void Wreck()
        {
            if (wrecked) return;
            wrecked = true;
            var pf = EnvLibrary.Model("heli_wreck");
            if (pf == null) return;
            foreach (var r in frame.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var w = Instantiate(pf, frame.parent).transform;
            w.localPosition = new Vector3(0, -0.6f, 0);
            w.localRotation = Quaternion.Euler(0, 180f + Random.Range(-15f, 15f), 0);
            w.localScale = Vector3.one * (6.6f / 14.8f);
        }

        // ---- brought down ------------------------------------------------------------------------
        // As Zona's falls: the rotor runs down and stops holding it up, the tail goes so it spins round its mast
        // faster and faster, the nose drops, it trails smoke and fire and falls, and it hits whatever is under it.
        bool crashing, down;
        float vy, spinRate, burnT, wreckT, rotorRate = 420f;

        public void Crash()
        {
            if (crashing) return;
            crashing = true;
            game.falling.Add(this);
            spinRate = yawRate + (Rng.Sim.Value() < 0.5f ? -60f : 60f);
            game.Blast(transform.position + Vector3.up * 0.5f, 2.2f);
            game.sfx.Play(game.sfx.explosion, transform.position, 0.8f, 1.3f);
        }

        // A tick of the fall and of the wreck, from the game (TickAir): what it lands on is part of the fight.
        public void Fall(float dt)
        {
            unit.Keep();
            t += dt;
            if (down)
            {
                // Burning where it fell, then gone.
                wreckT += dt;
                if ((burnT -= dt) <= 0 && wreckT < 22f)
                {
                    burnT = 0.35f;
                    game.fx.Smoke(transform.position + Vector3.up * 1.5f, Random.Range(3f, 5f), 5f);
                    if (wreckT < 12f) game.fx.Flame(transform.position + new Vector3(Random.Range(-1.5f, 1.5f), 0.6f, Random.Range(-1.5f, 1.5f)), 2.2f);
                }
                if (wreckT > 40f)
                {
                    transform.position += Vector3.down * dt * 0.6f;
                    if (wreckT > 44f) Destroy(gameObject);
                }
                return;
            }
            Vector3 p = transform.position;
            // Spinning up round the mast, nose going down, rocking.
            spinRate = Mathf.MoveTowards(spinRate, Mathf.Sign(spinRate == 0 ? 1 : spinRate) * 560f, 260f * dt);
            yaw += spinRate * dt;
            pitch = Mathf.MoveTowards(pitch, 24f, 18f * dt);
            roll = Mathf.Sin(t * 5.3f) * 14f + Mathf.Sin(t * 2.1f) * 8f;
            vy -= 9.8f * 0.72f * dt;
            vel *= Mathf.Exp(-dt * 0.6f);
            p += (vel + Vector3.up * vy) * dt;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
            rotorRate = Mathf.MoveTowards(rotorRate, 90f, 120f * dt);
            if (voice != null) { voice.pitch = Mathf.Max(0.35f, voice.pitch - dt * 0.25f); }
            if ((burnT -= dt) <= 0)
            {
                burnT = 0.06f;
                game.fx.Smoke(p + Vector3.up * 0.5f, Random.Range(1.5f, 2.5f), 3.5f);
                if (Random.value < 0.5f) game.fx.Flame(p + Vector3.up * 0.4f, 1.4f);
            }
            // What is under it: a roof, or the street.
            float floor = 0.2f;
            int id = game.grid.buildingAt[MapGrid.CY(p.z) * MapGrid.N + MapGrid.CX(p.x)];
            if (id >= 0 && !game.city.buildings[id].destroyed) floor = game.city.buildings[id].height + 0.3f;
            if (p.y > floor + 1.2f) return;
            // Down.
            down = true;
            p.y = floor + 0.6f;
            transform.position = p;
            pitch = Rng.Sim.Range(10f, 18f);
            roll = Rng.Sim.Range(-70f, 70f);
            if (voice != null) voice.Stop();
            game.Blast(p + Vector3.up, 5f);
            game.horde.DamageRadius(p.x, p.z, 7f, 700f);
            game.HurtAt(p, 6f, 60f);
            if (floor < 1f) game.fireZones.Add(new FireZone { pos = new Vector3(p.x, 0, p.z), radius = 5f, life = 12f, src = Game.SrcOther });
            // Burnt: its own textures at a quarter and greyed, not flat black (which reads as a hole in the ground).
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
                if (r.transform.name == "Disc" || r.transform.name == "Under" || r.transform.name == "Blades" || r.transform.name == "Hub") r.enabled = false;
            if (!WorksView.Char(gameObject, 0.25f))
            {
                var wreck = Mats.Lit(Palette.Scorch, 0.1f);
                foreach (var r in GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled) continue;
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++) arr[i] = wreck;
                    r.sharedMaterials = arr;
                }
            }
        }
        public void Off() { if (voice != null) voice.Stop(); hushed = false; }

        // The rotor's loop is set from the game's tick, which stops in a pause or a draft: it waits there too,
        // rather than droning on at its last volume.
        bool hushed;
        void LateUpdate()
        {
            if (voice == null || game == null) return;
            bool hold = game.state == GameState.Paused || game.Held;
            if (hold && !hushed && voice.isPlaying) { voice.Pause(); hushed = true; }
            else if (!hold && hushed) { voice.UnPause(); hushed = false; }
        }
    }
}
