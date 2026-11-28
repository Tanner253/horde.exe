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
        const int Commands = 11, MaxCards = 30;

        Game game;
        RectTransform canvasRect, hudRoot, titleRoot, pauseRoot, endRoot, selBox, hqFill, waveFill, bannerRoot, tipRoot, hintRoot;
        TextMeshProUGUI supplyText, incomeText, forceText, waveText, waveSub, killsText, hqText, hintText, bannerTitle, bannerSub,
            promptText, endTitle, endStats, volText, selTitle, selIdle, tipTitle, tipMeta, tipBody;
        Image flash, fade, hqFillImage, waveFillImage;
        TMP_FontAsset anton, oswald, roboto;
        readonly Sprite[] icons = new Sprite[12];
        Sprite gradient;

        readonly Image[] cmdIcon = new Image[Commands], cmdRim = new Image[Commands];
        readonly TextMeshProUGUI[] cmdCost = new TextMeshProUGUI[Commands];
        readonly CanvasGroup[] cmdGroup = new CanvasGroup[Commands];
        readonly GameObject[] cards = new GameObject[MaxCards];
        readonly Image[] cardIcon = new Image[MaxCards], cardHp = new Image[MaxCards];
        readonly List<TextMeshProUGUI> alerts = new List<TextMeshProUGUI>();
        readonly List<float> alertLife = new List<float>();
        float shownSupply, shownHq = 1f, refresh;
        int hovered = -1;
        Coroutine bannerCo;

        static readonly string[] CmdKey = { "Z", "X", "C", "B", "N", "Q", "E", "M", "G", "J", "K" };
        static readonly string[] CmdName = { "Rifle Squad", "Flamethrower", "Gun Truck", "Sandbags", "Razor Wire", "Airstrike", "Demolition", "MG Nest", "Secure Building", "Roof Snipers", "Forward Base" };
        static readonly int[] CmdCost = { Game.CostSquad, Game.CostFlamer, Game.CostHumvee, Game.CostSandbag, Game.CostWire, Game.CostAirstrike, Game.CostDemolish, Game.CostNest, Game.CostSecure, Game.CostSnipers, Game.CostFob };
        static readonly string[] CmdText =
        {
            "Four riflemen. Long reach, steady fire. The backbone of the line.",
            "One trooper with a flamethrower. Short reach, burns everything in a cone.",
            "Armoured truck with a roof gun. Fast, tough, shreds crowds at range.",
            "A barricade the horde must chew through. Troops fire over it. Drag to build a line.",
            "Slows and cuts whatever walks through it. Wears out under a crowd.",
            "A line of bombs that leaves the ground burning. R rotates. Keep your own troops clear.",
            "Bring a building down on everything around it. Leaves rubble you can build on.",
            "A dug-in machine gun that fires on its own at anything in sight.",
            "Hold a standing building next to your troops as a depot: +1.5 supply per second.",
            "A sniper team on a rooftop. Very long reach, hits hard, good against brutes.",
            "Raise a base on rubble: +2 supply per second, heals troops, reinforcements can arrive here."
        };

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

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, float fontSize = 26)
        {
            var rt = Box(parent, label, Palette.A(Palette.UiPanelLight, 0.96f), anchor, new Vector2(0.5f, 0.5f), pos, size, true);
            Frame(rt, Palette.A(Palette.Accent, 0.55f));
            var b = rt.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.Lerp(Color.white, Palette.Accent, 0.6f);
            colors.pressedColor = Palette.Accent;
            colors.selectedColor = Color.white;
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
                var tex = Resources.Load<Texture2D>("UI/icon_" + i);
                if (tex != null) icons[i] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            var grad = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float k = y / 31f;
                grad.SetPixel(0, y, Color.Lerp(Palette.UiPanel, Palette.UiPanelLight, k * k * 0.8f));
            }
            grad.Apply();
            gradient = Sprite.Create(grad, new Rect(0, 0, 1, 32), new Vector2(0.5f, 0.5f));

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

        RectTransform Bar(Transform parent, string name, bool top, float height)
        {
            var rt = Strip(parent, name, Color.white, top, height, true);
            var img = rt.GetComponent<Image>();
            img.sprite = gradient;
            img.color = new Color(1, 1, 1, 0.94f);
            Strip(rt, "Rule", Palette.A(Palette.Accent, 0.85f), !top, 2);
            return rt;
        }

        void BuildHud()
        {
            hudRoot = Stretch(canvasRect, "Hud", Color.clear, false);

            // ---- top bar ----
            var top = Bar(hudRoot, "TopBar", true, 66);
            Icon(top, 11, 40, Palette.Accent, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26, 2));
            Label(top, "SUPPLY", roboto, 13, Palette.UiDim, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(0, 1), new Vector2(78, -8), new Vector2(120, 16), 14f);
            supplyText = Label(top, "0", oswald, 36, Palette.Accent, TextAlignmentOptions.Left, new Vector2(0, 0), new Vector2(0, 0), new Vector2(78, 4), new Vector2(130, 42), 2f);
            incomeText = Label(top, "", roboto, 16, Palette.Good, TextAlignmentOptions.Left, new Vector2(0, 0), new Vector2(0, 0), new Vector2(196, 12), new Vector2(110, 22));
            Box(top, "Sep", Palette.A(Palette.UiDim, 0.35f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(312, 1), new Vector2(1, 40));
            Icon(top, 0, 34, Palette.UiText, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(332, 2));
            Label(top, "FORCE", roboto, 13, Palette.UiDim, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(0, 1), new Vector2(378, -8), new Vector2(120, 16), 14f);
            forceText = Label(top, "0 / 60", oswald, 30, Palette.UiText, TextAlignmentOptions.Left, new Vector2(0, 0), new Vector2(0, 0), new Vector2(378, 6), new Vector2(160, 38), 2f);

            waveText = Label(top, "", anton, 34, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(520, 40), 10f);
            var wb = Box(top, "WaveBar", Palette.A(Palette.Shadow, 0.9f), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(-250, 12), new Vector2(300, 6));
            waveFill = Box(wb, "Fill", Palette.Danger, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(300, 6));
            waveFillImage = waveFill.GetComponent<Image>();
            waveSub = Label(top, "", roboto, 14, Palette.UiDim, TextAlignmentOptions.Left, new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(64, 5), new Vector2(330, 20), 4f);

            Label(top, "KILLS", roboto, 13, Palette.UiDim, TextAlignmentOptions.Right, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-330, -8), new Vector2(120, 16), 14f);
            killsText = Label(top, "0", oswald, 30, Palette.UiText, TextAlignmentOptions.Right, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-330, 6), new Vector2(160, 38), 2f);
            Box(top, "Sep", Palette.A(Palette.UiDim, 0.35f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-308, 1), new Vector2(1, 40));
            hqText = Label(top, "COMMAND POST", roboto, 13, Palette.UiDim, TextAlignmentOptions.Left, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -10), new Vector2(264, 16), 10f);
            var hb = Box(top, "HqBar", Palette.A(Palette.Shadow, 0.9f), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-26, 14), new Vector2(264, 16));
            Frame(hb, Palette.A(Palette.UiDim, 0.5f));
            hqFill = Box(hb, "Fill", Palette.Good, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(2, 0), new Vector2(260, 12));
            hqFillImage = hqFill.GetComponent<Image>();

            // ---- bottom console ----
            var console = Bar(hudRoot, "Console", false, 214);
            var mapFrame = Box(console, "MapFrame", Palette.A(Palette.Shadow, 1f), new Vector2(0, 0), new Vector2(0, 0), new Vector2(14, 10), new Vector2(194, 194), true);
            Frame(mapFrame, Palette.A(Palette.Accent, 0.6f));
            var mapBox = Box(mapFrame, "Minimap", Color.clear, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(188, 188));
            var raw = mapBox.gameObject.AddComponent<RawImage>();
            mapBox.gameObject.AddComponent<Minimap>().Init(game, raw);

            var sel = Box(console, "Selection", Palette.A(Palette.Shadow, 0.55f), new Vector2(0, 0), new Vector2(0, 0), new Vector2(222, 10), new Vector2(640, 194), true);
            Frame(sel, Palette.A(Palette.UiDim, 0.35f));
            selTitle = Label(sel, "", oswald, 22, Palette.Accent, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -10), new Vector2(608, 28), 5f);
            selIdle = Label(sel, "", roboto, 16, Palette.UiDim, TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -44), new Vector2(608, 140), 1f);
            selIdle.lineSpacing = 22;
            for (int i = 0; i < MaxCards; i++)
            {
                var card = Box(sel, "Card", Palette.A(Palette.UiPanelLight, 0.95f), new Vector2(0, 1), new Vector2(0, 1), new Vector2(16 + (i % 10) * 61, -46 - (i / 10) * 48), new Vector2(56, 43));
                Frame(card, Palette.A(Palette.UiDim, 0.4f));
                cardIcon[i] = Icon(card, 0, 28, Palette.UiText, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 4));
                Box(card, "HpBack", Palette.A(Palette.Shadow, 1f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 3), new Vector2(48, 4));
                cardHp[i] = Box(card, "Hp", Palette.Good, new Vector2(0, 0), new Vector2(0, 0), new Vector2(4, 3), new Vector2(48, 4)).GetComponent<Image>();
                cards[i] = card.gameObject;
                card.gameObject.SetActive(false);
            }

            float bw = 104, bh = 60, gap = 6;
            var grid = Box(console, "Commands", Color.clear, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-14, 10), new Vector2(4 * bw + 3 * gap, 3 * bh + 2 * gap));
            for (int i = 0; i < Commands; i++)
            {
                int idx = i;
                var rt = Box(grid, CmdName[i], Palette.A(Palette.UiPanelLight, 0.96f), new Vector2(0, 1), new Vector2(0, 1), new Vector2((i % 4) * (bw + gap), -(i / 4) * (bh + gap)), new Vector2(bw, bh), true);
                cmdGroup[i] = rt.gameObject.AddComponent<CanvasGroup>();
                Frame(rt, i == 5 || i == 6 ? Palette.A(Palette.Danger, 0.7f) : Palette.A(Palette.UiDim, 0.45f));
                cmdRim[i] = Box(rt, "Active", Palette.Accent, new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(bw, 3)).GetComponent<Image>();
                var b = rt.gameObject.AddComponent<Button>();
                var colors = b.colors;
                colors.highlightedColor = Color.Lerp(Color.white, Palette.Accent, 0.45f);
                colors.pressedColor = Palette.Accent;
                colors.selectedColor = Color.white;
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
                cmdIcon[i] = Icon(rt, i, 38, Palette.UiText, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 5));
                var chip = Box(rt, "Key", Palette.A(Palette.Accent, 0.95f), new Vector2(0, 1), new Vector2(0, 1), new Vector2(3, -3), new Vector2(20, 18));
                Label(chip, CmdKey[i], oswald, 14, Palette.Shadow, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20, 18));
                cmdCost[i] = Label(rt, CmdCost[i].ToString(), oswald, 15, Palette.Accent, TextAlignmentOptions.Right, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-6, 2), new Vector2(90, 18), 1f);
            }

            // Tooltip above the command card.
            tipRoot = Box(hudRoot, "Tooltip", Palette.A(Palette.UiPanel, 0.96f), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-14, 224), new Vector2(4 * bw + 3 * gap, 118));
            Frame(tipRoot, Palette.A(Palette.Accent, 0.6f));
            tipTitle = Label(tipRoot, "", oswald, 24, Palette.UiText, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -8), new Vector2(300, 30), 4f);
            tipMeta = Label(tipRoot, "", oswald, 18, Palette.Accent, TextAlignmentOptions.Right, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -11), new Vector2(200, 24), 2f);
            tipBody = Label(tipRoot, "", roboto, 15, Palette.UiDim, TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -44), new Vector2(4 * bw + 3 * gap - 28, 66), 0.5f);
            tipBody.lineSpacing = 12;
            tipRoot.gameObject.SetActive(false);

            // Order-mode instruction pill and the alert feed.
            hintRoot = Box(hudRoot, "Hint", Palette.A(Palette.UiPanel, 0.9f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-100, 230), new Vector2(900, 38));
            Frame(hintRoot, Palette.A(Palette.Accent, 0.5f));
            hintText = Label(hintRoot, "", roboto, 16, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880, 30), 1f);
            hintRoot.gameObject.SetActive(false);
            for (int i = 0; i < 5; i++)
            {
                alerts.Add(Label(hudRoot, "", roboto, 18, Palette.UiText, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -92 - i * 28), new Vector2(700, 24), 2f));
                alertLife.Add(0);
            }

            bannerRoot = Box(hudRoot, "Banner", Palette.A(Palette.UiPanel, 0.72f), new Vector2(0.5f, 0.7f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 150));
            bannerRoot.anchorMin = new Vector2(0, 0.7f);
            bannerRoot.anchorMax = new Vector2(1, 0.7f);
            bannerRoot.sizeDelta = new Vector2(0, 150);
            Strip(bannerRoot, "Top", Palette.A(Palette.Accent, 0.7f), true, 2);
            Strip(bannerRoot, "Bottom", Palette.A(Palette.Accent, 0.7f), false, 2);
            bannerTitle = Label(bannerRoot, "", anton, 80, Palette.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(1700, 92), 16f);
            bannerSub = Label(bannerRoot, "", roboto, 22, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(1700, 30), 4f);
            bannerRoot.gameObject.SetActive(false);

            selBox = Box(canvasRect, "SelectionBox", Palette.A(Palette.Accent, 0.1f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), Vector2.zero, Vector2.zero);
            Frame(selBox, Palette.Accent, 2f);
            selBox.gameObject.SetActive(false);
        }

        void BuildTitle()
        {
            titleRoot = Stretch(canvasRect, "Title", Palette.A(Palette.Shadow, 0.5f), true);
            Label(titleRoot, "HORDE.EXE", anton, 210, Palette.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 0.63f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800, 230), 14f);
            Label(titleRoot, "HOLD THE CORDON  /  ENDLESS SIEGE  /  NO RELIEF", oswald, 26, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.49f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 40), 18f);
            MakeButton(titleRoot, "DEPLOY", new Vector2(0.5f, 0.37f), Vector2.zero, new Vector2(420, 74), () => game.StartRun(), 34);
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                MakeButton(titleRoot, "QUIT", new Vector2(0.5f, 0.37f), new Vector2(0, -92), new Vector2(420, 54), () => Application.Quit(), 22);
            promptText = Label(titleRoot, "OR PRESS ENTER", roboto, 16, Palette.UiDim, TextAlignmentOptions.Center, new Vector2(0.5f, 0.2f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 24), 12f);
            var help = Box(titleRoot, "Help", Palette.A(Palette.UiPanel, 0.82f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(1500, 96));
            Frame(help, Palette.A(Palette.UiDim, 0.4f));
            var h = Label(help,
                "<color=#E8B84A>DRAG</color> select    <color=#E8B84A>RIGHT-CLICK</color> move    <color=#E8B84A>WASD</color> pan    <color=#E8B84A>WHEEL</color> zoom    <color=#E8B84A>[ ]</color> rotate    <color=#E8B84A>V</color> street view    <color=#E8B84A>T</color> cut away buildings    <color=#E8B84A>F</color> select all\n" +
                "<color=#E8B84A>CTRL+1-9</color> set group    <color=#E8B84A>1-9</color> recall    <color=#E8B84A>H</color> command post    <color=#E8B84A>SPACE</color> call the wave    <color=#E8B84A>ESC</color> pause    Hover the command card for everything else.",
                roboto, 16, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1460, 70), 1f);
            h.lineSpacing = 26;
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
                            "</color>\nTROOPS LOST   <color=#E8B84A>" + game.lost + "</color>\nTIME   <color=#E8B84A>" + m + ":" + sec.ToString("00") + "</color>";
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
            alerts[0].text = "<color=#E8B84A>></color>  " + text.ToUpperInvariant();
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

            refresh -= dt;
            if (refresh > 0) return;
            refresh = 0.1f;
            forceText.text = game.Population + " / " + Game.PopCap;
            killsText.text = game.horde.kills.ToString("N0");
            incomeText.text = game.incomeRate > 0 ? "+" + game.incomeRate.ToString("0.#") + " / s" : "";
            hqText.text = "COMMAND POST   " + Mathf.RoundToInt(hq * 100) + "%";
            if (game.waveActive)
            {
                int left = game.horde.count + game.toSpawn;
                waveText.text = "WAVE " + game.wave;
                waveSub.text = left.ToString("N0") + " HOSTILES";
                waveSub.color = Palette.Danger;
                waveFillImage.color = Palette.Danger;
                waveFill.sizeDelta = new Vector2(300f * Mathf.Clamp01(left / Mathf.Max(1f, game.WaveTotal)), 6);
            }
            else
            {
                float tl = Mathf.Max(0, game.waveTimer);
                waveText.text = game.wave == 0 ? "PREPARE" : "WAVE " + game.wave + " CLEARED";
                waveSub.text = "NEXT IN " + Mathf.CeilToInt(tl) + "   SPACE TO CALL";
                waveSub.color = Palette.UiDim;
                waveFillImage.color = Palette.Accent;
                waveFill.sizeDelta = new Vector2(300f * Mathf.Clamp01(tl / 30f), 6);
            }

            // Selected-unit cards.
            var sel = game.ctrl.selected;
            int shown = 0, r = 0, fl = 0, tr = 0;
            for (int i = 0; i < sel.Count; i++)
            {
                var u = sel[i];
                if (u == null || u.dead) continue;
                if (u.type == UnitType.Rifle) r++; else if (u.type == UnitType.Flamer) fl++; else tr++;
                if (shown >= MaxCards) continue;
                if (!cards[shown].activeSelf) cards[shown].SetActive(true);
                int icon = u.type == UnitType.Rifle ? 0 : u.type == UnitType.Flamer ? 1 : 2;
                cardIcon[shown].sprite = icons[icon];
                float f = Mathf.Clamp01(u.hp / u.maxHp);
                cardHp[shown].rectTransform.sizeDelta = new Vector2(48f * f, 4);
                cardHp[shown].color = Color.Lerp(Palette.Danger, Palette.Good, f);
                shown++;
            }
            for (int i = shown; i < MaxCards; i++)
                if (cards[i].activeSelf) cards[i].SetActive(false);
            if (shown == 0)
            {
                selTitle.text = "NO UNITS SELECTED";
                selTitle.color = Palette.UiDim;
                selIdle.text = "Drag a box over your troops, or press F to select everyone.\nRight-click the ground to move.  Ctrl + number stores a group.";
            }
            else
            {
                string t = "";
                if (r > 0) t += r + (r == 1 ? " RIFLEMAN   " : " RIFLEMEN   ");
                if (fl > 0) t += fl + (fl == 1 ? " FLAMETHROWER   " : " FLAMETHROWERS   ");
                if (tr > 0) t += tr + (tr == 1 ? " GUN TRUCK" : " GUN TRUCKS");
                selTitle.text = t;
                selTitle.color = Palette.Accent;
                selIdle.text = "";
            }

            var mode = game.ctrl.mode;
            for (int i = 0; i < Commands; i++)
            {
                bool afford = game.supply >= CmdCost[i];
                bool ready = i != 5 || game.airstrikeReady <= 0;
                cmdGroup[i].alpha = afford && ready ? 1f : 0.38f;
                bool active = (i == 3 && mode == OrderMode.Sandbag) || (i == 4 && mode == OrderMode.Wire) || (i == 5 && mode == OrderMode.Airstrike) || (i == 6 && mode == OrderMode.Demolish) ||
                              (i == 7 && mode == OrderMode.Nest) || (i == 8 && mode == OrderMode.Secure) || (i == 9 && mode == OrderMode.Snipers) || (i == 10 && mode == OrderMode.Fob);
                cmdRim[i].enabled = active;
                cmdIcon[i].color = active ? Palette.Accent : Palette.UiText;
                cmdCost[i].text = i == 5 && game.airstrikeReady > 0 ? Mathf.CeilToInt(game.airstrikeReady) + "s" : CmdCost[i].ToString();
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
                case OrderMode.Snipers: hint = "Click a standing building to put a sniper team on its roof."; break;
                case OrderMode.Fob: hint = "Click the rubble of a demolished building to raise a forward base."; break;
                case OrderMode.Nest: hint = "Click to dig in a machine-gun nest.  Right-click to stop."; break;
                case OrderMode.Airstrike: hint = "Click to call the strike.  R rotates it.  Keep your own troops clear."; break;
                case OrderMode.Demolish: hint = "Click a building to bring it down on everything around it."; break;
            }
            bool showHint = hint.Length > 0;
            if (hintRoot.gameObject.activeSelf != showHint) hintRoot.gameObject.SetActive(showHint);
            if (showHint) hintText.text = hint;
        }
    }
}
