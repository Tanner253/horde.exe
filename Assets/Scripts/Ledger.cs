using System.Collections.Generic;
using System.Text;

namespace Horde
{
    public enum Source { Start, Kills, Strays, WaveBonus, Outposts, Landmarks, HoldBonus, Crates, Loot, Windows, Survivors, EarlyCall, Alpha, Cards, Refund, Debug }
    public enum Sink { Units, Fortifications, Calls, Repairs, Holdings, Rerolls, Demolish, Ammo, Buildings, Research }

    // Every supply that comes in or goes out, by where it came from and what it bought. One row per wave:
    // the break before it and the wave itself.
    public class Ledger
    {
        public static readonly int Sources = System.Enum.GetValues(typeof(Source)).Length, Sinks = System.Enum.GetValues(typeof(Sink)).Length;
        static readonly string[] SourceName = { L.N("Start"), L.N("Kills"), L.N("Strays"), L.N("Wave bonus"), L.N("Outposts"), L.N("Landmarks"), L.N("Hold bonus"), L.N("Crates"), L.N("Loot"), L.N("Windows"), L.N("Survivors"), L.N("Early call"), L.N("Alpha"), L.N("Cards"), L.N("Refunds"), L.N("Debug") };
        static readonly string[] SinkName = { L.N("Troops"), L.N("Fortifications"), L.N("Air support"), L.N("Repairs"), L.N("Holdings"), L.N("Rerolls"), L.N("Demolition"), L.N("Ammunition"), L.N("Buildings"), L.N("Research") };
        public static string NameOf(Source s) { return SourceName[(int)s]; }
        public static string NameOf(Sink s) { return SinkName[(int)s]; }

        public class Row
        {
            public int wave, supplyBefore, supplyAfter, holdings, holdingsLost, garrisoned, livePeak, hitsToKill;
            public float opened, waveStart, clearTime;
            public readonly int[] income = new int[Sources], spend = new int[Sinks];
            public bool closed;
            public int In { get { int n = 0; foreach (int v in income) n += v; return n; } }
            public int Out { get { int n = 0; foreach (int v in spend) n += v; return n; } }
            // Income minus spend matches the change in supply exactly, or something wrote supply behind our back.
            public bool Balanced { get { return supplyBefore + In - Out == supplyAfter; } }
        }

        public readonly int[] income = new int[Sources], spend = new int[Sinks];
        public readonly List<Row> rows = new List<Row>();
        public Row current;
        public int mismatches;

        public void Clear()
        {
            System.Array.Clear(income, 0, income.Length);
            System.Array.Clear(spend, 0, spend.Length);
            rows.Clear();
            current = null;
            mismatches = 0;
        }

        public void Open(int wave, int supply, float t)
        {
            current = new Row { wave = wave, supplyBefore = supply, opened = t };
            rows.Add(current);
        }

        public void Close(int supply)
        {
            if (current == null || current.closed) return;
            current.supplyAfter = supply;
            current.closed = true;
            if (!current.Balanced) mismatches++;
        }

        public void In(Source s, int n)
        {
            income[(int)s] += n;
            // A closed row is final; anything after it only counts in the run totals.
            if (current != null && !current.closed) current.income[(int)s] += n;
        }

        public void Out(Sink s, int n)
        {
            spend[(int)s] += n;
            if (current != null && !current.closed) current.spend[(int)s] += n;
        }

        public int TotalIn { get { int n = 0; foreach (int v in income) n += v; return n; } }
        public int TotalOut { get { int n = 0; foreach (int v in spend) n += v; return n; } }

        // For the end screen: the biggest sources and sinks first, zeros left out.
        public string Summary()
        {
            var sb = new StringBuilder();
            sb.Append(L.F("SUPPLY IN {0}:", TotalIn.ToString("N0", L.Fmt))).Append("  ");
            Append(sb, income, SourceName);
            sb.Append('\n').Append(L.F("SUPPLY OUT {0}:", TotalOut.ToString("N0", L.Fmt))).Append("  ");
            Append(sb, spend, SinkName);
            return sb.ToString();
        }

        static void Append(StringBuilder sb, int[] values, string[] names)
        {
            var idx = new List<int>();
            for (int i = 0; i < values.Length; i++) if (values[i] != 0) idx.Add(i);
            idx.Sort((a, b) => values[b].CompareTo(values[a]));
            if (idx.Count == 0) { sb.Append(L.T("none")); return; }
            for (int k = 0; k < idx.Count; k++)
            {
                if (k > 0) sb.Append("   ");
                sb.Append(L.T(names[idx[k]])).Append(' ').Append(values[idx[k]].ToString("N0", L.Fmt));
            }
        }

        // One line per row for the run log, and the same as CSV for the bench.
        public static string CsvHeader()
        {
            var sb = new StringBuilder("seed,wave,supply_before,income,spend,supply_after,balanced");
            foreach (var n in System.Enum.GetNames(typeof(Source))) sb.Append(",in_").Append(n);
            foreach (var n in System.Enum.GetNames(typeof(Sink))) sb.Append(",out_").Append(n);
            sb.Append(",holdings,holdings_lost,garrisoned,live_peak,clear_s,rifle_hits_to_kill");
            return sb.ToString();
        }

        public static string Csv(int seed, Row r)
        {
            var sb = new StringBuilder();
            sb.Append(seed).Append(',').Append(r.wave).Append(',').Append(r.supplyBefore).Append(',').Append(r.In).Append(',').Append(r.Out).Append(',').Append(r.supplyAfter).Append(',').Append(r.Balanced ? 1 : 0);
            foreach (int v in r.income) sb.Append(',').Append(v);
            foreach (int v in r.spend) sb.Append(',').Append(v);
            sb.Append(',').Append(r.holdings).Append(',').Append(r.holdingsLost).Append(',').Append(r.garrisoned).Append(',').Append(r.livePeak).Append(',').Append(r.clearTime.ToString("F0", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(r.hitsToKill);
            return sb.ToString();
        }

        public static string Line(Row r)
        {
            var sb = new StringBuilder();
            sb.Append("wave ").Append(r.wave).Append(" ledger: supply ").Append(r.supplyBefore).Append(" +").Append(r.In).Append(" -").Append(r.Out).Append(" = ").Append(r.supplyAfter).Append(r.Balanced ? " (balanced)" : " (MISMATCH)");
            sb.Append(" | in");
            for (int i = 0; i < r.income.Length; i++) if (r.income[i] != 0) sb.Append(' ').Append(((Source)i).ToString()).Append('=').Append(r.income[i]);
            sb.Append(" | out");
            for (int i = 0; i < r.spend.Length; i++) if (r.spend[i] != 0) sb.Append(' ').Append(((Sink)i).ToString()).Append('=').Append(r.spend[i]);
            sb.Append(" | holdings=").Append(r.holdings).Append(" lost=").Append(r.holdingsLost).Append(" garrisoned=").Append(r.garrisoned).Append(" livepeak=").Append(r.livePeak).Append(" clear=").Append((int)r.clearTime).Append("s rifle_htk=").Append(r.hitsToKill);
            return sb.ToString();
        }
    }
}
