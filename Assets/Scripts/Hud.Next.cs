using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Horde
{
    // Teaching without a manual: one NEXT line under the wave header that names the next thing to build or do and
    // what it buys, moves on when it is done and starts it when pressed (BASE_BUILDING 4.9); one-time tips in the
    // same place the first time something new happens; and the idle production button.
    public partial class Hud
    {
        Btn nextBtn, nextHide;
        Label nextTag, nextText, nextCost;
        int nextAt = -1;
        Action nextAct;
        // Tips waiting their turn, the one up now and how long it has left (real seconds: the card refreshes faster
        // while something is being placed, so counting refreshes cut a tip short there). Keys already shown, so a tip
        // asked for on every refresh does not read the saved settings each time.
        readonly List<string> tipQueue = new List<string>(), tipKeys = new List<string>();
        readonly HashSet<string> tipSeen = new HashSet<string>();
        string tipNow, tipKey;
        float tipLeft;
        // Whether the tip up now has been on screen yet (it is saved as seen then, not when it was asked for), whether
        // the line was on screen at the last look, and when that was: a tip's seconds run only while it can be read.
        bool tipDrawn, coachUp;
        float nextT;
        // What the line last said and when that changed. A press that lands just after belongs to what was there
        // before: OK on a tip that ran out under the pointer is not HIDE, and not "start the next step" either.
        string lineFor;
        float lineAt = -9f, hideAsked = -9f;
        const float LineGuard = 0.6f;

        static bool NextOn { get { return PlayerPrefs.GetInt("nextline", 1) != 0; } }

        void BuildNext()
        {
            nextBtn = Ui.Button(coach, "", "coach-box next-box", () =>
            {
                if (Time.unscaledTime - lineAt < LineGuard) return;
                if (tipNow != null) { tipLeft = 0; refresh = 0; return; }
                if (nextAct != null) { game.sfx.Ui(game.sfx.click, 0.5f); nextAct(); refresh = 0; }
            });
            nextTag = Ui.Text(nextBtn, L.T("NEXT"), "next-tag name amber");
            nextText = Ui.Text(nextBtn, "", "coach-text");
            nextCost = Ui.Text(nextBtn, "", "next-cost name amber");
            nextHide = Ui.Button(nextBtn, L.T("HIDE"), "coach-x", () =>
            {
                if (Time.unscaledTime - lineAt < LineGuard) return;
                if (tipNow != null) { tipLeft = 0; refresh = 0; return; }
                // Turning the whole line off asks once more: SURE? for three seconds.
                if (Time.unscaledTime - hideAsked > 3f) { hideAsked = Time.unscaledTime; game.sfx.Ui(game.sfx.click, 0.5f); refresh = 0; return; }
                hideAsked = -9f;
                PlayerPrefs.SetInt("nextline", 0);
                PlayerPrefs.Save();
                Toast(L.T("Goals and tips off: SETTINGS turns them back on"));
            });
            nextBtn.hold = on => { if (on) ShowInfo(tipNow != null ? L.T("TIP") : L.T("NEXT"), null, tipNow ?? L.T("What to do next, and what it gets you. Press it to start: it opens the building's card or starts placing the building. It moves on by itself when the step is done. HIDE turns it off; SETTINGS turns it back on."), null); else HideInfo(); };
        }

        // A tip the first time something happens, and never again on this device.
        public void Tip(string key, string text)
        {
            if (tipSeen.Contains(key) || game == null || game.autopilot || Bench.Running || !NextOn) return;
            tipSeen.Add(key);
            if (PlayerPrefs.GetInt("tip_" + key, 0) != 0) return;
            // Saved as seen when it is first drawn (UpdateNext): one that never reached the screen comes again.
            if (tipNow == null) TipUp(key, text);
            else { tipKeys.Add(key); tipQueue.Add(text); }
        }

        void TipUp(string key, string text)
        {
            tipNow = text;
            tipKey = key;
            tipDrawn = false;
            tipLeft = TipFor;
        }

        const float TipFor = 10f;

        // One of yours of this kind stands, finished or going up. The NEXT line asks again for one that was lost
        // (a lost Barracks used to leave it asking for an Armory, which needs one).
        bool Has(StructType t) { return FirstOf(t, false) != null; }

        // The steps, in order; the first one not yet done (and wanted now) is shown.
        static readonly string[] NextKey = { "rifle", "barracks", "assault", "depot", "annex", "armory", "weapons", "demolish", "comms", "motor", "bay", "helipad" };

        Structure FirstOf(StructType t, bool done)
        {
            Structure best = null;
            foreach (var s in game.structures)
                if (s.type == t && !s.dead && s.works != null && (!done || s.works.Done))
                {
                    if (best == null || (t == StructType.Barracks && best.works.addon != AddOn.None && s.works.addon == AddOn.None)) best = s;
                }
            return best;
        }

        // The house the demolish step points at: the nearest standing city building to the post.
        Building NearHouse()
        {
            Building best = null;
            float bd = float.MaxValue;
            foreach (var b in game.city.buildings)
            {
                if (b.destroyed || b.rubble || b.Charged) continue;
                float d = (b.center - game.hq.pos).sqrMagnitude;
                if (d < bd) { bd = d; best = b; }
            }
            return best;
        }

        void PickSite(Structure s)
        {
            if (s == null) return;
            game.rig.MoveTo(s.pos);
            ctrl.ClearSelection();
            ctrl.Pick(s);
        }

        void PlaceOrPick(StructType t)
        {
            ctrl.Unpick();
            ctrl.Place(t);
        }

        // Fills the line for step i, or returns false when that step is done or not wanted yet.
        bool NextStep(int i, out string text, out int cost)
        {
            text = null; cost = 0;
            nextAct = null;
            bool t = Ui.Touch;
            switch (i)
            {
                case 0:
                    if (game.rifleOrders >= 2) return false;
                    text = (t ? L.T("Train 2 Riflemen: RECRUIT, then RIFLEMAN") : L.T("Train 2 Riflemen: RIFLEMAN on the RECRUIT tab, or the 1 key")) + (game.rifleOrders == 1 ? "  " + L.T("(1 of 2)") : "");
                    cost = game.ManPrice(UnitType.Rifle);
                    nextAct = () => PickSite(game.hq);
                    return true;
                case 1:
                    if (Has(StructType.Barracks)) return false;
                    text = L.T("Build a Barracks: it trains Assault troopers and Medics");
                    cost = SiteSpec.Of(StructType.Barracks).cost;
                    nextAct = () => PlaceOrPick(StructType.Barracks);
                    return true;
                case 2:
                {
                    if (game.trainedKind[(int)UnitType.Assault] > 0) return false;
                    var b = FirstOf(StructType.Barracks, false);
                    if (b == null) return false;
                    float rising = b.works.Done ? -1f : (1f - b.works.built) * b.works.spec.time;
                    int queued = 0;
                    foreach (var q in b.works.queue) if (q == UnitType.Assault) queued++;
                    text = rising >= 0 ? L.F("Barracks going up: {0} s. Then train an Assault trooper there", Mathf.CeilToInt(rising))
                        : queued > 0 ? L.T("Assault trooper in training: he walks out soon")
                        : L.T("Train an Assault trooper at the Barracks");
                    cost = queued > 0 ? 0 : game.ManPrice(UnitType.Assault);
                    nextAct = () => PickSite(b);
                    return true;
                }
                case 3:
                    if (Has(StructType.Depot) || game.Population < game.PopCap - 4) return false;
                    text = L.T("Build a Depot: +8 force, room for eight more men");
                    cost = SiteSpec.Of(StructType.Depot).cost;
                    nextAct = () => PlaceOrPick(StructType.Depot);
                    return true;
                case 4:
                {
                    if (game.annexPlaced > 0) return false;
                    var b = FirstOf(StructType.Barracks, true);
                    if (b == null) return false;
                    text = L.T("Add a Tech Annex to the Barracks: Breachers, Gunners, Snipers");
                    cost = AddOnSpec.Annex.cost;
                    nextAct = () => PickSite(b);
                    return true;
                }
                case 5:
                    if (Has(StructType.Armory)) return false;
                    text = L.T("Build an Armory: weapon upgrades, Grenadiers, Flamers");
                    cost = SiteSpec.Of(StructType.Armory).cost;
                    nextAct = () => PlaceOrPick(StructType.Armory);
                    return true;
                case 6:
                {
                    if (game.startedTech[(int)Tech.Weapons] > 0 || game.Level(Tech.Weapons) > 0) return false;
                    var a = FirstOf(StructType.Armory, false);
                    if (a == null) return false;
                    text = a.works.Done ? L.T("Research Infantry Weapons I at the Armory: +12% damage") : L.F("Armory going up: {0} s. Then research Infantry Weapons I", Mathf.CeilToInt((1f - a.works.built) * a.works.spec.time));
                    cost = game.TechCost(Tech.Weapons, 1);
                    nextAct = () => PickSite(a);
                    return true;
                }
                case 7:
                {
                    if (game.didDemolish > 0) return false;
                    var h = NearHouse();
                    if (h == null) return false;
                    text = game.freeCharge ? L.T("Running out of room? Demolish the house by the park: the first charge is free") : L.T("Running out of room? Demolish the house by the park");
                    cost = game.DemolishPrice(h);
                    nextAct = () =>
                    {
                        var house = NearHouse();
                        if (house == null) return;
                        game.rig.MoveTo(house.center);
                        ctrl.ClearSelection();
                        ctrl.Pick(house);
                    };
                    return true;
                }
                case 8:
                    if (Has(StructType.Comms)) return false;
                    text = L.T("Build a Comms Tower: it brings airstrikes");
                    cost = SiteSpec.Of(StructType.Comms).cost;
                    nextAct = () => PlaceOrPick(StructType.Comms);
                    return true;
                case 9:
                    if (Has(StructType.Motor)) return false;
                    text = L.T("Build a Motor Pool: it trains Gun Trucks");
                    cost = SiteSpec.Of(StructType.Motor).cost;
                    nextAct = () => PlaceOrPick(StructType.Motor);
                    return true;
                case 10:
                {
                    if (game.bayPlaced > 0) return false;
                    int n = 0;
                    Structure bare = null;
                    foreach (var s in game.structures)
                        if (s.type == StructType.Barracks && !s.dead) { n++; if (s.works.Done && s.works.addon == AddOn.None) bare = s; }
                    text = n < 2 ? L.T("A second Barracks with a Double Bay trains two men an order") : L.T("Add a Double Bay to a Barracks: two men an order");
                    cost = n < 2 ? SiteSpec.Of(StructType.Barracks).cost : AddOnSpec.Bay.cost;
                    nextAct = () => { if (bare != null) PickSite(bare); else if (n < 2) PlaceOrPick(StructType.Barracks); else PickSite(FirstOf(StructType.Barracks, true)); };
                    return true;
                }
                case 11:
                    if (Has(StructType.Helipad)) return false;
                    text = L.T("Build a Helipad: helicopters, and the AC-130");
                    cost = SiteSpec.Of(StructType.Helipad).cost;
                    nextAct = () => PlaceOrPick(StructType.Helipad);
                    return true;
            }
            return false;
        }

        // Ten times a second: the tip up now, else the first step not yet done.
        void UpdateNext()
        {
            // A tip's ten seconds run only while it can be read: not with the line hidden under a banner, the draft, the
            // tree or a phone's card, and not with the whole HUD away (the pause menu, the gunner's screen), when this
            // is not called at all and the gap since the last look is long.
            float since = Time.unscaledTime - nextT;
            nextT = Time.unscaledTime;
            if (tipNow != null && coachUp && since < 0.5f) tipLeft -= since;
            if (tipNow != null && tipLeft <= 0)
            {
                tipNow = null;
                if (tipQueue.Count > 0) { TipUp(tipKeys[0], tipQueue[0]); tipKeys.RemoveAt(0); tipQueue.RemoveAt(0); }
            }
            string text = null;
            int cost = 0;
            nextAt = -1;
            if (game.Classic || !NextOn) { tipNow = null; tipQueue.Clear(); tipKeys.Clear(); }
            else if (tipNow == null)
                for (int i = 0; i < NextKey.Length; i++)
                    if (NextStep(i, out text, out cost)) { nextAt = i; break; }
            bool any = tipNow != null || nextAt >= 0;
            // Not over a banner, a card on a phone, the tree or a draft; a step waits while something is being placed,
            // a tip does not (one of them is about placing). From wave 2 a step also waits while the main body of a wave
            // is coming in: the line sits over the top of the field, where pushes arrive, and the fight is what matters then.
            bool fighting = game.waveActive && game.wave >= 2 && !game.Straggling;
            bool show = any && !game.autopilot && !Intro.Running && !Ui.Shown(banner) && !game.Held && !(Ui.Compact && Ui.Shown(info)) && (tipNow != null || ctrl.mode == OrderMode.None && !fighting);
            Ui.Show(coach, show);
            coachUp = show;
            if (!show) return;
            if (tipNow != null && !tipDrawn) { tipDrawn = true; PlayerPrefs.SetInt("tip_" + tipKey, 1); PlayerPrefs.Save(); }
            string line = tipNow ?? NextKey[nextAt];
            if (line != lineFor) { lineFor = line; lineAt = Time.unscaledTime; hideAsked = -9f; }
            Ui.Set(nextTag, tipNow != null ? L.T("TIP") : L.T("NEXT"));
            Ui.Set(nextText, tipNow ?? text);
            nextText.EnableInClassList("next-tip", tipNow != null);
            bool priced = tipNow == null && cost > 0;
            Ui.Show(nextCost, priced);
            if (priced)
            {
                // A step that cannot be paid for yet shows its price in red and waits.
                Ui.Set(nextCost, cost.ToString());
                nextCost.style.color = game.supply >= cost ? Amber : Red;
            }
            Ui.Set(nextHide.label, tipNow != null ? L.T("OK") : Time.unscaledTime - hideAsked < 3f ? L.T("SURE?") : L.T("HIDE"));
        }

        // ---- idle production ------------------------------------------------------------------------

        Btn idleSite;
        Label idleSiteN;
        int idleSiteAt, idleShown = -1;
        readonly List<Structure> idleSites = new List<Structure>();

        // Buildings that train, finished, with nothing in their queue.
        void FindIdleSites()
        {
            idleSites.Clear();
            foreach (var s in game.structures)
            {
                var w = s.works;
                if (w == null || s.dead || !w.Done || w.spec.trains.Length == 0 || w.queue.Count > 0) continue;
                idleSites.Add(s);
            }
        }

        // Goes to the next idle building and opens its card.
        public void NextIdleSite()
        {
            if (game.state != GameState.Playing || game.Held || game.Classic) return;
            FindIdleSites();
            if (idleSites.Count == 0) { Toast(L.T("Every building is training")); return; }
            idleSiteAt = (idleSiteAt + 1) % idleSites.Count;
            game.sfx.Ui(game.sfx.click, 0.5f, 1.2f);
            PickSite(idleSites[idleSiteAt]);
            refresh = 0;
        }

        void BuildIdleSite(VisualElement parent)
        {
            // A building mark and the count over NOT TRAINING: beside the troops' own IDLE chip on a phone, two chips
            // both saying IDLE could not be told apart.
            idleSite = Ui.Button(parent, "", "chip word-chip idle-site", NextIdleSite);
            var top = Ui.Box(idleSite, "idle-site-top");
            top.pickingMode = PickingMode.Ignore;
            var g = new Glyph("barracks", 0);
            g.AddToClassList("idle-site-glyph");
            top.Add(g);
            idleSiteN = Ui.Text(top, "", "chip-n idle-site-n name");
            Ui.Text(idleSite, L.T("NOT TRAINING"), "chip-word idle-site-word name");
            idleSite.hold = on => { if (on) ShowInfo(L.T("NOT TRAINING"), null, L.T("Buildings that train troops and have nothing in their queue. Press to go to the next one and open its card.") + (Ui.Touch ? "" : L.T(" Key: ` (left of 1).")), null); else HideInfo(); };
            // A mouse gets the same words while it is over it.
            idleSite.hover = on => { if (Ui.Touch) return; if (on) ShowInfo(L.T("NOT TRAINING"), null, L.T("Buildings that train troops and have nothing in their queue. Click to go to the next one and open its card. Key: ` (left of 1)."), null); else HideInfo(); };
            Ui.Show(idleSite, false);
        }

        void UpdateIdleSite()
        {
            FindIdleSites();
            bool on = !game.Classic && idleSites.Count > 0;
            Ui.Show(idleSite, on);
            if (on && idleSites.Count != idleShown) { idleShown = idleSites.Count; Ui.Set(idleSiteN, idleShown.ToString()); }
        }
    }
}
