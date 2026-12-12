using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Horde
{
    // What a finger needs that a mouse does not: ALL and + GROUP beside the kinds of troop (IDLE and the group chips
    // are there for a mouse too), a plate that says what a thing is while a finger is held on it, a compass to turn
    // the view back to north, the clear part of the screen that marks may use, and the view sliding so the building a
    // card is about stays in sight.
    public partial class Hud
    {
        static readonly string[] Plural = { L.N("RIFLEMEN"), L.N("ASSAULT"), L.N("BREACHERS"), L.N("GUNNERS"), L.N("SNIPERS"), L.N("GRENADIERS"), L.N("FLAMERS"), L.N("MEDICS"), L.N("GUN TRUCKS"), L.N("HELICOPTERS") };
        // The same in a sentence (REPEAT's toast), so each language can give the word its own case.
        static readonly string[] PluralLow = { L.N("riflemen"), L.N("assault"), L.N("breachers"), L.N("gunners"), L.N("snipers"), L.N("grenadiers"), L.N("flamers"), L.N("medics"), L.N("gun trucks"), L.N("helicopters") };

        // ---- the army bar: ALL and IDLE in front, the groups behind -------------------------------

        class GroupChip { public Btn el; public Label num, n; }
        Btn allChip, idleChip, addGroup;
        Label allN, idleN;
        // One for each group the keys can store; + GROUP, for a finger, fills the first three.
        readonly GroupChip[] groupChip = new GroupChip[RtsController.Groups];
        int idleWas;
        float idlePulse;

        void BuildArmyFront()
        {
            allChip = Ui.Button(army, "", "chip word-chip touch-only", () => ctrl.SelectAll());
            allChip.dbl = () => { ctrl.SelectAll(); ctrl.CentreOn(ctrl.selected); };
            Ui.Text(allChip, L.T("ALL"), "chip-word name");
            allN = Ui.Text(allChip, "", "chip-n name");
            idleChip = Ui.Button(army, "", "chip word-chip", () => ctrl.SelectIdle(false));
            idleChip.dbl = () => ctrl.SelectIdle(true);
            idleChip.hold = on => { if (on) ShowInfo(L.T("IDLE"), "", Ui.Touch ? L.T("Troops standing about with nothing to do. Tap to pick them, tap twice to go to them as well.") : L.T("Troops standing about with nothing to do. Click to pick them, twice to go to them as well. Key: C."), null); else HideInfo(); };
            Ui.Text(idleChip, L.T("IDLE"), "chip-word name");
            idleN = Ui.Text(idleChip, "", "chip-n name");
            // Buildings with nothing to train, beside the idle troops.
            BuildIdleSite(army);
        }

        void BuildArmyBack()
        {
            for (int i = 0; i < groupChip.Length; i++)
            {
                int k = i;
                var g = new GroupChip();
                g.el = Ui.Button(army, "", "chip group-chip", () => ctrl.Recall(k));
                g.el.dbl = () => { ctrl.Recall(k); ctrl.CentreOn(ctrl.selected); };
                // Held: what is picked now becomes this group; with nothing picked, the group is let go.
                g.el.hold = on =>
                {
                    if (!on) return;
                    if (ctrl.selected.Count > 0) { ctrl.SetGroup(k); Toast(L.F("Group {0} set", k + 1)); }
                    else { ctrl.ClearGroup(k); Toast(L.F("Group {0} cleared", k + 1)); }
                    game.sfx.Ui(game.sfx.click, 0.5f, 1.4f);
                    refresh = 0;
                };
                g.el.holdActs = true;
                // A mouse cannot hold: over the chip it is told the keys instead.
                g.el.hover = on => { if (Ui.Touch) return; if (on) ShowInfo(L.F("GROUP {0}", k + 1), "", L.F("Click to pick this group, twice to go to it. Alt+{0} does the same; Shift+{0} puts whoever is picked in its place.", k + 1), null); else HideInfo(); };
                g.num = Ui.Text(g.el, (i + 1).ToString(), "group-num name");
                g.n = Ui.Text(g.el, "", "group-n name dim");
                Ui.Show(g.el, false);
                groupChip[i] = g;
            }
            addGroup = Ui.Button(army, L.T("+ GROUP"), "chip add-group touch-only", () =>
            {
                int k = ctrl.FreeGroup();
                if (k < 0 || ctrl.selected.Count == 0) return;
                ctrl.SetGroup(k);
                Toast(L.F("Group {0} set: tap its chip to pick them again", k + 1));
                game.sfx.Ui(game.sfx.click, 0.5f, 1.4f);
                refresh = 0;
            });
            addGroup.hold = on => { if (on) ShowInfo(L.T("+ GROUP"), "", L.T("Keeps the troops picked now as a numbered group. Tap the number to pick them again, tap it twice to go to them, hold it to put whoever is picked in its place."), null); else HideInfo(); };
        }

        // A kind's chip: picks all of them, or, when all of them are picked already, takes them out.
        void KindChip(UnitType t)
        {
            int all = 0, picked = 0;
            foreach (var u in game.units) if (u.type == t && !u.dead) { all++; if (u.selected) picked++; }
            if (Ui.Touch && all > 0 && picked == all && ctrl.selected.Count > picked) { ctrl.ToggleType(t); return; }
            ctrl.SelectType(t);
        }

        void UpdateArmyFront(int picked, int idle)
        {
            int all = 0;
            foreach (var u in game.units) if (!u.dead) all++;
            // ALL and + GROUP are for a finger: a mouse has F, the box and Shift with a number. IDLE and the groups
            // that are set show for both.
            bool t = Ui.Touch;
            Ui.Show(allChip, t && all > 0);
            Ui.Set(allN, picked > 0 && picked == all ? all + "/" + all : all.ToString());
            allChip.EnableInClassList("on", picked > 0 && picked == all);
            Ui.Show(idleChip, idle > 0);
            Ui.Set(idleN, idle.ToString());
            // It flashes once when more men stand about with nothing to do.
            if (idle > idleWas) idlePulse = Time.unscaledTime + 0.6f;
            idleWas = idle;
            idleChip.EnableInClassList("fresh", Time.unscaledTime < idlePulse);
            for (int i = 0; i < groupChip.Length; i++)
            {
                var list = ctrl.Group(i);
                var g = groupChip[i];
                bool set = list != null && list.Count > 0;
                Ui.Show(g.el, set);
                if (!set) continue;
                Ui.Set(g.n, list.Count.ToString());
                bool lit = picked == list.Count;
                if (lit) foreach (var u in list) if (!u.selected) { lit = false; break; }
                g.el.EnableInClassList("on", lit);
            }
            Ui.Show(addGroup, t && picked > 0 && ctrl.FreeGroup() >= 0);
        }

        // ---- the info plate: what a thing is, while a finger is held on it -----------------------

        VisualElement sheetWrap;
        Plate sheet;
        Label sheetName, sheetLine, sheetText, sheetLock;

        void BuildPhone()
        {
            sheetWrap = Ui.Box(play, "sheet-wrap");
            sheet = Ui.Plate(sheetWrap, "sheet");
            sheet.pickingMode = PickingMode.Ignore;
            sheetName = Ui.Text(sheet, "", "sheet-name name");
            sheetLine = Ui.Text(sheet, "", "sheet-line name amber");
            sheetText = Ui.Text(sheet, "", "sheet-text");
            sheetLock = Ui.Text(sheet, "", "sheet-lock red");
            Ui.Show(sheetWrap, false);

            // The compass on the map's corner: shown once the view is turned, a tap turns it back to north.
            compass = Ui.Button(play, "", "compass", () => { game.rig.North(); game.sfx.Ui(game.sfx.click, 0.4f, 1.2f); });
            var ring = new VisualElement { pickingMode = PickingMode.Ignore };
            ring.AddToClassList("compass-ring");
            compass.Add(ring);
            compassArrow = new Glyph("arrow", 0);
            compassArrow.AddToClassList("compass-arrow");
            ring.Add(compassArrow);
            Ui.Show(compass, false);
        }

        Btn compass;
        Glyph compassArrow;

        public void ShowInfo(string name, string line, string text, string locked)
        {
            // For a mouse resting on a button the plate goes beside that button: under it in the top half of the
            // screen, over it in the bottom half. For a finger, and for the buttons with a hover of their own, it is
            // where the style sheet puts it.
            var by = Ui.Touch ? null : Btn.Resting;
            if (by != null)
            {
                Rect r = by.worldBound, p = play.worldBound;
                bool under = r.center.y < p.center.y;
                sheetWrap.style.top = under ? r.yMax - p.yMin + 8f : StyleKeyword.Auto;
                sheetWrap.style.bottom = under ? StyleKeyword.Auto : p.yMax - r.yMin + 8f;
                sheetWrap.style.left = Mathf.Clamp(r.center.x - p.xMin - 160f, 6f, Mathf.Max(6f, p.width - 326f));
                sheetWrap.style.right = StyleKeyword.Auto;
            }
            else sheetWrap.style.top = sheetWrap.style.bottom = sheetWrap.style.left = sheetWrap.style.right = StyleKeyword.Null;
            Ui.Set(sheetName, name);
            Ui.Set(sheetLine, line ?? "");
            Ui.Show(sheetLine, !string.IsNullOrEmpty(line));
            Ui.Set(sheetText, Words(text ?? ""));
            Ui.Set(sheetLock, locked ?? "");
            Ui.Show(sheetLock, !string.IsNullOrEmpty(locked));
            Ui.Show(sheetWrap, true);
            game.sfx.Ui(game.sfx.click, 0.3f, 1.6f);
        }

        public void HideInfo() { Ui.Show(sheetWrap, false); }

        // Words written for a mouse, said for a finger.
        static string Words(string s)
        {
            if (!Ui.Touch) return s;
            return s.Replace("right-click it", "tap it").Replace("Right-click", "Tap").Replace("right-click", "tap").Replace("Click", "Tap").Replace("click", "tap");
        }

        void OrderInfo(Act a, string name, string text)
        {
            a.el.hold = on => { if (on) ShowInfo(name, null, text, null); else HideInfo(); };
        }

        void CardInfo(Card c)
        {
            string why = c.needsLong != null ? c.needsLong() : null;
            ShowInfo(L.Up(c.title), c.facts != null ? c.facts() : L.F("{0} supply", c.price()), c.text, why);
        }

        void TrainInfo(int i)
        {
            if (worksShown == null || i >= trainShown) return;
            if (trainBtn[i].tech != Tech.None)
            {
                var r = trainBtn[i].tech;
                var w = worksShown.works;
                int level = w.research == r ? w.researchLevel : game.NextLevel(r);
                string why = game.ResearchProblem(worksShown, r, false);
                bool done = !TechSpec.Of(r).levels && game.Researched(r), here = w.research == r;
                string facts = done ? L.T("RESEARCH") + "   ·   " + L.T("DONE") : here ? L.T("RESEARCHING") + "   ·   " + L.F("{0} s left", Mathf.CeilToInt(game.ResearchLeft(w))) + "   ·   " + L.F("{0} paid", w.researchPaid)
                    : L.T("RESEARCH") + "   ·   " + L.F("{0} supply", game.TechCost(r, level)) + "   ·   " + L.F("{0} s", Mathf.RoundToInt(game.TechTime(r, level)));
                ShowInfo(L.Up(game.TechName(r, level)), facts, ResearchWords(worksShown, r, true), done || here ? null : why);
                return;
            }
            var t = trainBtn[i].t;
            var us = UnitSpec.Of(t);
            int n = game.OrderSize(worksShown, t);
            ShowInfo(L.Up(L.T(us.name)), L.F("{0} supply", game.ManPrice(t) * n) + "   ·   " + L.F("{0} s", Mathf.RoundToInt(Game.TrainTime(worksShown.works, t))) + "   ·   " + L.F("force {0}", us.force * n) + (n > 1 ? "   ·   " + L.T("two men") : ""),
                L.T(us.text), trainBtn[i].locked ? game.WhyNot(worksShown, t, false) : null);
        }

        // ---- REPEAT on a card -------------------------------------------------------------------

        void ToggleRepeat()
        {
            var s = ctrl.Trainer;
            if (s == null) return;
            bool on = !s.works.repeat;
            // Every building picked together goes the same way.
            foreach (var o in ctrl.picked) if (o.works != null && o.type == s.type) game.OrderRepeat(o, on, -1);
            var w = s.works;
            game.sfx.Ui(game.sfx.click, 0.5f, on ? 1.2f : 0.9f);
            if (on) Toast(w.ordered ? L.F("Repeat on: keeps training {0} here", L.T(PluralLow[(int)w.last])) : L.T("Repeat on: order a troop here and it keeps coming"));
            refresh = 0;
        }

        // A right-click on a troop's button: that troop is trained again and again here (or stops being).
        void LoopTrain(int i)
        {
            if (worksShown == null || i >= trainShown || trainBtn[i].tech != Tech.None || game.state != GameState.Playing || game.Held) return;
            var t = trainBtn[i].t;
            if (trainBtn[i].locked) { game.sfx.Ui(game.sfx.deny, 0.5f); Toast(game.WhyNot(worksShown, t, false)); return; }
            var w = worksShown.works;
            bool on = !(w.repeat && w.ordered && w.last == t);
            foreach (var o in ctrl.picked)
            {
                if (o.works == null || o.type != worksShown.type) continue;
                game.OrderRepeat(o, on, (int)t);
            }
            game.sfx.Ui(game.sfx.click, 0.5f, on ? 1.2f : 0.9f);
            Toast(on ? L.F("Repeat on: keeps training {0} here", L.T(PluralLow[(int)t])) : L.T("Repeat off"));
            refresh = 0;
        }

        // ---- the view follows the card ----------------------------------------------------------

        object cardFor;
        Vector3 revealAt;
        int revealWait;

        // A card opened for something new: once it has been laid out, the view slides so that thing is in sight.
        void Reveal(object key, Vector3 world)
        {
            if (key != cardFor) { cardFor = key; revealAt = world; revealWait = 2; }
        }

        void UpdateReveal()
        {
            if (revealWait <= 0 || !Ui.Compact || !Ui.Shown(info)) return;
            if (--revealWait > 0) return;
            Rect card = info.worldBound;
            if (float.IsNaN(card.yMin) || card.height < 10f) return;
            float top = Ui.Safe.z + 40f, low = card.yMin - 10f;
            Vector3 sp = game.cam.WorldToScreenPoint(revealAt);
            Vector2 p = Ui.ToPanel(sp);
            // The name and the marks over a building stand above it, so it wants room above as well.
            if (sp.z > 0 && p.y > top + 64f && p.y < low - 20f && p.x > Ui.Safe.x + 30f && p.x < Ui.Size.x - Ui.Safe.y - 30f) return;
            Vector2 want = new Vector2((Ui.Safe.x + Ui.Size.x - Ui.Safe.y) * 0.5f, (top + low) * 0.5f);
            Glide(revealAt, want);
        }

        // Slides the view so a point on the ground comes to sit at a place on the panel.
        void Glide(Vector3 world, Vector2 panel)
        {
            Vector2 screen = new Vector2(panel.x * Ui.Scale, Screen.height - panel.y * Ui.Scale);
            if (!game.GroundPoint(screen, out Vector3 g)) return;
            game.rig.GlideBy(world - g, 0.2f);
        }

        // Slides a point on the ground into the clear part of the screen, unless it is well inside it already: a ghost
        // that starts behind the post can start under the prompt strip.
        public void Frame(Vector3 world)
        {
            var f = Field();
            if (Ui.Compact) f.yMax = Ui.Size.y - Ui.Safe.z - Ui.Safe.w - 58f;
            Vector3 sp = game.cam.WorldToScreenPoint(world);
            Vector2 q = Ui.ToPanel(sp) - new Vector2(Ui.Safe.x, Ui.Safe.z);
            if (sp.z > 0 && q.x > f.xMin + 40f && q.x < f.xMax - 40f && q.y > f.yMin + 50f && q.y < f.yMax - 50f) return;
            // Only as far as needed: to a little below the middle, so the post mostly stays in view.
            Glide(world, new Vector2(f.center.x, f.yMin + f.height * 0.6f) + new Vector2(Ui.Safe.x, Ui.Safe.z));
        }

        // The middle of the clear part of the screen, in screen pixels, for a ghost to start at.
        public Vector2 FieldCentre()
        {
            var f = Field();
            // While placing, only the prompt strip is down there, whatever is open as the card is picked.
            if (Ui.Compact) f.yMax = Ui.Size.y - Ui.Safe.z - Ui.Safe.w - 58f;
            Vector2 p = f.center + new Vector2(Ui.Safe.x, Ui.Safe.z);
            return new Vector2(p.x * Ui.Scale, Screen.height - p.y * Ui.Scale);
        }

        // ---- the clear field --------------------------------------------------------------------

        // Places on a phone where a mark would sit under something that can be pressed: the map and the alert pills.
        bool Blocked(Vector2 p)
        {
            if (!Ui.Compact) return false;
            if (Inside(map, p, 50f, 40f)) return true;
            if (alerts.childCount > 0 && Inside(alerts, p, 50f, 40f)) return true;
            // And the notices while they are up, so a line of text is not printed across a roof count.
            for (int i = 0; i < 2 && i < toast.Count; i++)
                if (toastLife[i] > 0 && toast[i].text.Length > 0 && Inside(toast[i], p, 50f, 38f)) return true;
            return false;
        }

        // Moves a pin clamped to the edge of the field out from under the map or the pills.
        Vector2 Clear(Vector2 p)
        {
            if (!Ui.Compact) return p;
            if (Inside(map, p, 30f, 24f)) p = Below(map, p, 24f);
            if (Inside(alerts, p, 30f, 24f)) p = Below(alerts, p, 24f);
            return p;
        }

        static bool Inside(VisualElement e, Vector2 p, float sx, float sy)
        {
            if (!Ui.Shown(e)) return false;
            Rect r = e.worldBound;
            if (float.IsNaN(r.width) || r.width < 1f || r.height < 1f) return false;
            r.position -= new Vector2(Ui.Safe.x, Ui.Safe.z);
            return p.x > r.xMin - sx && p.x < r.xMax + sx && p.y > r.yMin - 4f && p.y < r.yMax + sy;
        }

        static Vector2 Below(VisualElement e, Vector2 p, float sy)
        {
            Rect r = e.worldBound;
            return new Vector2(p.x, r.yMax - Ui.Safe.z + sy + 2f);
        }

        // ---- every tenth of a second ------------------------------------------------------------

        void RefreshPhone()
        {
            UpdateReveal();
            // The compass, on the corner of the map, once the view has been turned.
            bool turned = Ui.Touch && Mathf.Abs(Mathf.DeltaAngle(game.rig.yaw, CameraRig.NorthYaw)) > 4f && game.spectre == null;
            Ui.Show(compass, turned);
            if (turned)
            {
                Rect m = map.worldBound;
                if (!float.IsNaN(m.width))
                {
                    compass.style.left = m.xMax - Ui.Safe.x - 26f;
                    compass.style.top = m.yMin - Ui.Safe.z - 14f;
                }
                compassArrow.style.rotate = new Rotate(CameraRig.NorthYaw - game.rig.yaw);
            }
            var tr = ctrl.Trainer;
            bool rep = tr != null && tr.works.Done && Ui.Shown(info);
            Ui.Show(repeatBtn, rep);
            if (rep)
            {
                string gap = Ui.Compact ? "\n" : "  ";
                Ui.Set(repeatBtn.label, L.T("REPEAT") + gap + (tr.works.repeat ? L.T("ON") : L.T("OFF")));
                repeatBtn.EnableInClassList("on", tr.works.repeat);
            }
        }

        // Labels that read differently on a phone.
        void PhoneWords()
        {
            bool p = Ui.Compact;
            Ui.Set(oLine.name, p ? L.T("LINE UP") : L.T("Line up"));
            Ui.Set(oOccupy.name, p ? L.T("TAKE ROOF") : L.T("Take a building"));
            Ui.Set(oOut.name, p ? L.T("COME OUT") : L.T("Come out"));
            Ui.Set(oBack.name, p ? L.T("FALL BACK") : L.T("Fall back"));
            Ui.Set(oStop.name, p ? L.T("STOP") : L.T("Stop"));
            Ui.Set(oClear.name, p ? L.T("DESELECT") : L.T("Deselect"));
            if (oUp != null) Ui.Set(oUp.name, p ? L.T("UPGRADE") : L.T("Upgrade"));
        }
    }
}
