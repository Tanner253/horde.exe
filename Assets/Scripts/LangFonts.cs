using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UIElements;
using TextFontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace Horde
{
    // Letters the interface's own faces lack, from fonts made for the translations (Tools/lang/subset.py):
    // HordeHeadCyr (Fira Sans Extra Condensed Black) gives Anton's headlines their Cyrillic; HordeCJK-SC/JP/KR (Noto Sans,
    // cut to the characters the tables use) give every face Chinese, Japanese and Korean. Roboto and Oswald carry their
    // own Cyrillic. The CJK face of the language in use comes first, so a Japanese kanji is drawn in its Japanese form.
    public static class LangFonts
    {
        static readonly string[] Cjk = { "SC", "JP", "KR" };

        static string[] Order()
        {
            switch (L.Lang)
            {
                case "ja": return new[] { "JP", "SC", "KR" };
                case "ko": return new[] { "KR", "JP", "SC" };
                default: return Cjk;
            }
        }

        static Font Load(string name)
        {
            var f = Resources.Load<Font>("Fonts/" + name);
            if (f == null) Debug.LogWarning("[Horde] no font Fonts/" + name);
            return f;
        }

        // ---- UI Toolkit ----

        static PanelTextSettings panelText;
        static string panelLang;

        // The panel's text settings with the fallbacks; built once for each language.
        public static PanelTextSettings Panel()
        {
            if (panelText != null && panelLang == L.Lang) return panelText;
            var list = new List<TextFontAsset>();
            Add(list, "HordeHeadCyr", 64, 6);
            foreach (var c in Order()) Add(list, "HordeCJK-" + c, 48, 5);
            if (panelText == null) panelText = ScriptableObject.CreateInstance<PanelTextSettings>();
            panelText.fallbackFontAssets = list;
            panelLang = L.Lang;
            return panelText;
        }

        static readonly Dictionary<string, TextFontAsset> made = new Dictionary<string, TextFontAsset>();

        static void Add(List<TextFontAsset> list, string name, int size, int pad)
        {
            if (!made.TryGetValue(name, out var fa) || fa == null)
            {
                var f = Load(name);
                if (f == null) return;
                fa = TextFontAsset.CreateFontAsset(f, size, pad, GlyphRenderMode.SDFAA, 1024, 1024);
                if (fa == null) return;
                fa.name = name;
                made[name] = fa;
            }
            list.Add(fa);
        }

        // ---- TextMeshPro (the opening film's subtitles, the gunship sight) ----

        static readonly Dictionary<string, TMP_FontAsset> tmpMade = new Dictionary<string, TMP_FontAsset>();
        static readonly HashSet<TMP_FontAsset> tmpDone = new HashSet<TMP_FontAsset>();

        // Gives a TextMeshPro face (Roboto: has Cyrillic) the CJK fallbacks.
        public static void Tmp(TMP_FontAsset face)
        {
            if (face == null || tmpDone.Contains(face)) return;
            tmpDone.Add(face);
            if (face.fallbackFontAssetTable == null) face.fallbackFontAssetTable = new List<TMP_FontAsset>();
            var added = new List<TMP_FontAsset>();
            foreach (var c in Order())
            {
                string name = "HordeCJK-" + c;
                if (!tmpMade.TryGetValue(name, out var fa) || fa == null)
                {
                    var f = Load(name);
                    if (f == null) continue;
                    fa = TMP_FontAsset.CreateFontAsset(f, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024);
                    if (fa == null) continue;
                    fa.name = name + " TMP";
                    tmpMade[name] = fa;
                }
                if (!face.fallbackFontAssetTable.Contains(fa)) { face.fallbackFontAssetTable.Add(fa); added.Add(fa); }
            }
#if UNITY_EDITOR
            // The face is an asset: in the Editor take the run-time fallbacks off again so they are never saved into it.
            Application.quitting += () => { foreach (var fa in added) face.fallbackFontAssetTable.Remove(fa); tmpDone.Remove(face); };
#endif
        }
    }
}
