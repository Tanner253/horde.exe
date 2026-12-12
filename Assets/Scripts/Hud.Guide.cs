using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Horde
{
    // ---- where more troops and upgrades come from, said on the screen ---------------------------------
    //
    // Three things a new player could not find: that the supply in hand already buys troops ("You can afford
    // RIFLEMAN x2" under the counter now and then, with RECRUIT or the card blinking), what a card is short of (the
    // missing amount in words and a bar filling toward it), and where picked troops get stronger (UPGRADE on their
    // order row: the cards waiting, the Armory's research, or the way to an Armory). The buttons that make a wall or a
    // building better are marked as upgrades on its card. Drawn only: every press goes through the orders the other
    // buttons use (Game.Do, the placing mode, the building's card).
    public partial class Hud
    {
        Btn affordBtn;
        Label affordText;
        float affordUntil = -1f, affordNext = 30f, affordSpent = -99f, affordCard = -1f;
        int affordKind = -1, affordSupply;
        // The elements blinking this refresh, and those that were the last time.
        readonly List<VisualElement> nudges = new List<VisualElement>(), nudged = new List<VisualElement>();
        Act oUp;

        void BuildGuide()
        {
            affordBtn = Ui.Button(play, "", "afford", () =>
            {
                if (affordKind < 0) return;
                game.sfx.Ui(game.sfx.click, 0.5f, 1.2f);
                if (open != 0) OpenDeck(0, false);
                affordCard = Time.unscaledTime + 3f;
                affordUntil = Time.unscaledTime;
            });
            affordText = Ui.Text(affordBtn, "", "afford-text name");
            Ui.Fit(affordText, 10f);
            Ui.Show(affordBtn, false);
        }

        // On the troops' order row: where they get stronger.
        void BuildUpgradeAct(VisualElement row)
        {
            oUp = NewAct(row, L.T("Upgrade"), "", TroopUpgrade);
            oUp.el.AddToClassList("up-act");
            OrderInfo(oUp, L.T("UPGRADE"), L.T("Where these troops get stronger: the upgrade cards when some are waiting, else the Armory's research (weapons and armour for everyone on foot) or the Motor Pool's for Gun Trucks. Press to go there, or to start building what is missing."));
        }

        // Which building's research makes the picked kind stronger.
        static StructType UpgradeAt(UnitType t) { return t == UnitType.Humvee ? StructType.Motor : StructType.Armory; }

        void TroopUpgrade()
        {
            if (game.state != GameState.Playing || game.Held) return;
            game.sfx.Ui(game.sfx.click, 0.5f);
            if (game.offers.Count > 0 && !game.draftOpen) { game.OpenDraft(true); return; }
            var t = PickedKind();
            var at = UpgradeAt(t);
            var site = FirstOf(at, false);
            if (site != null) { PickSite(site); refresh = 0; return; }
            string why = game.SiteNeeds(at, false);
            if (why != null) { Toast(why); OpenTech(true, TechFor(at)); return; }
            Toast(at == StructType.Armory ? L.T("Place an Armory: it researches weapons and armour for every soldier on foot") : L.T("Place a Motor Pool: it researches armour and guns for the Gun Trucks"));
            ctrl.ClearSelection();
            PlaceOrPick(at);
        }

        UnitType PickedKind()
        {
            foreach (var u in ctrl.selected) if (u != null && !u.dead) return u.type;
            return UnitType.Rifle;
        }

        // Every refresh while troops are picked: what UPGRADE would do, in its small words.
        void UpdateUpgradeAct(int n)
        {
            if (oUp == null) return;
            bool on = n > 0 && !game.Classic && (game.offers.Count > 0 || PickedKind() != UnitType.Heli);
            Ui.Show(oUp.el, on);
            if (!on) return;
            if (game.offers.Count > 0 && !game.draftOpen) { Ui.Set(oUp.sub, L.T("free cards waiting")); return; }
            var at = UpgradeAt(PickedKind());
            var site = FirstOf(at, false);
            Ui.Set(oUp.sub, site != null ? L.F("research at the {0}", L.T(SiteSpec.Of(at).name)) : L.F("build {0}  {1}", L.T(SiteSpec.Of(at).name), SiteSpec.Of(at).cost));
        }

        // ---- "you can afford" ------------------------------------------------------------------------

        // The dearest troop that can be trained now and paid for at least once, and how many the bank and the force
        // allow; -1 when none.
        int Affordable(out int n)
        {
            n = 0;
            int best = -1, bestPrice = 0, room = game.PopCap - game.Population;
            for (int i = 0; i < UnitSpec.Count; i++)
            {
                var t = (UnitType)i;
                if (game.Needs(t, true) != null) continue;
                int order = Mathf.Max(1, game.DeckOrder(t)), price = game.ManPrice(t) * order, force = UnitSpec.Of(t).force * order;
                if (price <= 0 || game.supply < price || room < force) continue;
                if (price > bestPrice) { best = i; bestPrice = price; n = Mathf.Min(game.supply / price, room / Mathf.Max(1, force)); }
            }
            return best;
        }

        void UpdateAfford()
        {
            if (affordBtn == null) return;
            float now = Time.unscaledTime;
            if (game.supply < affordSupply) affordSpent = now;
            affordSupply = game.supply;
            bool calm = !game.Held && !Intro.Running && ctrl.mode == OrderMode.None && !game.Classic && !game.autopilot && NextOn
                && !(game.waveActive && !game.Straggling) && FirstStep < 0 && !(Ui.Compact && Ui.Shown(info));
            bool shown = now < affordUntil;
            if (shown)
            {
                // Gone early once it is out of date: spent, or no longer calm.
                int k = Affordable(out int n);
                if (!calm || k != affordKind || n < 1) affordUntil = now;
                else Ui.Set(affordText, L.F("You can afford {0} x{1}", L.T(Short[k]), n));
            }
            else if (calm && now >= affordNext && now - affordSpent > 8f && game.elapsed > 20f)
            {
                int k = Affordable(out int n);
                // Worth saying for two of the cheapest, or one of anything dearer.
                if (k >= 0 && (n >= 2 || k != (int)UnitType.Rifle))
                {
                    affordKind = k;
                    affordUntil = now + 6.5f;
                    affordNext = now + 55f;
                    Ui.Set(affordText, L.F("You can afford {0} x{1}", L.T(Short[k]), n));
                    game.sfx.Ui(game.sfx.click, 0.25f, 1.5f);
                }
            }
            shown = now < affordUntil;
            Ui.Show(affordBtn, shown);
            if (shown) affordBtn.style.left = toasts.resolvedStyle.left;
            // The notices under the counter step down out of its way.
            toasts.style.translate = new Translate(0, shown ? (Ui.Compact ? 28f : 36f) : 0f);
            if (shown || now < affordCard)
            {
                if (open != 0) Nudge(tab[0]);
                else if (affordKind >= 0 && affordKind < decks[0].Count) Nudge(decks[0][affordKind].el);
            }
        }

        // ---- blinking what the words name ---------------------------------------------------------

        void Nudge(VisualElement e) { if (e != null && !nudges.Contains(e)) nudges.Add(e); }

        // Once a refresh, after everything that asks for a blink has asked.
        void ApplyNudges()
        {
            bool lit = Time.unscaledTime % 0.9f < 0.5f;
            foreach (var e in nudged) if (!nudges.Contains(e)) { e.EnableInClassList("nudge", false); e.EnableInClassList("nudge-on", false); }
            foreach (var e in nudges) { e.EnableInClassList("nudge", true); e.EnableInClassList("nudge-on", lit); }
            nudged.Clear();
            nudged.AddRange(nudges);
            nudges.Clear();
        }
    }
}
