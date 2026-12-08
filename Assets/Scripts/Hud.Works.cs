using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Horde
{
    // The command card of a building of yours (what it trains, its queue, its rally point), the marks over your
    // buildings while they go up or train, and the words under a building being placed.
    public partial class Hud
    {
        class TrainBtn { public Btn el; public VisualElement icon; public Label name, cost, meta, key; public UnitType t; }
        class QueueSlot { public Btn el; public VisualElement icon, fill; }

        readonly TrainBtn[] trainBtn = new TrainBtn[8];
        readonly QueueSlot[] queueSlot = new QueueSlot[Game.QueueMax];
        VisualElement worksRow, trainRow, queueBox;
        Label queueHint;
        Structure worksShown, confirmSell;
        float confirmT;
        int trainShown;

        void BuildWorksCard()
        {
            worksRow = Ui.Box(info, "works-row");
            trainRow = Ui.Box(worksRow, "train-row");
            for (int i = 0; i < trainBtn.Length; i++)
            {
                var b = new TrainBtn();
                int k = i;
                b.el = Ui.Button(trainRow, "", "train", () => PressTrain(k));
                b.key = Ui.Text(b.el, (i + 1).ToString(), "train-key name dim");
                b.icon = Ui.Icon(b.el, null, "train-icon");
                b.name = Ui.Text(b.el, "", "train-name name");
                b.cost = Ui.Text(b.el, "", "train-cost name amber");
                b.meta = Ui.Text(b.el, "", "train-meta dim");
                b.el.hover = on => { hoverTrain = on ? k : hoverTrain == k ? -1 : hoverTrain; };
                Ui.Show(b.el, false);
                trainBtn[i] = b;
            }
            queueBox = Ui.Box(worksRow, "queue");
            queueHint = Ui.Text(queueBox, "", "queue-hint dim");
            var slots = Ui.Box(queueBox, "queue-slots");
            for (int i = 0; i < queueSlot.Length; i++)
            {
                var q = new QueueSlot();
                int k = i;
                q.el = Ui.Button(slots, "", "qslot", () => { if (worksShown != null) { game.CancelQueue(worksShown, k); refresh = 0; } });
                q.icon = Ui.Icon(q.el, null, "qslot-icon");
                q.fill = Ui.Box(q.el, "qslot-fill");
                queueSlot[i] = q;
            }
            Ui.Show(worksRow, false);
        }

        int hoverTrain = -1;

        void PressTrain(int i)
        {
            if (worksShown == null || i >= trainShown || game.state != GameState.Playing || game.Drafting) return;
            game.TrainAt(worksShown, trainBtn[i].t);
            refresh = 0;
        }

        // Number keys press the train buttons of the picked building, in order.
        bool WorksKey(int i)
        {
            if (worksShown == null || !Ui.Shown(info) || !Ui.Shown(trainRow) || i >= trainShown) return false;
            PressTrain(i);
            return true;
        }

        // Fills the card for one building and returns how full its bar is.
        float UpdateWorks(Structure s)
        {
            var w = s.works;
            var spec = w.spec;
            worksShown = s;
            float health = Mathf.Clamp01(s.hp / Mathf.Max(1f, s.maxHp));
            Ui.Set(infoName, spec.name.ToUpperInvariant());
            if (!w.Done)
            {
                Ui.Set(infoSub, "BUILDING  " + Mathf.FloorToInt(w.built * 100f) + "%   " + Mathf.CeilToInt((1f - w.built) * spec.time) + " s left");
                Ui.Show(trainRow, false);
                Ui.Show(queueBox, false);
                trainShown = 0;
                int back = game.CancelRefund(s);
                float free = Game.FreeCancel - (game.elapsed - w.placed);
                Offer("Cancel building", free > 0 ? "all " + back + " back   " + Mathf.CeilToInt(free) + " s" : back + " back (three quarters)", true, () => { game.CancelSite(s); ctrl.Unpick(); }, true);
                return w.built;
            }
            string state = w.queue.Count > 0 ? "TRAINING " + Short[(int)w.queue[0]] + "   " + Mathf.CeilToInt(UnitSpec.Of(w.queue[0]).train - w.train) + " s"
                : spec.trains.Length > 0 ? "IDLE" : s.type == StructType.Depot ? "FORCE +" + spec.force : "";
            Ui.Set(infoSub, state + (state.Length > 0 ? "     " : "") + Mathf.CeilToInt(health * 100f) + "%");
            bool trains = spec.trains.Length > 0;
            Ui.Show(trainRow, trains);
            Ui.Show(queueBox, trains);
            trainShown = 0;
            if (trains)
            {
                for (int i = 0; i < trainBtn.Length; i++)
                {
                    var b = trainBtn[i];
                    bool on = i < spec.trains.Length;
                    Ui.Show(b.el, on);
                    if (!on) continue;
                    var t = spec.trains[i];
                    var us = UnitSpec.Of(t);
                    int price = game.ManPrice(t);
                    b.t = t;
                    b.icon.style.backgroundImage = icons[UnitIcon[(int)t]];
                    Ui.Set(b.name, Short[(int)t]);
                    Ui.Set(b.cost, price.ToString());
                    // A price you cannot pay is red; there is no error until it is pressed.
                    b.cost.style.color = game.supply < price ? Red : Amber;
                    Ui.Set(b.meta, Mathf.RoundToInt(us.train) + " s  ·  force " + us.force);
                    b.el.EnableInClassList("poor", game.supply < price || w.queue.Count >= Game.QueueMax);
                    trainShown++;
                }
                for (int i = 0; i < queueSlot.Length; i++)
                {
                    var q = queueSlot[i];
                    bool has = i < w.queue.Count;
                    q.el.EnableInClassList("empty", !has);
                    q.icon.style.backgroundImage = has ? icons[UnitIcon[(int)w.queue[i]]] : null;
                    float k = has && i == 0 ? Mathf.Clamp01(w.train / UnitSpec.Of(w.queue[0]).train) : 0f;
                    q.fill.style.width = Length.Percent(100f * k);
                }
                Ui.Set(queueHint, w.queue.Count > 0 ? (Ui.Touch ? "QUEUE  ·  tap one to cancel" : "QUEUE  ·  click one to cancel, Esc the last") : "QUEUE  ·  empty");
                Offer(w.rallied ? "Move rally point" : "Set rally point", s == game.hq ? "for every building" : "where new men go", true, () => ctrl.RallyMode(s));
            }
            int fix = game.RepairPrice(s);
            if (fix > 0) Offer("Repair   " + fix, "1 supply for 8 health", game.supply > 0, () => game.Repair(new List<Structure> { s }));
            if (s == game.hq)
            {
                var hs = StructSpec.Of(StructType.HQ);
                int up = game.UpgradePrice(ctrl.picked);
                if (up > 0) Offer(hs.upName + "   " + up, hs.upText.Split(',')[0].ToLowerInvariant(), game.supply >= hs.upCost, () => game.Upgrade(ctrl.picked));
            }
            else
            {
                // Two presses, so a slip of the finger does not knock down a building.
                bool sure = confirmSell == s && Time.unscaledTime - confirmT < 3f;
                Offer(sure ? "Press again to demolish" : "Demolish", "get " + game.SellRefund(s) + " back (half)", true, () =>
                {
                    if (confirmSell == s && Time.unscaledTime - confirmT < 3f) { confirmSell = null; game.SellSite(s); ctrl.Unpick(); }
                    else { confirmSell = s; confirmT = Time.unscaledTime; game.sfx.Ui(game.sfx.click, 0.5f, 0.7f); }
                }, true);
            }
            return health;
        }

        // ---- demolishing a city building ----------------------------------------------------------

        Building confirmHouse;
        float confirmHouseT;

        // The city building waiting for its second press, while the red line of what the collapse takes is drawn.
        public Building DemolishArmed
        {
            get { return confirmHouse != null && ctrl.house == confirmHouse && !confirmHouse.destroyed && Time.unscaledTime - confirmHouseT < 5f ? confirmHouse : null; }
        }

        // Two presses: the first draws the red line and says what goes with it, the second sets the charges.
        void DemolishOffer(Building b)
        {
            int price = game.DemolishPrice(b);
            string why = game.ChargeProblem(b, true);
            bool sure = why == null && DemolishArmed == b;
            string sub;
            if (why != null) sub = why;
            else if (sure)
            {
                int lost = game.ChargeLosses(b);
                sub = lost > 0 ? "takes " + lost + " of your defences" : "10 s fuse, your men step out";
            }
            else sub = price == 0 ? "first one free: room to build" : "clears room to build";
            Offer(sure ? "Press again: set charges" : "Demolish   " + (price == 0 ? "FREE" : price.ToString()), sub, why == null, () =>
            {
                if (DemolishArmed == b) { confirmHouse = null; game.Demolish(b); }
                else { confirmHouse = b; confirmHouseT = Time.unscaledTime; game.sfx.Ui(game.sfx.click, 0.5f, 0.7f); }
            }, true, why != null ? game.ChargeProblem(b) : null);
        }

        // ---- marks over your buildings -----------------------------------------------------------

        class SiteMark { public Plate el; public Glyph glyph; public VisualElement icon, bar, fill; public Label text, name; }
        readonly List<SiteMark> siteMarks = new List<SiteMark>();
        Label siteLabel;

        void BuildSiteMarks()
        {
            for (int i = 0; i < 14; i++)
            {
                var m = new SiteMark();
                m.el = Ui.Plate(markLayer, "site-mark");
                m.el.pickingMode = PickingMode.Ignore;
                m.name = Ui.Text(m.el, "", "site-mark-name name sh");
                var row = Ui.Box(m.el, "row");
                m.glyph = new Glyph("barracks", 18);
                m.glyph.AddToClassList("site-mark-glyph");
                row.Add(m.glyph);
                m.icon = Ui.Icon(row, null, "site-mark-icon");
                m.text = Ui.Text(row, "", "site-mark-text name");
                m.bar = Ui.Box(m.el, "site-mark-bar");
                m.fill = Ui.Box(m.bar, "site-mark-fill");
                Ui.Show(m.el, false);
                siteMarks.Add(m);
            }
            siteLabel = Ui.Text(markLayer, "", "site-note name sh");
            Ui.Show(siteLabel, false);
        }

        void UpdateSiteMarks()
        {
            int n = 0;
            var f0 = Field();
            Structure picked = ctrl.picked.Count > 0 ? ctrl.picked[0] : null;
            // Nothing is drawn over the command card: on a phone it fills the middle of the screen.
            Rect card = Ui.Shown(info) ? info.worldBound : new Rect();
            if (card.width > 1f) card = Rect.MinMaxRect(card.xMin - 60f, card.yMin - 8f, card.xMax + 60f, card.yMax + 50f);
            foreach (var s in game.structures)
            {
                var w = s.works;
                if (w == null || s.dead || n >= siteMarks.Count) continue;
                bool sel = picked == s, hover = ctrl.hoverSite == s, hit = w.hitT > 0;
                if (w.Done && w.queue.Count == 0 && !sel && !hover && !hit) continue;
                // The post shows a mark only while it trains or is picked; it has its own bar at the top.
                Vector3 sp = game.cam.WorldToScreenPoint(s.pos + Vector3.up * (w.spec.height * Mathf.Max(0.35f, w.built) + 1.6f));
                if (sp.z < 0) continue;
                Vector2 p = Local(sp);
                if (p.x < f0.xMin || p.x > f0.xMax || p.y < f0.yMin || p.y > f0.yMax + 60) continue;
                if (card.width > 1f && card.Contains(p + new Vector2(Ui.Safe.x, Ui.Safe.z))) continue;
                var m = siteMarks[n++];
                Ui.Show(m.el, true);
                m.el.style.translate = new Translate(p.x, p.y);
                Ui.Set(m.name, sel || hover ? w.spec.name.ToUpperInvariant() : "");
                bool training = w.Done && w.queue.Count > 0;
                Ui.Show(m.glyph, !training);
                Ui.Show(m.icon, training);
                float k;
                if (!w.Done)
                {
                    m.glyph.SetKind(s.type == StructType.Depot ? "depot" : "barracks");
                    Ui.Set(m.text, "BUILDING " + Mathf.FloorToInt(w.built * 100f) + "%");
                    k = w.built;
                    m.fill.style.backgroundColor = Amber;
                }
                else if (training)
                {
                    var t = w.queue[0];
                    m.icon.style.backgroundImage = icons[UnitIcon[(int)t]];
                    Ui.Set(m.text, Mathf.CeilToInt(UnitSpec.Of(t).train - w.train) + " s" + (w.queue.Count > 1 ? "  +" + (w.queue.Count - 1) : ""));
                    k = Mathf.Clamp01(w.train / UnitSpec.Of(t).train);
                    m.fill.style.backgroundColor = Green;
                }
                else
                {
                    m.glyph.SetKind(s.type == StructType.Depot ? "depot" : s == game.hq ? "post" : "barracks");
                    k = Mathf.Clamp01(s.hp / s.maxHp);
                    Ui.Set(m.text, Mathf.CeilToInt(k * 100f) + "%");
                    m.fill.style.backgroundColor = Color.Lerp(Red, Green, k);
                }
                m.fill.style.width = Length.Percent(100f * k);
                // Hit: the mark flashes red.
                m.el.EnableInClassList("hit", hit && Time.unscaledTime % 0.4f < 0.22f);
            }
            for (int i = n; i < siteMarks.Count; i++) Ui.Show(siteMarks[i].el, false);

            // Under a building being placed: what it is and its price, or why it cannot go there.
            // A phone shows the price and the reason in the prompt bar under the ghost instead (Hud.Refresh): down here
            // a label would cover the ghost's door arrow, and up top it would run under the wave header.
            bool note = !Ui.Compact && ctrl.siteShown && ctrl.Siting && !string.IsNullOrEmpty(ctrl.siteNote);
            Ui.Show(siteLabel, note);
            if (note)
            {
                Vector3 sp = game.cam.WorldToScreenPoint(ctrl.siteAt);
                Vector2 p = Local(sp);
                Ui.Set(siteLabel, ctrl.siteNote);
                siteLabel.style.color = ctrl.siteBad ? Red : Bone;
                float wdt = siteLabel.layout.width;
                if (float.IsNaN(wdt)) wdt = 200f;
                float x = Mathf.Clamp(p.x - wdt * 0.5f, 8f, Ui.Size.x - Ui.Safe.x - Ui.Safe.y - wdt - 8f);
                // Never under the prompt bar or the panels below it, where it could not be read.
                float hgt = siteLabel.layout.height, floor = Ui.Size.y - 150f;
                if (float.IsNaN(hgt)) hgt = 28f;
                Rect bar = modeBar.worldBound;
                if (bar.height > 1f) floor = Mathf.Min(floor, bar.yMin - Ui.Safe.z - hgt - 6f);
                siteLabel.style.translate = new Translate(x, Mathf.Clamp(p.y, 60f, Mathf.Max(60f, floor)));
            }
        }
    }
}
