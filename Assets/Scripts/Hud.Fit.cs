using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Horde
{
    // ---- the top bar keeps clear of itself ---------------------------------------------------------
    //
    // Whatever the numbers and whatever the language, nothing in the top bar runs into anything else. On a desktop the
    // two sides take the room their contents need, up to a limit that leaves the middle a fair share (past it the
    // post's bar gives way first, its words cut from the front so the percentage stays); the middle, centred on the
    // screen, is as wide as the room left between the wider side and the centre line allows. On a phone the middle is
    // what is left between the sides in the one row. Either way the words in the middle get smaller to fit, down to
    // three fifths of their size, and past that are cut short with an ellipsis (Hud.uss). Drawn only.
    public partial class Hud
    {
        VisualElement topRight, waveBar;
        const float TopGap = 14f, MidMin = 230f, MidMax = 420f, SubMax = 560f;
        int fitWait;

        class Fit { public string text; public float maxW = -1f, baseSize = -1f, baseLs; }
        readonly Dictionary<Label, Fit> fits = new Dictionary<Label, Fit>();

        // After a change of layout (desktop and phone differ in sizes) the words start again from their own size.
        void RelayoutTop()
        {
            if (topRight == null) topRight = top.Q(className: "top-right");
            if (waveBar == null) waveBar = waveBlock.Q(className: "wave-bar");
            foreach (var kv in fits)
            {
                kv.Key.style.fontSize = StyleKeyword.Null;
                kv.Key.style.letterSpacing = StyleKeyword.Null;
                kv.Key.style.maxWidth = StyleKeyword.Null;
            }
            fits.Clear();
            topLeft.style.maxWidth = topRight.style.maxWidth = StyleKeyword.Null;
            centre.style.width = waveBlock.style.width = waveBar.style.width = StyleKeyword.Null;
            // Two frames for the style sheet's sizes to be the ones read back.
            fitWait = 2;
        }

        void FitTop()
        {
            if (topRight == null) RelayoutTop();
            if (fitWait > 0) { fitWait--; return; }
            float playW = play.layout.width;
            if (float.IsNaN(playW) || playW <= 0f) return;
            if (Ui.Compact)
            {
                // One row: the sides together take no more than leaves the middle its two buttons and a short wave
                // line; each may have half of that, or more while the other needs less.
                float btns = (Ui.Shown(draftBtn) ? Width(draftBtn) : 0f) + (Ui.Shown(callBtn) ? Width(callBtn) : 0f);
                float room = Mathf.Max(240f, playW - 16f - btns - 96f);
                topLeft.style.maxWidth = Mathf.Max(room * 0.5f, room - Width(topRight));
                topRight.style.maxWidth = Mathf.Max(room * 0.5f, room - Width(topLeft));
                float w = waveBlock.layout.width;
                if (float.IsNaN(w) || w <= 0f) return;
                FitLabel(waveText, w);
                FitLabel(waveSub, w);
                return;
            }
            float half = playW * 0.5f - (Margin + 16f);
            float sideCap = half - MidMin * 0.5f - TopGap;
            topLeft.style.maxWidth = topRight.style.maxWidth = sideCap;
            float side = Mathf.Max(Width(topLeft), Width(topRight));
            float mid = Mathf.Clamp(2f * (half - side - TopGap), MidMin, MidMax);
            if (Mathf.Abs(centre.resolvedStyle.width - mid) > 0.5f)
            {
                centre.style.width = mid;
                waveBlock.style.width = mid;
                waveBar.style.width = Mathf.Min(340f, mid - 24f);
            }
            FitLabel(waveText, mid);
            // The line under the wave sits below the sides' bottom edge: it may run wider than the middle.
            FitLabel(waveSub, Mathf.Min(SubMax, 2f * half));
        }

        static float Width(VisualElement e)
        {
            float w = e.layout.width;
            if (float.IsNaN(w)) return 0f;
            var r = e.resolvedStyle;
            return w + r.marginLeft + r.marginRight;
        }

        // Smaller to fit maxW, from the size the style sheet gives it; never under three fifths of it (then cut short).
        void FitLabel(Label l, float maxW)
        {
            if (!fits.TryGetValue(l, out var f)) { f = new Fit(); fits[l] = f; }
            var rs = l.resolvedStyle;
            if (f.baseSize < 0f)
            {
                if (float.IsNaN(rs.fontSize) || rs.fontSize <= 0f) return;
                f.baseSize = rs.fontSize;
                f.baseLs = rs.letterSpacing;
            }
            string text = l.text ?? "";
            if (text == f.text && Mathf.Abs(maxW - f.maxW) < 0.5f) return;
            f.text = text;
            f.maxW = maxW;
            float s = Mathf.Max(1f, rs.fontSize), ls = rs.letterSpacing;
            int n = text.Length;
            float w = text.Length == 0 ? 0f : l.MeasureTextSize(text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            // The width at its own size, from the width at the size it has now (the spacing does not grow with it).
            float own = (w - n * ls) * f.baseSize / s + n * f.baseLs;
            float k = own <= maxW || own <= 0f ? 1f : Mathf.Max(0.6f, (maxW - 4f) / own);
            if (k >= 0.999f)
            {
                l.style.fontSize = StyleKeyword.Null;
                l.style.letterSpacing = StyleKeyword.Null;
            }
            else
            {
                l.style.fontSize = f.baseSize * k;
                l.style.letterSpacing = f.baseLs * k;
            }
            l.style.maxWidth = maxW;
        }
    }
}
