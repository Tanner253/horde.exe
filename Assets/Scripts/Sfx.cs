using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // Every sound is synthesised at startup, so the game ships with no audio files.
    // Volumes run through one gain layer (Master) that the settings buttons control.
    public class Sfx : MonoBehaviour
    {
        const int Rate = 22050;
        public static float Master = 0.8f;

        public AudioClip shot, mg, explosion, collapse, click, place, horn, win, lose, deny, jet, beep, death, buy, rotor, boom, drone;
        AudioClip[] groans, dies, attacks, crackle;
        public AudioClip heavy, stone;
        AudioClip flameLoop, ambientLoop;
        public float flameHeat;

        Game game;
        readonly List<AudioSource> pool = new List<AudioSource>();
        int poolHead;
        AudioSource ambient, flame;
        readonly Dictionary<AudioClip, float> lastPlayed = new Dictionary<AudioClip, float>();
        System.Random rnd = new System.Random(1234);

        float White() { return (float)(rnd.NextDouble() * 2.0 - 1.0); }

        AudioClip Bake(string name, float[] d, bool loop = false)
        {
            int fade = Rate / 200;
            if (!loop)
            {
                for (int i = 0; i < fade && i < d.Length; i++)
                {
                    float k = i / (float)fade;
                    d[i] *= k;
                    d[d.Length - 1 - i] *= k;
                }
            }
            else
            {
                // Crossfade the tail into the head so the loop has no seam.
                int x = Rate / 4;
                for (int i = 0; i < x; i++)
                {
                    float k = i / (float)x;
                    d[i] = d[i] * k + d[d.Length - x + i] * (1f - k);
                }
                System.Array.Resize(ref d, d.Length - x);
            }
            float peak = 0.001f;
            for (int i = 0; i < d.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            float g = 0.9f / peak;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        float[] Gunshot(float dur, float crack, float thumpHz, float lowpass)
        {
            var d = new float[(int)(dur * Rate)];
            float lp = 0, ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (White() - lp) * lowpass;
                float f = Mathf.Lerp(thumpHz, thumpHz * 0.4f, t / dur);
                ph += f / Rate;
                d[i] = lp * Mathf.Exp(-t * crack) + Mathf.Sin(ph * 6.2832f) * Mathf.Exp(-t * 26f) * 0.7f;
            }
            return d;
        }

        float[] Rumble(float dur, float decay, float attack, float hz)
        {
            var d = new float[(int)(dur * Rate)];
            float brown = 0, lp = 0, ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                brown = Mathf.Clamp(brown + White() * 0.09f, -1f, 1f);
                lp += (White() - lp) * 0.25f;
                float env = Mathf.Clamp01(t / attack) * Mathf.Exp(-Mathf.Max(0, t - attack) * decay);
                ph += Mathf.Lerp(hz, hz * 0.5f, t / dur) / Rate;
                float crack = t < 0.06f ? lp * (1f - t / 0.06f) * 1.2f : 0f;
                float debris = Mathf.Abs(Mathf.Sin(t * 37f)) > 0.985f ? lp * 0.6f : 0f;
                d[i] = (brown * 1.1f + Mathf.Sin(ph * 6.2832f) * 0.7f + debris) * env + crack;
            }
            return d;
        }

        float[] Groan(float f0, float dur)
        {
            var d = new float[(int)(dur * Rate)];
            float ph = 0, lp = 0, lp2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / dur;
                float f = f0 * (1f + 0.12f * Mathf.Sin(t * 9f) - 0.25f * k);
                ph += f / Rate;
                float saw = (ph % 1f) * 2f - 1f;
                float src = saw * 0.8f + White() * 0.25f;
                float cutoff = 0.05f + 0.09f * Mathf.Sin(k * Mathf.PI);
                lp += (src - lp) * cutoff;
                lp2 += (lp - lp2) * 0.3f;
                d[i] = lp2 * Mathf.Sin(k * Mathf.PI) * (0.8f + 0.2f * Mathf.Sin(t * 23f));
            }
            return d;
        }

        float[] Tone(float dur, float[] notes, float noteLen, bool square, float decay)
        {
            var d = new float[(int)(dur * Rate)];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = (int)(n * noteLen * 0.85f * Rate);
                float ph = 0, lp = 0;
                for (int i = start; i < d.Length; i++)
                {
                    float t = (i - start) / (float)Rate;
                    ph += notes[n] / Rate;
                    float w = square ? (ph % 1f < 0.5f ? 1f : -1f) : Mathf.Sin(ph * 6.2832f);
                    lp += (w - lp) * 0.25f;
                    d[i] += lp * Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 80f) * 0.5f;
                }
            }
            return d;
        }

        float[] Jet(float dur)
        {
            var d = new float[(int)(dur * Rate)];
            float lp = 0, lp2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float k = i / (float)d.Length;
                float cut = 0.02f + 0.5f * Mathf.Pow(Mathf.Sin(k * Mathf.PI), 3f);
                lp += (White() - lp) * cut;
                lp2 += (lp - lp2) * 0.6f;
                d[i] = lp2 * Mathf.Pow(Mathf.Sin(k * Mathf.PI), 2f);
            }
            return d;
        }

        float[] Noise(float dur, float lowpass, float decay)
        {
            var d = new float[(int)(dur * Rate)];
            float lp = 0;
            for (int i = 0; i < d.Length; i++)
            {
                lp += (White() - lp) * lowpass;
                d[i] = lp * (decay > 0 ? Mathf.Exp(-i / (float)Rate * decay) : 1f);
            }
            return d;
        }

        float[] Ambient(float dur)
        {
            var d = new float[(int)(dur * Rate)];
            float brown = 0, lp = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                brown = Mathf.Clamp(brown + White() * 0.03f, -1f, 1f);
                lp += (brown - lp) * 0.05f;
                float swell = 0.6f + 0.4f * Mathf.Sin(t * 6.2832f / dur * 2f);
                d[i] = lp * swell * 1.4f + Mathf.Sin(t * 6.2832f * 55f) * 0.10f + Mathf.Sin(t * 6.2832f * 82.5f) * 0.05f * swell;
            }
            return d;
        }

        // Four turboprops, a little out of step with each other.
        float[] Props(float dur)
        {
            var d = new float[(int)(dur * Rate)];
            float lp = 0;
            float[] hz = { 67.4f, 68.1f, 68.9f, 69.4f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, v = 0;
                foreach (float f in hz)
                    v += Mathf.Sin(t * f * 6.2832f) * 0.5f + Mathf.Sin(t * f * 12.566f + f) * 0.3f + Mathf.Sin(t * f * 18.85f + f * 2f) * 0.13f;
                lp += (White() - lp) * 0.12f;
                d[i] = v * 0.4f + lp * 0.8f;
            }
            return d;
        }

        public void Init(Game g)
        {
            game = g;
            shot = Bake("shot", Gunshot(0.16f, 34f, 170f, 0.75f));
            mg = Bake("mg", Gunshot(0.14f, 28f, 115f, 0.5f));
            explosion = Bake("explosion", Rumble(1.7f, 3.2f, 0.01f, 58f));
            collapse = Bake("collapse", Rumble(3.6f, 1.3f, 0.7f, 40f));
            click = Bake("click", Noise(0.03f, 0.45f, 90f));
            place = Bake("place", Gunshot(0.14f, 60f, 95f, 0.2f));
            buy = Bake("buy", Tone(0.3f, new[] { 392f, 523f }, 0.09f, false, 14f));
            deny = Bake("deny", Tone(0.16f, new[] { 110f }, 0.1f, true, 10f));
            beep = Bake("beep", Tone(0.09f, new[] { 1040f }, 0.1f, false, 20f));
            horn = Bake("horn", Tone(1.8f, new[] { 82.4f, 82.9f, 123.5f }, 0.02f, true, 1.6f));
            win = Bake("win", Tone(1.6f, new[] { 261.6f, 329.6f, 392f, 523.3f }, 0.2f, false, 3f));
            lose = Bake("lose", Tone(2.0f, new[] { 196f, 155.6f, 116.5f, 77.8f }, 0.3f, true, 2.2f));
            jet = Bake("jet", Jet(2.6f));
            boom = Bake("boom", Rumble(2.4f, 1.9f, 0.004f, 46f));
            drone = Bake("drone", Props(6f), true);
            death = Bake("death", Groan(180f, 0.45f));
            groans = new[] { Bake("groan0", Groan(74f, 1.0f)), Bake("groan1", Groan(96f, 0.8f)), Bake("groan2", Groan(58f, 1.3f)), Bake("groan3", Groan(120f, 0.6f)) };
            flameLoop = Bake("flame", Noise(1.4f, 0.22f, 0), true);
            ambientLoop = Bake("ambient", Ambient(8f), true);

            // Recorded sounds replace the synthesised ones wherever a file exists.
            shot = Load("shot_ar", shot);
            mg = Load("shot_ak", mg);
            beep = Load("c4_beep", beep);
            place = Load("thud", place);
            heavy = Load("shot_barrett", null);
            stone = Load("break_stone", null);
            groans = LoadSet(new[] { "z_groan", "z_groan_2", "z_groan_3", "z_groan_4", "z_growl", "z_growl_2", "z_growl_3", "z_growl_4" }, groans);
            dies = LoadSet(new[] { "z_die", "z_die_2", "z_die_3", "z_die_4" }, null);
            attacks = LoadSet(new[] { "z_attack", "z_attack_2", "z_attack_3", "z_attack_4" }, null);
            crackle = LoadSet(new[] { "fire_crack", "fire_crack_2", "fire_crack_3", "fire_crack_4" }, null);

            foreach (var v in Resources.LoadAll<AudioClip>("Audio/Voice"))
            {
                if (v.name.EndsWith("_yes") || v.name.EndsWith("_go") || v.name.EndsWith("_omw")) ackClips.Add(v);
                else if (v.name.EndsWith("_down") || v.name.EndsWith("_help")) lossClips.Add(v);
            }
            for (int i = 0; i < 28; i++) pool.Add(NewSource("Sfx" + i));
            rotor = Resources.Load<AudioClip>("Audio/rotor");
            ambient = NewSource("Ambient");
            ambient.clip = ambientLoop;
            ambient.loop = true;
            ambient.volume = 0;
            ambient.Play();
            flame = NewSource("Flame");
            flame.clip = flameLoop;
            flame.loop = true;
            flame.volume = 0;
            flame.Play();
        }

        static AudioClip Load(string name, AudioClip fallback)
        {
            var c = Resources.Load<AudioClip>("Audio/" + name);
            return c != null ? c : fallback;
        }

        static AudioClip[] LoadSet(string[] names, AudioClip[] fallback)
        {
            var list = new List<AudioClip>();
            foreach (string n in names)
            {
                var c = Resources.Load<AudioClip>("Audio/" + n);
                if (c != null) list.Add(c);
            }
            return list.Count > 0 ? list.ToArray() : fallback;
        }

        float lastDie, lastAttack, lastCrackle, lastAck, lastLoss;
        readonly List<AudioClip> ackClips = new List<AudioClip>(), lossClips = new List<AudioClip>();

        // Troops answer a move order, and call out when one of them goes down.
        public void Ack()
        {
            if (ackClips.Count == 0 || Time.unscaledTime - lastAck < 1.4f) return;
            lastAck = Time.unscaledTime;
            Ui(ackClips[Random.Range(0, ackClips.Count)], 0.75f, Random.Range(0.96f, 1.04f));
        }

        public void Loss()
        {
            if (lossClips.Count == 0 || Time.unscaledTime - lastLoss < 5f) return;
            lastLoss = Time.unscaledTime;
            Ui(lossClips[Random.Range(0, lossClips.Count)], 0.8f);
        }

        public void ZombieDie(Vector3 pos)
        {
            if (dies == null || Time.unscaledTime - lastDie < 0.12f) return;
            lastDie = Time.unscaledTime;
            Play(dies[Random.Range(0, dies.Length)], pos, 0.45f, Random.Range(0.85f, 1.15f));
        }

        public void ZombieAttack(Vector3 pos)
        {
            if (attacks == null || Time.unscaledTime - lastAttack < 0.25f) return;
            lastAttack = Time.unscaledTime;
            Play(attacks[Random.Range(0, attacks.Length)], pos, 0.5f, Random.Range(0.85f, 1.15f));
        }

        public void Crackle(Vector3 pos)
        {
            if (crackle == null || Time.unscaledTime - lastCrackle < 0.2f) return;
            lastCrackle = Time.unscaledTime;
            Play(crackle[Random.Range(0, crackle.Length)], pos, 0.6f, Random.Range(0.8f, 1.2f));
        }

        AudioSource NewSource(string n)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0;
            return s;
        }

        // World sounds fade with distance from what the camera is looking at.
        public void Play(AudioClip clip, Vector3 pos, float vol, float pitch = 1f, float minGap = 0f)
        {
            if (clip == null) return;
            float now = Time.unscaledTime;
            if (minGap > 0 && lastPlayed.TryGetValue(clip, out float last) && now - last < minGap) return;
            float reach = 60f + game.rig.distance * 1.1f;
            float d = Vector3.Distance(pos, game.rig.transform.position);
            float att = Mathf.Clamp01(1f - d / reach);
            att *= att * Mathf.Lerp(1f, 0.6f, game.rig.Zoom01);
            if (att < 0.02f) return;
            lastPlayed[clip] = now;
            var s = pool[poolHead];
            poolHead = (poolHead + 1) % pool.Count;
            s.pitch = pitch;
            s.volume = vol * att * Master;
            s.clip = clip;
            s.Play();
        }

        public void Ui(AudioClip clip, float vol = 0.7f, float pitch = 1f)
        {
            if (clip == null) return;
            var s = pool[poolHead];
            poolHead = (poolHead + 1) % pool.Count;
            s.pitch = pitch;
            s.volume = vol * Master;
            s.clip = clip;
            s.Play();
        }

        public void Scream(Vector3 at)
        {
            Groan(at);
            ZombieDie(at);
        }

        public void Groan(Vector3 pos)
        {
            Play(groans[Random.Range(0, groans.Length)], pos, 0.5f, Random.Range(0.8f, 1.2f));
        }

        void Update()
        {
            if (ambient == null) return;
            ambient.volume = Mathf.MoveTowards(ambient.volume, 0.5f * Master, Time.unscaledDeltaTime * 0.3f);
            flameHeat = Mathf.MoveTowards(flameHeat, 0, Time.unscaledDeltaTime * 4f);
            flame.volume = flameHeat * 0.45f * Master;
        }
    }
}
