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
        // Tips waiting their turn, the one up now and how long it stays.
        readonly List<string> tipQueue = new List<string>();
        string tipNow;
        float tipLeft;

        static bool NextOn { get { return PlayerPrefs.GetInt("nextline", 1) != 0; } }

        void BuildNext()
        {
            nextBtn = Ui.Button(coach, "", "coach-box next-box", () => { if (tipNow != null) { tipLeft = 0; return; } if (nextAct != null) { game.sfx.Ui(game.sfx.click, 0.5f); nextAct(); refresh = 0; } });
            nextTag = Ui.Text(nextBtn, "NEXT", "next-tag name amber");
            nextText = Ui.Text(nextBtn, "", "coach-text");
            nextCost = Ui.Text(nextBtn, "", "next-cost name amber");
            nextHide = Ui.Button(nextBtn, "HIDE", "coach-x", () =>
            {
                if (tipNow != null) { tipLeft = 0; return; }
                PlayerPrefs.SetInt("nextline", 0);
                Toast("Goals and tips off: SETTINGS turns them back on");
            });
            nextBtn.hold = on => { if (on) ShowInfo(tipNow != null ? "TIP" : "NEXT", null, tipNow ?? "What to do next, and what it gets you. Press it to start: it opens the building's card or starts placing the building. It moves on by itself when the step is done. HIDE turns it off; SETTINGS turns it back on.", null); else HideInfo(); };
        }

        // A tip the first time something happens, and never again on this device.
        public void Tip(string key, string text)
        {
            if (game == null || game.autopilot || Bench.Running || !NextOn) return;
            string k = "tip_" + key;
            if (PlayerPrefs.GetInt(k, 0) != 0) return;
            PlayerPrefs.SetInt(k, 1);
            if (tipNow == null) { tipNow = text; tipLeft = 10f; }
            else if (tipQueue.Count < 3) tipQueue.Add(text);
        }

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
                    text = (t ? "Tap" : "Select") + " the Command Post and train 2 Riflemen" + (game.rifleOrders == 1 ? "  (1 of 2)" : "");
                    cost = game.ManPrice(UnitType.Rifle);
                    nextAct = () => PickSite(game.hq);
                    return true;
                case 1:
                    if (game.placedKind[(int)StructType.Barracks] > 0) return false;
                    text = "Build a Barracks: it trains Assault troopers and Medics";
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
                    text = rising >= 0 ? "Barracks going up: " + Mathf.CeilToInt(rising) + " s. Then train an Assault trooper there"
                        : queued > 0 ? "Assault trooper in training: he walks out soon"
                        : "Train an Assault trooper at the Barracks";
                    cost = queued > 0 ? 0 : game.ManPrice(UnitType.Assault);
                    nextAct = () => PickSite(b);
                    return true;
                }
                case 3:
                    if (game.placedKind[(int)StructType.Depot] > 0 || game.Population < game.PopCap - 4) return false;
                    text = "Build a Depot: +8 force, room for eight more men";
                    cost = SiteSpec.Of(StructType.Depot).cost;
                    nextAct = () => PlaceOrPick(StructType.Depot);
                    return true;
                case 4:
                {
                    if (game.annexPlaced > 0) return false;
                    var b = FirstOf(StructType.Barracks, true);
                    if (b == null) return false;
                    text = "Add a Tech Annex to the Barracks: Breachers, Gunners, Snipers";
                    cost = AddOnSpec.Annex.cost;
                    nextAct = () => PickSite(b);
                    return true;
                }
                case 5:
                    if (game.placedKind[(int)StructType.Armory] > 0) return false;
                    text = "Build an Armory: weapon upgrades, Grenadiers, Flamers";
                    cost = SiteSpec.Of(StructType.Armory).cost;
                    nextAct = () => PlaceOrPick(StructType.Armory);
                    return true;
                case 6:
                {
                    if (game.startedTech[(int)Tech.Weapons] > 0 || game.Level(Tech.Weapons) > 0) return false;
                    var a = FirstOf(StructType.Armory, false);
                    if (a == null) return false;
                    text = a.works.Done ? "Research Infantry Weapons I at the Armory: +12% damage" : "Armory going up: " + Mathf.CeilToInt((1f - a.works.built) * a.works.spec.time) + " s. Then research Infantry Weapons I";
                    cost = game.TechCost(Tech.Weapons, 1);
                    nextAct = () => PickSite(a);
                    return true;
                }
                case 7:
                {
                    if (game.didDemolish > 0) return false;
                    var h = NearHouse();
                    if (h == null) return false;
                    text = "Running out of room? Demolish the house by the park" + (game.freeCharge ? ": the first charge is free" : "");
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
                    if (game.placedKind[(int)StructType.Comms] > 0) return false;
                    text = "Build a Comms Tower: it brings airstrikes";
                    cost = SiteSpec.Of(StructType.Comms).cost;
                    nextAct = () => PlaceOrPick(StructType.Comms);
                    return true;
                case 9:
                    if (game.placedKind[(int)StructType.Motor] > 0) return false;
                    text = "Build a Motor Pool: it trains Gun Trucks";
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
                    text = n < 2 ? "A second Barracks with a Double Bay trains two men an order" : "Add a Double Bay to a Barracks: two men an order";
                    cost = n < 2 ? SiteSpec.Of(StructType.Barracks).cost : AddOnSpec.Bay.cost;
                    nextAct = () => { if (bare != null) PickSite(bare); else if (n < 2) PlaceOrPick(StructType.Barracks); else PickSite(FirstOf(StructType.Barracks, true)); };
                    return true;
                }
                case 11:
                    if (game.placedKind[(int)StructType.Helipad] > 0) return false;
                    text = "Build a Helipad: helicopters, and the AC-130";
                    cost = SiteSpec.Of(StructType.Helipad).cost;
                    nextAct = () => PlaceOrPick(StructType.Helipad);
                    return true;
            }
            return false;
        }

        // Ten times a second: the tip up now, else the first step not yet done.
        void UpdateNext()
        {
            if (tipNow != null && (tipLeft -= 0.1f) <= 0f)
            {
                tipNow = null;
                if (tipQueue.Count > 0) { tipNow = tipQueue[0]; tipQueue.RemoveAt(0); tipLeft = 10f; }
            }
            string text = null;
            int cost = 0;
            nextAt = -1;
            if (game.Classic || !NextOn) { tipNow = null; tipQueue.Clear(); }
            else if (tipNow == null)
                for (int i = 0; i < NextKey.Length; i++)
                    if (NextStep(i, out text, out cost)) { nextAt = i; break; }
            bool any = tipNow != null || nextAt >= 0;
            // Not over a banner, a card on a phone, the tree or a draft; a step waits while something is being placed,
            // a tip does not (one of them is about placing).
            bool show = any && !game.autopilot && !Ui.Shown(banner) && !game.Held && !(Ui.Compact && Ui.Shown(info)) && (tipNow != null || ctrl.mode == OrderMode.None);
            Ui.Show(coach, show);
            if (!show) return;
            Ui.Set(nextTag, tipNow != null ? "TIP" : "NEXT");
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
            Ui.Set(nextHide.label, tipNow != null ? "OK" : "HIDE");
        }

        // ---- idle production ------------------------------------------------------------------------

        Btn idleSite;
        Label idleSiteN;
        int idleSiteAt;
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
            if (idleSites.Count == 0) { Toast("Every building is training"); return; }
            idleSiteAt = (idleSiteAt + 1) % idleSites.Count;
            game.sfx.Ui(game.sfx.click, 0.5f, 1.2f);
            PickSite(idleSites[idleSiteAt]);
            refresh = 0;
        }

        void BuildIdleSite(VisualElement parent)
        {
            idleSite = Ui.Button(parent, "", "chip word-chip idle-site", NextIdleSite);
            var g = new Glyph("barracks", 0);
            g.AddToClassList("idle-site-glyph");
            idleSite.Add(g);
            idleSiteN = Ui.Text(idleSite, "", "chip-n idle-site-n name");
            idleSite.hold = on => { if (on) ShowInfo("IDLE BUILDINGS", null, "Buildings that train troops and have nothing in their queue. Press to go to the next one and open its card." + (Ui.Touch ? "" : " Key: ` (left of 1)."), null); else HideInfo(); };
            // A mouse gets the same words while it is over it.
            idleSite.hover = on => { if (Ui.Touch) return; if (on) ShowInfo("IDLE BUILDINGS", null, "Buildings that train troops and have nothing in their queue. Click to go to the next one and open its card. Key: ` (left of 1).", null); else HideInfo(); };
            Ui.Show(idleSite, false);
        }

        void UpdateIdleSite()
        {
            FindIdleSites();
            bool on = !game.Classic && idleSites.Count > 0;
            Ui.Show(idleSite, on);
            if (on) Ui.Set(idleSiteN, "IDLE " + idleSites.Count);
        }
    }
}
