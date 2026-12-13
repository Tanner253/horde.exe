using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // A helicopter called in over a point. It flies like one: thrust comes from tilting, so it pitches down to
    // go, rears up to stop, leans into turns, and hangs facing what it is shooting at, drifting round it.
    // Its flight and its guns run in the game's tick (Tick, from Game.TickAir); the frame only draws it part-way
    // between ticks, turns the rotors, throws up dust and sets its sound.
    public class Gunship : MonoBehaviour
    {
        const float Scale = 0.62f, Stay = 30f, Height = 27f, Ring = 44f;
        // How far round the marked point it hunts.
        public const float Reach = 58f;
        static readonly Vector3 Hub = new Vector3(0f, 6.29f, 0f), Tail = new Vector3(1.05f, 6.85f, 16.02f);

        enum Phase { In, Work, Out }

        Game game;
        Phase phase;
        Vector3 centre, vel, lastVel, exit;
        float t, work, side, gun, burst, rocket, yaw, yawRate, pitch, roll, wash, height, weave;
        int rockets, aimAt = -1;
        Transform body, disc, tailDisc;
        AudioSource voice;
        Smooth smooth;

        public static Gunship Call(Game g, Vector3 at)
        {
            var s = new GameObject("Gunship").AddComponent<Gunship>();
            s.game = g;
            s.centre = at;
            s.Build();
            return s;
        }

        // The gunship's part of the state hash.
        public void Hash(ref Fnv f)
        {
            f.Add((int)phase); f.Add(transform.position); f.Add(centre); f.Add(vel); f.Add(lastVel); f.Add(exit);
            f.Add(t); f.Add(work); f.Add(side); f.Add(gun); f.Add(burst); f.Add(rocket); f.Add(yaw); f.Add(yawRate); f.Add(pitch); f.Add(roll);
            f.Add(wash); f.Add(height); f.Add(weave); f.Add(rockets); f.Add(aimAt);
        }

        // Off station: the game starts its cooldown. Once, whether it flies off or is removed.
        void Leave()
        {
            if (game != null) game.GunshipOver(this);
        }

        void OnDestroy() { Leave(); }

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
            transform.position = centre + from * 210f + Vector3.up * 46f;
            exit = Quaternion.Euler(0, Rng.Sim.Range(-40f, 40f), 0) * -from;
            vel = -from * 42f;
            yaw = Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg;
            height = transform.position.y;
            side = Rng.Sim.Value() < 0.5f ? -1f : 1f;

            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            smooth = new Smooth(transform, body);
            // The model's nose points along -z and its origin is under the hub.
            var frame = new GameObject("Frame").transform;
            frame.SetParent(body, false);
            frame.localScale = Vector3.one * Scale;
            frame.localRotation = Quaternion.Euler(0, 180f, 0);
            frame.localPosition = new Vector3(0, -4.4f * Scale, 0);
            Part("heli_body", frame, Vector3.zero);
            disc = HeliBody.Rotor(frame, Hub, 9.6f, 4, Vector3.up);
            tailDisc = HeliBody.Rotor(frame, Tail, 2.3f, 4, Vector3.right);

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

        // Out of sight on its way home: no more ticks, and the object goes at the end of the frame.
        public bool gone;

        public void Tick(float dt)
        {
            smooth.Keep();
            t += dt;
            Fly(dt);
            if (phase == Phase.Work) Fire(dt);
            Wash(dt);
            if (phase != Phase.Out || (transform.position - centre).magnitude <= 250f) return;
            gone = true;
            Destroy(gameObject);
        }

        void LateUpdate()
        {
            if (game == null) return;
            if (!Bench.Blind)
            {
                smooth.Draw(game.Alpha);
                Spin(t - (1f - game.Alpha) * Game.TickDt);
            }
            bool playing = game.state == GameState.Playing;
            if (voice == null) return;
            voice.pitch = game.state == GameState.Paused ? 0f : 1f + Mathf.Clamp(vel.magnitude * 0.002f, 0f, 0.12f);
            // The run is over and nothing moves any more: its sound dies away.
            if (game.state == GameState.Ended) voice.volume = Mathf.MoveTowards(voice.volume, 0f, Time.unscaledDeltaTime);
            if (!playing) return;
            float d = (transform.position - game.rig.transform.position).magnitude;
            voice.volume = Sfx.Master * 0.375f * Mathf.Clamp01(1.15f - d / 190f);
            voice.panStereo = Mathf.Clamp(game.cam.transform.InverseTransformPoint(transform.position).x / 80f, -0.8f, 0.8f);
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
                float pace = 12.5f + 4f * Mathf.Sin(weave * 0.7f);
                want = along * pace - inward * (Ring - flat.magnitude) * 0.9f;
                wantHeight = Height + Mathf.Sin(weave * 0.55f) * 1.6f;
                Vector3 look = aimAt >= 0 && aimAt < game.horde.count ? new Vector3(game.horde.px[aimAt] - p.x, 0, game.horde.pz[aimAt] - p.z) : inward;
                wantYaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                if (work > Stay) { phase = Phase.Out; Leave(); }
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

        // now: its own clock at the moment being drawn.
        void Spin(float now)
        {
            // The disc turns slowly backward, the way blurred blades seem to.
            if (disc != null) disc.localRotation = Quaternion.Euler(0, now * 1010f, 0);
            if (tailDisc != null) tailDisc.localRotation = Quaternion.Euler(0, now * 600f, 0);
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
                Vector2 spread = Rng.Sim.InCircle() * (Reach - 24f);
                aimAt = h.FindNearest(centre.x + spread.x, centre.z + spread.y, 28f, false);
                burst = Rng.Sim.Range(0.7f, 1.3f);
            }
            if (aimAt >= 0 && aimAt < h.count && burst > 0 && gun <= 0)
            {
                Vector3 at = new Vector3(h.px[aimAt] + Rng.Sim.Range(-1.6f, 1.6f), 0.5f, h.pz[aimAt] + Rng.Sim.Range(-1.6f, 1.6f));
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
            if (rocket <= 0 && game.Thickest(centre, 0f, Reach, out Vector3 spot))
            {
                // A pair, one from each stub wing.
                rockets++;
                rocket = rockets % 2 == 1 ? 0.22f : Rng.Sim.Range(2.0f, 3.0f);
                Vector3 wing = transform.position + transform.right * (rockets % 2 == 1 ? 2.4f : -2.4f) - transform.up * 1.4f + transform.forward;
                game.fx.Muzzle(wing, 1.6f, transform.forward);
                game.LaunchRocket(wing, spot + new Vector3(Rng.Sim.Range(-2f, 2f), 0, Rng.Sim.Range(-2f, 2f)));
                pitch -= 1.2f;
            }
        }
    }
}
