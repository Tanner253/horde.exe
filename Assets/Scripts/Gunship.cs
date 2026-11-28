using UnityEngine;

namespace Horde
{
    // A helicopter called in over a point: flies in, circles it firing its cannon and the odd rocket, and leaves.
    public class Gunship : MonoBehaviour
    {
        Game game;
        Vector3 centre, from;
        float t, angle, gun, rocket, bank;
        Transform model;
        const float Stay = 22f, Radius = 24f, Height = 27f, Arrive = 4f;

        public static void Call(Game g, Vector3 at)
        {
            var go = new GameObject("Gunship");
            var s = go.AddComponent<Gunship>();
            s.game = g;
            s.centre = at;
            s.from = at + new Vector3(-150f, 55f, -90f);
            var pf = EnvLibrary.Model("apache");
            if (pf != null)
            {
                s.model = Instantiate(pf, go.transform).transform;
                s.model.localScale = Vector3.one * 0.62f;
                // The model's nose points along -z.
                s.model.localRotation = Quaternion.Euler(0, 180f, 0);
                s.model.localPosition = new Vector3(0, -2.5f, 0);
            }
            go.transform.position = s.from;
        }

        Vector3 Orbit(float a) { return centre + new Vector3(Mathf.Cos(a) * Radius, Height, Mathf.Sin(a) * Radius); }

        void Update()
        {
            if (game == null || game.state == GameState.Paused) return;
            float dt = Time.deltaTime;
            t += dt;
            Vector3 old = transform.position, p;
            if (t < Arrive) p = Vector3.Lerp(from, Orbit(angle), Mathf.SmoothStep(0, 1, t / Arrive));
            else if (t < Arrive + Stay)
            {
                angle += dt * 0.42f;
                p = Orbit(angle);
                Fire(dt);
            }
            else
            {
                p = old + (transform.forward * 30f + Vector3.up * 7f) * dt;
                if (t > Arrive + Stay + 7f) { Destroy(gameObject); return; }
            }
            p.y += Mathf.Sin(Time.time * 1.7f) * 0.02f;
            transform.position = p;
            Vector3 v = (p - old) / Mathf.Max(dt, 1e-4f);
            v.y = 0;
            if (v.sqrMagnitude > 0.5f)
            {
                bank = Mathf.Lerp(bank, t > Arrive && t < Arrive + Stay ? -14f : 0f, dt * 2f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(v) * Quaternion.Euler(9f, 0, bank), dt * 3f);
            }
            if (game.sfx.mg != null && Time.frameCount % 7 == 0) game.sfx.flameHeat = game.sfx.flameHeat;
        }

        void Fire(float dt)
        {
            var h = game.horde;
            gun -= dt;
            rocket -= dt;
            Vector3 nose = transform.position + transform.forward * 4f - Vector3.up * 2f;
            if (gun <= 0)
            {
                gun = 0.07f;
                int i = h.FindNearest(centre.x + Random.Range(-14f, 14f), centre.z + Random.Range(-14f, 14f), 16f, false);
                if (i >= 0)
                {
                    Vector3 at = new Vector3(h.px[i], 0.8f, h.pz[i]);
                    game.fx.Tracer(nose, at);
                    game.fx.Muzzle(nose, 1.2f, (at - nose).normalized);
                    game.fx.Dust(at, 0.4f, 1, 1.4f, 0.8f);
                    h.DamageRadius(at.x, at.z, 1.6f, 90f);
                    game.sfx.Play(game.sfx.mg, at, 0.3f, Random.Range(0.75f, 0.85f), 0.05f);
                }
            }
            if (rocket <= 0 && game.Thickest(centre, 0f, 22f, out Vector3 spot))
            {
                rocket = Random.Range(1.6f, 2.4f);
                game.LaunchRocket(nose, spot);
            }
        }
    }
}
