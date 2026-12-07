namespace Horde
{
    // The run seed and the dice drawn from it. Equal conditions for the same seed, not a bit-exact replay:
    // effects and combat stay on UnityEngine.Random.
    //   City     layout, the first sleepers and what each building holds (drawn in order at the start)
    //   Director twists, push sides and sizes (a fresh stream per wave, so nothing the player does can shift it)
    //   Draft    card offers and the bot's pick (a fresh stream per draft, keyed by wave and kind)
    //   Field    supply drops and survivors (one stream for the run)
    public static class Rng
    {
        public const int CityStream = 1, DirectorStream = 2, DraftStream = 3, FieldStream = 4, RubbleStream = 5, TwistStream = 6;

        public static int Seed { get; private set; }
        public static System.Random City, Field, Rubble;

        public static void Init(int seed)
        {
            Seed = seed;
            City = new System.Random(Mix(seed, CityStream));
            Field = new System.Random(Mix(seed, FieldStream));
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

        // The same calls UnityEngine.Random offers, on a seeded stream.
        public static float Value(this System.Random r) { return (float)r.NextDouble(); }
        public static float Range(this System.Random r, float lo, float hi) { return lo + (float)r.NextDouble() * (hi - lo); }
        public static int Range(this System.Random r, int lo, int hi) { return hi <= lo ? lo : r.Next(lo, hi); }
    }
}
