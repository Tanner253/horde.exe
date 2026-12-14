using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Horde
{
    // HOW TO PLAY's little films: one thing to do, sketched from above with plain shapes and played on a loop.
    // Blue dots are your troops, red dots the infected, the amber block the Command Post. Drawn, not recorded: they
    // cost nothing to download and stay sharp at any size. They run on the real clock, so a paused game plays them.
    public class HowDemo : VisualElement
    {
        public enum Kind { Goal, Move, Train, Roof, Wall, Wave, Cards, Field }

        static readonly Color Ground = new Color(0.075f, 0.08f, 0.07f, 1f), Road = new Color(0.13f, 0.135f, 0.12f, 1f),
            Block = new Color(0.24f, 0.25f, 0.22f, 1f), RoofEdge = new Color(0.36f, 0.37f, 0.33f, 1f),
            Friend = new Color(0.45f, 0.74f, 0.98f, 1f), Foe = new Color(0.9f, 0.32f, 0.24f, 1f),
            Amber = new Color(0.94f, 0.67f, 0.26f, 1f), Bone = new Color(0.87f, 0.84f, 0.76f, 1f),
            Sand = new Color(0.7f, 0.6f, 0.4f, 1f), Tracer = new Color(1f, 0.86f, 0.5f, 0.9f);

        readonly Kind kind;
        readonly float offset;
        IVisualElementScheduledItem tick;
        Painter2D p;
        float W, H;

        public HowDemo(Kind k)
        {
            kind = k;
            offset = (int)k * 0.83f;
            AddToClassList("how-demo");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            // Drawn again about 30 times a second, only while it can be seen.
            RegisterCallback<AttachToPanelEvent>(e => { tick?.Pause(); tick = schedule.Execute(() => { if (Seen()) MarkDirtyRepaint(); }).Every(33); });
            RegisterCallback<DetachFromPanelEvent>(e => { tick?.Pause(); tick = null; });
        }

        bool Seen()
        {
            if (panel == null || float.IsNaN(layout.width) || layout.width < 2f) return false;
            for (VisualElement e = this; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        // ---- shapes, in a box 0..1 across and 0..1 down; sizes are a share of the height --------------------------

        Vector2 P(float u, float v) { return new Vector2(u * W, v * H); }

        void Rect(float u, float v, float w, float h, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(P(u, v)); p.LineTo(P(u + w, v)); p.LineTo(P(u + w, v + h)); p.LineTo(P(u, v + h));
            p.ClosePath();
            p.Fill();
        }

        // A square of side s (a share of the height) centred on (u, v).
        void Square(float u, float v, float s, Color c) { float w = s * H / W; Rect(u - w * 0.5f, v - s * 0.5f, w, s, c); }

        void Outline(float u, float v, float w, float h, Color c, float width)
        {
            p.strokeColor = c; p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(P(u, v)); p.LineTo(P(u + w, v)); p.LineTo(P(u + w, v + h)); p.LineTo(P(u, v + h));
            p.ClosePath();
            p.Stroke();
        }

        void Dot(float u, float v, float r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            var o = P(u, v);
            float rr = r * H;
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                var q = o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                if (i == 0) p.MoveTo(q); else p.LineTo(q);
            }
            p.ClosePath();
            p.Fill();
        }

        void Ring(float u, float v, float r, Color c, float width)
        {
            p.strokeColor = c; p.lineWidth = width;
            p.BeginPath();
            var o = P(u, v);
            float rr = r * H;
            for (int i = 0; i <= 28; i++)
            {
                float a = i * Mathf.PI * 2f / 28f;
                var q = o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                if (i == 0) p.MoveTo(q); else p.LineTo(q);
            }
            p.Stroke();
        }

        void Line(float u0, float v0, float u1, float v1, Color c, float width)
        {
            p.strokeColor = c; p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(P(u0, v0)); p.LineTo(P(u1, v1));
            p.Stroke();
        }

        void Plus(float u, float v, float s, Color c)
        {
            float w = s * H / W;
            Rect(u - w * 0.5f, v - s * 0.12f, w, s * 0.24f, c);
            Rect(u - w * 0.12f, v - s * 0.5f, w * 0.24f, s, c);
        }

        static Color A(Color c, float a) { c.a *= Mathf.Clamp01(a); return c; }
        static float Ramp(float f, float a, float b) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((f - a) / (b - a))); }
        static float Lerp(float a, float b, float k) { return a + (b - a) * k; }

        // The pointer: an arrow for a mouse, a fingertip for a phone. Pressed: smaller, with a ring going out.
        void Pointer(float u, float v, bool down, float since)
        {
            if (since >= 0f && since < 0.18f) Ring(u, v, 0.04f + since * 0.5f, A(Bone, 1f - since / 0.18f), 1.4f);
            if (Ui.Touch)
            {
                Dot(u, v, down ? 0.045f : 0.055f, A(Bone, 0.45f));
                Ring(u, v, down ? 0.045f : 0.055f, A(Bone, 0.9f), 1.2f);
                return;
            }
            float s = (down ? 0.1f : 0.12f) * H;
            var o = P(u, v);
            p.fillColor = Bone;
            p.strokeColor = Ground;
            p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(o);
            p.LineTo(o + new Vector2(0f, s));
            p.LineTo(o + new Vector2(s * 0.28f, s * 0.74f));
            p.LineTo(o + new Vector2(s * 0.62f, s * 0.7f));
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        // A pointer that moves from a to b between f0 and f1 and presses at each time in taps.
        void Pointer(float f, float[] path, float[] taps)
        {
            // path: u, v, time, u, v, time ... held at the ends.
            float u = path[0], v = path[1];
            for (int i = 3; i + 2 < path.Length; i += 3)
            {
                float t0 = path[i - 1], t1 = path[i + 2];
                if (f >= t0) { float k = Ramp(f, t0, t1); u = Lerp(path[i - 3], path[i], k); v = Lerp(path[i - 2], path[i + 1], k); }
            }
            bool down = false;
            float since = -1f;
            foreach (var t in taps)
            {
                if (f >= t && f < t + 0.05f) down = true;
                if (f >= t && f - t < 0.18f) since = f - t;
            }
            Pointer(u, v, down, since);
        }

        void Streets()
        {
            Rect(0f, 0f, 1f, 1f, Ground);
            Rect(0f, 0.42f, 1f, 0.16f, Road);
            Rect(0.46f, 0f, 0.08f, 1f, Road);
        }

        void Post(float u, float v, float s)
        {
            Square(u, v, s, Amber);
            Square(u, v, s * 0.55f, new Color(0.35f, 0.24f, 0.08f, 1f));
        }

        void Building(float u, float v, float w, float h)
        {
            Rect(u, v, w, h, Block);
            Outline(u, v, w, h, RoofEdge, 1.2f);
        }

        // ---- the films -----------------------------------------------------------------------------------------

        void Draw(MeshGenerationContext ctx)
        {
            W = layout.width; H = layout.height;
            if (W < 4f || H < 4f || float.IsNaN(W)) return;
            p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            float now = Time.realtimeSinceStartup + offset;
            switch (kind)
            {
                case Kind.Goal: Goal(now % 5f / 5f); break;
                case Kind.Move: Move(now % 5f / 5f); break;
                case Kind.Train: Train(now % 5f / 5f); break;
                case Kind.Roof: Roof(now % 5.5f / 5.5f); break;
                case Kind.Wall: Wall(now % 6f / 6f); break;
                case Kind.Wave: Wave(now % 5.5f / 5.5f); break;
                case Kind.Cards: Cards(now % 4.5f / 4.5f); break;
                case Kind.Field: Field(now % 6f / 6f); break;
            }
        }

        // The goal: they come from the red mark for the post; the troops around it shoot them down.
        void Goal(float f)
        {
            Streets();
            float pulse = 0.5f + 0.5f * Mathf.Sin(f * Mathf.PI * 8f);
            Mark(0.5f, 0.07f, pulse);
            Post(0.5f, 0.58f, 0.16f);
            float[] su = { 0.4f, 0.6f, 0.44f, 0.56f }, sv = { 0.44f, 0.44f, 0.74f, 0.74f };
            for (int i = 0; i < 4; i++) Dot(su[i] * 1f, sv[i], 0.035f, Friend);
            for (int i = 0; i < 8; i++)
            {
                float s = i * 0.1f, q = (f - s) / 0.32f;
                if (q < 0f || q > 1f) continue;
                float u0 = 0.5f + ((i * 37) % 7 - 3) * 0.035f;
                float u = Lerp(u0, 0.5f + (u0 - 0.5f) * 0.6f, q), v = Lerp(0.1f, 0.3f, q);
                if (q > 0.8f) Line(i % 2 == 0 ? 0.4f : 0.6f, 0.44f, u, v, Tracer, 1.3f);
                Dot(u, v, 0.03f, A(Foe, q > 0.92f ? (1f - q) / 0.08f : 1f));
            }
        }

        void Mark(float u, float v, float pulse)
        {
            p.fillColor = A(Foe, 0.55f + 0.45f * pulse);
            var o = P(u, v);
            float s = 0.07f * H;
            p.BeginPath();
            p.MoveTo(o + new Vector2(-s, -s * 0.5f)); p.LineTo(o + new Vector2(s, -s * 0.5f)); p.LineTo(o + new Vector2(0f, s * 0.7f));
            p.ClosePath();
            p.Fill();
        }

        // Pick troops with a box (or a tap), then send them with a press on the ground.
        void Move(float f)
        {
            Streets();
            float[] hu = { 0.2f, 0.27f, 0.22f, 0.29f }, hv = { 0.56f, 0.6f, 0.7f, 0.72f };
            float[] gu = { 0.7f, 0.77f, 0.72f, 0.79f }, gv = { 0.24f, 0.28f, 0.36f, 0.38f };
            bool picked = f > 0.36f && f < 0.97f;
            float go = Ramp(f, 0.52f, 0.86f);
            if (f > 0.15f && f < 0.4f)
            {
                float k = Ramp(f, 0.15f, 0.34f);
                float u1 = Lerp(0.13f, 0.37f, k), v1 = Lerp(0.48f, 0.82f, k);
                Rect(0.13f, 0.48f, u1 - 0.13f, v1 - 0.48f, A(Friend, 0.12f));
                Outline(0.13f, 0.48f, u1 - 0.13f, v1 - 0.48f, A(Friend, 0.8f), 1.2f);
            }
            if (f > 0.5f && f < 0.9f)
            {
                float k = Ramp(f, 0.5f, 0.6f);
                Ring(0.745f, 0.31f, 0.05f + 0.04f * (1f - k), A(Amber, 1f - Ramp(f, 0.8f, 0.9f)), 1.6f);
                Line(0.27f, 0.62f, Lerp(0.27f, 0.72f, k), Lerp(0.62f, 0.33f, k), A(Amber, 0.5f * (1f - go)), 1.4f);
            }
            for (int i = 0; i < 4; i++)
            {
                float u = Lerp(hu[i], gu[i], go), v = Lerp(hv[i], gv[i], go);
                if (picked) Ring(u, v, 0.05f, A(Friend, 0.9f), 1.2f);
                Dot(u, v, 0.032f, Friend);
            }
            Pointer(f, new[] { 0.5f, 0.2f, 0f, 0.13f, 0.48f, 0.15f, 0.37f, 0.82f, 0.34f, 0.745f, 0.31f, 0.48f, 0.85f, 0.15f, 0.9f }, Ui.Touch ? new[] { 0.36f, 0.5f } : new[] { 0.15f, 0.5f });
        }

        // Tap your building, tap the troop on its card: each tap trains one, who walks out to the street.
        void Train(float f)
        {
            Streets();
            Building(0.14f, 0.2f, 0.26f, 0.5f);
            float open = Ramp(f, 0.14f, 0.2f) * (1f - Ramp(f, 0.9f, 0.96f));
            if (f > 0.12f && f < 0.2f) Outline(0.14f, 0.2f, 0.26f, 0.5f, Amber, 2f);
            if (open > 0f)
            {
                Rect(0.5f, 0.08f, 0.22f, 0.2f, A(new Color(0.1f, 0.1f, 0.09f, 1f), open));
                Outline(0.5f, 0.08f, 0.22f, 0.2f, A(Amber, open), 1.2f);
                Dot(0.56f, 0.18f, 0.035f, A(Friend, open));
                Rect(0.62f, 0.15f, 0.07f, 0.06f, A(Bone, 0.5f * open));
            }
            float[] taps = { 0.3f, 0.45f, 0.6f };
            for (int i = 0; i < taps.Length; i++)
            {
                float k = Ramp(f, taps[i] + 0.04f, taps[i] + 0.22f);
                if (f < taps[i] + 0.04f) continue;
                float u = Lerp(0.33f, 0.58f + i * 0.09f, k), v = Lerp(0.6f, 0.6f, k);
                Dot(u, v, 0.032f, Friend);
            }
            Pointer(f, new[] { 0.8f, 0.75f, 0f, 0.27f, 0.45f, 0.12f, 0.61f, 0.18f, 0.25f, 0.61f, 0.18f, 0.7f, 0.85f, 0.85f, 0.85f }, new[] { 0.14f, 0.3f, 0.45f, 0.6f });
        }

        // Send troops onto a roof: from up there they see and shoot further.
        void Roof(float f)
        {
            Streets();
            Building(0.38f, 0.24f, 0.24f, 0.5f);
            float go = Ramp(f, 0.28f, 0.48f);
            float[] hu = { 0.12f, 0.18f }, hv = { 0.78f, 0.84f }, gu = { 0.45f, 0.55f }, gv = { 0.42f, 0.56f };
            if (f > 0.24f && f < 0.32f) Outline(0.38f, 0.24f, 0.24f, 0.5f, Amber, 2f);
            float reach = Lerp(0.16f, 0.32f, Ramp(f, 0.48f, 0.58f));
            for (int i = 0; i < 2; i++)
            {
                float u = Lerp(hu[i], gu[i], go), v = Lerp(hv[i], gv[i], go);
                if (f > 0.48f) Ring(u, v, reach, A(Friend, 0.35f), 1f);
                Ring(u, v, 0.05f, A(Friend, f < 0.95f ? 0.9f : 0f), 1.2f);
                Dot(u, v, 0.032f, Friend);
            }
            for (int i = 0; i < 4; i++)
            {
                float s = 0.5f + i * 0.1f, q = (f - s) / 0.2f;
                if (q < 0f || q > 1f) continue;
                float u = Lerp(1.02f, 0.82f, q), v = 0.3f + i * 0.12f;
                if (q > 0.7f) Line(i < 2 ? 0.45f : 0.55f, i < 2 ? 0.42f : 0.56f, u, v, Tracer, 1.2f);
                Dot(u, v, 0.03f, A(Foe, q > 0.9f ? (1f - q) / 0.1f : 1f));
            }
            Pointer(f, new[] { 0.3f, 0.9f, 0f, 0.5f, 0.5f, 0.24f, 0.75f, 0.9f, 0.45f }, new[] { 0.24f });
        }

        // Draw a wall with a drag; set a gun behind it. They pile up on the bags and the gun cuts them down.
        void Wall(float f)
        {
            Rect(0f, 0f, 1f, 1f, Ground);
            Rect(0f, 0.14f, 1f, 0.12f, Road);
            Post(0.5f, 0.86f, 0.14f);
            float built = Ramp(f, 0.12f, 0.4f);
            int bags = Mathf.FloorToInt(built * 12f + 0.001f);
            for (int i = 0; i < bags; i++) Rect(0.18f + i * 0.054f, 0.44f, 0.046f, 0.06f, Sand);
            float gun = Ramp(f, 0.45f, 0.52f);
            if (gun > 0f)
            {
                Square(0.5f, 0.64f, 0.1f * gun, new Color(0.3f, 0.31f, 0.27f, 1f));
                Line(0.5f, 0.64f, 0.5f, 0.64f - 0.08f * gun, Bone, 2f);
            }
            for (int i = 0; i < 7; i++)
            {
                float s = 0.5f + i * 0.055f, q = (f - s) / 0.16f;
                if (q < 0f) continue;
                float u = 0.24f + (i * 41 % 9) * 0.065f;
                float v = Lerp(0.02f, 0.4f, Mathf.Clamp01(q));
                float dead = Ramp(f, s + 0.2f, s + 0.24f);
                if (q >= 1f && dead > 0f && dead < 1f) Line(0.5f, 0.57f, u, v, Tracer, 1.2f);
                if (dead < 1f) Dot(u, v, 0.03f, A(Foe, 1f - dead));
            }
            Pointer(f, new[] { 0.3f, 0.75f, 0f, 0.18f, 0.47f, 0.1f, 0.82f, 0.47f, 0.4f, 0.5f, 0.7f, 0.44f, 0.9f, 0.9f, 0.6f }, new[] { 0.12f, 0.44f });
        }

        // The break counts down; call the wave early and it pays extra supply.
        void Wave(float f)
        {
            Streets();
            Post(0.5f, 0.56f, 0.13f);
            float[] su = { 0.42f, 0.58f, 0.5f }, sv = { 0.48f, 0.48f, 0.7f };
            for (int i = 0; i < 3; i++) Dot(su[i], sv[i], 0.032f, Friend);
            bool early = f >= 0.36f;
            float left = early ? 0f : 1f - f / 0.36f * 0.55f;
            Rect(0.04f, 0.05f, 0.5f, 0.05f, A(Bone, 0.15f));
            Rect(0.04f, 0.05f, 0.5f * left, 0.05f, A(Bone, 0.6f));
            bool flash = f > 0.33f && f < 0.42f;
            Rect(0.66f, 0.03f, 0.3f, 0.1f, flash ? Amber : A(Amber, 0.25f));
            Outline(0.66f, 0.03f, 0.3f, 0.1f, Amber, 1.2f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(f * Mathf.PI * 10f);
            Mark(0.06f, 0.5f, pulse);
            Mark(0.94f, 0.5f, pulse);
            if (early)
            {
                float up = Ramp(f, 0.36f, 0.6f);
                Plus(0.81f, Lerp(0.2f, 0.12f, up), 0.08f, A(Amber, 1f - Ramp(f, 0.55f, 0.65f)));
                for (int i = 0; i < 8; i++)
                {
                    float s = 0.42f + i * 0.06f, q = (f - s) / 0.22f;
                    if (q < 0f || q > 1f) continue;
                    bool west = i % 2 == 0;
                    float u = west ? Lerp(0.08f, 0.33f, q) : Lerp(0.92f, 0.67f, q), v = 0.5f + ((i * 29) % 5 - 2) * 0.03f;
                    if (q > 0.75f) Line(west ? 0.42f : 0.58f, 0.48f, u, v, Tracer, 1.2f);
                    Dot(u, v, 0.03f, A(Foe, q > 0.9f ? (1f - q) / 0.1f : 1f));
                }
            }
            Pointer(f, new[] { 0.6f, 0.8f, 0f, 0.8f, 0.09f, 0.3f, 0.8f, 0.09f, 0.6f, 0.65f, 0.85f, 0.8f }, new[] { 0.35f });
        }

        // After a wave: three cards; take one.
        void Cards(float f)
        {
            Rect(0f, 0f, 1f, 1f, new Color(0.05f, 0.05f, 0.045f, 1f));
            Color[] edge = { new Color(0.66f, 0.66f, 0.62f, 1f), new Color(0.48f, 0.71f, 0.97f, 1f), new Color(1f, 0.74f, 0.32f, 1f) };
            float rise = Ramp(f, 0f, 0.2f), pick = Ramp(f, 0.55f, 0.62f), away = Ramp(f, 0.85f, 0.97f);
            for (int i = 0; i < 3; i++)
            {
                bool chosen = i == 1;
                float a = chosen ? 1f - away : (1f - pick * 0.75f) * (1f - away);
                float u = 0.1f + i * 0.29f, v = Lerp(1.05f, 0.2f, Ramp(f, i * 0.05f, 0.2f + i * 0.05f)) - (chosen ? 0.05f * pick : 0f);
                Rect(u, v, 0.22f, 0.62f, A(new Color(0.12f, 0.12f, 0.11f, 1f), a));
                Rect(u, v, 0.22f, 0.05f, A(edge[i], a));
                Square(u + 0.11f, v + 0.24f, 0.18f, A(edge[i], 0.5f * a));
                Rect(u + 0.03f, v + 0.42f, 0.16f, 0.04f, A(Bone, 0.4f * a));
                Rect(u + 0.03f, v + 0.5f, 0.12f, 0.03f, A(Bone, 0.25f * a));
                if (chosen && pick > 0f) Outline(u, v, 0.22f, 0.62f, A(Amber, a), 2f);
            }
            if (rise < 1f) return;
            Pointer(f, new[] { 0.9f, 0.95f, 0.2f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.8f, 0.9f, 0.95f, 0.95f }, new[] { 0.55f });
        }

        // A crate comes down outside the wall: the truck fetches it, and it pays supply at the post.
        void Field(float f)
        {
            Rect(0f, 0f, 1f, 1f, Ground);
            Post(0.3f, 0.72f, 0.14f);
            for (int i = 0; i < 9; i++) if (i != 4) Rect(0.06f + i * 0.054f, 0.5f, 0.046f, 0.05f, Sand);
            float land = Ramp(f, 0.04f, 0.14f);
            bool held = f > 0.5f, home = f > 0.8f;
            if (!held) { Square(0.78f, Lerp(0.05f, 0.22f, land), 0.09f, Amber); Plus(0.78f, Lerp(0.05f, 0.22f, land), 0.05f, new Color(0.35f, 0.24f, 0.08f, 1f)); }
            if (land >= 1f && !held) Ring(0.78f, 0.22f, 0.07f + 0.03f * Mathf.Sin(f * Mathf.PI * 12f), A(Amber, 0.6f), 1.2f);
            float u, v;
            if (f < 0.2f) { u = 0.3f; v = 0.6f; }
            else if (f < 0.5f) { float k = Ramp(f, 0.2f, 0.5f); u = k < 0.4f ? 0.3f : Lerp(0.3f, 0.78f, (k - 0.4f) / 0.6f); v = k < 0.4f ? Lerp(0.6f, 0.36f, k / 0.4f) : Lerp(0.36f, 0.3f, (k - 0.4f) / 0.6f); }
            else { float k = Ramp(f, 0.5f, 0.8f); u = k < 0.6f ? Lerp(0.78f, 0.3f, k / 0.6f) : 0.3f; v = k < 0.6f ? Lerp(0.3f, 0.36f, k / 0.6f) : Lerp(0.36f, 0.6f, (k - 0.6f) / 0.4f); }
            Rect(u - 0.05f, v - 0.04f, 0.1f, 0.08f, new Color(0.4f, 0.42f, 0.35f, 1f));
            if (held && !home) Square(u, v, 0.05f, Amber);
            if (home) Plus(0.3f, Lerp(0.6f, 0.44f, Ramp(f, 0.8f, 0.95f)), 0.08f, A(Amber, 1f - Ramp(f, 0.9f, 0.98f)));
        }
    }
}
