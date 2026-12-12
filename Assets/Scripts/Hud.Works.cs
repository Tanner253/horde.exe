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
        // A button on a building's card: a troop to train, or (tech set) a research to start.
        class TrainBtn { public Btn el; public VisualElement icon, fill; public Label name, cost, meta, key, loop; public Glyph padlock; public UnitType t; public Tech tech = Tech.None; public bool locked; public float fresh; }
        class QueueSlot { public Btn el; public VisualElement icon, fill; public Label n; }

        readonly TrainBtn[] trainBtn = new TrainBtn[8];
        readonly QueueSlot[] queueSlot = new QueueSlot[Game.QueueMax];
        VisualElement worksRow, trainRow, queueBox;
        Slide trainSlide;
        VisualElement trainWrap;
        Btn trainNext, trainPrev;
        Label queueHint, worksNote;
        Structure worksShown, confirmSell;
        float confirmT;
        int trainShown;

        void BuildWorksCard()
        {
            worksRow = Ui.Box(info, "works-row");
            // A Barracks with an Annex trains eight kinds: the row slides sideways when they do not all fit.
            trainWrap = Ui.Box(worksRow, "train-wrap");
            trainSlide = new Slide(true);
            trainSlide.AddToClassList("train-slide");
            trainWrap.Add(trainSlide);
            trainRow = trainSlide.inner;
            trainRow.AddToClassList("train-row");
            // As wide as its buttons, so the slide knows there is more.
            trainRow.style.alignSelf = Align.FlexStart;
            // Arrows at the ends say there is more along the row, and push it along.
            trainNext = Ui.Button(trainWrap, "", "train-more next", () => trainSlide.Nudge(-240f));
            var on = new Glyph("more", 0);
            on.AddToClassList("more-glyph");
            trainNext.Add(on);
            trainPrev = Ui.Button(trainWrap, "", "train-more prev", () => trainSlide.Nudge(240f));
            var back = new Glyph("more", 0);
            back.style.rotate = new Rotate(180);
            back.AddToClassList("more-glyph");
            trainPrev.Add(back);
            // What a building that trains nobody is for.
            worksNote = Ui.Text(worksRow, "", "works-note dim");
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
                b.padlock = new Glyph("lock", 0);
                b.padlock.AddToClassList("train-lock");
                b.el.Add(b.padlock);
                // How far a research has got, along the foot of its button.
                b.fill = Ui.Box(b.el, "train-fill");
                b.el.hover = on => { hoverTrain = on ? k : hoverTrain == k ? -1 : hoverTrain; };
                b.el.hold = on => { if (on) TrainInfo(k); else HideInfo(); };
                b.el.alt = () => LoopTrain(k);
                // REPEAT on, for this troop.
                b.loop = Ui.Text(b.el, L.T("REPEAT"), "train-loop name green");
                Ui.Show(b.loop, false);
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
                q.el = Ui.Button(slots, "", "qslot", () => { if (worksShown != null) { game.Do(Op.Unqueue, worksShown.id, k); refresh = 0; } });
                q.icon = Ui.Icon(q.el, null, "qslot-icon");
                q.fill = Ui.Box(q.el, "qslot-fill");
                q.n = Ui.Text(q.el, "", "qslot-n name amber");
                queueSlot[i] = q;
            }
            Ui.Show(worksRow, false);
        }

        int hoverTrain = -1;

        Structure LeastBusy(UnitType t)
        {
            Structure best = worksShown;
            float bd = float.MaxValue;
            foreach (var s in ctrl.picked)
            {
                var w = s.works;
                if (w == null || s.dead || !w.Done || s.type != worksShown.type || !game.Allowed(w, t)) continue;
                float d = (w.queue.Count >= Game.QueueMax ? 1e6f : 0f) + w.Busy;
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }

        void PressTrain(int i)
        {
            if (worksShown == null || i >= trainShown || game.state != GameState.Playing || game.Held) return;
            if (trainBtn[i].tech != Tech.None) { PressResearch(trainBtn[i].tech); return; }
            // A locked one says what it needs; the add-on that unlocks it is a button on this same card.
            if (trainBtn[i].locked)
            {
                game.sfx.Ui(game.sfx.deny, 0.5f);
                Toast(game.WhyNot(worksShown, trainBtn[i].t, false));
                Tip("locked", L.T("A padlock means something has to be built first, and it says what. TECH (Y) shows the whole tree and the way there."));
                return;
            }
            // Several of one kind picked (a double-click): the least busy of them trains it.
            game.OrderTrain(LeastBusy(trainBtn[i].t), trainBtn[i].t);
            refresh = 0;
        }

        // A research button: starts it, or says why not (and how to stop the one going on).
        void PressResearch(Tech t)
        {
            var s = worksShown;
            string why = game.ResearchProblem(s, t, false);
            if (why != null)
            {
                game.sfx.Ui(game.sfx.deny, 0.5f);
                Toast(s.works.research == t ? L.F("{0}. {1} below gives all {2} back", why, Ui.Touch ? L.T("CANCEL") : L.T("Cancel"), s.works.researchPaid) : why);
                return;
            }
            game.Do(Op.Research, s.id, (int)t);
            refresh = 0;
        }

        // What a research button says it does, for the line under the card and a held finger. The held sheet
        // already shows the name, price and time above it (body), so it gets only what the research does.
        string ResearchWords(Structure s, Tech t, bool body = false)
        {
            var w = s.works;
            int level = w.research == t ? w.researchLevel : game.NextLevel(t);
            var sp = TechSpec.Of(t);
            string head = game.TechName(t, level);
            int now = sp.levels ? Mathf.RoundToInt(((t == Tech.Weapons ? game.WeaponMult : game.ArmourMult) - 1f) * 100f) : 0;
            string line = now > 0 ? L.F("{0} Now +{1}%.", L.T(sp.line), now) : L.T(sp.line);
            if (!sp.levels && game.Researched(t)) return body ? L.F("Done. {0}", L.T(sp.line)) : L.F("{0} (done): {1}", head, L.T(sp.line));
            if (body) return line;
            return L.F("{0}: {1}  {2} supply, {3} s.", head, line, game.TechCost(t, level), Mathf.RoundToInt(game.TechTime(t, level)));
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
            if (worksShown != s)
            {
                for (int i = 0; i < trainBtn.Length; i++) { trainBtn[i].locked = false; trainBtn[i].fresh = 0; }
                trainSlide.Nudge(10000f); // each building's card opens at its first troop
            }
            worksShown = s;
            float health = Mathf.Clamp01(s.hp / Mathf.Max(1f, s.maxHp));
            var add = AddOnSpec.Of(w.addon);
            int many = ctrl.picked.Count;
            Ui.Set(infoName, many > 1 ? L.Up(L.T(spec.name)) + "  x" + many : L.Up(L.T(spec.name)) + (add != null && !w.AddonRising ? "  +  " + L.Up(L.T(add.name)) : ""));
            if (spec.Pad && w.Done && w.addon == AddOn.None) Tip("addon", L.T("A Barracks or Motor Pool takes one add-on, on the strip beside it: a Tech Annex unlocks more, a Double Bay trains two an order. Choose one on its card."));
            if (!w.Done)
            {
                Ui.Set(infoSub, L.F("BUILDING  {0}%   {1} s left", Mathf.FloorToInt(w.built * 100f), Mathf.CeilToInt((1f - w.built) * spec.time)));
                Ui.Show(trainWrap, false);
                Ui.Show(queueBox, false);
                Ui.Show(worksNote, false);
                trainShown = 0;
                int back = game.CancelRefund(s);
                float free = Game.FreeCancel - (game.elapsed - w.placed);
                Offer(L.T("Cancel building"), free > 0 ? L.F("all {0} back   {1} s", back, Mathf.CeilToInt(free)) : L.F("{0} back (three quarters)", back), true, () => { game.Do(Op.Cancel, s.id); ctrl.Unpick(); }, true);
                return w.built;
            }
            string state = w.queue.Count > 0 ? L.F("TRAINING {0}{1}   {2} s", L.T(Short[(int)w.queue[0]]), w.queueN[0] > 1 ? " x" + w.queueN[0] : "", Mathf.CeilToInt(Game.TrainTime(w, w.queue[0]) - w.train))
                : spec.trains.Length > 0 ? L.T("IDLE") : s.type == StructType.Depot ? L.F("FORCE +{0}", spec.force) : "";
            var techs = TechSpec.At(s.type);
            if (techs.Length > 0 && spec.trains.Length == 0) state = L.T("IDLE");
            // Research in place of IDLE; while it also trains, the training is named and the research button counts down
            // (both ran past the card on a Motor Pool).
            if (w.Researching && w.queue.Count == 0) state = L.F("RESEARCHING {0}  {1} s", game.TechLabel(w.research, w.researchLevel), Mathf.CeilToInt(game.ResearchLeft(w)));
            if (w.AddonRising) state += (state.Length > 0 ? "     " : "") + L.T(add.tag) + " " + Mathf.FloorToInt(w.addonBuilt * 100f) + "%";
            Ui.Set(infoSub, state + (state.Length > 0 ? "     " : "") + Mathf.CeilToInt(health * 100f) + "%");
            bool trains = spec.trains.Length > 0, research = techs.Length > 0, items = trains || research;
            Ui.Show(trainWrap, items);
            // When the row does not fit, both arrows keep their own room at the ends, so no troop sits under one;
            // an arrow with nothing further its way is dimmed.
            // A phone fits all eight: it has no arrows, and the row slides with a fade if it ever does not.
            bool over = items && !Ui.Compact && trainRow.layout.width > trainWrap.layout.width + 1f;
            float gap = over ? 38f : 0f;
            if (trainWrap.style.paddingRight.value.value != gap) { trainWrap.style.paddingRight = gap; trainWrap.style.paddingLeft = gap; }
            Ui.Show(trainNext, over);
            Ui.Show(trainPrev, over);
            trainNext.EnableInClassList("off", !trainSlide.MoreAfter);
            trainPrev.EnableInClassList("off", !trainSlide.MoreBefore);
            Ui.Show(queueBox, trains);
            // On a desktop a line under the buttons says what the one under the pointer does, or what the building is for.
            Ui.Show(worksNote, (!trains || research) && !Ui.Compact);
            if (!trains || research)
            {
                bool tip = hoverTrain >= 0 && hoverTrain < trainBtn.Length && trainBtn[hoverTrain].tech != Tech.None && Ui.Shown(trainBtn[hoverTrain].el);
                Ui.Set(worksNote, tip ? ResearchWords(s, trainBtn[hoverTrain].tech) : L.T(spec.gives ?? spec.line));
            }
            trainShown = 0;
            if (items)
            {
                bool bay = w.Has(AddOn.Bay);
                for (int i = 0; i < trainBtn.Length; i++)
                {
                    var b = trainBtn[i];
                    bool on = i < spec.trains.Length + techs.Length;
                    Ui.Show(b.el, on);
                    if (!on) continue;
                    if (i >= spec.trains.Length) { ResearchButton(s, b, techs[i - spec.trains.Length]); trainShown++; continue; }
                    b.tech = Tech.None;
                    b.fill.style.width = 0;
                    b.el.EnableInClassList("going", false);
                    var t = spec.trains[i];
                    var us = UnitSpec.Of(t);
                    string why = game.WhyNot(s, t, true);
                    bool locked = why != null;
                    // Just unlocked: the button flashes for a moment, so the new men are seen.
                    if (b.locked && !locked && b.t == t) b.fresh = Time.unscaledTime + 2.2f;
                    b.locked = locked;
                    int n = locked ? 1 : game.OrderSize(s, t), price = game.ManPrice(t) * n;
                    b.t = t;
                    b.icon.style.backgroundImage = icons[UnitIcon[(int)t]];
                    Ui.Set(b.name, L.T(Short[(int)t]) + (bay && !locked ? "  x" + n : ""));
                    // On a phone NEEDS ARMORY is wider than the button: it takes two lines, where the price and time were.
                    // (The word may come back in English or in the player's language: both are known.)
                    bool needs = why == "ANNEX" || why == "ARMORY" || why == L.T("ANNEX") || why == L.T("ARMORY") || why == SiteSpec.Of(StructType.Armory).TagShown;
                    bool two = locked && Ui.Compact && needs;
                    Ui.Set(b.cost, locked ? (two ? L.T("NEEDS") : needs ? L.F("NEEDS {0}", L.T(why)) : L.T(why)) : price.ToString());
                    // A price you cannot pay is red; there is no error until it is pressed.
                    b.cost.style.color = locked ? Dim : game.supply < price ? Red : Amber;
                    // Short of the price: how much more, where the time would be.
                    bool shortOf = !locked && game.supply < price;
                    Ui.Set(b.meta, two ? L.T(why) : locked ? "" : shortOf ? L.F("need {0} more", price - game.supply) : Ui.Compact ? L.F("{0} s", Mathf.RoundToInt(Game.TrainTime(w, t))) : L.F("{0} s  ·  force {1}", Mathf.RoundToInt(Game.TrainTime(w, t)), us.force * n));
                    b.meta.style.color = shortOf ? Red : StyleKeyword.Null;
                    Ui.Show(b.padlock, locked);
                    b.el.EnableInClassList("locked", locked);
                    b.el.EnableInClassList("poor", locked || game.supply < price || w.queue.Count >= Game.QueueMax);
                    b.el.EnableInClassList("fresh", b.fresh > Time.unscaledTime && Time.unscaledTime % 0.5f < 0.3f);
                    Ui.Show(b.loop, !locked && w.repeat && w.ordered && w.last == t);
                    trainShown++;
                }
                for (int i = 0; i < queueSlot.Length && trains; i++)
                {
                    var q = queueSlot[i];
                    bool has = i < w.queue.Count;
                    q.el.EnableInClassList("empty", !has);
                    q.icon.style.backgroundImage = has ? icons[UnitIcon[(int)w.queue[i]]] : null;
                    Ui.Set(q.n, has && w.queueN[i] > 1 ? "x" + w.queueN[i] : "");
                    float k = has && i == 0 ? Mathf.Clamp01(w.train / Game.TrainTime(w, w.queue[0])) : 0f;
                    q.fill.style.width = Length.Percent(100f * k);
                }
                Ui.Set(queueHint, Ui.Compact ? (w.queue.Count > 0 ? L.T("QUEUE\ntap to cancel") : L.T("QUEUE\nempty"))
                    // Two lines on a desktop card: on one, the hint pushed the fifth slot under REPEAT.
                    : w.queue.Count > 0 ? (Ui.Touch ? L.T("QUEUE  ·  tap one\nto cancel it") : L.T("QUEUE  ·  click one\nto cancel, Esc the last")) : L.T("QUEUE  ·  empty"));
            }
            if (spec.Pad) AddonOffers(s);
            if (trains) Offer(w.rallied ? L.T("Move rally point") : L.T("Set rally point"), s == game.hq ? L.T("for every building") : L.T("where new men go"), true, () => ctrl.RallyMode(s));
            int fix = game.RepairPrice(s);
            if (fix > 0) Offer(L.F("Repair   {0}", fix), L.T("1 supply for 8 health"), game.supply > 0, () => game.OrderPieces(Op.Repair, new List<Structure> { s }));
            // One research at a time here, and the state line names it, so the button only says what it does. It goes
            // next to Demolish, the two red ones together.
            if (w.Researching)
                Offer(L.T("Cancel research"), L.F("all {0} back   {1} s left", w.researchPaid, Mathf.CeilToInt(game.ResearchLeft(w))), true, () => game.Do(Op.Unresearch, s.id), true);
            if (s == game.hq)
            {
                var hs = StructSpec.Of(StructType.HQ);
                int up = game.UpgradePrice(ctrl.picked);
                if (up > 0) Offer(L.T(hs.upName) + "   " + up, L.Lead(L.T(hs.upText)), game.supply >= hs.upCost, () => game.OrderPieces(Op.Improve, ctrl.picked), upgrade: true,
                    deny: L.F("Not enough supply: {0} more for {1}", hs.upCost - game.supply, L.T(hs.upName)));
            }
            else
            {
                // Two presses, so a slip of the finger does not knock down a building.
                bool sure = confirmSell == s && Time.unscaledTime - confirmT < 3f;
                // What demolishing gives back: half the building, and all of a research or add-on under way there.
                int extra = (w.Researching ? w.researchPaid : 0) + (w.AddonRising ? game.AddonRefund(w) : 0);
                Offer(sure ? (Ui.Touch ? L.T("TAP AGAIN: DEMOLISH") : L.T("Press again to demolish")) : L.T("Demolish"), extra > 0 ? L.F("get {0} back", game.SellRefund(s) + extra) : L.F("get {0} back (half)", game.SellRefund(s) + extra), true, () =>
                {
                    if (confirmSell == s && Time.unscaledTime - confirmT < 3f) { confirmSell = null; game.Do(Op.Sell, s.id); ctrl.Unpick(); }
                    else { confirmSell = s; confirmT = Time.unscaledTime; game.sfx.Ui(game.sfx.click, 0.5f, 0.7f); }
                }, true);
                Fixed();
            }
            return health;
        }

        // One research on the card: its level and price, DONE, its time going down while it runs, or what it waits for.
        void ResearchButton(Structure s, TrainBtn b, Tech t)
        {
            var w = s.works;
            var sp = TechSpec.Of(t);
            Ui.Show(b.loop, false);
            bool here = w.research == t;
            int level = here ? w.researchLevel : game.NextLevel(t), price = game.TechCost(t, level);
            string why = here ? null : game.ResearchProblem(s, t, true);
            // The brief words come back in the player's language: compared with the same words through the table.
            bool done = why == L.T("DONE"), one = why == L.T("BUSY"), away = why == L.T("ELSEWHERE"), busy = one || away, locked = why != null && !done && !busy;
            if (b.locked && !locked && b.tech == t) b.fresh = Time.unscaledTime + 2.2f;
            b.locked = locked;
            b.tech = t;
            b.icon.style.backgroundImage = icons[sp.icon];
            Ui.Set(b.name, game.TechLabel(t, done ? game.Level(t) : level));
            Ui.Set(b.cost, here ? L.F("{0} s", Mathf.CeilToInt(game.ResearchLeft(w))) : done ? L.T("DONE") : locked ? L.T("NEEDS") : one ? L.T("BUSY") : away ? L.T("RUNNING") : price.ToString());
            b.cost.style.color = here || done ? Green : locked || busy ? Dim : game.supply < price ? Red : Amber;
            // A phone's button is too narrow for "one at a time": the big word says it, and a held finger the rest.
            bool shortOf = !here && !done && !busy && !locked && game.supply < price;
            Ui.Set(b.meta, done || Ui.Compact && (here || busy) ? "" : here ? L.T("researching") : locked ? why : one ? L.T("one at a time") : away ? L.T("elsewhere")
                : shortOf ? L.F("need {0} more", price - game.supply)
                : Ui.Compact ? L.F("{0} s", Mathf.RoundToInt(game.TechTime(t, level))) : L.F("{0} s  ·  {1}", Mathf.RoundToInt(game.TechTime(t, level)), game.TechGain(t)));
            b.meta.style.color = shortOf ? Red : StyleKeyword.Null;
            Ui.Show(b.padlock, locked);
            b.fill.style.width = Length.Percent(here ? 100f * Mathf.Clamp01(w.researchT / game.TechTime(t, level)) : 0f);
            b.el.EnableInClassList("locked", locked);
            b.el.EnableInClassList("going", here);
            b.el.EnableInClassList("poor", !here && (locked || busy || done || game.supply < price));
            b.el.EnableInClassList("fresh", b.fresh > Time.unscaledTime && Time.unscaledTime % 0.5f < 0.3f);
        }

        // The add-on on the pad: pick one of the two, watch it go up (and cancel it), or swap it for the other.
        void AddonOffers(Structure s)
        {
            var w = s.works;
            if (w.AddonRising)
            {
                var a = AddOnSpec.Of(w.addon);
                int back = game.AddonRefund(w);
                float free = Game.FreeCancel - (game.elapsed - w.addonPlaced);
                Offer(L.F("Cancel {0}", L.T(a.name)), free > 0 ? L.F("all {0} back   {1} s", back, Mathf.CeilToInt(free)) : L.F("{0} back (three quarters)", back), true, () => game.Do(Op.Unaddon, s.id), true);
                return;
            }
            foreach (var a in new[] { AddOnSpec.Annex, AddOnSpec.Bay })
            {
                if (w.addon == a.kind) continue;
                bool swap = w.addon != AddOn.None;
                string why = game.AddonProblem(s, a.kind);
                // A swap says so underneath ("Swap to Double Bay   75" ran past its button), and that research
                // on the Annex stops with it, all paid back.
                bool stops = swap && w.Researching && TechSpec.Of(w.research).annex;
                string sub = why ?? (stops ? L.T("swap: research refunded") : swap ? L.F("swap: the {0} goes", L.T(AddOnSpec.Of(w.addon).name)) : L.T(a.Brief(s.type)));
                Offer(L.T(a.name) + "   " + a.cost, sub, why == null && game.supply >= a.cost, () => game.Do(Op.Addon, s.id, (int)a.kind), false, why, upgrade: !swap);
            }
        }

        // An add-on was finished somewhere: nothing more to do here, the card's buttons flash by themselves.
        public void Unlocked(Structure s) { refresh = 0; }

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
                sub = lost > 0 ? L.F("takes {0} of your defences", lost) : L.T("10 s fuse, your men step out");
            }
            else sub = price == 0 ? L.T("first one free: room to build") : L.T("clears room to build");
            Offer(sure ? (Ui.Touch ? L.T("TAP AGAIN: SET CHARGES") : L.T("Press again: set charges")) : L.F("Demolish   {0}", price == 0 ? L.T("FREE") : price.ToString()), sub, why == null, () =>
            {
                if (DemolishArmed == b) { confirmHouse = null; game.Do(Op.Charge, b.id); }
                else { confirmHouse = b; confirmHouseT = Time.unscaledTime; game.sfx.Ui(game.sfx.click, 0.5f, 0.7f); }
            }, true, why != null ? game.ChargeProblem(b) : null);
            Fixed();
        }

        // The last button offered keeps one width whatever it says, so a second press lands where the first did.
        void Fixed()
        {
            if (infoN > 0) infoBtn[infoN - 1].el.EnableInClassList("fixed", true);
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

        static string GlyphOf(Structure s) { return SiteGlyph(s.type); }

        // The drawn mark for each kind of building, on its card, over it and in the tech tree.
        public static string SiteGlyph(StructType t)
        {
            switch (t)
            {
                case StructType.Depot: return "depot";
                case StructType.Armory: return "armory";
                case StructType.HQ: return "post";
                case StructType.Comms: return "comms";
                case StructType.Motor: return "motor";
                case StructType.Helipad: return "helipad";
            }
            return "barracks";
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
                if (w.Done && w.queue.Count == 0 && !w.AddonRising && !w.Researching && !sel && !hover && !hit) continue;
                // The post shows a mark only while it trains or is picked; it has its own bar at the top.
                Vector3 sp = game.cam.WorldToScreenPoint(s.pos + Vector3.up * (w.spec.height * Mathf.Max(0.35f, w.built) + 1.6f));
                if (sp.z < 0) continue;
                Vector2 p = Local(sp);
                // On a phone the view is close, so a tall building's mark can stand under the top bar: it is kept just below it.
                // (p is the foot of the mark; the badge and the name stand about 60 above it.)
                if (Ui.Compact && p.y < f0.yMin + 62f && p.y > f0.yMin - 80f) p.y = f0.yMin + 62f;
                if (p.x < f0.xMin || p.x > f0.xMax || p.y < f0.yMin || p.y > f0.yMax + (Ui.Compact ? 0 : 60) || Blocked(p)) continue;
                if (card.width > 1f && card.Contains(p + new Vector2(Ui.Safe.x, Ui.Safe.z))) continue;
                var m = siteMarks[n++];
                Ui.Show(m.el, true);
                m.el.style.translate = new Translate(p.x, p.y);
                if (Ui.Compact) Dodge(p, sel || hover);
                Ui.Set(m.name, sel || hover ? L.Up(L.T(w.spec.name)) : "");
                bool training = w.Done && w.queue.Count > 0, rising = w.Done && !training && w.AddonRising, research = w.Done && !training && !rising && w.Researching;
                Ui.Show(m.glyph, !training && !research);
                Ui.Show(m.icon, training || research);
                float k;
                if (!w.Done || rising)
                {
                    m.glyph.SetKind(rising ? (w.addon == AddOn.Annex ? "annex" : "bay") : GlyphOf(s));
                    Ui.Set(m.text, (rising ? L.T(AddOnSpec.Of(w.addon).tag) : L.T("BUILDING")) + " " + Mathf.FloorToInt((rising ? w.addonBuilt : w.built) * 100f) + "%");
                    k = rising ? w.addonBuilt : w.built;
                    m.fill.style.backgroundColor = Amber;
                }
                else if (training)
                {
                    var t = w.queue[0];
                    m.icon.style.backgroundImage = icons[UnitIcon[(int)t]];
                    Ui.Set(m.text, L.F("{0} s", Mathf.CeilToInt(Game.TrainTime(w, t) - w.train)) + (w.queue.Count > 1 ? "  +" + (w.queue.Count - 1) : ""));
                    k = Mathf.Clamp01(w.train / Game.TrainTime(w, t));
                    m.fill.style.backgroundColor = Green;
                }
                else if (research)
                {
                    // Research going on: its picture and the time left.
                    m.icon.style.backgroundImage = icons[TechSpec.Of(w.research).icon];
                    Ui.Set(m.text, L.F("{0} s", Mathf.CeilToInt(game.ResearchLeft(w))));
                    k = Mathf.Clamp01(w.researchT / game.TechTime(w.research, w.researchLevel));
                    m.fill.style.backgroundColor = Amber;
                }
                else
                {
                    m.glyph.SetKind(s == game.hq ? "post" : GlyphOf(s));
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
