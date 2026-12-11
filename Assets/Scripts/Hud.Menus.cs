using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Horde
{
    // The screens that stop play: title and service record, the draft, pause, and the end of a run. And the
    // instruments of the AC-130's gunner, which take the place of everything else while it is on station.
    public partial class Hud
    {
        static readonly string[] Ranks = { "STANDARD", "RARE", "ELITE", "BARGAIN" };
        static readonly Color[] RankInk = { new Color(0.66f, 0.66f, 0.62f), new Color(0.48f, 0.71f, 0.97f), new Color(1f, 0.74f, 0.32f), new Color(0.95f, 0.40f, 0.32f) };
        // Every key RtsController.Keys handles is here (but the two test keys, F9 and F10), and I, which the HUD reads.
        static readonly string[][] MouseKeys =
        {
            new[] { "TROOPS", "Click", "pick a squad", "Drag", "pick everyone in the box", "Right-click", "send them there", "Right-click building", "put them on its roof", "Right-drag", "form a line", "F", "pick everyone", "C", "pick idle troops and go to them", "X   G", "stop   fall back", "Shift+1 to 9", "keep those picked as a group", "Alt+1 to 9", "pick that group (twice: go to it)" },
            new[] { "BUY AND BUILD", "R   B   V", "recruit, build, support", "1 to 0   -   =", "take a card (1 2 3 in a draft)", "Right-click   Esc", "put it away", "Z", "undo what you built", "Click a wall or gun", "repair, improve, remove", "Delete", "remove the picked wall or gun", "Click your building", "its card: train, research, add-on", "Right-click a troop's button", "keep training that troop", "`  (left of 1)", "next building with nothing to train", "Y", "tech tree: what each building unlocks" },
            new[] { "VIEW AND TIME", "W A S D", "move the view", "Middle-drag", "pull the ground along", "Wheel", "zoom", "Q   E", "turn", "H", "back to the post", "Space", "call the next wave", "L", "game speed", "P", "pause (Esc too, with nothing open)", "Tab   T", "street view   see through", "I", "this run's stats" }
        };
        static readonly string[][] TouchKeys =
        {
            new[] { "TROOPS", "Tap a soldier", "pick his squad (again: only him)", "Tap twice", "every one of his kind", "ALL   IDLE", "everyone, or those doing nothing", "Tap the ground", "send them there", "Drag from a soldier", "send them with an arrow", "Tap a building", "put them on its roof", "Hold a soldier", "add or take away his squad", "Hold the ground, drag", "pick everyone in the box", "LINE UP, then drag", "form a line", "+ GROUP", "keep those picked as a group" },
            new[] { "BUY AND BUILD", "RECRUIT   BUILD   SUPPORT", "the cards", "Drag", "draw a wall", "Tap a wall or gun", "repair, improve, remove", "Tap your building", "its card: train, research, add-on", "REPEAT", "keeps training the last troop", "Hold any button", "what it is and does", "TECH", "what each building unlocks" },
            new[] { "VIEW", "Drag", "move", "Two fingers", "zoom and turn", "The arrow on the map", "face north again", "Tap the map", "jump there", "CALL NOW", "the next wave, for supply" }
        };

        // A screen of choices down the left and one page at a time on the right. The arrow keys and Enter work it.
        class Menu
        {
            public VisualElement root, list;
            public Plate body;
            public readonly List<Btn> items = new List<Btn>();
            public readonly List<VisualElement> pages = new List<VisualElement>();
            public readonly List<Action> acts = new List<Action>();
            public int at = -1, open = -1;
            // Each two-press item's way to take its question back (Risky).
            public readonly List<Action> risky = new List<Action>();
        }

        Menu titleMenu, pauseMenu, endMenu;
        Btn endAgain;
        VisualElement titleRoot, pauseRoot, endRoot, draftRoot;
        Label bestText;
        readonly List<Action> shown = new List<Action>();
        readonly List<VisualElement> keyLists = new List<VisualElement>();

        Menu NewMenu(string classes)
        {
            var m = new Menu();
            m.root = Ui.Box(root, "fill menu " + classes);
            m.root.pickingMode = PickingMode.Position;
            var frame = Ui.Box(m.root, "menu-frame");
            m.list = Ui.Box(frame, "menu-list");
            m.body = Ui.Plate(frame, "menu-body");
            return m;
        }

        Btn Item(Menu m, string label, string classes, Action act, VisualElement page = null)
        {
            int k = m.items.Count;
            Btn b = null;
            Action go = () =>
            {
                game.sfx.Ui(game.sfx.click, 0.6f);
                m.at = k;
                foreach (var r in m.risky) r();
                if (page != null) OpenPage(m, k);
                else act();
                Light(m);
            };
            b = Ui.Button(m.list, label, "menu-item " + classes, go);
            m.items.Add(b);
            m.pages.Add(page);
            m.acts.Add(go);
            if (page != null) { m.body.Add(page); Ui.Show(page, false); }
            return b;
        }

        // The ones that throw something away ask once more (in their own words, when there is more to say than SURE?).
        // The question stands for a while, so the second press counts whether it comes at once or after a pause, a
        // look at the page or the pointer gone and back; pressing another item takes it back.
        const float RiskyFor = 8f;
        Btn Risky(Menu m, string label, Action act, Func<string> ask = null)
        {
            float asked = -99f;
            Btn b = null;
            int k = m.items.Count;
            b = Item(m, label, "", () =>
            {
                if (Time.unscaledTime - asked < RiskyFor) { asked = -99f; b.label.text = label; act(); return; }
                float at = asked = Time.unscaledTime;
                b.label.text = ask != null ? ask() : "SURE?";
                b.schedule.Execute(() => { if (asked == at) { asked = -99f; b.label.text = label; } }).StartingIn((long)(RiskyFor * 1000f));
            });
            // Another item pressed: the question is taken back.
            m.risky.Add(() => { if (asked > -99f && m.at != k) { asked = -99f; b.label.text = label; } });
            return b;
        }

        void OpenPage(Menu m, int k)
        {
            for (int i = 0; i < m.pages.Count; i++) if (m.pages[i] != null) Ui.Show(m.pages[i], i == k);
            m.open = k;
            Ui.Show(m.body, k >= 0 && m.pages[k] != null);
            Refill();
            Light(m);
        }

        void Light(Menu m)
        {
            for (int i = 0; i < m.items.Count; i++)
            {
                m.items[i].EnableInClassList("open", i == m.open && m.pages[i] != null);
                m.items[i].EnableInClassList("at", i == m.at && !Ui.Touch);
            }
        }

        // ---- pages -----------------------------------------------------------------------------

        VisualElement Page(string title, out Label side)
        {
            var p = Ui.Box(null, "page");
            var head = Ui.Box(p, "page-head");
            Ui.Text(head, title, "page-title name");
            side = Ui.Text(head, "", "page-side name amber");
            return p;
        }

        VisualElement RunPage()
        {
            var p = Page("THIS RUN", out Label side);
            var sl = new Slide(false, true);
            sl.AddToClassList("page-slide");
            p.Add(sl);
            var body = Ui.Text(sl.inner, "", "run-stats");
            body.enableRichText = true;
            shown.Add(() =>
            {
                Ui.Set(side, "WAVE " + game.wave);
                Ui.Set(body, RunText(true));
            });
            return p;
        }

        // Every stat that differs from the start, then every card taken.
        string RunText(bool cards)
        {
            var sb = new System.Text.StringBuilder();
            if (cards)
                sb.Append("<color=#A8A496>Wave</color>  ").Append(game.wave).Append("     <color=#A8A496>Score</color>  ").Append(game.Score().ToString("N0")).Append(" x").Append(game.mult)
                  .Append("     <color=#A8A496>Kills</color>  ").Append(game.horde.kills.ToString("N0"))
                  .Append("     <color=#A8A496>Force</color>  ").Append(game.Population).Append(" / ").Append(game.PopCap).Append("\n\n");
            else sb.Append("<color=#F0AC42>RUN STATS</color>   <color=#A8A496>I hides</color>\n");
            int n = 0;
            foreach (var st in game.up.Stats())
            {
                if (!st.changed) continue;
                n++;
                sb.Append(st.name).Append("   <color=").Append(st.good ? "#92BE6A" : "#E85842").Append(">").Append(st.value).Append("</color>\n");
            }
            if (n == 0) sb.Append("<color=#A8A496>No changes yet. Upgrades come after each wave.</color>\n");
            if (cards && game.up.list.Count > 0)
            {
                sb.Append("\n<color=#F0AC42>CARDS TAKEN</color>\n");
                var seen = new Dictionary<string, int>();
                foreach (var c in game.up.list) seen[c] = seen.TryGetValue(c, out int k) ? k + 1 : 1;
                foreach (var kv in seen) sb.Append(kv.Key).Append(kv.Value > 1 ? "  x" + kv.Value : "").Append("\n");
            }
            return sb.ToString();
        }

        VisualElement HowTo()
        {
            var p = Page("HOW TO PLAY", out _);
            var s = new Slide(false, true);
            s.AddToClassList("page-slide");
            p.Add(s);
            // The goal before the keys, scrolling with them: what ends the run and where the threat comes from.
            Ui.Text(s.inner, "Keep the Command Post standing: the run ends when it falls. Waves come from the red marks, bigger and tougher each time. Kills pay supply for troops, walls and buildings.", "page-note dim");
            var box = Ui.Box(s.inner, "keys");
            keyLists.Add(box);
            // Filled at the next Refill: the title's page and the pause menu's each have a list (the second one was
            // made after the first fill and stayed empty).
            keysDone = false;
            return p;
        }

        VisualElement Upgrades()
        {
            var p = Page("UPGRADES", out Label purse);
            Ui.Text(p, "Bought with commendations, which every run earns. Kept for good.", "page-note dim");
            var s = new Slide(false, true);
            s.AddToClassList("page-slide");
            p.Add(s);
            var grid = Ui.Box(s.inner, "perk-grid");
            foreach (var perk in Meta.Perks)
            {
                var k = perk;
                var card = Ui.Plate(grid, "perk-card");
                Ui.Text(card, k.name, "perk-name name");
                Ui.Text(card, k.text, "perk-text dim");
                var pips = Ui.Box(card, "perk-pips");
                var dots = new VisualElement[k.max];
                for (int i = 0; i < k.max; i++) dots[i] = Ui.Box(pips, "pip");
                var buy = Ui.Button(card, " ", "perk-buy", () =>
                {
                    game.sfx.Ui(Meta.Buy(k) ? game.sfx.buy : game.sfx.deny, 0.7f);
                    Refill();
                });
                shown.Add(() =>
                {
                    bool can = !k.Full && Meta.Purse >= k.Cost;
                    for (int i = 0; i < k.max; i++) dots[i].EnableInClassList("on", i < k.Rank);
                    Ui.Set(buy.label, k.Full ? "COMPLETE" : can ? "BUY   " + k.Cost : "COSTS   " + k.Cost);
                    buy.EnableInClassList("go", can);
                    buy.EnableInClassList("off", !can);
                });
            }
            shown.Add(() => Ui.Set(purse, Meta.Purse + (Meta.Purse == 1 ? " commendation" : " commendations")));
            return p;
        }

        VisualElement Choice(VisualElement p, string name, string[] options, Func<int> now, Action<int> set)
        {
            var row = Ui.Box(p, "set-row");
            Ui.Text(row, name, "set-name");
            var box = Ui.Box(row, "set-options");
            var b = new Btn[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int k = i;
                // Written out at once: a browser tab closed or reloaded straight after would otherwise lose the choice.
                b[i] = Ui.Button(box, options[i], "set-option", () => { game.sfx.Ui(game.sfx.click, 0.6f); set(k); PlayerPrefs.Save(); Refill(); });
            }
            shown.Add(() => { int n = now(); for (int i = 0; i < b.Length; i++) b[i].EnableInClassList("on", i == n); });
            return row;
        }

        VisualElement SettingsPage()
        {
            var p = Page("SETTINGS", out _);
            Choice(p, "Sound", new[] { "OFF", "LOW", "MEDIUM", "FULL" }, () => Mathf.RoundToInt(Sfx.Master * 3f), k =>
            {
                Sfx.Master = k / 3f;
                PlayerPrefs.SetFloat("volume", Sfx.Master);
            });
            Choice(p, "Music", new[] { "OFF", "LOW", "MEDIUM", "FULL" }, () => Mathf.RoundToInt(Music.Volume * 3f), k => { Music.Volume = k / 3f; PlayerPrefs.SetFloat(Music.Pref, Music.Volume); });
            Choice(p, "Graphics", new[] { "AUTO", "HIGH", "MEDIUM", "LOW" }, () => Ui.Graphics, Ui.SetGraphics);
            Choice(p, "Goals and tips", new[] { "OFF", "ON" }, () => PlayerPrefs.GetInt("nextline", 1), k => PlayerPrefs.SetInt("nextline", k));
            Choice(p, "Opening film", new[] { "FIRST RUN ONLY", "EVERY RUN" }, () => PlayerPrefs.GetInt("intro", 0), k => { PlayerPrefs.SetInt("intro", k); if (k == 1) PlayerPrefs.SetInt("introSeen", 0); });
            // On a phone the interface is sized to the screen, so this does nothing there and is not shown.
            var size = Choice(p, "Interface size", new[] { "SMALL", "NORMAL", "LARGE" }, () => Ui.SizeChoice, Ui.SetSize);
            // A phone has no T or Tab: seeing inside buildings and the street view are switched here.
            var cut = Choice(p, "Cut roofs away", new[] { "OFF", "ON" }, () => game.cutawayAll ? 1 : 0, k => game.cutawayAll = k == 1);
            var street = Choice(p, "Street view", new[] { "OFF", "ON" }, () => game.rig.street ? 1 : 0, k => { if (game.rig.street != (k == 1)) game.rig.ToggleStreet(); });
            shown.Add(() => { Ui.Show(size, !Ui.Compact); Ui.Show(cut, Ui.Touch); Ui.Show(street, Ui.Touch); });
            if (Ui.CanFullscreen) Choice(p, "Full screen", new[] { "TURN ON OR OFF" }, () => -1, k => Ui.Fullscreen());
            return p;
        }

        bool keysTouch, keysDone;

        void Refill()
        {
            foreach (var s in shown) s();
            if (bestText != null) Ui.Set(bestText, Meta.BestWave > 0 ? "Best so far: wave " + Meta.BestWave : "");
            if (keysDone && keysTouch == Ui.Touch) return;
            keysDone = true;
            keysTouch = Ui.Touch;
            foreach (var box in keyLists)
            {
                box.Clear();
                foreach (var group in Ui.Touch ? TouchKeys : MouseKeys)
                {
                    var col = Ui.Box(box, "key-col");
                    Ui.Text(col, group[0], "key-head name amber");
                    for (int i = 1; i + 1 < group.Length; i += 2)
                    {
                        var row = Ui.Box(col, "key-row");
                        Ui.Text(row, group[i], "key-k");
                        Ui.Text(row, group[i + 1], "key-t dim");
                    }
                }
            }
        }

        void BuildTitle()
        {
            titleMenu = NewMenu("title");
            titleRoot = titleMenu.root;
            var side = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) side.SetPixel(x, 0, new Color(0.012f, 0.012f, 0.012f, Mathf.SmoothStep(0.92f, 0.25f, x / 63f)));
            side.Apply();
            titleRoot.style.backgroundImage = side;
            Ui.Text(titleMenu.list, "HORDE.EXE", "logo display");
            Ui.Text(titleMenu.list, "Hold the cordon. They do not stop coming.", "tag dim");
            Item(titleMenu, "PLAY", "go", Deploy);
            // The page's own screens, where there is a page to show them (the browser build with its scripts).
            if (Game.HasPage)
            {
                // Seven items: on a phone held sideways the column is pressed together to fit (Hud.uss .long).
                titleMenu.list.AddToClassList("long");
                Item(titleMenu, "RANKED", "", () => Game.Menu("ranked"));
                Item(titleMenu, "CO-OP", "", () => Game.Menu("coop"));
                Item(titleMenu, "LEADERBOARD", "", () => Game.Menu("board"));
            }
            int upgrades = titleMenu.items.Count;
            Item(titleMenu, "UPGRADES", "", null, Upgrades());
            Item(titleMenu, "HOW TO PLAY", "", null, HowTo());
            Item(titleMenu, "SETTINGS", "", null, SettingsPage());
            bestText = Ui.Text(titleMenu.list, "", "best dim");
            OpenPage(titleMenu, upgrades + (PlayerPrefs.GetInt("coached", 0) == 0 && Meta.BestWave == 0 ? 1 : 0));
            titleMenu.at = 0;
            Light(titleMenu);
            DressTitle();
        }

        void Deploy()
        {
            // A phone gives the game its whole screen, if it will.
            if (Ui.Touch && Ui.CanFullscreen && !Screen.fullScreen && Application.platform == RuntimePlatform.WebGLPlayer) Ui.Fullscreen();
            game.StartRun();
        }

        // ---- the draft -----------------------------------------------------------------------

        class OfferCard { public Btn el; public VisualElement edge, icon; public Label change, rank, name, text; }
        readonly OfferCard[] offerCards = new OfferCard[3];
        Btn rerollBtn;
        Label draftSub;
        // The draft opens by itself after a wave, often under a finger about to tap the ground or a digit on its way
        // down to train a man: its cards and keys wait a moment, from when these three cards went up.
        float draftAt = -10f;
        const float DraftGuard = 0.8f;
        List<Upgrades.Offer> draftFor;

        // The cards on screen are the ones on offer, and have been up long enough to have been read.
        public bool DraftReady { get { return Ui.Shown(draftRoot) && draftFor == game.offers && (takenFor != game.offers || game.Tick > takenTick + (game.mode == Mode.Coop ? 60 : 0)) && Time.unscaledTime - draftAt >= DraftGuard; } }

        // A digit that was down before the cards were ready puts the moment off: keys pressed to train do not pick.
        public void DraftHold(float s) { draftAt = Mathf.Max(draftAt, Time.unscaledTime + s - DraftGuard); }

        void BuildDraft()
        {
            draftRoot = Ui.Box(root, "fill draft");
            draftRoot.pickingMode = PickingMode.Position;
            Ui.Text(draftRoot, "CHOOSE AN UPGRADE", "draft-title display");
            draftSub = Ui.Text(draftRoot, "", "draft-sub dim");
            var row = Ui.Box(draftRoot, "offers");
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var c = new OfferCard();
                // A card is taken only by a press that began on it after the wait and stayed put: not by a finger that
                // was already coming down when the draft opened, nor by a drag that happens to end where it began.
                float pressT = -10f;
                Vector2 pressAt = Vector2.zero;
                bool slid = false;
                c.el = Ui.Button(row, "", "offer", () =>
                {
                    if (!DraftReady || pressT < draftAt + DraftGuard || slid) return;
                    Take(k);
                });
                c.el.RegisterCallback<PointerDownEvent>(e => { pressT = Time.unscaledTime; pressAt = e.position; slid = false; }, TrickleDown.TrickleDown);
                c.el.RegisterCallback<PointerMoveEvent>(e => { if (((Vector2)e.position - pressAt).sqrMagnitude > 12f * 12f) slid = true; }, TrickleDown.TrickleDown);
                c.edge = Ui.Box(c.el, "offer-edge");
                Ui.Text(c.el, (i + 1).ToString(), "offer-key name dim");
                c.icon = Ui.Icon(c.el, null, "offer-icon");
                c.rank = Ui.Text(c.el, "", "offer-rank");
                c.name = Ui.Text(c.el, "", "offer-name name");
                c.text = Ui.Text(c.el, "", "offer-text dim");
                c.change = Ui.Text(c.el, "", "offer-change");
                offerCards[i] = c;
            }
            var foot = Ui.Box(draftRoot, "draft-foot");
            rerollBtn = Ui.Button(foot, " ", "", () =>
            {
                if (!DraftReady || !Mine()) return;
                if (game.supply < game.RerollPrice) { game.sfx.Ui(game.sfx.deny, 0.5f); Toast("Not enough supply"); return; }
                game.Do(game.mode == Mode.Coop ? new Order(Op.Reroll, game.offersDrawn) : new Order(Op.Reroll));
                Sent();
            });
            Ui.Button(foot, "DECIDE LATER", "", () => { game.Do(Op.Later); game.OpenDraft(false); AfterDraft(); });
            Ui.Show(draftRoot, false);
        }

        // A card is taken by an order, which runs at the next tick: until the cards change, no second press counts
        // (one would take a card from the next draft owed). An order that ran and changed nothing (new cards the
        // supply no longer covered) lets go once its tick has passed: in co-op, where it comes back through the relay,
        // two seconds of ticks later.
        List<Upgrades.Offer> takenFor;
        int takenTick;

        void Sent() { takenFor = game.offers; takenTick = game.Tick; }

        public void Take(int k)
        {
            if (!DraftReady || !Mine() || k >= game.offers.Count) return;
            // In co-op the press names the cards it saw (Game.Apply): another player's take or reroll may land first.
            game.Do(game.mode == Mode.Coop ? new Order(Op.Take, k, game.offersDrawn) : new Order(Op.Take, k));
            Sent();
        }

        // In co-op the cards go round the players: someone else's are shown, not taken.
        bool Mine()
        {
            if (game.MayTake) return true;
            game.sfx.Ui(game.sfx.deny, 0.5f);
            Toast(game.DraftNote());
            return false;
        }

        void AfterDraft()
        {
            ShowDraft(game.Drafting);
            refresh = 0;
        }

        void ShowDraft(bool on)
        {
            // The wait starts again for every new set of three: the next draft owed, or new cards bought.
            if (on && (!Ui.Shown(draftRoot) || draftFor != game.offers)) draftAt = Time.unscaledTime;
            draftFor = on ? game.offers : null;
            Ui.Show(draftRoot, on);
            // In co-op the fight goes on behind the cards: a lighter shade.
            draftRoot.EnableInClassList("coop", game.mode == Mode.Coop);
            if (!on) return;
            draftSub.text = (game.DraftNote() ?? "The fight waits while you choose.") + (game.offersOwed > 1 ? "  " + game.offersOwed + " to take." : "");
            for (int i = 0; i < 3; i++)
            {
                var c = offerCards[i];
                bool has = i < game.offers.Count;
                Ui.Show(c.el, has);
                if (!has) continue;
                var o = game.offers[i];
                c.name.text = o.name;
                c.text.text = o.text;
                var ch = game.up.Preview(o);
                c.change.text = string.Join("\n", ch);
                Ui.Show(c.change, ch.Count > 0);
                int had = game.up.Count(o.name);
                if (had > 0) c.name.text = o.name + "  " + new string('I', had + 1);
                c.rank.text = Ranks[o.rare];
                c.rank.style.color = RankInk[o.rare];
                c.edge.style.backgroundColor = RankInk[o.rare];
                c.name.style.color = o.rare == 0 ? Bone : RankInk[o.rare];
                c.icon.style.backgroundImage = icons[Mathf.Clamp(o.icon, 0, icons.Length - 1)];
            }
            rerollBtn.label.text = game.RerollPrice == 0 ? "NEW CARDS   FREE" : "NEW CARDS   " + game.RerollPrice;
            rerollBtn.EnableInClassList("off", game.supply < game.RerollPrice);
        }

        // ---- pause and end -------------------------------------------------------------------

        void BuildPause()
        {
            Sfx.Master = PlayerPrefs.GetFloat("volume", Sfx.Master);
            pauseMenu = NewMenu("pause");
            pauseRoot = pauseMenu.root;
            pausedTitle = Ui.Text(pauseMenu.list, "PAUSED", "menu-title display");
            pausedNote = Ui.Text(pauseMenu.list, "", "tag dim");
            Item(pauseMenu, "RESUME", "go", () => game.AskPause());
            Item(pauseMenu, "THIS RUN", "", null, RunPage());
            Item(pauseMenu, "HOW TO PLAY", "", null, HowTo());
            Item(pauseMenu, "SETTINGS", "", null, SettingsPage());
            // Leaving a run keeps what it has earned so far: the second press says how much, and banks it on the way out.
            Func<string> keeps = () => { int n = Meta.Worth(game); return n > 0 ? "SURE? +" + n + " EARNED" : "SURE?"; };
            // Restart: the run is left as QUIT leaves it, and a new one starts. A ranked run is ended and reported as a
            // quit, marked again so the page asks for a new ticket itself.
            againBtn = Risky(pauseMenu, Tx("RESTART RUN"), () =>
            {
                if (game.mode == Mode.Ranked) { game.again = true; game.LeaveRun(); return; }
                game.Bank();
                Game.Again = true;
                StartCoroutine(FadeThen(() => game.Restart()));
            }, () => game.mode == Mode.Ranked ? "SURE?" : keeps());
            // A ranked run ends where it stands (its result goes to the server); co-op leaves the match.
            Risky(pauseMenu, "QUIT TO TITLE", () => { if (game.LeaveRun()) return; game.Bank(); StartCoroutine(FadeThen(() => game.Restart())); }, keeps);
            OpenPage(pauseMenu, 1);
            pauseMenu.at = 0;
            Light(pauseMenu);
        }

        Label pausedTitle, pausedNote;
        Btn againBtn;

        // Ranked: the real time the run has stood still, against what the server allows. Co-op and ranked cannot start again.
        void UpdatePause()
        {
            bool ranked = game.mode == Mode.Ranked;
            Ui.Show(againBtn, game.mode == Mode.Solo || game.mode == Mode.Ranked);
            // Ranked has its note as well as every item: on a phone the column is pressed together to fit.
            pauseMenu.list.EnableInClassList("long", ranked);
            Ui.Show(pausedNote, ranked || game.mode == Mode.Coop);
            if (ranked)
            {
                int t = Mathf.FloorToInt(game.pausedFor);
                Ui.Set(pausedNote, "RANKED   ·   stood still " + t / 60 + ":" + (t % 60).ToString("00") + " of " + (int)(Game.PauseAllowed / 60) + ":00   ·   QUIT ends the run here");
            }
            else if (game.mode == Mode.Coop) Ui.Set(pausedNote, "CO-OP   ·   paused for everyone   ·   QUIT leaves the match");
        }

        // ---- co-op: who is in the match, and a mark while the others' orders are awaited -----------------
        Label rosterText, waitText;

        public void Roster(string text)
        {
            if (root == null) return;
            if (rosterText == null)
            {
                rosterText = Ui.Text(root, "", "name sh");
                rosterText.pickingMode = PickingMode.Ignore;
                rosterText.style.position = Position.Absolute;
                rosterText.style.left = 14;
                rosterText.style.top = 96;
                rosterText.style.fontSize = 13;
                rosterText.style.color = Bone;
            }
            Ui.Set(rosterText, text);
            Ui.Show(rosterText, !string.IsNullOrEmpty(text));
        }

        public void Waiting(bool on)
        {
            if (root == null || waitText == null && !on) return;
            if (waitText == null)
            {
                waitText = Ui.Text(root, "WAITING FOR THE OTHER PLAYER", "name sh");
                waitText.pickingMode = PickingMode.Ignore;
                waitText.style.position = Position.Absolute;
                waitText.style.right = 14;
                waitText.style.bottom = 150;
                waitText.style.fontSize = 14;
                waitText.style.color = Amber;
            }
            Ui.Show(waitText, on);
        }

        Label endTitle, endCause, endReach, endBest, taken, ledger, scoreParts;
        readonly Label[] stat = new Label[5];
        // The end screen takes no press and no Enter for its first moment: the click that was meant for the fight as the
        // post fell must not start the next run.
        const float EndWait = 0.8f;
        float endShown = -9f;
        bool endWaiting;

        void BuildEnd()
        {
            endRoot = Ui.Box(root, "fill menu end");
            endRoot.pickingMode = PickingMode.Position;
            // Everything to read sits on one dark plate, so it is legible whatever the scene behind is doing.
            var plate = Ui.Plate(endRoot, "end-plate");
            endTitle = Ui.Text(plate, "", "menu-title display");
            // Why it ended, then how far it got against the best: the same wave number the title screen keeps.
            endCause = Ui.Text(plate, "", "end-cause");
            var reach = Ui.Box(plate, "end-reach-row");
            endReach = Ui.Text(reach, "", "end-reach name amber");
            endBest = Ui.Text(reach, "", "end-best name");
            var row = Ui.Box(plate, "stats");
            string[] names = { "SCORE", "HOSTILES DOWN", "TROOPS LOST", "TIME", "COMMENDATIONS" };
            for (int i = 0; i < stat.Length; i++)
            {
                var s = Ui.Box(row, "stat");
                stat[i] = Ui.Text(s, "", "stat-n name amber");
                Ui.Text(s, names[i], "stat-l dim");
            }
            // The cards taken and the ledger slide when they are long, so the buttons stay on the screen.
            var list = new Slide(false, true);
            list.AddToClassList("end-slide");
            plate.Add(list);
            list.inner.style.alignItems = Align.Center;
            // Where the score came from, part by part.
            scoreParts = Ui.Text(list.inner, "", "taken");
            taken = Ui.Text(list.inner, "", "taken dim");
            ledger = Ui.Text(list.inner, "", "ledger dim");
            endMenu = new Menu { root = endRoot, list = Ui.Box(endRoot, "end-btns"), body = new Plate() };
            // After a ranked run, again means a new ticket from the page; after co-op, back to the match's room. Only a
            // solo run starts the next one here.
            endAgain = Item(endMenu, "PLAY AGAIN", "go", () =>
            {
                if (game.mode == Mode.Ranked) Game.Menu("ranked");
                else if (game.mode == Mode.Coop) Game.Menu("coop");
                else { Game.Again = true; StartCoroutine(FadeThen(() => game.Restart())); }
            });
            Item(endMenu, "UPGRADES AND TITLE", "", () => StartCoroutine(FadeThen(() => game.Restart())));
            endMenu.at = 0;
        }

        // The post has fallen and the field is watched a moment before the panel (Game.DrawFinale): the fight's own
        // controls and marks go now, and the end menu's keys wait until ShowEnd.
        public void EndComing()
        {
            stateOn = false;
            ShowHud(false);
            endShown = float.MaxValue;
        }

        public void ShowEnd(bool won)
        {
            endTitle.text = won ? "CORDON HELD" : "CORDON LOST";
            endAgain.label.text = game.mode == Mode.Ranked ? "RANKED AGAIN" : game.mode == Mode.Coop ? "CO-OP ROOM" : "PLAY AGAIN";
            endTitle.style.color = won ? Amber : Red;
            Ui.Set(endCause, game.endCause);
            Ui.Show(endCause, game.endCause.Length > 0);
            endReach.text = game.wave > 0 ? "REACHED WAVE " + game.wave : "FELL BEFORE WAVE 1";
            bool best = Meta.BestWave > game.bestBefore;
            endBest.text = best ? "NEW BEST" : game.bestBefore > 0 ? "best: wave " + game.bestBefore : "";
            endBest.style.color = best ? Green : Dim;
            stat[0].text = game.Score().ToString("N0");
            stat[1].text = game.horde.kills.ToString("N0");
            stat[2].text = game.lost.ToString();
            stat[3].text = (int)(game.elapsed / 60) + ":" + ((int)(game.elapsed % 60)).ToString("00");
            stat[4].text = "+" + game.earned;
            scoreParts.text = game.ScoreBreakdown();
            taken.text = game.up.list.Count > 0 ? "UPGRADES TAKEN:   " + string.Join("   ", game.up.list) : "";
            // Where the supply came from and went: in minus out is what is left on the counter.
            ledger.text = game.ledger.Summary() + "\nUNSPENT " + game.supply.ToString("N0") + "      CITY SEED " + game.seed;
            endShown = Time.unscaledTime;
            endMenu.at = 0;
            Light(endMenu);
            OnStateChanged();
            StartCoroutine(Pulse(flash, won ? Amber : Red, 0.55f, 0.3f));
            StartCoroutine(Ease.Tween(0.4f, k => endTitle.style.scale = new Scale(Vector2.one * Mathf.Max(0.01f, k)), Ease.OutBack));
            // Faded in over the fallen post rather than cut to.
            endRoot.style.opacity = 0f;
            StartCoroutine(Ease.Tween(0.6f, k => endRoot.style.opacity = k, Ease.OutCubic));
        }

        void UpdateMenus()
        {
            var s = game.state;
            var m = s == GameState.Title ? titleMenu : s == GameState.Paused ? pauseMenu : s == GameState.Ended ? endMenu : null;
            if (s == GameState.Paused) UpdatePause();
            if (m == null || WebWarm.Busy || Game.Covered) return;
            if (s == GameState.Ended)
            {
                // Its buttons are dead, and look it, until the screen has been up a moment; Enter waits with them.
                bool wait = Time.unscaledTime - endShown < EndWait;
                if (wait != endWaiting) { endWaiting = wait; foreach (var b in endMenu.items) b.SetEnabled(!wait); }
                if (wait) return;
            }
            if (keysTouch != Ui.Touch) { Refill(); Light(m); }
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return;
            int step = (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            if (step != 0)
            {
                m.at = (m.at + step + m.items.Count) % m.items.Count;
                // Pages open as they are passed over, so nothing is hidden behind a choice.
                if (m.pages[m.at] != null) OpenPage(m, m.at);
                Light(m);
                game.sfx.Ui(game.sfx.click, 0.3f, 1.2f);
            }
            else if ((k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) && m.at >= 0) m.acts[m.at]();
        }

        // ---- the gunner's screen -------------------------------------------------------------

        VisualElement sight, spTape, spFire, spZoomNow, spZoomLens;
        Label spMode, spTime, spKills, spData, spVoice, spDanger, spHelp, spPost;
        Btn spLeave;
        readonly Label[] spTapeT = new Label[9];
        readonly Btn[] spGun = new Btn[3];
        readonly Label[] spGunName = new Label[3], spGunLeft = new Label[3];
        readonly VisualElement[] spGunBar = new VisualElement[3];
        public Action<int> onGun;
        public Action onSwap, onLeave;

        void BuildSight()
        {
            sight = Ui.Box(root, "fill sp");
            for (int i = 0; i < 4; i++)
            {
                var f = Ui.Box(sight, "sp-frame");
                bool r = i % 2 == 1, b = i > 1;
                if (r) { f.style.right = 24; f.style.borderRightWidth = 2; } else { f.style.left = 24; f.style.borderLeftWidth = 2; }
                if (b) { f.style.bottom = 20; f.style.borderBottomWidth = 2; } else { f.style.top = 20; f.style.borderTopWidth = 2; }
            }
            spTape = Ui.Box(sight, "sp-tape");
            for (int i = 0; i < 9; i++) spTapeT[i] = Ui.Text(spTape, "", "sp-tape-t sh");
            Ui.Box(spTape, "sp-notch");
            spMode = Ui.Text(sight, "", "sp-mode sh");
            var right = Ui.Box(sight, "sp-right");
            spTime = Ui.Text(right, "", "sp-time sh");
            spKills = Ui.Text(right, "", "sp-kills sh");
            var tools = Ui.Box(sight, "sp-tools");
            Ui.Button(tools, "HOT / COLD", "", () => { if (onSwap != null) onSwap(); });
            // LEAVE asks once (the gunner's own code: the label reads SURE? while it waits for the second press).
            spLeave = Ui.Button(tools, "LEAVE", "", () => { if (onLeave != null) onLeave(); });
            var spPause = Ui.Button(tools, "", "sp-pause", () => game.AskPause());
            spPause.Add(new Glyph("pause", 16) { ink = Color.white });
            spData = Ui.Text(sight, "", "sp-data sh");
            // The zoom bar: narrow at the top, wide at the bottom; the mark is the gun in hand's narrowest useful lens.
            var zoom = Ui.Box(sight, "sp-zoom");
            Ui.Text(zoom, "ZOOM", "sp-zoom-t sh");
            var track = Ui.Box(zoom, "sp-zoom-track");
            spZoomLens = Ui.Box(track, "sp-zoom-lens");
            spZoomNow = Ui.Box(track, "sp-zoom-now");
            var guns = Ui.Box(sight, "sp-guns");
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                spGun[i] = Ui.Button(guns, "", "sp-gun", () => { if (onGun != null) onGun(k); });
                var row = Ui.Box(spGun[i], "sp-gun-row");
                spGunName[i] = Ui.Text(row, "", "sp-gun-t sh");
                spGunLeft[i] = Ui.Text(row, "", "sp-gun-t sh");
                spGunBar[i] = Ui.Box(Ui.Box(spGun[i], "sp-gun-back"), "sp-gun-bar");
            }
            spVoice = Ui.Text(sight, "", "sp-voice sh");
            spHelp = Ui.Text(sight, "Hold left mouse: fire     1 2 3: gun     Wheel: zoom     W A S D or screen edge: move     T: hot / cold     P: pause     Esc: leave", "sp-help sh");
            spDanger = Ui.Text(sight, "DANGER CLOSE", "sp-danger sh");
            // The field's alarms are not drawn up here: the one that ends the run is.
            spPost = Ui.Text(sight, "COMMAND POST UNDER ATTACK", "sp-post sh");
            spFire = Ui.Box(sight, "sp-fire");
            spFire.pickingMode = PickingMode.Position;
            spFire.name = "sp-fire";
            Ui.Text(spFire, "FIRE", "sp-fire-t");
            Ui.Show(sight, false);
        }

        // Every menu keeps clear of a notch and the home bar; its backdrop still runs to the screen's edge.
        void RelayoutMenus()
        {
            var s = Ui.Safe;
            foreach (var r in new[] { titleRoot, pauseRoot, endRoot, draftRoot })
            {
                if (r == null) continue;
                r.style.paddingLeft = s.x;
                r.style.paddingRight = s.y;
                r.style.paddingTop = s.z;
                r.style.paddingBottom = s.w;
            }
            // On a phone a page slides inside the safe canvas less 24, its title and the plate's edges.
            float tall = Ui.Size.y - s.z - s.w - 84f;
            root.Query<Slide>(className: "page-slide").ForEach(sl =>
            {
                if (Ui.Compact) sl.style.maxHeight = Mathf.Max(120f, tall);
                else sl.style.maxHeight = StyleKeyword.Null;
            });
        }

        void RelayoutSight()
        {
            var s = Ui.Safe;
            sight.style.left = s.x;
            sight.style.right = s.y;
            sight.style.top = s.z;
            sight.style.bottom = s.w;
        }

        public bool IsFire(VisualElement e) { return e == spFire; }

        public class SightState
        {
            public string[] name = new string[3], left = new string[3];
            public float[] fill = new float[3];
            public int pick, kills;
            public float time, head, voiceA, dangerA, zoom, lens;
            public string mode, data, voice;
            public bool firing, leaving, post;
        }

        public void ShowSight(SightState s)
        {
            Ui.Set(spMode, s.mode);
            Ui.Set(spTime, "STATION  " + Mathf.CeilToInt(s.time) + " s");
            spTime.style.opacity = s.time < 8f && Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.2f ? 0.3f : 1f;
            Ui.Set(spKills, "KILLS  " + s.kills);
            Ui.Set(spData, s.data);
            Ui.Set(spVoice, s.voice);
            spVoice.style.opacity = s.voiceA;
            spDanger.style.opacity = s.dangerA;
            spPost.style.opacity = !s.post ? 0f : Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.55f ? 1f : 0.3f;
            Ui.Set(spLeave.label, s.leaving ? "SURE?" : "LEAVE");
            spFire.EnableInClassList("down", s.firing);
            spZoomNow.style.top = Length.Percent(100f * s.zoom);
            spZoomLens.style.top = Length.Percent(100f * s.lens);
            for (int i = 0; i < 3; i++)
            {
                spGun[i].EnableInClassList("on", i == s.pick);
                Ui.Set(spGunName[i], s.name[i]);
                Ui.Set(spGunLeft[i], s.left[i]);
                spGunBar[i].style.width = Length.Percent(100f * s.fill[i]);
            }
            for (int i = 0; i < spTapeT.Length; i++)
            {
                float d = Mathf.Round(s.head / 10f) * 10f + (i - 4) * 10f;
                spTapeT[i].style.translate = new Translate((d - s.head) * (Ui.Compact ? 4f : 6f), 0);
                Ui.Set(spTapeT[i], Mathf.RoundToInt(Mathf.Repeat(d, 360f)).ToString("000"));
                spTapeT[i].style.opacity = Mathf.Clamp01(0.95f - Mathf.Abs(d - s.head) * 0.02f);
            }
        }
    }
}
