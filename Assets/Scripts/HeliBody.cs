using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // The light helicopter's airframe: flies to where it is told, leaning to accelerate and to stop, rotors blurred.
    public class HeliBody : MonoBehaviour
    {
        Vector3 vel, acc;
        float yawRate, pitch, roll, t;
        public float yaw;
        Transform disc, tailDisc, frame;
        AudioSource voice;
        Game game;

        public static HeliBody Create(Game g, Transform unit)
        {
            var h = unit.gameObject.AddComponent<HeliBody>();
            h.game = g;
            h.Build();
            return h;
        }

        void Build()
        {
            frame = new GameObject("Frame").transform;
            frame.SetParent(transform, false);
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
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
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
            frame.localRotation = Quaternion.Euler(pitch, 0, roll);
            if (disc != null) disc.localRotation = Quaternion.Euler(0, t * 1130f, 0);
            if (tailDisc != null) tailDisc.localRotation = Quaternion.Euler(0, t * 600f, 0);
            if (Random.value < dt * 14f && p.y < 24f)
            {
                float a = Random.value * 6.283f;
                Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                game.fx.Wash(new Vector3(p.x, 0.3f, p.z) + o * 3f, o);
            }
            if (voice != null)
            {
                float far = (p - game.rig.transform.position).magnitude;
                voice.volume = Sfx.Master * 0.45f * Mathf.Clamp01(1.1f - far / 130f);
            }
        }

        public void Kick(float k) { pitch -= k; }
        public void Off() { if (voice != null) voice.Stop(); }
    }
}
