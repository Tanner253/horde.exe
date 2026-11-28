using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Horde
{
    // The interface: a top status bar, a bottom console (tactical map, selected-unit cards, an
    // icon command card with tooltips), an alert feed, banners, and the title, pause and end screens.
    // Type is Anton for display, Oswald for numbers and labels, Roboto for body text.
    public class Hud : MonoBehaviour
    {
        const int Commands = 19, Types = 10;

        Game game;
        RectTransform canvasRect, hudRoot, titleRoot, pauseRoot, endRoot, selBox, hqFill, waveFill, bannerRoot, tipRoot, hintRoot;
        TextMeshProUGUI supplyText, incomeText, forceText, waveText, waveSub, killsText, hqText, hintText, bannerTitle, bannerSub,
            promptText, endTitle, endStats, volText, selTitle, selIdle, tipTitle, tipMeta, tipBody;
        Image flash, fade, hqFillImage, waveFillImage;
        TMP_FontAsset anton, oswald, roboto;
        readonly Sprite[] icons = new Sprite[21];

        readonly Image[] cmdIcon = new Image[Commands], cmdRim = new Image[Commands];
        readonly TextMeshProUGUI[] cmdCost = new TextMeshProUGUI[Commands];
        readonly CanvasGroup[] cmdGroup = new CanvasGroup[Commands];
        readonly GameObject[] cards = new GameObject[Types];
        readonly Image[] cardHp = new Image[Types], cmdCool = new Image[Commands];
        readonly TextMeshProUGUI[] cardCount = new TextMeshProUGUI[Types];
        Sprite panelSprite, slotSprite, fadeSprite;
        TextMeshProUGUI speedText;
        RectTransform draftRoot;
        readonly Image[] draftIcon = new Image[3];
        readonly TextMeshProUGUI[] draftName = new TextMeshProUGUI[3], draftText = new TextMeshProUGUI[3];
        readonly GameObject[] draftCard = new GameObject[3];
        readonly TextMeshProUGUI[] draftRank = new TextMeshProUGUI[3];
        readonly Image[] draftEdge = new Image[3];
        TextMeshProUGUI rerollText;
        static readonly string[] Ranks = { "STANDARD", "RARE", "ELITE", "BARGAIN" };
        static readonly Color[] RankInk = { new Color(0.62f, 0.62f, 0.58f), new Color(0.45f, 0.68f, 0.95f), new Color(1f, 0.72f, 0.28f), new Color(0.92f, 0.33f, 0.26f) };
        static readonly Color Ink = new Color(0.035f, 0.037f, 0.036f, 0.86f), Bone = new Color(0.87f, 0.84f, 0.76f), Dim = new Color(0.62f, 0.60f, 0.54f), Amber = new Color(0.93f, 0.66f, 0.25f);
        static readonly int[] SlotOrder = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18 };
        static readonly string[] GroupName = { "REINFORCE", "FORTIFY", "SUPPORT" };
        static readonly int[] GroupStart = { 0, 10, 13 };
        readonly List<TextMeshProUGUI> alerts = new List<TextMeshProUGUI>();
        readonly List<float> alertLife = new List<float>();
        float shownSupply, shownHq = 1f, refresh;
        int hovered = -1;
        Coroutine bannerCo;

        static readonly string[] CmdKey = { "Z", "X", "C", "V", "B", "N", "M", "<", ">", "/", "G", "J", "K", "Y", "U", "I", "O", "P", ";" };
        static readonly string[] CmdName = { "", "", "", "", "", "", "", "", "", "", "Sandbags", "Razor Wire", "MG Nest", "Airstrike", "Demolition", "Secure Building", "Forward Base", "Gunship", "AC-130" };
        static readonly int[] CmdCost = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, Game.CostSandbag, Game.CostWire, Game.CostNest, Game.CostAirstrike, Game.CostDemolish, Game.CostSecure, Game.CostFob, Game.CostGunship, Game.CostSpectre };
        static readonly string[] CmdText =
        {
            "", "", "", "", "", "", "", "", "", "",
            "A barricade the horde must chew through. Troops fire over it. Drag to build a line.",
            "Slows and cuts whatever walks through it. Wears out under a crowd.",
            "A dug-in machine gun that fires on its own at anything in sight.",
            "A line of bombs that leaves the ground burning. R rotates. Keep your own troops clear.",
            "Bring a building down on everything around it. Leaves rubble you can build on.",
            "Hold a standing building next to your troops as a depot: +1.5 supply per second.",
            "Build on open ground or rubble. Its own gun, heals and rearms everyone near, +6 force, +2 supply a second. Recruits arrive here, and it takes over if the command post falls.",
            "A helicopter circles the spot for twenty seconds with cannon and rockets.",
            "Take the gunner's seat for forty seconds: thermal sight, 25 mm, 40 mm and 105 mm."
        };

        // Icons: weapons 0-7 come from renders of the models; the rest from the drawn sheet.
        static readonly int[] CmdIcon = { 0, 1, 2, 3, 4, 5, 6, 17, 7, 18, 8, 9, 10, 11, 12, 13, 14, 19, 20 };
        static readonly string[] CmdShort = { "RIFLES", "SMG", "SHOTGUN", "MG", "SNIPER", "LAUNCH", "FLAME", "MEDIC", "TRUCK", "HELI", "BAGS", "WIRE", "NEST", "STRIKE", "DEMO", "DEPOT", "BASE", "GUNSHIP", "AC-130" };
        const int SupplyIcon = 15, ForceIcon = 16;

        string hoverText;
        public void Hover(string text) { hoverText = text; }

        public bool PointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        // ---- builders ------------------------------------------------------------------------

        RectTransform Box(Transform parent, string name, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            if (c.a > 0)
            {
                var img = go.AddComponent<Image>();
                img.color = c;
                img.raycastTarget = raycast;
            }
            return rt;
        }

        RectTransform Stretch(Transform parent, string name, Color c, bool raycast)
        {
            var rt = Box(parent, name, c, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, raycast);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        RectTransform Strip(Transform parent, string name, Color c, bool top, float height, bool raycast = false)
        {
            var rt = Box(parent, name, c, Vector2.zero, new Vector2(0.5f, top ? 1 : 0), Vector2.zero, Vector2.zero, raycast);
            rt.anchorMin = new Vector2(0, top ? 1 : 0);
            rt.anchorMax = new Vector2(1, top ? 1 : 0);
            rt.sizeDelta = new Vector2(0, height);
            return rt;
        }

        TextMeshProUGUI Label(Transform parent, string text, TMP_FontAsset font, float size, Color c, TextAlignmentOptions align, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, float spacing = 0f)
        {
            var rt = Box(parent, "Text", Color.clear, anchor, pivot, pos, box);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.characterSpacing = spacing;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        Image Icon(Transform parent, int index, float size, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos)
        {
            var rt = Box(parent, "Icon", Color.white, anchor, pivot, pos, new Vector2(size, size));
            var img = rt.GetComponent<Image>();
            img.sprite = icons[index];
            img.color = icons[index] != null ? c : Color.clear;
            img.preserveAspect = true;
            return img;
        }

        // Thin rule on each edge of a panel.
        void Frame(RectTransform rt, Color c, float w = 1f)
        {
            for (int side = 0; side < 4; side++)
            {
                var e = Box(rt, "Edge", c, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                bool horizontal = side < 2;
                float at = side % 2;
                e.anchorMin = horizontal ? new Vector2(0, at) : new Vector2(at, 0);
                e.anchorMax = horizontal ? new Vector2(1, at) : new Vector2(at, 1);
                e.pivot = horizontal ? new Vector2(0.5f, at) : new Vector2(at, 0.5f);
                e.sizeDelta = horizontal ? new Vector2(0, w) : new Vector2(w, 0);
            }
        }

        // A rectangle with cut corners and a hairline edge, drawn once and nine-sliced everywhere.
        static Sprite Cut(int cut, float fill, float edge)
        {
            const int n = 48;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Min(x, n - 1 - x), dy = Mathf.Min(y, n - 1 - y);
                // Only the upper-right and lower-left corners are cut.
                bool cutCorner = (x > n / 2) == (y > n / 2);
                float d = Mathf.Min(dx, dy);
                if (cutCorner) d = Mathf.Min(d, (dx + dy - cut) * 0.7071f);
                float inside = Mathf.Clamp01(d + 1f), line = Mathf.Clamp01(1.6f - Mathf.Abs(d - 0.6f));
                float v = Mathf.Lerp(fill, edge, line);
                t.SetPixel(x, y, new Color(v, v, v, inside * Mathf.Lerp(1f, 1f, line)));
            }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * 20);
        }

        RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool raycast = true)
        {
            var rt = Box(parent, name, Color.white, anchor, pivot, pos, size, raycast);
            var img = rt.GetComponent<Image>();
            img.sprite = panelSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(1, 1, 1, 0.88f);
            return rt;
        }

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, float fontSize = 26)
        {
            var rt = Panel(parent, label, anchor, new Vector2(0.5f, 0.5f), pos, size);
            var b = rt.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.normalColor = new Color(1f, 1f, 1f, 1f);
            colors.colorMultiplier = 3f;
            colors.normalColor = Color.white * 0.34f + Color.black * 0.66f;
            colors.highlightedColor = new Color(1f, 0.72f, 0.3f, 1f);
            colors.pressedColor = new Color(0.7f, 0.5f, 0.2f, 1f);
            colors.selectedColor = colors.normalColor;
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            b.onClick.AddListener(onClick);
            b.onClick.AddListener(() => game.sfx.Ui(game.sfx.click));
            Label(rt, label, oswald, fontSize, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, 8f);
            return b;
        }

        public void Init(Game g)
        {
            game = g;
            anton = Resources.Load<TMP_FontAsset>("Fonts/Anton SDF");
            oswald = Resources.Load<TMP_FontAsset>("Fonts/Oswald Bold SDF");
            roboto = Resources.Load<TMP_FontAsset>("Fonts/Roboto-Bold SDF");
            for (int i = 0; i < icons.Length; i++)
            {
                // old sheet: 0 men, 1 flame, 2 truck, 3 bags, 4 wire, 5 strike, 6 charge, 7 gun, 8 building, 9 scope, 10 tent, 11 supply
                int[] drawn = { 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 7, 5, 6, 8, 10, 11, 0, 9, 5, 5, 5 };
                var tex = i < 6 ? Resources.Load<Texture2D>("UI/weapon_" + i) : i >= 17 ? Resources.Load<Texture2D>("UI/weapon_" + (i - 11)) : null;
                if (tex == null) tex = Resources.Load<Texture2D>("UI/icon_" + drawn[i]);
                if (tex != null) icons[i] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            for (int i = 0; i < UnitSpec.Count; i++) { CmdName[i] = UnitSpec.All[i].name; CmdCost[i] = UnitSpec.All[i].cost; CmdText[i] = UnitSpec.All[i].text; }
            panelSprite = Cut(14, 0.055f, 0.30f);
            slotSprite = Cut(10, 0.075f, 0.34f);
            var grad = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++) grad.SetPixel(0, y, new Color(0.02f, 0.02f, 0.02f, Mathf.Pow(y / 31f, 1.6f)));
            grad.Apply();
            fadeSprite = Sprite.Create(grad, new Rect(0, 0, 1, 32), new Vector2(0.5f, 0.5f));

            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasRect = (RectTransform)canvasGo.transform;
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(transform, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            BuildHud();
            BuildTitle();
            BuildPause();
            BuildEnd();
            flash = Stretch(canvasRect, "Flash", Palette.A(Palette.Accent, 0.001f), false).GetComponent<Image>();
            fade = Stretch(canvasRect, "Fade", Palette.A(Palette.Shadow, 0.001f), false).GetComponent<Image>();
            shownSupply = game.supply;
            OnStateChanged(false);
        }

        void BuildHud()
        {
            hudRoot = Stretch(canvasRect, "Hud", Color.clear, false);
            // Only a soft shade behind the type: the battlefield runs to the edges of the screen.
            foreach (bool top in new[] { true, false })
            {
                var shade = Strip(hudRoot, "Shade", Color.white, top, top ? 120 : 190);
                var img = shade.GetComponent<Image>();
                img.sprite = fadeSprite;
                img.color = new Color(1, 1, 1, top ? 0.62f : 0.55f);
                if (!top) shade.localScale = new Vector3(1, -1, 1);
                if (!top) shade.pivot = new Vector2(0.5f, 1f);
            }

            // ---- resources, top left ----
            Vector2 tl = new Vector2(0, 1), tr = new Vector2(1, 1), bl = Vector2.zero, mid = new Vector2(0.5f, 0.5f);
            Icon(hudRoot, SupplyIcon, 34, Amber, tl, tl, new Vector2(30, -20));
            supplyText = Label(hudRoot, "0", oswald, 40, Bone, TextAlignmentOptions.Left, tl, tl, new Vector2(74, -12), new Vector2(150, 50));
            incomeText = Label(hudRoot, "", roboto, 15, Palette.Good, TextAlignmentOptions.Left, tl, tl, new Vector2(76, -60), new Vector2(150, 20), 1f);
            Icon(hudRoot, ForceIcon, 30, Dim, tl, tl, new Vector2(226, -22));
            forceText = Label(hudRoot, "0 / 60", oswald, 30, Bone, TextAlignmentOptions.Left, tl, tl, new Vector2(266, -17), new Vector2(160, 40));

            // ---- wave, top centre ----
            Vector2 tc = new Vector2(0.5f, 1);
            waveText = Label(hudRoot, "", anton, 32, Bone, TextAlignmentOptions.Center, tc, tc, new Vector2(0, -8), new Vector2(520, 42), 10f);
            var wb = Box(hudRoot, "WaveBar", new Color(0, 0, 0, 0.6f), tc, new Vector2(0, 1), new Vector2(-210, -54), new Vector2(420, 5));
            waveFill = Box(wb, "Fill", Palette.Danger, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(420, 5));
            waveFillImage = waveFill.GetComponent<Image>();
            for (int i = 1; i < 10; i++) Box(wb, "Tick", new Color(0, 0, 0, 0.85f), new Vector2(0, 0.5f), mid, new Vector2(i * 42, 0), new Vector2(2, 5));
            waveSub = Label(hudRoot, "", roboto, 15, Dim, TextAlignmentOptions.Center, tc, tc, new Vector2(0, -64), new Vector2(520, 22), 3f);

            // ---- command post and kills, top right ----
            hqText = Label(hudRoot, "COMMAND POST", roboto, 14, Dim, TextAlignmentOptions.Right, tr, tr, new Vector2(-30, -16), new Vector2(300, 18), 4f);
            var hb = Box(hudRoot, "HqBar", new Color(0, 0, 0, 0.6f), tr, tr, new Vector2(-30, -40), new Vector2(264, 10));
            hqFill = Box(hb, "Fill", Palette.Good, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(2, 0), new Vector2(260, 6));
            hqFillImage = hqFill.GetComponent<Image>();
            killsText = Label(hudRoot, "0", oswald, 30, Bone, TextAlignmentOptions.Right, tr, tr, new Vector2(-324, -17), new Vector2(160, 40));
            Label(hudRoot, "KILLS", roboto, 13, Dim, TextAlignmentOptions.Right, tr, tr, new Vector2(-324, -56), new Vector2(120, 16), 4f);

            // ---- tactical map, bottom left ----
            var mapFrame = Panel(hudRoot, "MapFrame", bl, bl, new Vector2(22, 22), new Vector2(232, 232));
            var mapBox = Box(mapFrame, "Minimap", Color.clear, mid, mid, Vector2.zero, new Vector2(208, 208));
            var raw = mapBox.gameObject.AddComponent<RawImage>();
            mapBox.gameObject.AddComponent<Minimap>().Init(game, raw);

            // ---- what is selected: one card per kind of unit, click to keep only that kind ----
            for (int i = 0; i < Types; i++)
            {
                int idx = i;
                var card = Panel(hudRoot, "Card" + i, bl, bl, new Vector2(266, 22), new Vector2(150, 48));
                Icon(card, CmdIcon[i], 34, Bone, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 3));
                cardCount[i] = Label(card, "", oswald, 24, Bone, TextAlignmentOptions.Left, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(50, 4), new Vector2(40, 32));
                Label(card, UnitSpec.All[i].plural, roboto, 11, Dim, TextAlignmentOptions.Right, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 3), new Vector2(90, 18));
                Box(card, "HpBack", new Color(0, 0, 0, 0.7f), bl, bl, new Vector2(10, 5), new Vector2(130, 3));
                cardHp[i] = Box(card, "Hp", Palette.Good, bl, bl, new Vector2(10, 5), new Vector2(130, 3)).GetComponent<Image>();
                card.gameObject.AddComponent<Button>().onClick.AddListener(() => KeepOnly((UnitType)idx));
                cards[i] = card.gameObject;
                cards[i].SetActive(false);
            }
            selTitle = Label(hudRoot, "", roboto, 15, Dim, TextAlignmentOptions.BottomLeft, bl, bl, new Vector2(270, 24), new Vector2(190, 60));

            // ---- command bar, bottom centre ----
            const float slot = 62, gap = 3, groupGap = 16;
            float total = Commands * slot + (Commands - 3) * gap + 2 * groupGap;
            Vector2 bc = new Vector2(0.5f, 0);
            float at = 960f - total - 24f;
            int group = 0;
            for (int k = 0; k < Commands; k++)
            {
                int idx = SlotOrder[k];
                if (group < 3 && GroupStart[group] == k)
                {
                    if (k > 0) at += groupGap - gap;
                    Label(hudRoot, GroupName[group], roboto, 13, Dim, TextAlignmentOptions.Left, bc, new Vector2(0, 0), new Vector2(at + 2, 104), new Vector2(200, 18), 6f);
                    group++;
                }
                var rt = Box(hudRoot, CmdName[idx], Color.white, bc, new Vector2(0, 0), new Vector2(at, 18), new Vector2(slot, slot + 20), true);
                at += slot + gap;
                var img = rt.GetComponent<Image>();
                img.sprite = slotSprite;
                img.type = Image.Type.Sliced;
                cmdGroup[idx] = rt.gameObject.AddComponent<CanvasGroup>();
                var b = rt.gameObject.AddComponent<Button>();
                var colors = b.colors;
                colors.colorMultiplier = 3f;
                colors.normalColor = colors.selectedColor = new Color(0.34f, 0.34f, 0.34f, 0.3f);
                colors.highlightedColor = new Color(1f, 0.74f, 0.34f, 0.34f);
                colors.pressedColor = new Color(0.6f, 0.42f, 0.16f, 0.34f);
                colors.fadeDuration = 0.06f;
                b.colors = colors;
                b.onClick.AddListener(() => game.ctrl.Command(idx));
                var trig = rt.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => hovered = idx);
                var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                exit.callback.AddListener(_ => { if (hovered == idx) hovered = -1; });
                trig.triggers.Add(enter);
                trig.triggers.Add(exit);
                cmdIcon[idx] = Icon(rt, CmdIcon[idx], idx < 6 ? 50 : 34, Bone, mid, mid, new Vector2(0, 12));
                cmdCool[idx] = Box(rt, "Cool", new Color(0, 0, 0, 0.65f), bc, bc, new Vector2(0, 2), new Vector2(slot - 4, 0)).GetComponent<Image>();
                cmdRim[idx] = Box(rt, "Active", Amber, bc, bc, Vector2.zero, new Vector2(slot - 10, 3)).GetComponent<Image>();
                Label(rt, CmdKey[idx], oswald, 15, Dim, TextAlignmentOptions.Left, tl, tl, new Vector2(7, -3), new Vector2(24, 20));
                cmdCost[idx] = Label(rt, CmdCost[idx].ToString(), oswald, 17, Amber, TextAlignmentOptions.Center, bc, bc, new Vector2(0, 1), new Vector2(slot, 20));
                Label(rt, CmdShort[idx], roboto, 10.5f, Dim, TextAlignmentOptions.Center, bc, bc, new Vector2(0, 19), new Vector2(slot + 8, 14));
            }

            // Game speed, beside the wave.
            var sp = Panel(hudRoot, "Speed", tc, tc, new Vector2(286, -18), new Vector2(84, 40));
            speedText = Label(sp, "1x", oswald, 22, Bone, TextAlignmentOptions.Center, mid, mid, new Vector2(-8, 1), new Vector2(60, 34));
            Label(sp, "L", roboto, 12, Dim, TextAlignmentOptions.Right, tr, tr, new Vector2(-8, -4), new Vector2(20, 16));
            sp.gameObject.AddComponent<Button>().onClick.AddListener(() => game.CycleSpeed());

            // The draft: three upgrades, take one. Sits under the wave and never stops the game.
            draftRoot = Box(hudRoot, "Draft", Color.clear, tc, tc, new Vector2(0, -190), new Vector2(1020, 150));
            Label(draftRoot, "CHOOSE ONE", roboto, 15, Amber, TextAlignmentOptions.Center, tc, new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(400, 20), 8f);
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var card = Panel(draftRoot, "Offer" + i, tl, tl, new Vector2(i * 344, 0), new Vector2(332, 138));
                draftEdge[i] = Box(card, "Edge", Color.white, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -1), new Vector2(304, 3)).GetComponent<Image>();
                draftRank[i] = Label(card, "", roboto, 12, Dim, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(94, -12), new Vector2(226, 16), 4f);
                draftIcon[i] = Icon(card, 0, 64, Bone, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0));
                draftName[i] = Label(card, "", oswald, 22, Bone, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(94, -28), new Vector2(226, 30));
                draftText[i] = Label(card, "", roboto, 16, Dim, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(94, -60), new Vector2(226, 72));
                var b = card.gameObject.AddComponent<Button>();
                var bc2 = b.colors;
                bc2.colorMultiplier = 3f;
                bc2.normalColor = bc2.selectedColor = new Color(0.42f, 0.42f, 0.42f, 0.33f);
                bc2.highlightedColor = new Color(1f, 0.74f, 0.34f, 0.34f);
                bc2.pressedColor = new Color(0.6f, 0.42f, 0.16f, 0.34f);
                b.colors = bc2;
                b.onClick.AddListener(() => game.TakeOffer(idx));
                draftCard[i] = card.gameObject;
            }
            var rr = Panel(draftRoot, "Reroll", tc, tc, new Vector2(0, -148), new Vector2(210, 38));
            rerollText = Label(rr, "", oswald, 18, Bone, TextAlignmentOptions.Center, mid, mid, Vector2.zero, new Vector2(200, 30));
            rr.gameObject.AddComponent<Button>().onClick.AddListener(() => game.Reroll());
            draftRoot.gameObject.SetActive(false);

            BuildMarkers();
            BuildGoals();

            // Tooltip, right above the bar.
            tipRoot = Panel(hudRoot, "Tooltip", bc, bc, new Vector2(330, 126), new Vector2(600, 92), false);
            tipTitle = Label(tipRoot, "", oswald, 24, Bone, TextAlignmentOptions.Left, tl, tl, new Vector2(18, -8), new Vector2(340, 32));
            tipMeta = Label(tipRoot, "", oswald, 19, Amber, TextAlignmentOptions.Right, tr, tr, new Vector2(-18, -11), new Vector2(200, 26));
            tipBody = Label(tipRoot, "", roboto, 15, Dim, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(18, -42), new Vector2(524, 46));
            tipBody.lineSpacing = 8;
            tipRoot.gameObject.SetActive(false);

            // Order-mode instruction pill and the alert feed.
            hintRoot = Panel(hudRoot, "Hint", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 236), new Vector2(760, 40), false);
            hintText = Label(hintRoot, "", roboto, 16, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880, 30), 1f);
            hintRoot.gameObject.SetActive(false);
            for (int i = 0; i < 5; i++)
            {
                alerts.Add(Label(hudRoot, "", roboto, 18, Palette.UiText, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -108 - i * 26), new Vector2(700, 24), 1f));
                alertLife.Add(0);
            }

            // Wave announcements: plain type high on the screen, nothing covering the field.
            bannerRoot = Box(hudRoot, "Banner", Color.clear, new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 120));
            bannerTitle = Label(bannerRoot, "", anton, 64, Bone, TextAlignmentOptions.Center, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(1400, 76), 12f);
            bannerSub = Label(bannerRoot, "", roboto, 21, Bone, TextAlignmentOptions.Center, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(1400, 30), 2f);
            bannerRoot.gameObject.SetActive(false);

            selBox = Box(canvasRect, "SelectionBox", Palette.A(Palette.Accent, 0.1f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), Vector2.zero, Vector2.zero);
            Frame(selBox, Palette.Accent, 2f);
            selBox.gameObject.SetActive(false);
        }

        void BuildTitle()
        {
            titleRoot = Stretch(canvasRect, "Title", new Color(0, 0, 0, 0.12f), true);
            // A dark column down the left carries the menu; the live city fills the rest.
            var side = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) side.SetPixel(x, 0, new Color(0.012f, 0.012f, 0.012f, Mathf.SmoothStep(0.94f, 0f, x / 63f)));
            side.Apply();
            var col = Box(titleRoot, "Column", Color.white, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(1380, 1500));
            col.GetComponent<Image>().sprite = Sprite.Create(side, new Rect(0, 0, 64, 1), mid0);
            Vector2 l = new Vector2(0, 0.5f);
            Label(titleRoot, "HORDE.EXE", anton, 150, Bone, TextAlignmentOptions.Left, l, l, new Vector2(110, 190), new Vector2(1100, 180), 4f);
            Label(titleRoot, "Hold the cordon. They do not stop coming.", roboto, 24, Dim, TextAlignmentOptions.Left, l, l, new Vector2(116, 92), new Vector2(900, 36));
            MakeButton(titleRoot, "DEPLOY", l, new Vector2(286, -6), new Vector2(340, 72), () => game.StartRun(), 32);
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                MakeButton(titleRoot, "QUIT", l, new Vector2(286, -92), new Vector2(340, 56), () => Application.Quit(), 22);
            BuildRecord(titleRoot);
            promptText = Label(titleRoot, "or press Enter", roboto, 16, Dim, TextAlignmentOptions.Left, l, l, new Vector2(480, -6), new Vector2(300, 24));
            string[] keys = { "Drag", "select troops", "Right-click", "move, or occupy", "W A S D", "pan", "Right-drag", "form a line", "Q  E", "rotate view", "Tab", "street view", "T", "cut away buildings", "F", "select everyone", "Ctrl + 1-9", "store a group", "Space / L", "call wave / speed" };
            for (int i = 0; i < keys.Length / 2; i++)
            {
                float x = 116 + (i / 5) * 330, y = -210 - (i % 5) * 32;
                Label(titleRoot, keys[i * 2], roboto, 17, Amber, TextAlignmentOptions.Left, l, l, new Vector2(x, y), new Vector2(130, 26));
                Label(titleRoot, keys[i * 2 + 1], roboto, 17, Bone, TextAlignmentOptions.Left, l, l, new Vector2(x + 126, y), new Vector2(220, 26));
            }
        }

        // ---- markers over buildings and bases -------------------------------------------------

        class Marker { public RectTransform rt; public Image bar, back; public TextMeshProUGUI text, tag; public Building house; public Structure post; }
        readonly List<Marker> markers = new List<Marker>();
        RectTransform markerRoot, leaveRoot, goalRoot;
        readonly TextMeshProUGUI[] goalText = new TextMeshProUGUI[5];
        readonly string[] goals = { "Drag a box round your soldiers", "Hold right mouse and drag: form a line", "Right-click a building: send them in", "Press G and drag: lay sandbags", "Space: call the wave" };
        float goalsDone;

        public void ShowHud(bool on) { hudRoot.gameObject.SetActive(on); }

        void BuildMarkers()
        {
            markerRoot = Box(hudRoot, "Markers", Color.clear, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            markerRoot.SetAsFirstSibling();
            for (int i = 0; i < 24; i++)
            {
                var m = new Marker();
                m.rt = Panel(markerRoot, "Marker", Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(104, 38));
                m.back = m.rt.GetComponent<Image>();
                Icon(m.rt, ForceIcon, 22, Bone, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 2));
                m.text = Label(m.rt, "", oswald, 19, Bone, TextAlignmentOptions.Left, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(36, 2), new Vector2(70, 26));
                m.tag = Label(m.rt, "", roboto, 12, Amber, TextAlignmentOptions.Center, new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 1), new Vector2(220, 16));
                m.bar = Box(m.rt, "Bar", Palette.Good, Vector2.zero, Vector2.zero, new Vector2(6, 3), new Vector2(92, 3)).GetComponent<Image>();
                var mk = m;
                var b = m.rt.gameObject.AddComponent<Button>();
                var cs = b.colors;
                cs.colorMultiplier = 3f;
                cs.normalColor = cs.selectedColor = new Color(0.4f, 0.4f, 0.4f, 0.33f);
                cs.highlightedColor = new Color(1f, 0.74f, 0.34f, 0.34f);
                b.colors = cs;
                b.onClick.AddListener(() => ClickMarker(mk));
                m.rt.gameObject.SetActive(false);
                markers.Add(m);
            }
            leaveRoot = Panel(hudRoot, "Leave", Vector2.zero, Vector2.zero, new Vector2(266, 240), new Vector2(230, 44));
            Label(leaveRoot, "Everyone out", oswald, 20, Bone, TextAlignmentOptions.Center, mid0, mid0, Vector2.zero, new Vector2(220, 36));
            leaveRoot.gameObject.SetActive(false);
            leaveRoot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                foreach (var u in new List<Unit>(game.ctrl.selected))
                    if (u != null && u.house != null) u.MoveTo(u.DoorStep);
            });
        }

        // A building's marker: send the selected troops in, or with nobody selected, pick up whoever is inside.
        // A base's marker: have reinforcements arrive there.
        void ClickMarker(Marker m)
        {
            if (m.post != null)
            {
                game.arrival = m.post == game.hq ? null : m.post;
                Toast("Reinforcements will arrive here");
                game.sfx.Ui(game.sfx.click, 0.6f);
                return;
            }
            if (m.house == null) return;
            var send = new List<Unit>();
            foreach (var u in game.ctrl.selected) if (u != null && u.Infantry && u.house != m.house) send.Add(u);
            if (send.Count > 0 && m.house.garrison.Count < Building.MaxGarrison) game.OrderGarrison(m.house, send);
            else if (m.house.garrison.Count > 0) game.ctrl.SelectOnly(new List<Unit>(m.house.garrison));
        }

        void UpdateMarkers()
        {
            int n = 0;
            float scale = canvasRect.localScale.x;
            Vector3 focus = game.rig.transform.position;
            var sel = game.ctrl.selected;
            bool foot = false;
            Vector3 at = Vector3.zero;
            int c = 0;
            foreach (var u in sel) if (u != null && u.Infantry && !u.dead && !u.OnRoof) { foot = true; at += u.transform.position; c++; }
            if (c > 0) at /= c;
            bool far = game.rig.distance > 150f;
            foreach (var s in game.structures)
            {
                if (n >= markers.Count || (s.type != StructType.Fob && s != game.hq)) continue;
                var m = markers[n];
                if (!Place(m, s.pos + Vector3.up * 6.5f, scale)) continue;
                n++;
                m.post = s;
                m.house = null;
                bool here = game.arrival == s || (game.arrival == null && s == game.hq);
                m.text.text = here ? "RALLY" : "SET";
                m.text.color = here ? Amber : Dim;
                m.tag.text = s == game.hq ? "COMMAND POST" : "FORWARD BASE";
                float f = Mathf.Clamp01(s.hp / s.maxHp);
                m.bar.rectTransform.sizeDelta = new Vector2(92f * f, 3);
                m.bar.color = Color.Lerp(Palette.Danger, Palette.Good, f);
            }
            foreach (var b in game.city.buildings)
            {
                if (n >= markers.Count) break;
                if (b.destroyed) continue;
                bool held = b.garrison.Count > 0;
                // Occupied buildings always say so; empty ones only near the troops you could send.
                if (!held && (!foot || far || (b.center - at).magnitude > 42f + b.Radius)) continue;
                var m = markers[n];
                if (!Place(m, b.center + Vector3.up * (b.height + 2.5f), scale)) continue;
                n++;
                m.house = b;
                m.post = null;
                m.text.text = b.garrison.Count + " / " + Building.MaxGarrison;
                m.text.color = held ? Bone : Dim;
                float f = Mathf.Clamp01(b.door / Building.DoorHp);
                m.tag.text = held && f < 0.98f ? "DOOR " + Mathf.CeilToInt(f * 100) + "%" : held ? "" : "OCCUPY";
                m.tag.color = held ? Palette.Danger : Amber;
                m.bar.rectTransform.sizeDelta = new Vector2(92f * (held ? f : 0f), 3);
                m.bar.color = Color.Lerp(Palette.Danger, Palette.Good, f);
            }
            for (int i = n; i < markers.Count; i++)
                if (markers[i].rt.gameObject.activeSelf) markers[i].rt.gameObject.SetActive(false);
            bool inside = false;
            foreach (var u in sel) if (u != null && u.house != null) { inside = true; break; }
            if (leaveRoot.gameObject.activeSelf != inside) leaveRoot.gameObject.SetActive(inside);
        }

        bool Place(Marker m, Vector3 world, float scale)
        {
            Vector3 sp = game.cam.WorldToScreenPoint(world);
            bool on = sp.z > 0 && sp.x > 40 && sp.x < Screen.width - 40 && sp.y > 150 * scale && sp.y < Screen.height - 100 * scale;
            if (on && draftRoot.gameObject.activeSelf && sp.y > Screen.height - 400 * scale && Mathf.Abs(sp.x - Screen.width * 0.5f) < 560 * scale) on = false;
            if (!on) return false;
            if (!m.rt.gameObject.activeSelf) m.rt.gameObject.SetActive(true);
            m.rt.anchoredPosition = new Vector2(sp.x, sp.y) / scale;
            return true;
        }

        // ---- first steps: five things to try, ticked off as they are done ------------------------

        void BuildGoals()
        {
            goalRoot = Panel(hudRoot, "Goals", new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -250), new Vector2(372, 196), false);
            Label(goalRoot, "FIRST STEPS", roboto, 14, Amber, TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -12), new Vector2(300, 18), 4f);
            for (int i = 0; i < goals.Length; i++)
                goalText[i] = Label(goalRoot, goals[i], roboto, 17, Bone, TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -38 - i * 30), new Vector2(346, 26));
        }

        void UpdateGoals()
        {
            if (goalRoot == null || !goalRoot.gameObject.activeSelf) return;
            bool[] done = { game.didSelect, game.didLine, game.didOccupy, game.didFortify, game.didCall || game.wave > 0 };
            int n = 0;
            for (int i = 0; i < done.Length; i++)
            {
                if (done[i]) n++;
                goalText[i].color = done[i] ? new Color(0.5f, 0.62f, 0.4f) : Bone;
                goalText[i].fontStyle = done[i] ? FontStyles.Strikethrough : FontStyles.Normal;
            }
            if (n == done.Length) goalsDone += 0.1f;
            if (goalsDone > 3f || game.wave >= 3 || game.autopilot) goalRoot.gameObject.SetActive(false);
        }

        // ---- the service record: what the last runs earned, spent before the next ---------------

        TextMeshProUGUI purseText;
        readonly List<System.Action> recordRows = new List<System.Action>();

        void BuildRecord(Transform parent)
        {
            Vector2 tl = new Vector2(0, 1), tr = new Vector2(1, 1);
            var box = Panel(parent, "Record", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-70, 0), new Vector2(520, 590));
            Label(box, "SERVICE RECORD", oswald, 30, Bone, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(26, -18), new Vector2(300, 40));
            purseText = Label(box, "", oswald, 26, Amber, TextAlignmentOptions.TopRight, tr, tr, new Vector2(-26, -20), new Vector2(240, 36));
            Label(box, "Commendations are earned by waves and kills, and kept for good.", roboto, 15, Dim, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(26, -58), new Vector2(470, 22));
            for (int i = 0; i < Meta.Perks.Length; i++)
            {
                var p = Meta.Perks[i];
                var row = Panel(box, "Perk", tl, tl, new Vector2(20, -92 - i * 80), new Vector2(480, 72));
                Label(row, p.name, oswald, 22, Bone, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(16, -8), new Vector2(240, 30));
                Label(row, p.text, roboto, 15, Dim, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(16, -40), new Vector2(340, 22));
                var pips = new Image[p.max];
                for (int k = 0; k < p.max; k++) pips[k] = Box(row, "Pip", Color.white, tr, tr, new Vector2(-16 - (p.max - 1 - k) * 22, -14), new Vector2(18, 7)).GetComponent<Image>();
                var price = Label(row, "", oswald, 22, Amber, TextAlignmentOptions.BottomRight, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 8), new Vector2(120, 30));
                System.Action show = () =>
                {
                    for (int k = 0; k < p.max; k++) pips[k].color = k < p.Rank ? Amber : new Color(1, 1, 1, 0.14f);
                    price.text = p.Full ? "FULL" : p.Cost.ToString();
                    price.color = p.Full ? Dim : Meta.Purse >= p.Cost ? Amber : Palette.Danger;
                };
                recordRows.Add(show);
                row.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    game.sfx.Ui(Meta.Buy(p) ? game.sfx.buy : game.sfx.deny, 0.7f);
                    ShowRecord();
                });
            }
            ShowRecord();
        }

        void ShowRecord()
        {
            foreach (var r in recordRows) r();
            purseText.text = Meta.Purse.ToString();
        }

        static readonly Vector2 mid0 = new Vector2(0.5f, 0.5f);

        void KeepOnly(UnitType t)
        {
            var sel = game.ctrl.selected;
            for (int i = sel.Count - 1; i >= 0; i--)
            {
                if (sel[i] != null && sel[i].type == t) continue;
                if (sel[i] != null) sel[i].SetSelected(false);
                sel.RemoveAt(i);
            }
        }

        void BuildPause()
        {
            pauseRoot = Stretch(canvasRect, "Pause", Palette.A(Palette.Shadow, 0.74f), true);
            Label(pauseRoot, "PAUSED", anton, 120, Palette.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 0.7f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 140), 20f);
            MakeButton(pauseRoot, "RESUME", new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(360, 64), () => game.TogglePause());
            MakeButton(pauseRoot, "RESTART", new Vector2(0.5f, 0.52f), new Vector2(0, -80), new Vector2(360, 64), () => StartCoroutine(FadeThen(() => game.Restart())));
            volText = Label(pauseRoot, "", oswald, 22, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(360, 30), 6f);
            MakeButton(pauseRoot, "-", new Vector2(0.5f, 0.52f), new Vector2(-150, -220), new Vector2(60, 52), () => SetVolume(-0.1f), 34);
            MakeButton(pauseRoot, "+", new Vector2(0.5f, 0.52f), new Vector2(150, -220), new Vector2(60, 52), () => SetVolume(0.1f), 34);
            SetVolume(0);
        }

        void SetVolume(float delta)
        {
            Sfx.Master = Mathf.Clamp01(Mathf.Round((Sfx.Master + delta) * 10f) / 10f);
            volText.text = "VOLUME  " + Mathf.RoundToInt(Sfx.Master * 100) + "%";
        }

        void BuildEnd()
        {
            endRoot = Stretch(canvasRect, "End", Palette.A(Palette.Shadow, 0.76f), true);
            endTitle = Label(endRoot, "", anton, 150, Palette.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 170), 16f);
            endStats = Label(endRoot, "", oswald, 30, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 200), 8f);
            endStats.lineSpacing = 30;
            MakeButton(endRoot, "REDEPLOY", new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(380, 70), () => StartCoroutine(FadeThen(() => game.Restart())), 30);
        }

        // ---- state ---------------------------------------------------------------------------

        public void OnStateChanged(bool animate = true)
        {
            var s = game.state;
            titleRoot.gameObject.SetActive(s == GameState.Title);
            pauseRoot.gameObject.SetActive(s == GameState.Paused);
            endRoot.gameObject.SetActive(s == GameState.Ended);
            hudRoot.gameObject.SetActive(s != GameState.Title);
            if (animate) StartCoroutine(Pulse(fade, 0.35f, 0.3f));
        }

        IEnumerator Pulse(Image img, float peak, float dur)
        {
            Color c = img.color;
            yield return Ease.Tween(dur, k => { c.a = Mathf.Lerp(peak, 0, k); img.color = c; }, Ease.OutCubic);
        }

        IEnumerator FadeThen(System.Action then)
        {
            Color c = fade.color;
            fade.raycastTarget = true;
            yield return Ease.Tween(0.3f, k => { c.a = k; fade.color = c; }, Ease.OutCubic);
            then();
        }

        public void ShowEnd(bool won)
        {
            endTitle.text = won ? "CORDON HELD" : "CORDON LOST";
            endTitle.color = won ? Palette.Accent : Palette.Danger;
            int m = (int)(game.elapsed / 60), sec = (int)(game.elapsed % 60);
            endStats.text = "WAVES SURVIVED   <color=#E8B84A>" + Mathf.Max(0, game.wave - 1) + "</color>\nHOSTILES DOWN   <color=#E8B84A>" + game.horde.kills.ToString("N0") +
                            "</color>\nTROOPS LOST   <color=#E8B84A>" + game.lost + "</color>\nTIME   <color=#E8B84A>" + m + ":" + sec.ToString("00") + "</color>" +
                            (game.earned > 0 ? "\nCOMMENDATIONS   <color=#E8B84A>+" + game.earned + "</color>" : "") + (game.up.list.Count > 0 ? "\n<size=20><color=#9A988E>" + string.Join("   ", game.up.list) + "</color></size>" : "");
            OnStateChanged();
            flash.color = Palette.A(won ? Palette.Accent : Palette.Danger, 0.6f);
            StartCoroutine(Pulse(flash, 0.6f, 0.25f));
            endTitle.rectTransform.localScale = Vector3.zero;
            StartCoroutine(Ease.Tween(0.4f, k => endTitle.rectTransform.localScale = Vector3.one * k, Ease.OutBack));
        }

        public void Banner(string title, string sub, Color c, float hold)
        {
            if (bannerCo != null) StopCoroutine(bannerCo);
            bannerCo = StartCoroutine(BannerRoutine(title, sub, c, hold));
        }

        IEnumerator BannerRoutine(string title, string sub, Color c, float hold)
        {
            bannerTitle.text = title;
            bannerTitle.color = c;
            bannerSub.text = sub;
            bannerRoot.gameObject.SetActive(true);
            flash.color = Palette.A(c, 0.3f);
            StartCoroutine(Pulse(flash, 0.3f, 0.12f));
            yield return Ease.Tween(0.3f, k => bannerRoot.localScale = new Vector3(1, k, 1), Ease.OutBack);
            yield return new WaitForSecondsRealtime(hold);
            yield return Ease.Tween(0.2f, k => bannerRoot.localScale = new Vector3(1, 1f - k, 1), Ease.OutCubic);
            bannerRoot.gameObject.SetActive(false);
        }

        // Alerts stack under the top bar, newest first, and fade after a few seconds.
        public void Toast(string text)
        {
            for (int i = alerts.Count - 1; i > 0; i--)
            {
                alerts[i].text = alerts[i - 1].text;
                alertLife[i] = alertLife[i - 1];
            }
            alerts[0].text = text;
            alertLife[0] = 5f;
        }

        public void SetSelectionBox(bool on, Vector2 a, Vector2 b)
        {
            if (selBox.gameObject.activeSelf != on) selBox.gameObject.SetActive(on);
            if (!on) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Vector2.Min(a, b), null, out Vector2 lo);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Vector2.Max(a, b), null, out Vector2 hi);
            selBox.anchoredPosition = lo;
            selBox.sizeDelta = hi - lo;
        }

        void Update()
        {
            if (Bench.Blind) return;
            if (game == null) return;
            float dt = Time.unscaledDeltaTime;
            if (game.state == GameState.Title)
            {
                Color c = promptText.color;
                c.a = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 3.9f);
                promptText.color = c;
                return;
            }

            shownSupply = Mathf.MoveTowards(shownSupply, game.supply, Mathf.Max(60f, Mathf.Abs(game.supply - shownSupply) * 6f) * dt);
            supplyText.text = Mathf.RoundToInt(shownSupply).ToString("N0");
            float hq = Mathf.Clamp01(game.hq.hp / game.hq.maxHp);
            shownHq = Mathf.Lerp(shownHq, hq, 1f - Mathf.Exp(-8f * dt));
            hqFill.sizeDelta = new Vector2(260f * shownHq, 12);
            hqFillImage.color = Color.Lerp(Palette.Danger, Palette.Good, shownHq);

            for (int i = 0; i < alerts.Count; i++)
            {
                alertLife[i] -= dt;
                Color ac = alerts[i].color;
                ac.a = Mathf.Clamp01(alertLife[i]);
                alerts[i].color = ac;
            }

            if (hudRoot.gameObject.activeSelf && game.state == GameState.Playing) UpdateMarkers();
            refresh -= dt;
            if (refresh > 0) return;
            refresh = 0.1f;
            forceText.text = game.Population + " / " + game.PopCap;
            killsText.text = game.horde.kills.ToString("N0");
            incomeText.text = game.incomeRate > 0 ? "+" + game.incomeRate.ToString("0.#") + " / s" : "";
            hqText.text = "COMMAND POST  " + Mathf.RoundToInt(hq * 100) + "%";
            if (game.waveActive)
            {
                int left = game.horde.count + game.toSpawn;
                waveText.text = "WAVE " + game.wave;
                waveSub.text = left.ToString("N0") + " hostiles";
                waveSub.color = Palette.Danger;
                waveFillImage.color = Palette.Danger;
                waveFill.sizeDelta = new Vector2(420f * Mathf.Clamp01(left / Mathf.Max(1f, game.WaveTotal)), 5);
            }
            else
            {
                float tl = Mathf.Max(0, game.waveTimer);
                waveText.text = game.wave == 0 ? "PREPARE" : "WAVE " + game.wave + " CLEARED";
                waveSub.text = "Next wave in " + Mathf.CeilToInt(tl) + " s.  Space calls it now.";
                waveSub.color = Palette.UiDim;
                waveFillImage.color = Palette.Accent;
                waveFill.sizeDelta = new Vector2(420f * Mathf.Clamp01(tl / 30f), 5);
            }

            // One card per selected kind, stacked from the bottom.
            var sel = game.ctrl.selected;
            int[] num = new int[Types];
            float[] health = new float[Types];
            foreach (var u in sel)
            {
                if (u == null || u.dead) continue;
                num[(int)u.type]++;
                health[(int)u.type] += Mathf.Clamp01(u.hp / u.maxHp);
            }
            int row = 0;
            for (int i = 0; i < Types; i++)
            {
                bool on = num[i] > 0;
                if (cards[i].activeSelf != on) cards[i].SetActive(on);
                if (!on) continue;
                ((RectTransform)cards[i].transform).anchoredPosition = new Vector2(266 + (row / 4) * 156, 22 + (row % 4) * 53 + (row >= 4 ? 108 : row % 4 >= 2 && false ? 0 : 0));
                row++;
                cardCount[i].text = num[i].ToString();
                float f = health[i] / num[i];
                cardHp[i].rectTransform.sizeDelta = new Vector2(130f * f, 3);
                cardHp[i].color = Color.Lerp(Palette.Danger, Palette.Good, f);
            }
            selTitle.text = row == 0 ? "Drag a box over troops,\nor press F for everyone." : "";

            UpdateGoals();
            speedText.text = game.speed.ToString("0") + "x";
            speedText.color = game.speed > 1f ? Amber : Bone;
            bool draft = game.offers.Count > 0 && game.state == GameState.Playing;
            if (draftRoot.gameObject.activeSelf != draft) draftRoot.gameObject.SetActive(draft);
            if (draft) { rerollText.text = game.RerollPrice == 0 ? "Reroll   free" : "Reroll   " + game.RerollPrice; rerollText.color = game.supply >= game.RerollPrice ? Bone : Palette.Danger; }
            for (int i = 0; draft && i < 3; i++)
            {
                bool has = i < game.offers.Count;
                if (draftCard[i].activeSelf != has) draftCard[i].SetActive(has);
                if (!has) continue;
                var o = game.offers[i];
                draftName[i].text = o.name;
                draftText[i].text = o.text;
                draftRank[i].text = Ranks[o.rare];
                draftRank[i].color = draftEdge[i].color = RankInk[o.rare];
                draftName[i].color = o.rare == 0 ? Bone : RankInk[o.rare];
                draftIcon[i].sprite = icons[Mathf.Clamp(o.icon, 0, icons.Length - 1)];
            }

            var mode = game.ctrl.mode;
            for (int i = 0; i < Commands; i++)
            {
                bool afford = game.supply >= CmdCost[i];
                float wait = i == 13 ? game.airstrikeReady : i == 17 ? game.gunshipReady : i == 18 ? game.spectreReady : 0f, full = i == 18 ? Game.SpectreCooldown : i == 17 ? Game.GunshipCooldown : Game.AirstrikeCooldown;
                bool ready = wait <= 0;
                if (i == 12) CmdCost[i] = Game.CostNest;
                if (i == 13) CmdCost[i] = game.AirstrikePrice;
                if (i == 17) CmdCost[i] = game.GunshipPrice;
                if (i == 18) CmdCost[i] = game.SpectrePrice;
                if (i < RtsController.Recruits) CmdCost[i] = game.CostOf((UnitType)i);
                cmdGroup[i].alpha = afford && ready ? 1f : 0.5f;
                cmdCost[i].color = afford ? Amber : Palette.Danger;
                cmdCool[i].rectTransform.sizeDelta = new Vector2(58, ready ? 0 : 60f * Mathf.Clamp01(wait / full));
                bool active = i >= RtsController.Recruits && mode == RtsController.Orders[i - RtsController.Recruits];
                cmdRim[i].enabled = active;
                cmdIcon[i].color = active ? Amber : Bone;
                cmdCost[i].text = wait > 0 ? Mathf.CeilToInt(wait) + "s" : CmdCost[i].ToString();
            }

            bool tip = hovered >= 0;
            if (tipRoot.gameObject.activeSelf != tip) tipRoot.gameObject.SetActive(tip);
            if (tip)
            {
                tipTitle.text = CmdName[hovered].ToUpperInvariant();
                tipMeta.text = CmdCost[hovered] + " SUPPLY   [" + CmdKey[hovered] + "]";
                tipBody.text = CmdText[hovered];
            }

            string hint = "";
            switch (mode)
            {
                case OrderMode.Sandbag: hint = "Click or drag to stack sandbags.  Right-click to stop."; break;
                case OrderMode.Wire: hint = "Click or drag to lay razor wire.  Right-click to stop."; break;
                case OrderMode.Secure: hint = "Click a standing building next to your troops to hold it as a supply depot."; break;
                case OrderMode.Fob: hint = "Click open ground or rubble to raise a base. Recruits will arrive there."; break;
                case OrderMode.Nest: hint = "Click to dig in a machine-gun nest.  Right-click to stop."; break;
                case OrderMode.Airstrike: hint = "Click to call the strike.  R rotates it.  Keep your own troops clear."; break;
                case OrderMode.Spectre: hint = "Click where the AC-130 should circle.  Right-click to stop."; break;
                case OrderMode.Gunship: hint = "Click where the gunship should circle.  Right-click to stop."; break;
                case OrderMode.Demolish: hint = "Click a building to bring it down on everything around it."; break;
            }
            if (hint.Length == 0 && hoverText != null) hint = hoverText;
            bool showHint = hint.Length > 0;
            if (hintRoot.gameObject.activeSelf != showHint) hintRoot.gameObject.SetActive(showHint);
            if (showHint) hintText.text = hint;
        }
    }
}
