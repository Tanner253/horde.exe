using UnityEngine;

namespace Horde
{
    // A small generator of our own for everything that decides the fight: PCG32 (64 bits of state, 32 out), whole
    // numbers only, so the same seed gives the same numbers on every machine and build. Fractions are made from
    // 24 of its bits, which a float holds exactly.
    public sealed class Dice
    {
        ulong state, inc;

        public Dice(int seed, int stream)
        {
            unchecked
            {
                inc = ((ulong)(uint)stream << 1) | 1u;
                Next();
                state += ((ulong)(uint)seed << 32) | (uint)Rng.Mix(seed, stream);
                Next();
            }
        }

        public uint Next()
        {
            unchecked
            {
                ulong old = state;
                state = old * 6364136223846793005ul + inc;
                uint x = (uint)(((old >> 18) ^ old) >> 27);
                int rot = (int)(old >> 59);
                return (x >> rot) | (x << ((-rot) & 31));
            }
        }

        // Where the stream stands, for the state hash.
        public ulong State { get { return state; } }

        // From 0 up to, never reaching, 1.
        public float Value() { return (Next() >> 8) * (1f / 16777216f); }
        // From lo up to, never reaching, hi.
        public float Range(float lo, float hi) { return lo + Value() * (hi - lo); }
        // A whole number from lo up to hi - 1.
        public int Range(int lo, int hi) { return hi <= lo ? lo : lo + (int)(((ulong)Next() * (ulong)(hi - lo)) >> 32); }
        // A point inside the circle of radius 1: tried until one falls inside, so no sines are needed.
        public Vector2 InCircle()
        {
            for (int n = 0; n < 16; n++)
            {
                float x = Value() * 2f - 1f, y = Value() * 2f - 1f;
                if (x * x + y * y <= 1f) return new Vector2(x, y);
            }
            return Vector2.zero;
        }
    }

    // The state hash: 64-bit FNV-1a, fed whole numbers a byte at a time and fractions as their exact bits, so two
    // simulations agree on it only if every number in them is the same. A struct passed by ref: no garbage.
    public struct Fnv
    {
        public ulong h;
        public static Fnv New() { return new Fnv { h = 14695981039346656037ul }; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)]
        struct Bits { [System.Runtime.InteropServices.FieldOffset(0)] public float f; [System.Runtime.InteropServices.FieldOffset(0)] public uint u; }

        public void Add(uint u)
        {
            unchecked
            {
                h = (h ^ (u & 255u)) * 1099511628211ul;
                h = (h ^ ((u >> 8) & 255u)) * 1099511628211ul;
                h = (h ^ ((u >> 16) & 255u)) * 1099511628211ul;
                h = (h ^ (u >> 24)) * 1099511628211ul;
            }
        }
        public void Add(int v) { Add(unchecked((uint)v)); }
        public void Add(bool b) { Add(b ? 1u : 0u); }
        public void Add(ulong v) { Add(unchecked((uint)v)); Add(unchecked((uint)(v >> 32))); }
        // Every "not a number" counts as the same one.
        public void Add(float f) { Bits b = default; b.f = f; Add(f != f ? 0x7fc00000u : b.u); }
        public void Add(Vector3 v) { Add(v.x); Add(v.y); Add(v.z); }
        public void Add(byte[] a) { unchecked { for (int i = 0; i < a.Length; i++) h = (h ^ a[i]) * 1099511628211ul; } }
    }

    // The run seed and the dice drawn from it. One seed gives one run: the same city, the same waves and, for
    // the same orders, the same fight to the last shot.
    //   City     layout, the first sleepers and what each building holds (drawn in order at the start)
    //   Director twists, push sides and sizes (a fresh stream per wave, so nothing the player does can shift it)
    //   Draft    card offers and the bot's pick (a fresh stream per draft, keyed by wave and kind)
    //   Sim      everything rolled inside a tick: where and what each body is, hits and misses, timers, scatter
    //   Field    supply drops and survivors (one stream for the run, so a fight does not move the crates)
    //   Bot      the autopilot's and the bench's own choices: orders from outside, which must not move Sim (a
    //            recording of their orders is played back without them)
    //   Rubble   how a cleared lot's debris lies (drawn only, never read by the simulation)
    // The simulation draws from these and never from UnityEngine.Random; effects, sound and the interface draw
    // from UnityEngine.Random and never from these.
    public static class Rng
    {
        public const int CityStream = 1, DirectorStream = 2, DraftStream = 3, FieldStream = 4, RubbleStream = 5, TwistStream = 6, SimStream = 7, BotStream = 8;

        public static int Seed { get; private set; }
        public static System.Random City, Rubble;
        public static Dice Sim, Field, Bot;

        // A new scene: the city is about to be built from this seed.
        public static void Init(int seed)
        {
            City = new System.Random(Mix(seed, CityStream));
            Start(seed);
        }

        // The start of a run: every stream that is drawn from during play begins again from the seed, whatever
        // was rolled before it (the title screen, the browser's warm-up, an earlier run in the same session).
        public static void Start(int seed)
        {
            Seed = seed;
            Sim = new Dice(seed, SimStream);
            Field = new Dice(seed, FieldStream);
            Bot = new Dice(seed, BotStream);
            Rubble = new System.Random(Mix(seed, RubbleStream));
        }

        // A stream of its own for one keyed event (one wave's plan, one draft).
        public static System.Random For(int stream, int a, int b = 0) { return new System.Random(Mix(Seed, stream, a, b)); }

        // A new seed for a casual run: different every page load.
        static int fresh;
        public static int Fresh()
        {
            long now = System.DateTime.UtcNow.Ticks;
            int s = Mix((int)now, (int)(now >> 32), System.Environment.TickCount, ++fresh);
            return s == 0 ? 1 : s;
        }

        public static int Mix(int seed, int a, int b = 0, int c = 0)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u;
                h ^= (uint)a * 0x85EBCA77u; h = (h << 13) | (h >> 19); h *= 0xC2B2AE3Du;
                h ^= (uint)b * 0x27D4EB2Fu; h = (h << 11) | (h >> 21); h *= 0x165667B1u;
                h ^= (uint)c * 0x9E3779B1u;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (int)(h & 0x7fffffff);
            }
        }

        // The same calls on a seeded System.Random stream (the city, a wave's plan, a draft).
        public static float Value(this System.Random r) { return (float)r.NextDouble(); }
        public static float Range(this System.Random r, float lo, float hi) { return lo + (float)r.NextDouble() * (hi - lo); }
        public static int Range(this System.Random r, int lo, int hi) { return hi <= lo ? lo : r.Next(lo, hi); }
    }
}
