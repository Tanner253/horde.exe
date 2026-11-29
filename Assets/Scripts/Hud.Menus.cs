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
        static readonly string[] MouseKeys = { "Left click", "pick a squad", "Left drag", "pick several", "Double click", "every one of a kind", "Right click", "move, or enter a building", "Right drag", "form a line", "Shift + right", "then go there next", "W A S D / wheel", "move and zoom the view", "Q  E", "turn the view", "F", "pick everyone", "Space", "call the wave", "Shift + 1-9", "store a group", "Tab  /  T", "street view / cut away" };
        static readonly string[] TouchKeys = { "Tap", "pick a squad, then tap where to send it", "Tap a building", "send the picked squad in", "Drag", "move the view", "Two fingers", "zoom and turn", "Hold, then drag", "box, or a line with troops picked" };

        VisualElement titleRoot, pauseRoot, endRoot, draftRoot;
        Label purseText, bestText, startNote;
        readonly List<Action> recordRows = new List<Action>();
        readonly List<VisualElement> keyLists = new List<VisualElement>();

        VisualElement Keys(VisualElement parent, string classes)
        {
            var box = Ui.Box(parent, classes);
            keyLists.Add(box);
            return box;
        }

        bool keysTouch, keysCompact, keysDone;

        void FillKeys()
        {
            if (keysDone && keysTouch == Ui.Touch && keysCompact == Ui.Compact) return;
            keysDone = true;
            keysTouch = Ui.Touch;
            keysCompact = Ui.Compact;
            ShowRecord();
            var list = Ui.Touch ? TouchKeys : MouseKeys;
            for (int b = 0; b < keyLists.Count; b++)
            {
                var box = keyLists[b];
                box.Clear();
                // On the title of a small window only the first few.
                int n = b == 0 && Ui.Compact ? Mathf.Min(5, list.Length / 2) : list.Length / 2;
                if (b == 0 && !Ui.Compact) n = Mathf.Min(10, n);
                for (int i = 0; i < n; i++)
                {
                    var row = Ui.Box(box, "key-row");
                    Ui.Text(row, list[i * 2], "key-k amber");
                    Ui.Text(row, list[i * 2 + 1], "key-t grow");
                }
            }
        }

        void BuildTitle()
        {
            titleRoot = Ui.Box(root, "fill title");
            titleRoot.pickingMode = PickingMode.Position;
            var side = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) side.SetPixel(x, 0, new Color(0.012f, 0.012f, 0.012f, Mathf.Lerp(Mathf.SmoothStep(0.95f, 0.16f, x / 63f), 0.16f, 0f)));
            side.Apply();
            titleRoot.style.backgroundImage = side;
            var left = Ui.Box(titleRoot, "title-left");
            Ui.Text(left, "HORDE.EXE", "logo display");
            Ui.Text(left, "Hold the cordon. They do not stop coming.", "tag dim");
            Ui.Button(left, "DEPLOY", "deploy go", Deploy);
            bestText = Ui.Text(left, "", "best dim");
            startNote = null;
            Keys(left, "keys");

            var box = Ui.Plate(titleRoot, "record");
            var head = Ui.Box(box, "record-head");
            Ui.Text(head, "SERVICE RECORD", "record-title name");
            purseText = Ui.Text(head, "", "record-purse name amber");
            Ui.Text(box, "Commendations are earned by waves and kills, and kept for good.", "record-note dim");
            var slide = new Slide(false);
            slide.AddToClassList("perks");
            box.Add(slide);
            foreach (var perk in Meta.Perks)
            {
                var p = perk;
                var row = Ui.Button(slide.inner, "", "perk", () =>
                {
                    game.sfx.Ui(Meta.Buy(p) ? game.sfx.buy : game.sfx.deny, 0.7f);
                    ShowRecord();
                });
                var words = Ui.Box(row, "grow");
                Ui.Text(words, p.name, "perk-name name");
                Ui.Text(words, p.text, "perk-text dim");
                var end = Ui.Box(row, "perk-side");
                var pips = Ui.Box(end, "perk-pips");
                var dots = new VisualElement[p.max];
                for (int k = 0; k < p.max; k++) dots[k] = Ui.Box(pips, "pip");
                var price = Ui.Text(end, "", "perk-cost name");
                recordRows.Add(() =>
                {
                    for (int k = 0; k < p.max; k++) dots[k].EnableInClassList("on", k < p.Rank);
                    price.text = p.Full ? "FULL" : p.Cost.ToString();
                    price.style.color = p.Full ? Dim : Meta.Purse >= p.Cost ? Amber : Red;
                });
            }
            ShowRecord();
        }

        void Deploy()
        {
            game.sfx.Ui(game.sfx.click);
            // A phone gives the game its whole screen, if it will.
            if (Ui.Touch && Ui.CanFullscreen && !Screen.fullScreen && Application.platform == RuntimePlatform.WebGLPlayer) Ui.Fullscreen();
            game.StartRun();
        }

        void ShowRecord()
        {
            foreach (var r in recordRows) r();
            purseText.text = Meta.Purse.ToString();
            bestText.text = Meta.BestWave > 0 ? "Best so far: wave " + Meta.BestWave : Ui.Touch ? "" : "or press Enter";
        }

        // ---- the draft -----------------------------------------------------------------------

        class OfferCard { public Btn el; public VisualElement edge, icon; public Label rank, name, text; }
        readonly OfferCard[] offerCards = new OfferCard[3];
        Btn rerollBtn;
        Label draftSub;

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
                c.el = Ui.Button(row, "", "offer", () => { game.TakeOffer(k); AfterDraft(); });
                c.edge = Ui.Box(c.el, "offer-edge");
                Ui.Text(c.el, (i + 1).ToString(), "offer-key name dim");
                c.icon = Ui.Icon(c.el, null, "offer-icon");
                c.rank = Ui.Text(c.el, "", "offer-rank");
                c.name = Ui.Text(c.el, "", "offer-name name");
                c.text = Ui.Text(c.el, "", "offer-text dim");
                offerCards[i] = c;
            }
            var foot = Ui.Box(draftRoot, "draft-foot");
            rerollBtn = Ui.Button(foot, " ", "", () => { game.Reroll(); ShowDraft(game.Drafting); });
            Ui.Button(foot, "DECIDE LATER", "", () => { game.OpenDraft(false); AfterDraft(); });
            Ui.Show(draftRoot, false);
        }

        void AfterDraft()
        {
            ShowDraft(game.Drafting);
            refresh = 0;
        }

        void ShowDraft(bool on)
        {
            Ui.Show(draftRoot, on);
            if (!on) return;
            draftSub.text = "The fight waits while you choose." + (game.offersOwed > 1 ? "  " + game.offersOwed + " to take." : "");
            for (int i = 0; i < 3; i++)
            {
                var c = offerCards[i];
                bool has = i < game.offers.Count;
                Ui.Show(c.el, has);
                if (!has) continue;
                var o = game.offers[i];
                c.name.text = o.name;
                c.text.text = o.text;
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

        Label volText, qualText;

        void Setting(VisualElement col, string name, out Label value, Action<int> change)
        {
            var row = Ui.Box(col, "set-row");
            Ui.Text(row, name, "set-name");
            Ui.Button(row, "-", "set-btn", () => { change(-1); game.sfx.Ui(game.sfx.click); ShowSettings(); });
            value = Ui.Text(row, "", "set-val name");
            Ui.Button(row, "+", "set-btn", () => { change(1); game.sfx.Ui(game.sfx.click); ShowSettings(); });
        }

        void BuildPause()
        {
            pauseRoot = Ui.Box(root, "fill menu");
            pauseRoot.pickingMode = PickingMode.Position;
            Ui.Text(pauseRoot, "PAUSED", "menu-title display amber");
            var cols = Ui.Box(pauseRoot, "menu-cols");
            var col = Ui.Box(cols, "menu-col");
            Ui.Button(col, "RESUME", "menu-btn go", () => game.TogglePause());
            Ui.Button(col, "START AGAIN", "menu-btn", () => { Game.Again = true; StartCoroutine(FadeThen(() => game.Restart())); });
            Ui.Button(col, "QUIT TO TITLE", "menu-btn", () => StartCoroutine(FadeThen(() => game.Restart())));
            Sfx.Master = PlayerPrefs.GetFloat("volume", Sfx.Master);
            Setting(col, "Volume", out volText, d =>
            {
                Sfx.Master = Mathf.Clamp01(Mathf.Round((Sfx.Master + d * 0.1f) * 10f) / 10f);
                PlayerPrefs.SetFloat("volume", Sfx.Master);
            });
            Setting(col, "Detail", out qualText, d => Ui.SetQuality(Mathf.Clamp(Mathf.Round((Ui.QualityLimit + d * 0.2f) * 10f) / 10f, 0.4f, 1f)));
            Keys(cols, "menu-keys");
        }

        void ShowSettings()
        {
            volText.text = Mathf.RoundToInt(Sfx.Master * 100) + "%";
            qualText.text = Mathf.RoundToInt(Ui.QualityLimit * 100) + "%";
        }

        Label endTitle, taken;
        readonly Label[] stat = new Label[5];

        void BuildEnd()
        {
            endRoot = Ui.Box(root, "fill menu");
            endRoot.pickingMode = PickingMode.Position;
            endTitle = Ui.Text(endRoot, "", "menu-title display");
            var row = Ui.Box(endRoot, "stats");
            string[] names = { "WAVES SURVIVED", "HOSTILES DOWN", "TROOPS LOST", "TIME", "COMMENDATIONS" };
            for (int i = 0; i < 5; i++)
            {
                var s = Ui.Box(row, "stat");
                stat[i] = Ui.Text(s, "", "stat-n name amber");
                Ui.Text(s, names[i], "stat-l dim");
            }
            taken = Ui.Text(endRoot, "", "taken dim");
            var btns = Ui.Box(endRoot, "end-btns");
            Ui.Button(btns, "DEPLOY AGAIN", "go", () => { Game.Again = true; StartCoroutine(FadeThen(() => game.Restart())); });
            Ui.Button(btns, "SERVICE RECORD", "", () => StartCoroutine(FadeThen(() => game.Restart())));
        }

        public void ShowEnd(bool won)
        {
            endTitle.text = won ? "CORDON HELD" : "CORDON LOST";
            endTitle.style.color = won ? Amber : Red;
            stat[0].text = Mathf.Max(0, game.wave - 1).ToString();
            stat[1].text = game.horde.kills.ToString("N0");
            stat[2].text = game.lost.ToString();
            stat[3].text = (int)(game.elapsed / 60) + ":" + ((int)(game.elapsed % 60)).ToString("00");
            stat[4].text = "+" + game.earned;
            taken.text = game.up.list.Count > 0 ? string.Join("   ", game.up.list) : "";
            ShowRecord();
            OnStateChanged();
            StartCoroutine(Pulse(flash, won ? Amber : Red, 0.55f, 0.3f));
            StartCoroutine(Ease.Tween(0.4f, k => endTitle.style.scale = new Scale(Vector2.one * Mathf.Max(0.01f, k)), Ease.OutBack));
        }

        void UpdateMenus()
        {
            var s = game.state;
            if (s == GameState.Title || s == GameState.Paused) FillKeys();
        }

        // ---- the gunner's screen -------------------------------------------------------------

        VisualElement sight, spTape, spFire;
        Label spMode, spTime, spKills, spData, spVoice, spDanger, spHelp;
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
            Ui.Button(tools, "LEAVE", "", () => { if (onLeave != null) onLeave(); });
            spData = Ui.Text(sight, "", "sp-data sh");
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
            spHelp = Ui.Text(sight, "Hold left mouse: fire     1 2 3: gun     Wheel: zoom     W A S D or screen edge: move     T: hot / cold     Esc: leave", "sp-help sh");
            spDanger = Ui.Text(sight, "DANGER CLOSE", "sp-danger sh");
            spFire = Ui.Box(sight, "sp-fire");
            spFire.pickingMode = PickingMode.Position;
            spFire.name = "sp-fire";
            Ui.Text(spFire, "FIRE", "sp-fire-t");
            Ui.Show(sight, false);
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
            public float time, head, voiceA, dangerA;
            public string mode, data, voice;
            public bool firing;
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
            spFire.EnableInClassList("down", s.firing);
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
