using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Horde
{
    // The words the player reads, in their language. English is the source: every call takes the English text, which
    // is also the key into Resources/Lang/<code>.json, so a string missing from a table shows in English.
    //
    //   L.T("PAUSE")                          a fixed string
    //   L.F("+{0} supply", n)                 a format string; arguments are written with the invariant culture
    //   L.P(n, "{0} wave", "{0} waves")       a count: the table holds the forms the language needs ({0} is n)
    //   L.N("RIFLEMAN")                       marks a literal for the table without translating it (data arrays and
    //                                         names kept as ids); translate where it is shown with L.T(value)
    //   L.Up(s)                               upper case for the language (Turkish dotted I, German ß to SS)
    //
    // Tools/lang/extract.py finds these calls and lists what each table lacks. Nothing here touches the simulation:
    // the order log, hashes and Rng never see a translated string.
    public static class L
    {
        public static readonly string[] Codes = { "en", "ru", "es", "pt", "de", "fr", "tr", "pl", "zh", "ja", "ko" };
        // Each language in its own name, for the settings page.
        public static readonly string[] Names = { "ENGLISH", "РУССКИЙ", "ESPAÑOL", "PORTUGUÊS", "DEUTSCH", "FRANÇAIS", "TÜRKÇE", "POLSKI", "简体中文", "日本語", "한국어" };
        public const string Pref = "lang";

        static string lang;
        static bool chosen;     // picked in SETTINGS this session: a ?lang= in the address no longer applies
        static Dictionary<string, object> table;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string HordeLang();
        [DllImport("__Internal")] static extern void HordeSetLang(string code, int keep);
#else
        static string HordeLang() { return ""; }
        static void HordeSetLang(string code, int keep) { }
#endif

        // The language in use: "en", "ru", ...
        public static string Lang { get { if (lang == null) Load(); return lang; } }
        public static int Index { get { return Mathf.Max(0, Array.IndexOf(Codes, Lang)); } }
        public static bool Cjk { get { var l = Lang; return l == "zh" || l == "ja" || l == "ko"; } }

        // The saved choice, else the browser's or the system's language, else English.
        static string Pick()
        {
            // On the web: the page's candidates, first a ?lang= in the address (for testing), then its saved choice,
            // then the browser's languages. The game's own saved choice comes after the ?lang= one.
            string[] web = new string[0];
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                try { web = (HordeLang() ?? "").Split(','); } catch (Exception) { }
                if (!chosen && web.Length > 0 && Match(web[0]) != null) return Match(web[0]);
            }
            string saved = PlayerPrefs.GetString(Pref, "");
            if (Array.IndexOf(Codes, saved) >= 0) return saved;
            foreach (var tag in web)
            {
                string c = Match(tag);
                if (c != null) return c;
            }
            return Match(Application.systemLanguage) ?? "en";
        }

        // A BCP 47 tag ("pt-BR", "zh-Hans-CN") to one of the codes, or null.
        public static string Match(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            string t = tag.Trim().ToLowerInvariant();
            int dash = t.IndexOfAny(new[] { '-', '_' });
            string head = dash > 0 ? t.Substring(0, dash) : t;
            return Array.IndexOf(Codes, head) >= 0 ? head : null;
        }

        static string Match(SystemLanguage s)
        {
            switch (s)
            {
                case SystemLanguage.Russian: case SystemLanguage.Belarusian: case SystemLanguage.Ukrainian: return "ru";
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.Portuguese: return "pt";
                case SystemLanguage.German: return "de";
                case SystemLanguage.French: return "fr";
                case SystemLanguage.Turkish: return "tr";
                case SystemLanguage.Polish: return "pl";
                case SystemLanguage.Chinese: case SystemLanguage.ChineseSimplified: case SystemLanguage.ChineseTraditional: return "zh";
                case SystemLanguage.Japanese: return "ja";
                case SystemLanguage.Korean: return "ko";
                case SystemLanguage.English: return "en";
            }
            return null;
        }

        static void Load()
        {
            lang = "en";
            try { lang = Pick(); } catch (Exception e) { Debug.LogWarning("[Horde] language: " + e.Message); }
            table = new Dictionary<string, object>();
            if (lang != "en")
            {
                var ta = Resources.Load<TextAsset>("Lang/" + lang);
                if (ta != null)
                {
                    try { table = Json.Parse(ta.text); }
                    catch (Exception e) { Debug.LogWarning("[Horde] Lang/" + lang + ": " + e.Message); }
                }
            }
            try { HordeSetLang(lang, PlayerPrefs.HasKey(Pref) ? 1 : 0); } catch (Exception) { }
        }

        // Saves the choice and tells the page; the caller reloads the scene so everything is built again in it.
        public static void Choose(string code)
        {
            if (Array.IndexOf(Codes, code) < 0) code = "en";
            chosen = true;
            PlayerPrefs.SetString(Pref, code);
            PlayerPrefs.Save();
            lang = null;
            table = null;
            fmt = null;
            Load();
        }

        public static string N(string en) { return en; }

        public static string T(string en)
        {
            if (string.IsNullOrEmpty(en)) return en;
            if (table == null) Load();
            if (table.TryGetValue(en, out var v))
            {
                if (v is string s && s.Length > 0) return s;
                if (v is string[] a && a.Length > 0) return a[a.Length - 1];
            }
            return en;
        }

        public static string F(string en, params object[] args)
        {
            string f = T(en);
            try { return string.Format(Fmt, f, args); }
            catch (FormatException)
            {
                try { return string.Format(Fmt, en, args); } catch (FormatException) { return en; }
            }
        }

        // A count in a sentence. The key is "one|other" in English; a table holds a string, or the forms its language
        // has in the order of Form() (Russian and Polish: one, few, many; French: one (0 and 1), other).
        public static string P(long n, string one, string other, params object[] more)
        {
            if (table == null) Load();
            string f = null;
            if (table.TryGetValue(one + "|" + other, out var v))
            {
                if (v is string s && s.Length > 0) f = s;
                else if (v is string[] a && a.Length > 0) f = a[Mathf.Min(Form(lang, n), a.Length - 1)];
            }
            if (f == null) f = n == 1 ? one : other;
            var args = new object[1 + (more == null ? 0 : more.Length)];
            args[0] = n;
            if (more != null) Array.Copy(more, 0, args, 1, more.Length);
            try { return string.Format(Fmt, f, args); }
            catch (FormatException) { return string.Format(Fmt, n == 1 ? one : other, args); }
        }

        // Which plural form a count takes, as an index into the table's list.
        public static int Form(string code, long n)
        {
            n = Math.Abs(n);
            long d = n % 10, h = n % 100;
            switch (code)
            {
                case "ru":
                    if (d == 1 && h != 11) return 0;
                    if (d >= 2 && d <= 4 && (h < 12 || h > 14)) return 1;
                    return 2;
                case "pl":
                    if (n == 1) return 0;
                    if (d >= 2 && d <= 4 && (h < 12 || h > 14)) return 1;
                    return 2;
                case "fr":
                case "pt":
                    return n <= 1 ? 0 : 1;
                case "zh": case "ja": case "ko": case "tr":
                    return 0;
                default:
                    return n == 1 ? 0 : 1;
            }
        }

        // Upper case as the language writes it.
        public static string Up(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            string l = Lang;
            if (l == "tr") s = s.Replace('i', 'İ').Replace('ı', 'I');
            s = s.ToUpperInvariant();
            if (l == "de" || s.IndexOf('ß') >= 0) s = s.Replace("ß", "SS");
            return s;
        }

        // The first clause of a sentence, for a short sub-line under a button: "Stronger walls, more health" ->
        // "stronger walls". Only English is lowered; other languages keep their own capitals (German nouns).
        public static string Lead(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            int i = s.IndexOfAny(new[] { ',', '，', '、', '；', ';' });
            string h = i > 0 ? s.Substring(0, i) : s;
            return Lang == "en" ? h.ToLowerInvariant() : h;
        }

        static string Sep()
        {
            switch (Lang)
            {
                case "ru": case "fr": case "pl": return " ";
                case "de": case "es": case "pt": case "tr": return ".";
                default: return ",";
            }
        }

        // Numbers as the invariant culture writes them, but with the language's thousands mark: "N0" gives 20.000 in
        // German, 20 000 in Russian, 20,000 in English. For display only; L.F and L.P format with it.
        static NumberFormatInfo fmt;
        public static NumberFormatInfo Fmt
        {
            get
            {
                if (fmt == null)
                {
                    var f = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
                    f.NumberGroupSeparator = Sep();
                    fmt = f;
                }
                return fmt;
            }
        }

        // A whole number with the language's thousands mark, for totals shown with room to spare.
        public static string Num(long n)
        {
            string sep = Sep();
            string s = Math.Abs(n).ToString(CultureInfo.InvariantCulture);
            if (s.Length <= 4) return (n < 0 ? "-" : "") + s;
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && (s.Length - i) % 3 == 0) sb.Append(sep);
                sb.Append(s[i]);
            }
            return (n < 0 ? "-" : "") + sb;
        }

        // Just enough JSON for the tables: one object of strings, or of string lists (plural forms).
        static class Json
        {
            public static Dictionary<string, object> Parse(string s)
            {
                int i = 0;
                var d = new Dictionary<string, object>();
                Ws(s, ref i);
                Expect(s, ref i, '{');
                Ws(s, ref i);
                if (s[i] == '}') return d;
                while (true)
                {
                    Ws(s, ref i);
                    string k = Str(s, ref i);
                    Ws(s, ref i);
                    Expect(s, ref i, ':');
                    Ws(s, ref i);
                    if (s[i] == '[')
                    {
                        i++;
                        var list = new List<string>();
                        Ws(s, ref i);
                        if (s[i] != ']')
                            while (true)
                            {
                                Ws(s, ref i);
                                list.Add(Str(s, ref i));
                                Ws(s, ref i);
                                if (s[i] == ',') { i++; continue; }
                                break;
                            }
                        Expect(s, ref i, ']');
                        d[k] = list.ToArray();
                    }
                    else d[k] = Str(s, ref i);
                    Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    Expect(s, ref i, '}');
                    return d;
                }
            }

            static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

            static void Expect(string s, ref int i, char c)
            {
                if (i >= s.Length || s[i] != c) throw new FormatException("expected '" + c + "' at " + i);
                i++;
            }

            static string Str(string s, ref int i)
            {
                Expect(s, ref i, '"');
                var sb = new StringBuilder();
                while (i < s.Length && s[i] != '"')
                {
                    char c = s[i++];
                    if (c != '\\') { sb.Append(c); continue; }
                    char e = s[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                        default: sb.Append(e); break;
                    }
                }
                Expect(s, ref i, '"');
                return sb.ToString();
            }
        }
    }
}
