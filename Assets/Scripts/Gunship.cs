using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // A helicopter called in over a point. It flies like one: thrust comes from tilting, so it pitches down to
    // go, rears up to stop, leans into turns, and hangs facing what it is shooting at, drifting round it.
    public class Gunship : MonoBehaviour
    {
        const float Scale = 0.62f, Stay = 24f, Height = 25f, Ring = 27f;
        static readonly Vector3 Hub = new Vector3(0f, 6.29f, 0f), Tail = new Vector3(1.05f, 6.85f, 16.02f);

        enum Phase { In, Work, Out }

        Game game;
        Phase phase;
        Vector3 centre, vel, lastVel, exit;
        float t, work, side, gun, burst, rocket, yaw, yawRate, pitch, roll, spin, wash, height, weave;
        int rockets, aimAt = -1;
        Transform body, rotor, tail, disc, tailDisc;
        AudioSource voice;

        public static void Call(Game g, Vector3 at)
        {
            var s = new GameObject("Gunship").AddComponent<Gunship>();
            s.game = g;
            s.centre = at;
            s.Build();
        }

        static Transform Part(string model, Transform parent, Vector3 at)
        {
            var pf = EnvLibrary.Model(model);
            if (pf == null) return null;
            var t = Instantiate(pf, parent).transform;
            t.localPosition = at;
            var group = t.GetComponent<LODGroup>();
            if (group != null) Destroy(group);
            return t;
        }

        void Build()
        {
            // Comes from behind the command post, over the player's shoulder.
            Vector3 from = game.hq.pos - centre;
            from.y = 0;
            from = from.sqrMagnitude < 1f ? Vector3.back : from.normalized;
            transform.position = centre + from * 190f + Vector3.up * 46f;
            exit = Quaternion.Euler(0, Random.Range(-40f, 40f), 0) * -from;
            vel = -from * 42f;
            yaw = Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg;
            height = transform.position.y;
            side = Random.value < 0.5f ? -1f : 1f;

            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            // The model's nose points along -z and its origin is under the hub.
            var frame = new GameObject("Frame").transform;
            frame.SetParent(body, false);
            frame.localScale = Vector3.one * Scale;
            frame.localRotation = Quaternion.Euler(0, 180f, 0);
            frame.localPosition = new Vector3(0, -4.4f * Scale, 0);
            Part("heli_body", frame, Vector3.zero);
            rotor = Part("heli_rotor", frame, Hub);
            tail = Part("heli_tail", frame, Tail);
            disc = Disc(frame, Hub, 9.6f, 4, Vector3.up);
            tailDisc = Disc(frame, Tail, 2.3f, 4, Vector3.right);

            if (game.sfx.rotor != null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.clip = game.sfx.rotor;
                voice.loop = true;
                voice.spatialBlend = 0f;
                voice.volume = 0f;
                voice.Play();
            }
        }

        // What an eye sees of blades turning too fast to follow: a faint disc, denser toward its rim.
        static Transform Disc(Transform parent, Vector3 at, float radius, int blades, Vector3 axis)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                float streak = Mathf.Pow(Mathf.Abs(Mathf.Cos(Mathf.Atan2(v, u) * blades * 0.5f)), 6f);
                float a = r > 1f ? 0f : Mathf.SmoothStep(0f, 1f, (1f - r) * 14f) * (0.10f + 0.20f * streak) * Mathf.Clamp01(r * 4f);
                tex.SetPixel(x, y, new Color(0.10f, 0.10f, 0.10f, a));
            }
            tex.Apply();
            var go = new GameObject("Disc");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            go.AddComponent<MeshFilter>().sharedMesh = MeshGen.GroundQuad(radius * 2f);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Alpha(tex, new Color(0.5f, 0.5f, 0.5f, 0.5f));
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        void Update()
        {
            if (game == null) return;
            if (voice != null) voice.pitch = game.state == GameState.Paused ? 0f : 1f + Mathf.Clamp(vel.magnitude * 0.002f, 0f, 0.12f);
            if (game.state == GameState.Paused) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            t += dt;
            Fly(dt);
            Spin(dt);
            if (phase == Phase.Work) Fire(dt);
            Wash(dt);
            if (voice != null)
            {
                float d = (transform.position - game.rig.transform.position).magnitude;
                voice.volume = Sfx.Master * 0.75f * Mathf.Clamp01(1.15f - d / 190f);
                voice.panStereo = Mathf.Clamp(game.cam.transform.InverseTransformPoint(transform.position).x / 80f, -0.8f, 0.8f);
            }
            if (phase == Phase.Out && (transform.position - centre).magnitude > 230f) Destroy(gameObject);
        }

        void Fly(float dt)
        {
            Vector3 p = transform.position, flat = new Vector3(p.x - centre.x, 0, p.z - centre.z), want;
            float wantYaw, wantHeight = Height, agility = 7.5f;
            weave += dt;
            if (phase == Phase.In)
            {
                // Full speed, then rear up and brake into the ring round the target.
                float gap = flat.magnitude - Ring;
                want = -flat.normalized * Mathf.Min(42f, Mathf.Sqrt(Mathf.Max(0f, gap) * 2f * 6.2f));
                wantYaw = Mathf.Atan2(-flat.x, -flat.z) * Mathf.Rad2Deg;
                agility = 9f;
                wantHeight = Mathf.Lerp(Height, 46f, Mathf.Clamp01(gap / 130f));
                if (gap < 5f) { phase = Phase.Work; work = 0; rocket = 1.4f; }
            }
            else if (phase == Phase.Work)
            {
                // Strafes round the target with its nose on it, changing its mind about which way now and then.
                work += dt;
                if (work % 8f < dt && work > 4f) side = -side;
                Vector3 inward = -flat.normalized, along = new Vector3(inward.z, 0, -inward.x) * side;
                float pace = 8.5f + 3f * Mathf.Sin(weave * 0.7f);
                want = along * pace - inward * (Ring - flat.magnitude) * 0.9f;
                wantHeight = Height + Mathf.Sin(weave * 0.55f) * 1.6f;
                Vector3 look = aimAt >= 0 && aimAt < game.horde.count ? new Vector3(game.horde.px[aimAt] - p.x, 0, game.horde.pz[aimAt] - p.z) : inward;
                wantYaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                if (work > Stay) phase = Phase.Out;
            }
            else
            {
                want = exit * 44f;
                wantYaw = Mathf.Atan2(exit.x, exit.z) * Mathf.Rad2Deg;
                wantHeight = 52f;
                agility = 8f;
            }

            // It can only accelerate as fast as it can lean.
            Vector3 dv = want - vel;
            dv.y = 0;
            Vector3 acc = Vector3.ClampMagnitude(dv * 1.4f, agility);
            lastVel = Vector3.Lerp(lastVel, acc, 1f - Mathf.Exp(-dt * 3.2f));
            vel += lastVel * dt;
            height = Mathf.Lerp(height, wantHeight, 1f - Mathf.Exp(-dt * 0.9f));
            p += vel * dt;
            p.y = height + Mathf.Sin(t * 1.3f) * 0.25f + Mathf.Sin(t * 2.9f) * 0.08f;
            transform.position = p;

            // Nose comes round like something heavy: a spring, not a snap.
            float err = Mathf.DeltaAngle(yaw, wantYaw);
            yawRate += (Mathf.Clamp(err * 2.2f, -75f, 75f) - yawRate) * (1f - Mathf.Exp(-dt * 3f));
            yaw += yawRate * dt;
            Quaternion heading = Quaternion.Euler(0, yaw, 0);
            Vector3 la = Quaternion.Inverse(heading) * lastVel, lv = Quaternion.Inverse(heading) * vel;
            float wantPitch = Mathf.Clamp(la.z * 2.6f + lv.z * 0.28f, -24f, 22f);
            float wantRoll = Mathf.Clamp(-la.x * 3.2f - lv.x * 0.55f - yawRate * 0.10f, -30f, 30f);
            pitch = Mathf.Lerp(pitch, wantPitch, 1f - Mathf.Exp(-dt * 2.6f));
            roll = Mathf.Lerp(roll, wantRoll, 1f - Mathf.Exp(-dt * 2.6f));
            // Recoil of the cannon and the shiver of the airframe.
            float shiver = Mathf.PerlinNoise(t * 9f, 0.3f) - 0.5f;
            transform.rotation = heading * Quaternion.Euler(pitch + shiver * 0.8f, 0, roll + (Mathf.PerlinNoise(0.7f, t * 8f) - 0.5f) * 0.9f);
        }

        void Spin(float dt)
        {
            spin += dt * 1150f;
            if (rotor != null) rotor.localRotation = Quaternion.Euler(0, spin, 0);
            if (tail != null) tail.localRotation = Quaternion.Euler(spin * 2.3f, 0, 0);
            // The disc turns slowly backward, the way blurred blades seem to.
            if (disc != null) disc.localRotation = Quaternion.Euler(0, -t * 60f, 0);
            if (tailDisc != null) tailDisc.localRotation = Quaternion.Euler(t * 95f, 0, 0) * Quaternion.FromToRotation(Vector3.up, Vector3.right);
        }

        void Wash(float dt)
        {
            wash -= dt;
            if (wash > 0) return;
            wash = 0.06f;
            Vector3 p = transform.position;
            float a = Random.value * 6.283f, strength = Mathf.Clamp01(1.4f - p.y / 60f);
            if (Random.value > strength) return;
            Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 at = new Vector3(p.x, 0.3f, p.z) + o * Random.Range(4f, 8f);
            if (game.grid.solid[MapGrid.CY(at.z) * MapGrid.N + MapGrid.CX(at.x)] == MapGrid.Wall) return;
            game.fx.Wash(at, o);
        }

        void Fire(float dt)
        {
            var h = game.horde;
            gun -= dt;
            burst -= dt;
            rocket -= dt;
            Vector3 chin = transform.position + transform.forward * 4.2f - transform.up * 2.4f;
            if (aimAt < 0 || aimAt >= h.count || burst <= -0.5f)
            {
                aimAt = h.FindNearest(centre.x + Random.Range(-15f, 15f), centre.z + Random.Range(-15f, 15f), 18f, false);
                burst = Random.Range(0.7f, 1.3f);
            }
            if (aimAt >= 0 && aimAt < h.count && burst > 0 && gun <= 0)
            {
                Vector3 at = new Vector3(h.px[aimAt] + Random.Range(-1.6f, 1.6f), 0.5f, h.pz[aimAt] + Random.Range(-1.6f, 1.6f));
                Vector3 dir = (at - chin).normalized;
                // Only when the nose is on it.
                if (Vector3.Angle(new Vector3(dir.x, 0, dir.z), new Vector3(transform.forward.x, 0, transform.forward.z)) < 38f)
                {
                    gun = 0.085f;
                    game.fx.Tracer(chin, at);
                    game.fx.Muzzle(chin, 1.5f, dir);
                    game.fx.Spark(at);
                    h.DamageRadius(at.x, at.z, 1.9f, 95f);
                    game.sfx.Play(game.sfx.mg, at, 0.36f, Random.Range(0.7f, 0.8f), 0.05f);
                    pitch -= 0.35f;
                }
            }
            if (rocket <= 0 && game.Thickest(centre, 0f, 24f, out Vector3 spot))
            {
                // A pair, one from each stub wing.
                rockets++;
                rocket = rockets % 2 == 1 ? 0.22f : Random.Range(2.0f, 3.0f);
                Vector3 wing = transform.position + transform.right * (rockets % 2 == 1 ? 2.4f : -2.4f) - transform.up * 1.4f + transform.forward;
                game.fx.Muzzle(wing, 1.6f, transform.forward);
                game.LaunchRocket(wing, spot + new Vector3(Random.Range(-2f, 2f), 0, Random.Range(-2f, 2f)));
                pitch -= 1.2f;
            }
        }
    }
}
