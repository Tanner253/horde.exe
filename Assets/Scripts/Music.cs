using System;
using System.Collections;
using UnityEngine;

namespace Horde
{
    // The score: a theme for the title, a quiet bed while the defences go up, a fight that builds with the number of
    // infected near the command post, and a stinger as a wave comes, as one is beaten back and as the post falls.
    // Every part is written below as notes (Score) and drawn sample by sample a few milliseconds a frame while the
    // title is up, so the game still ships with no music files. The parts are crossfaded here.
    //
    // Presentation only: it reads the game (its state, the wave, how many awake infected stand within 40 m of the
    // post) and writes nothing back. Its noise has its own fixed seed, not a game stream. It lives across scene loads,
    // so a restart crossfades instead of cutting.
    public class Music : MonoBehaviour
    {
        // The Music setting (0 to 1), under the Sound setting.
        public static float Volume = 0.67f;
        public const string Pref = "music";
        // How loud the score sits against the game's sounds.
        const float Mix = 0.65f;

        static Music I;
        static AudioClip menu, bed, pulse, drive, hit, clear, fall;
        static bool baking;

        Game game;
        AudioSource menuSrc, bedSrc, pulseSrc, driveSrc, sting;
        float menuV = 0f, bedV, pulseV, driveV, duck = 1f, heat, nearT, endT, holdT;
        bool layers, wasWave, ended;
        GameState was = GameState.Title;

        public static void Ensure(Game g)
        {
            if (Bench.Running || Application.isBatchMode) return;
            if (I == null)
            {
                var go = new GameObject("Music");
                DontDestroyOnLoad(go);
                I = go.AddComponent<Music>();
                Volume = PlayerPrefs.GetFloat(Pref, Volume);
                I.menuSrc = I.Source("Menu", true);
                I.bedSrc = I.Source("Bed", true);
                I.pulseSrc = I.Source("Pulse", true);
                I.driveSrc = I.Source("Drive", true);
                I.sting = I.Source("Sting", false);
                if (!baking) I.StartCoroutine(I.BakeAll());
            }
            I.Bind(g);
        }

        AudioSource Source(string n, bool loop)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.loop = loop;
            s.volume = 0f;
            s.priority = 16;
            return s;
        }

        // A new run's scene: what it shows decides the music from here.
        void Bind(Game g)
        {
            game = g;
            was = g != null ? g.state : GameState.Title;
            wasWave = g != null && g.waveActive;
            ended = false;
            endT = 0f;
            heat = 0f;
        }

        // Drawn a few milliseconds a frame: the title's theme first, then what a run needs, then the stingers.
        IEnumerator BakeAll()
        {
            baking = true;
            var sw = new System.Diagnostics.Stopwatch();
            for (int k = 0; k < 7; k++)
            {
                if (k == 0 && menu != null || k == 1 && bed != null || k == 2 && pulse != null || k == 3 && drive != null ||
                    k == 4 && hit != null || k == 5 && clear != null || k == 6 && fall != null) continue;
                var part = Score.Make(k);
                var it = Score.Write(k, part);
                while (true)
                {
                    sw.Restart();
                    bool more;
                    // A slice of the frame: smaller on a phone, and none at all while a fight is on screen (the run's
                    // layers are made before its first wave; whatever is left waits for a quiet moment).
                    double slice = Ui.Touch ? 1.5 : 3.0;
                    if (game != null && game.waveActive && game.state == GameState.Playing) slice = 0.25;
                    while ((more = it.MoveNext()) && sw.Elapsed.TotalMilliseconds < slice) { }
                    if (!more) break;
                    yield return null;
                }
                var fin = Score.Finish(part);
                while (fin.MoveNext()) yield return null;
                var clip = AudioClip.Create("Music_" + part.name, part.len, 1, Score.Rate, false);
                clip.SetData(part.dry, 0);
                part.dry = null;
                switch (k)
                {
                    case 0: menu = clip; break;
                    case 1: bed = clip; break;
                    case 2: pulse = clip; break;
                    case 3: drive = clip; break;
                    case 4: hit = clip; break;
                    case 5: clear = clip; break;
                    default: fall = clip; break;
                }
                yield return null;
            }
            baking = false;
        }


        void Stinger(AudioClip c, float vol)
        {
            if (c == null || Volume <= 0f) return;
            sting.Stop();
            sting.clip = c;
            sting.volume = vol * Sfx.Master * Volume * Mix;
            sting.Play();
        }

        // The run's three layers start together, on the same frame, and loop for the whole run (the bed is twice
        // the others' length, so their bars stay in step); only their volumes move.
        void StartLayers()
        {
            if (layers || bed == null || pulse == null || drive == null) return;
            layers = true;
            bedSrc.clip = bed; pulseSrc.clip = pulse; driveSrc.clip = drive;
            bedSrc.Play(); pulseSrc.Play(); driveSrc.Play();
        }

        void StopLayers()
        {
            if (!layers) return;
            layers = false;
            bedSrc.Stop(); pulseSrc.Stop(); driveSrc.Stop();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (game == null) game = FindFirstObjectByType<Game>();
            if (menu != null && !menuSrc.isPlaying) { menuSrc.clip = menu; menuSrc.Play(); }

            float m = 1f, b = 0f, p = 0f, d = 0f;
            bool paused = false, run = false;
            if (game != null)
            {
                var st = game.state;
                if (st != was)
                {
                    if (st == GameState.Ended && !ended) { ended = true; Stinger(fall, 0.95f); }
                    was = st;
                }
                bool wave = game.waveActive;
                if (st == GameState.Playing && wave != wasWave)
                {
                    if (wave) Stinger(hit, 0.7f);
                    else { Stinger(clear, 0.8f); holdT = 2.5f; }
                }
                wasWave = wave;
                if (Intro.Running) m = 0f;
                else if (st == GameState.Playing || st == GameState.Paused)
                {
                    run = true;
                    paused = st == GameState.Paused;
                    m = 0f;
                    StartLayers();
                    Heat(dt, wave);
                    if (wave)
                    {
                        b = Mathf.Lerp(0.8f, 0.45f, heat);
                        p = Mathf.Lerp(0.5f, 1f, heat);
                        d = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.7f, heat));
                    }
                    else
                    {
                        b = 1f;
                        p = 0.55f * heat;
                    }
                    // Just after a wave is beaten back the stinger has the floor.
                    if (holdT > 0f) { holdT -= dt; p *= 0.3f; d = 0f; }
                }
                else if (st == GameState.Ended)
                {
                    endT += dt;
                    m = endT > 7f ? 0.55f : 0f;
                }
            }
            if (!run && layers && bedV < 0.005f && pulseV < 0.005f && driveV < 0.005f) StopLayers();

            // In slowly, out a little quicker; the fight comes up fast and goes down slow.
            menuV = Mathf.MoveTowards(menuV, m, dt / (m > menuV ? 3f : 2.2f));
            bedV = Mathf.MoveTowards(bedV, b, dt / (b > bedV ? 3f : 2.5f));
            pulseV = Mathf.MoveTowards(pulseV, p, dt / (p > pulseV ? 1.2f : (ended ? 1f : 4f)));
            driveV = Mathf.MoveTowards(driveV, d, dt / (d > driveV ? 1.2f : (ended ? 1f : 3.5f)));
            if (ended) { bedV = Mathf.MoveTowards(bedV, 0f, dt / 1.5f); }

            // Under the announcer and the opening film's briefing; lower while the game is paused.
            bool talk = Intro.Talking || game != null && game.sfx != null && game.sfx.Speaking;
            duck = Mathf.MoveTowards(duck, talk ? 0.5f : 1f, dt * (talk ? 4f : 0.8f));
            float g = Sfx.Master * Volume * Mix * duck * (paused ? 0.45f : 1f);
            menuSrc.volume = menuV * g;
            bedSrc.volume = bedV * g;
            pulseSrc.volume = pulseV * g;
            driveSrc.volume = driveV * g;
        }

        // How hot it is round the post: awake infected in the 80 m square about it, looked up twice a second.
        void Heat(float dt, bool wave)
        {
            nearT -= dt;
            if (nearT > 0f || game.hq == null || game.horde == null) return;
            nearT = 0.5f;
            Vector3 c = game.hq.pos;
            int n = game.horde.AwakeIn(c.x - 40f, c.z - 40f, c.x + 40f, c.z + 40f);
            float want = Mathf.Sqrt(Mathf.Clamp01(n / 90f));
            // Up within a couple of seconds, down over about eight.
            heat = want > heat ? Mathf.Min(want, heat + 0.5f * 0.45f) : Mathf.Max(want, heat - 0.5f * 0.12f);
        }
    }

    // The score, as notes, drawn into sample buffers. Nothing here touches Unity, so the same code can be run outside
    // the game to listen to it (a loop's notes that ring past its end are wrapped round to its start, and its echo is
    // run round twice, so it loops without a seam).
    //
    // D minor, 100 beats a minute (bars of 2.4 s), four chords two bars each: D minor, B flat, G minor, A (its first
    // bar with the fourth held). Whatever carries a part sits over about 150 Hz, where a phone's speaker plays.
    public static class Score
    {
        public const int Rate = 22050;
        const float Beat = 0.6f, Bar = 2.4f;
        const float MBeat = 0.8f, MBar = 3.2f;

        public sealed class Part
        {
            public readonly string name;
            public readonly bool loop;
            public readonly int len;
            public readonly float rms, peak, room;
            public float[] dry, wet;
            static float[] wetPool;

            public Part(string name, float seconds, bool loop, float rms, float peak, float room)
            {
                this.name = name;
                this.loop = loop;
                this.rms = rms;
                this.peak = peak;
                this.room = room;
                len = (int)Math.Round(seconds * Rate);
                dry = new float[len];
                // The reverb's send is scratch, wanted only until Finish: one buffer, reused part after part (the parts
                // are made one at a time), instead of a fresh one each.
                if (wetPool == null || wetPool.Length < len) wetPool = new float[len];
                else Array.Clear(wetPool, 0, len);
                wet = wetPool;
            }

            public void Add(int i, float v, float send)
            {
                // A loop's notes start inside it and are shorter than it: one wrap at most.
                if (loop) { if (i >= len) i -= len; }
                else if ((uint)i >= (uint)len) return;
                dry[i] += v;
                wet[i] += v * send;
            }
        }

        // Which part is which: 0 title theme, 1 bed, 2 pulse, 3 drive, 4 wave start, 5 wave beaten, 6 the post falls.
        public static readonly string[] Names = { "menu", "bed", "pulse", "drive", "hit", "clear", "fall" };

        public static Part Make(int k)
        {
            switch (k)
            {
                case 0: return new Part("menu", MBar * 8, true, 0.11f, 0.95f, 0.42f);
                case 1: return new Part("bed", Bar * 16, true, 0.1f, 0.95f, 0.38f);
                case 2: return new Part("pulse", Bar * 8, true, 0.09f, 0.95f, 0.2f);
                case 3: return new Part("drive", Bar * 8, true, 0.085f, 0.95f, 0.3f);
                case 4: return new Part("hit", 4.5f, false, 0f, 0.9f, 0.4f);
                case 5: return new Part("clear", 6f, false, 0f, 0.8f, 0.45f);
                default: return new Part("fall", 8f, false, 0f, 0.9f, 0.45f);
            }
        }

        public static IEnumerator Write(int k, Part p)
        {
            Tables();
            switch (k)
            {
                case 0: return Flat(Menu(p));
                case 1: return Flat(Bed(p));
                case 2: return Flat(Pulse(p));
                case 3: return Flat(Drive(p));
                case 4: return Flat(Hit(p));
                case 5: return Flat(Clear(p));
                default: return Flat(Fall(p));
            }
        }

        // ---- the chords --------------------------------------------------------------------------

        // Pads in the middle (D3 to E4), moving as little as they can from chord to chord.
        static readonly float[][] Pads = { new float[] { 50, 53, 57, 62 }, new float[] { 50, 53, 58, 62 }, new float[] { 50, 55, 58, 62 }, new float[] { 49, 52, 57, 64 } };
        static readonly float[] Sus = { 50, 52, 57, 64 };
        static readonly float[] Roots = { 38, 34, 31, 33 };
        static readonly float[][] Arp = { new float[] { 62, 65, 69, 74 }, new float[] { 62, 65, 70, 74 }, new float[] { 62, 67, 70, 74 }, new float[] { 61, 64, 69, 73 } };

        // The bell's tune over the bed's second half: falling lines, one to a chord (bar, beat, note, beats).
        static readonly float[] Motif =
        {
            0, 0, 69, 2,  0, 2, 65, 1,  0, 3, 64, 1,  1, 0, 62, 3,
            2, 0, 70, 2,  2, 2, 69, 1,  2, 3, 65, 1,  3, 0, 62, 3,
            4, 0, 67, 2,  4, 2, 70, 1,  4, 3, 69, 1,  5, 0, 67, 3,
            6, 0, 69, 2,  6, 2, 64, 1,  6, 3, 62, 1,  7, 0, 61, 3
        };

        // The title's slow tune, a held voice (bar, beat, note, beats).
        static readonly float[] Theme =
        {
            0, 0, 62, 4,
            1, 0, 65, 2,  1, 2, 64, 2,
            2, 0, 62, 3,  2, 3, 65, 1,
            3, 0, 70, 2,  3, 2, 69, 2,
            4, 0, 67, 3,  4, 3, 70, 1,
            5, 0, 69, 2,  5, 2, 67, 2,
            6, 0, 64, 3,  6, 3, 65, 1,
            7, 0, 61, 2,  7, 2, 64, 2
        };

        // ---- the parts ---------------------------------------------------------------------------

        static IEnumerator Menu(Part p)
        {
            float L = p.len / (float)Rate;
            yield return Drone(p, 38f, 0.07f, L);
            yield return Wind(p, 0.05f, L);
            for (int b = 0; b < 8; b += 2) yield return Chords(p, b, MBar, 0.07f, 1500f, 0.5f);
            for (int b = 0; b < 8; b++)
            {
                float t = b * MBar;
                if (b % 2 == 0) yield return Taiko(p, t, 0.5f, 0.6f, 52f);
                else yield return Taiko(p, t + MBeat * 2.5f, 0.3f, 0.6f, 60f);
                int c = (b / 2) % 4;
                yield return Bell(p, t + MBeat * 0.02f, Arp[c][3] + (b % 2 == 0 ? 0 : -5), 0.09f, 0.65f, 3.2f);
            }
            for (int i = 0; i < Theme.Length; i += 4)
                yield return Lead(p, Theme[i] * MBar + Theme[i + 1] * MBeat, Theme[i + 3] * MBeat, Theme[i + 2], 0.13f, 0.5f);
        }

        // Two bars of a chord from bar b (the A chord's first bar holds the fourth).
        static IEnumerator Chords(Part p, int b, float bar, float gain, float cut, float send)
        {
            int c = (b / 2) % 4;
            float t = b * bar;
            if (c == 3)
            {
                foreach (float m in Sus) yield return Pad(p, t, bar * 1.02f, m, gain, cut, send);
                foreach (float m in Pads[3]) yield return Pad(p, t + bar, bar * 1.02f, m, gain, cut, send);
            }
            else foreach (float m in Pads[c]) yield return Pad(p, t, bar * 2.02f, m, gain, cut, send);
        }

        static IEnumerator Bed(Part p)
        {
            float L = p.len / (float)Rate;
            yield return Drone(p, 38f, 0.065f, L);
            for (int b = 0; b < 16; b += 2) yield return Chords(p, b, Bar, 0.065f, b < 8 ? 1200f : 1700f, 0.4f);
            // A clock: a dry tick each beat, a little higher on the bar.
            for (int b = 0; b < 16; b++)
                for (int k = 0; k < 4; k++) yield return Tick(p, b * Bar + k * Beat, k == 0 ? 0.05f : 0.032f, k == 0 ? 2100f : 1650f);
            // First half: one soft bell on each chord. Second half: the tune.
            for (int b = 0; b < 8; b += 2)
            {
                int c = (b / 2) % 4;
                yield return Bell(p, b * Bar, Arp[c][2], 0.17f, 0.5f, 2.6f);
                yield return Bell(p, b * Bar + Beat * 5f, Arp[c][1], 0.1f, 0.5f, 2.2f);
            }
            for (int i = 0; i < Motif.Length; i += 4)
                yield return Bell(p, (8 + Motif[i]) * Bar + Motif[i + 1] * Beat, Motif[i + 2], 0.21f, 0.45f, 1.4f + Motif[i + 3] * 0.35f);
        }

        static IEnumerator Pulse(Part p)
        {
            float[] accent = { 1f, 0.5f, 0.55f, 0.9f, 0.5f, 0.55f, 0.85f, 0.6f };
            for (int b = 0; b < 8; b++)
            {
                float t = b * Bar;
                int c = b / 2;
                // An octave over the chord's root, with its own sine an octave down: a phone plays the first.
                float root = Roots[c] + 12f;
                yield return Kick(p, t, 0.9f);
                yield return Kick(p, t + 2f * Beat, 0.8f);
                if (b % 4 == 3) yield return Kick(p, t + 3.5f * Beat, 0.55f);
                for (int e = 0; e < 8; e++)
                {
                    float n = root + (e == 6 ? 12f : 0f) + (b % 2 == 1 && e == 7 ? 7f : 0f);
                    yield return Bass(p, t + e * Beat * 0.5f, 0.27f, n, 0.26f * accent[e]);
                }
                if (b % 2 == 1) yield return Taiko(p, t + 1.5f * Beat, 0.45f, 0.3f, 64f);
            }
        }

        static readonly float[] SusArp = { 62, 64, 69, 74 };

        static IEnumerator Drive(Part p)
        {
            float s = Beat * 0.25f;
            int[] arp = { 0, 1, 2, 1, 3, 2, 1, 2 };
            float[] hat = { 1f, 0.35f, 0.65f, 0.35f };
            for (int b = 0; b < 8; b++)
            {
                float t = b * Bar;
                int c = b / 2;
                bool fill = b == 7;
                yield return Snare(p, t + Beat, 0.5f);
                if (!fill) yield return Snare(p, t + 3f * Beat, 0.5f);
                for (int k = 0; k < 16; k++)
                {
                    if (fill && k >= 8) continue;
                    yield return Hat(p, t + k * s, 0.16f * hat[k % 4]);
                }
                float[] ch = b == 6 ? SusArp : Arp[c];
                for (int k = 0; k < 16; k++)
                    yield return Pluck(p, t + k * s, s * 0.9f, ch[arp[k % 8]], 0.1f * (k % 4 == 0 ? 1f : 0.75f), 0.2f);
                if (b % 2 == 0)
                {
                    float r = Roots[c] + 12f;
                    yield return Braam(p, t, Bar * 1.8f, new[] { r, r + 7f, r + 12f }, 0.16f, 0.35f);
                }
            }
            // The last two beats: toms falling into the top of the loop, a cymbal drawn in under them, a crash on one.
            float f0 = 7 * Bar + 2f * Beat;
            for (int k = 0; k < 8; k++) yield return Tom(p, f0 + k * s, 150f - k * 10f, 0.42f + k * 0.03f);
            yield return Swell(p, f0, 2f * Beat, 0.12f);
            yield return Crash(p, 0f, 0.16f);
        }

        static IEnumerator Hit(Part p)
        {
            yield return Taiko(p, 0f, 1f, 0.5f, 50f);
            yield return Kick(p, 0f, 0.8f);
            yield return Crash(p, 0f, 0.12f);
            yield return Braam(p, 0.02f, 2.4f, new[] { 50f, 57f, 62f, 65f }, 0.28f, 0.45f);
            yield return Taiko(p, 0.9f, 0.45f, 0.5f, 58f);
        }

        static IEnumerator Clear(Part p)
        {
            yield return Taiko(p, 0f, 0.4f, 0.6f, 56f);
            foreach (float m in new[] { 50f, 54f, 57f, 62f }) yield return PadA(p, 0f, 2.4f, m, 0.075f, 1100f, 0.5f, 0.25f);
            float[] up = { 62, 66, 69, 74, 78 };
            for (int i = 0; i < up.Length; i++) yield return Bell(p, 0.05f + i * 0.17f, up[i], 0.17f - i * 0.015f, 0.5f, 2.4f);
        }

        static IEnumerator Fall(Part p)
        {
            yield return Taiko(p, 0f, 1f, 0.55f, 46f);
            yield return Kick(p, 0f, 0.7f);
            yield return Braam(p, 0.02f, 4.2f, new[] { 38f, 45f, 50f, 53f }, 0.3f, 0.45f);
            foreach (float m in new[] { 50f, 53f, 57f }) yield return PadA(p, 0.4f, 3.6f, m, 0.06f, 700f, 0.5f, 1.2f);
            float[] down = { 69, 65, 62, 57 };
            for (int i = 0; i < down.Length; i++) yield return Bell(p, 0.7f + i * 0.65f, down[i], 0.13f, 0.6f, 2.8f);
            yield return Taiko(p, 3.4f, 0.5f, 0.6f, 44f);
        }

        // Runs a part's notes, each of which may itself step: one sample block at a time.
        static IEnumerator Flat(IEnumerator root)
        {
            var stack = new System.Collections.Generic.Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); yield return null; continue; }
                if (top.Current is IEnumerator inner) { stack.Push(inner); continue; }
                yield return null;
            }
        }

        // ---- the instruments ---------------------------------------------------------------------

        const int TabN = 2048;
        static float[] sine, saw24, saw10, saw5;

        // Band-limited saws (24, 10 and 5 harmonics, softened at the top) and a sine, one cycle each.
        static void Tables()
        {
            if (sine != null) return;
            sine = new float[TabN + 1];
            for (int i = 0; i <= TabN; i++) sine[i] = (float)Math.Sin(2.0 * Math.PI * i / TabN);
            saw24 = Saw(24); saw10 = Saw(10); saw5 = Saw(5);
        }

        static float[] Saw(int h)
        {
            var t = new float[TabN + 1];
            float peak = 0f;
            for (int i = 0; i < TabN; i++)
            {
                double x = 2.0 * Math.PI * i / TabN, v = 0;
                for (int k = 1; k <= h; k++)
                {
                    double sigma = Math.Sin(Math.PI * k / (h + 1)) / (Math.PI * k / (h + 1));
                    v += Math.Sin(k * x) / k * sigma;
                }
                t[i] = (float)v;
                peak = Math.Max(peak, Math.Abs(t[i]));
            }
            for (int i = 0; i < TabN; i++) t[i] /= peak;
            t[TabN] = t[0];
            return t;
        }

        // The saw with as many harmonics as fit under the top of the band for this note.
        static float[] SawFor(float hz) { return hz < 380f ? saw24 : hz < 900f ? saw10 : saw5; }

        static float Look(float[] t, double ph)
        {
            ph -= Math.Floor(ph);
            double x = ph * TabN;
            int i = (int)x;
            float f = (float)(x - i);
            return t[i] + (t[i + 1] - t[i]) * f;
        }

        static float Hz(float m) { return 440f * (float)Math.Pow(2.0, (m - 69.0) / 12.0); }

        // Its own noise, the same every time (not a game stream).
        static uint seed = 0x9E3779B9u;
        static float Noise()
        {
            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            return (seed & 0xFFFFFF) / 8388608f - 1f;
        }
        static double Phase() { return (Noise() + 1f) * 0.5f; }

        // A state-variable filter (Zavalishin's), low, band and high from one pass.
        struct Svf
        {
            float ic1, ic2, a1, a2, a3, k;
            public float lp, bp, hp;

            public void Set(float fc, float q)
            {
                fc = Math.Max(20f, Math.Min(fc, Rate * 0.45f));
                float g = (float)Math.Tan(Math.PI * fc / Rate);
                k = 1f / q;
                a1 = 1f / (1f + g * (g + k));
                a2 = g * a1;
                a3 = g * a2;
            }

            public void Run(float x)
            {
                float v3 = x - ic2, v1 = a1 * ic1 + a2 * v3, v2 = ic2 + a2 * ic1 + a3 * v3;
                ic1 = 2f * v1 - ic1;
                ic2 = 2f * v2 - ic2;
                lp = v2; bp = v1; hp = x - k * v1 - v2;
            }
        }

        static float Ease(float x) { x = Math.Max(0f, Math.Min(1f, x)); return x * x * (3f - 2f * x); }

        // Held, then let go: 1 while held, falling to exactly 0 over rel after.
        static float Release(float t, float len, float rel)
        {
            if (t < len) return 1f;
            float u = (t - len) / rel;
            return u >= 1f ? 0f : (float)Math.Exp(-u * 3.5f) * (1f - u);
        }

        // A pad note: two saws a few cents apart and a sine an octave down, filtered warm, slow in and slow out, the
        // filter drifting a little so it breathes.
        static IEnumerator Pad(Part p, float t0, float len, float m, float gain, float cut, float send) { return PadA(p, t0, len, m, gain, cut, send, Math.Min(1.1f, len * 0.4f)); }

        static IEnumerator PadA(Part p, float t0, float len, float m, float gain, float cut, float send, float att)
        {
            float f = Hz(m);
            var tab = SawFor(f * 1.01f);
            const float rel = 1.8f;
            int s0 = (int)(t0 * Rate), n = (int)((len + rel) * Rate);
            double p1 = Phase(), p2 = Phase(), p3 = Phase();
            double d1 = f * Math.Pow(2, 7 / 1200.0) / Rate, d2 = f * Math.Pow(2, -7 / 1200.0) / Rate, d3 = f * 0.5 / Rate;
            var flt = new Svf();
            float drift = m * 0.7f;
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                if ((i & 31) == 0) flt.Set(cut * (0.85f + 0.15f * (float)Math.Sin(t * 0.8f + drift)), 0.8f);
                float env = Ease(t / att) * Release(t, len, rel);
                float x = Look(tab, p1) + Look(tab, p2) + 0.6f * Look(sine, p3);
                p1 += d1; p2 += d2; p3 += d3;
                flt.Run(x);
                p.Add(s0 + i, flt.lp * env * gain, send);
            }
        }

        // A low held note under everything, its pitch nudged so a whole number of cycles fits the loop (no click
        // where it wraps), swelling slowly in and out twice a loop.
        static IEnumerator Drone(Part p, float m, float gain, float L)
        {
            float f = Hz(m);
            double cyc = Math.Round(f * L) / L / Rate, cyc2 = Math.Round(f * 2.0 * L + 1) / L / Rate;
            var tab = saw10;
            var flt = new Svf();
            flt.Set(420f, 0.7f);
            double ph = 0, ph2 = 0;
            for (int i = 0; i < p.len; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                float sw = 0.75f + 0.25f * (float)Math.Sin(2.0 * Math.PI * 2.0 * t / L);
                flt.Run(Look(tab, ph2));
                float x = Look(sine, ph) * 0.8f + flt.lp * 0.5f;
                ph += cyc; ph2 += cyc2;
                p.Add(i, x * sw * gain, 0.15f);
            }
        }

        // Wind: noise through a band that wanders between 400 and 1400 Hz. Drawn half a second past the loop's end
        // and faded there, so its tail, wrapped round, crossfades into its start.
        static IEnumerator Wind(Part p, float gain, float L)
        {
            var flt = new Svf();
            int fade = Rate / 2, n = p.len + fade;
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                if ((i & 31) == 0) flt.Set(900f + 500f * (float)Math.Sin(2.0 * Math.PI * 3.0 * t / L), 1.4f);
                flt.Run(Noise());
                float sw = 0.6f + 0.4f * (float)Math.Sin(2.0 * Math.PI * 2.0 * t / L + 1.0);
                float edge = i < fade ? (float)Math.Sqrt(i / (float)fade) : i > n - fade ? (float)Math.Sqrt((n - i) / (float)fade) : 1f;
                p.Add(i, flt.bp * gain * sw * edge, 0.5f);
            }
        }

        // A struck note: an electric-piano bell (FM, the modulator twice the carrier, its brightness falling away),
        // with a faint glassy partial above.
        static IEnumerator Bell(Part p, float t0, float m, float gain, float send, float decay)
        {
            float f = Hz(m);
            int s0 = (int)(t0 * Rate), n = (int)((decay * 1.6f + 0.2f) * Rate);
            double pc = 0, pm = 0, pg = 0, dc = f / Rate, dm = 2.0 * f / Rate, dg = 3.98 * f / Rate;
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                float env = Math.Min(1f, t * 250f) * (float)Math.Exp(-t * 3.0 / decay) * (1f - (float)i / n);
                float index = 2.2f * (float)Math.Exp(-t * 3.5f) + 0.35f;
                float mod = Look(sine, pm) * index / 6.2832f;
                float x = Look(sine, pc + mod) + 0.22f * Look(sine, pg) * (float)Math.Exp(-t * 4f);
                pc += dc; pm += dm; pg += dg;
                p.Add(s0 + i, x * env * gain, send);
            }
        }

        // The title's tune: a bowed voice, a saw softened and filtered, swelling in, a slow vibrato after a moment.
        static IEnumerator Lead(Part p, float t0, float len, float m, float gain, float send)
        {
            float f = Hz(m);
            var tab = SawFor(f);
            const float rel = 0.7f;
            int s0 = (int)(t0 * Rate), n = (int)((len + rel) * Rate);
            double ph = Phase(), ph2 = Phase();
            var flt = new Svf();
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                float vib = 1f + 0.0045f * (float)Math.Sin(t * 2.0 * Math.PI * 5.2) * Ease((t - 0.35f) / 0.5f);
                if ((i & 31) == 0) flt.Set(900f + 1800f * Ease(t / 0.4f) * Release(t, len, rel), 0.9f);
                float env = Ease(t / 0.22f) * Release(t, len, rel) * (0.9f + 0.1f * (float)Math.Sin(t * 1.7));
                flt.Run(Look(tab, ph) * 0.7f + Look(tab, ph2) * 0.5f);
                ph += f * vib / Rate;
                ph2 += f * 1.003 * vib / Rate;
                p.Add(s0 + i, flt.lp * env * gain, send);
            }
        }

        // A kick: a sine falling from about 160 Hz, the knock at 200 Hz that a phone plays, a click on top.
        static IEnumerator Kick(Part p, float t0, float gain)
        {
            int s0 = (int)(t0 * Rate), n = (int)(0.45f * Rate);
            double ph = 0, pk = 0;
            var flt = new Svf();
            flt.Set(2600f, 0.9f);
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                float f = 47f + 115f * (float)Math.Exp(-t * 26f);
                ph += f / Rate;
                pk += 205.0 / Rate;
                flt.Run(Noise());
                float x = 0.8f * Look(sine, ph) * (float)Math.Exp(-t * 9f) + 0.5f * Look(sine, pk) * (float)Math.Exp(-t * 30f) + flt.bp * 0.9f * (float)Math.Exp(-t * 160f);
                p.Add(s0 + i, x * gain * (1f - (float)i / n), 0.05f);
            }
        }

        // A big drum: lower and longer than the kick, with a skin of filtered noise.
        static IEnumerator Taiko(Part p, float t0, float gain, float send, float hz)
        {
            int s0 = (int)(t0 * Rate), n = (int)(1.3f * Rate);
            double ph = 0, pk = 0;
            var flt = new Svf();
            flt.Set(380f, 0.9f);
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                float f = hz + hz * 0.9f * (float)Math.Exp(-t * 14f);
                ph += f / Rate;
                pk += hz * 3.1 / Rate;
                flt.Run(Noise());
                float x = Look(sine, ph) * (float)Math.Exp(-t * 4.2f) + 0.35f * Look(sine, pk) * (float)Math.Exp(-t * 13f) + flt.lp * 1.4f * (float)Math.Exp(-t * 16f);
                p.Add(s0 + i, x * gain * (1f - (float)i / n), send);
            }
        }

        static IEnumerator Tom(Part p, float t0, float hz, float gain)
        {
            int s0 = (int)(t0 * Rate), n = (int)(0.5f * Rate);
            double ph = 0;
            var flt = new Svf();
            flt.Set(900f, 0.8f);
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                ph += hz * (1f + 0.45f * (float)Math.Exp(-t * 24f)) / Rate;
                flt.Run(Noise());
                float x = Look(sine, ph) * (float)Math.Exp(-t * 9f) + flt.lp * 0.6f * (float)Math.Exp(-t * 30f);
                p.Add(s0 + i, x * gain * (1f - (float)i / n), 0.25f);
            }
        }

        static IEnumerator Snare(Part p, float t0, float gain)
        {
            int s0 = (int)(t0 * Rate), n = (int)(0.4f * Rate);
            double ph = 0;
            var flt = new Svf();
            flt.Set(2300f, 0.75f);
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                ph += 190f * (1f + 0.3f * (float)Math.Exp(-t * 40f)) / Rate;
                flt.Run(Noise());
                float x = 0.55f * Look(sine, ph) * (float)Math.Exp(-t * 24f) + 1.1f * flt.bp * (float)Math.Exp(-t * 15f);
                p.Add(s0 + i, x * gain * (1f - (float)i / n), 0.3f);
            }
        }

        static IEnumerator Hat(Part p, float t0, float gain)
        {
            int s0 = (int)(t0 * Rate), n = (int)(0.07f * Rate);
            var flt = new Svf();
            flt.Set(7200f, 0.7f);
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                flt.Run(Noise());
                p.Add(s0 + i, flt.hp * gain * (float)Math.Exp(-t * 70f), 0.08f);
            }
        }

        static IEnumerator Crash(Part p, float t0, float gain)
        {
            int s0 = (int)(t0 * Rate), n = (int)(2.2f * Rate);
            var flt = new Svf();
            flt.Set(4200f, 0.6f);
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                flt.Run(Noise());
                p.Add(s0 + i, flt.hp * gain * (float)Math.Exp(-t * 2.2f) * Math.Min(1f, t * 400f) * (1f - (float)i / n), 0.3f);
            }
        }

        // A cymbal drawn in, loudest just as it ends.
        static IEnumerator Swell(Part p, float t0, float len, float gain)
        {
            int s0 = (int)(t0 * Rate), n = (int)(len * Rate);
            var flt = new Svf();
            flt.Set(3500f, 0.6f);
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float k = (float)i / n;
                flt.Run(Noise());
                p.Add(s0 + i, flt.hp * gain * k * k * k, 0.2f);
            }
        }

        // A clock's tick: a short high tone and a breath of noise.
        static IEnumerator Tick(Part p, float t0, float gain, float hz)
        {
            int s0 = (int)(t0 * Rate), n = (int)(0.05f * Rate);
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                ph += hz / Rate;
                float x = Look(sine, ph) * (float)Math.Exp(-t * 130f) + Noise() * 0.3f * (float)Math.Exp(-t * 350f);
                p.Add(s0 + i, x * gain, 0.12f);
            }
        }

        // The bass: a plucked saw with its octave-down sine, the filter closing fast.
        static IEnumerator Bass(Part p, float t0, float len, float m, float gain)
        {
            float f = Hz(m);
            var tab = SawFor(f);
            int s0 = (int)(t0 * Rate), n = (int)((len + 0.06f) * Rate);
            double ph = Phase(), ps = 0;
            var flt = new Svf();
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                if ((i & 15) == 0) flt.Set(380f + 1900f * (float)Math.Exp(-t * 10f), 1.3f);
                float env = Math.Min(1f, t * 300f) * (float)Math.Exp(-t * 4.5f) * Release(t, len, 0.06f);
                flt.Run(Look(tab, ph));
                ph += f / Rate;
                ps += f * 0.5 / Rate;
                p.Add(s0 + i, (flt.lp + 0.6f * Look(sine, ps)) * env * gain, 0.04f);
            }
        }

        // A short string stab for the running sixteenths.
        static IEnumerator Pluck(Part p, float t0, float len, float m, float gain, float send)
        {
            float f = Hz(m);
            var tab = SawFor(f);
            int s0 = (int)(t0 * Rate), n = (int)((len + 0.08f) * Rate);
            double ph = Phase(), ph2 = Phase();
            var flt = new Svf();
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                if ((i & 15) == 0) flt.Set(1800f + 2600f * (float)Math.Exp(-t * 16f), 0.9f);
                float env = Math.Min(1f, t * 400f) * (float)Math.Exp(-t * 7f) * Release(t, len, 0.08f);
                flt.Run(Look(tab, ph) + 0.6f * Look(tab, ph2));
                ph += f / Rate;
                ph2 += f * 1.004 / Rate;
                p.Add(s0 + i, flt.lp * env * gain, send);
            }
        }

        // A low brass blast: detuned saws on a root, fifth and octave, the filter opening hard and closing slowly,
        // driven a little.
        static IEnumerator Braam(Part p, float t0, float len, float[] notes, float gain, float send)
        {
            int s0 = (int)(t0 * Rate), n = (int)((len + 1.2f) * Rate);
            int v = notes.Length * 3;
            var ph = new double[v];
            var dp = new double[v];
            var tabs = new float[v][];
            for (int j = 0; j < notes.Length; j++)
                for (int d = 0; d < 3; d++)
                {
                    float f = Hz(notes[j]) * (float)Math.Pow(2, (d - 1) * 11 / 1200.0);
                    ph[j * 3 + d] = Phase();
                    dp[j * 3 + d] = f / Rate;
                    tabs[j * 3 + d] = SawFor(f);
                }
            var flt = new Svf();
            float norm = 1f / v;
            for (int i = 0; i < n; i++)
            {
                if ((i & 4095) == 4095) yield return null;
                float t = i / (float)Rate;
                if ((i & 15) == 0)
                {
                    float open = t < 0.22f ? Ease(t / 0.22f) : (float)Math.Exp(-(t - 0.22f) * 1.1f);
                    flt.Set(200f + 2200f * open, 1.3f);
                }
                float x = 0f;
                for (int k = 0; k < v; k++) { x += Look(tabs[k], ph[k]); ph[k] += dp[k]; }
                flt.Run(x * norm * 3f);
                float y = (float)Math.Tanh(flt.lp * 1.6f);
                float env = Ease(t / 0.05f) * (float)Math.Exp(-t * 0.55f) * Release(t, len, 1.2f);
                p.Add(s0 + i, y * env * gain, send);
            }
        }

        // ---- the room and the level ----------------------------------------------------------------

        // The echo (four combs and two all-passes, damped), run round twice on a loop so the tail of its end rings
        // into its start; then a gentle cut under 30 Hz, the level brought to the part's loudness, and the peaks
        // rounded off. Yields between slices.
        public static IEnumerator Finish(Part p)
        {
            int[] combLen = { 557, 617, 677, 743 };
            int[] apLen = { 277, 173 };
            var combs = new float[4][];
            var store = new float[4];
            var idx = new int[4];
            for (int c = 0; c < 4; c++) combs[c] = new float[combLen[c]];
            var aps = new float[2][];
            var apIdx = new int[2];
            for (int a = 0; a < 2; a++) aps[a] = new float[apLen[a]];
            const float fb = 0.83f, damp = 0.32f;
            int passes = p.loop ? 2 : 1;
            for (int pass = 0; pass < passes; pass++)
            {
                bool write = pass == passes - 1;
                for (int i = 0; i < p.len; i++)
                {
                    float x = p.wet[i] * 0.12f, y = 0f;
                    for (int c = 0; c < 4; c++)
                    {
                        float o = combs[c][idx[c]];
                        store[c] = o * (1f - damp) + store[c] * damp;
                        combs[c][idx[c]] = x + store[c] * fb;
                        if (++idx[c] >= combLen[c]) idx[c] = 0;
                        y += o;
                    }
                    for (int a = 0; a < 2; a++)
                    {
                        float b = aps[a][apIdx[a]];
                        aps[a][apIdx[a]] = y + b * 0.5f;
                        y = b - y;
                        if (++apIdx[a] >= apLen[a]) apIdx[a] = 0;
                    }
                    if (write) p.dry[i] += y * p.room * 2.2f;
                    if ((i & 16383) == 16383) yield return null;
                }
            }
            p.wet = null;
            // Under 30 Hz out (and any offset), one pole, round twice on a loop.
            float hpA = (float)Math.Exp(-2.0 * Math.PI * 30.0 / Rate), lastX = 0f, lastY = 0f;
            for (int pass = 0; pass < passes; pass++)
            {
                bool write = pass == passes - 1;
                for (int i = 0; i < p.len; i++)
                {
                    float x = p.dry[i];
                    float y = hpA * (lastY + x - lastX);
                    lastX = x; lastY = y;
                    if (write) p.dry[i] = y;
                    if ((i & 65535) == 65535) yield return null;
                }
                yield return null;
            }
            // Loudness is measured over 150 Hz, as a phone's speaker would play it, so a part heavy in low drum is
            // not left quiet on one.
            double sum = 0;
            float peak = 0f;
            var ear = new Svf();
            ear.Set(150f, 0.71f);
            for (int i = 0; i < p.len; i++)
            {
                ear.Run(p.dry[i]); sum += ear.hp * ear.hp; peak = Math.Max(peak, Math.Abs(p.dry[i]));
                if ((i & 65535) == 65535) yield return null;
            }
            float rms = (float)Math.Sqrt(sum / Math.Max(1, p.len));
            float g = p.rms > 0f ? p.rms / Math.Max(1e-5f, rms) : p.peak / Math.Max(1e-5f, peak);
            // Never pushed more than 6 dB past the part's peak: the rounding below would turn it to mush.
            g = Math.Min(g, 2f * p.peak / Math.Max(1e-5f, peak));
            const float knee = 0.7f;
            float room = p.peak - knee;
            for (int i = 0; i < p.len; i++)
            {
                float x = p.dry[i] * g, a = Math.Abs(x);
                if (a > knee) x = Math.Sign(x) * (knee + room * (float)Math.Tanh((a - knee) / room));
                p.dry[i] = x;
                if ((i & 65535) == 65535) yield return null;
            }
            yield return null;
        }
    }
}
