using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Horde
{
    // The whole interface, built in code with uGUI and TextMeshPro: title, in-game HUD, pause and
    // end screens, all coloured from the palette.
    public class Hud : MonoBehaviour
    {
        Game game;
        RectTransform canvasRect, hudRoot, titleRoot, pauseRoot, endRoot, selBox, hqFill, bannerRoot;
        TextMeshProUGUI supplyText, forceText, waveText, waveSub, killsText, hintText, toastText, bannerTitle, bannerSub, promptText, endTitle, endStats, volText, hqText;
        Image flash, fade;
        readonly Image[] cmdBg = new Image[11];
        readonly TextMeshProUGUI[] cmdCost = new TextMeshProUGUI[11];
        readonly CanvasGroup[] cmdGroup = new CanvasGroup[11];
        float shownSupply, shownHq = 1f, toastT, refresh;
        Coroutine bannerCo;

        static readonly string[] CmdKey = { "Z", "X", "C", "B", "N", "Q", "E", "M", "G", "J", "K" };
        TextMeshProUGUI selText, supplyCaption;
        static readonly string[] CmdName = { "RIFLE SQUAD", "FLAMETHROWER", "GUN TRUCK", "SANDBAGS", "RAZOR WIRE", "AIRSTRIKE", "DEMOLITION", "MG NEST", "SECURE BLDG", "ROOF SNIPERS", "FORWARD BASE" };
        static readonly int[] CmdCost = { Game.CostSquad, Game.CostFlamer, Game.CostHumvee, Game.CostSandbag, Game.CostWire, Game.CostAirstrike, Game.CostDemolish, Game.CostNest, Game.CostSecure, Game.CostSnipers, Game.CostFob };

        public bool PointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        // ---- builders ------------------------------------------------------------------------

        RectTransform Box(Transform parent, string name, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool raycast = true)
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

        TextMeshProUGUI Label(Transform parent, string text, float size, Color c, TextAlignmentOptions align, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, float spacing = 4f, bool outline = true)
        {
            var rt = Box(parent, "Text", Color.clear, anchor, pivot, pos, box);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.fontStyle = FontStyles.Bold;
            t.characterSpacing = spacing;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = Mathf.Max(8f, size * 0.35f);
            if (outline)
            {
                t.outlineWidth = 0.17f;
                t.outlineColor = Palette.Shadow;
            }
            return t;
        }

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, float fontSize = 26)
        {
            var rt = Box(parent, label, Palette.A(Palette.UiPanelLight, 0.95f), anchor, new Vector2(0.5f, 0.5f), pos, size);
            Box(rt, "Edge", Palette.Accent, new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(size.x, 3), false);
            var b = rt.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.Lerp(Color.white, Palette.Accent, 0.55f);
            colors.pressedColor = Palette.Accent;
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            b.onClick.AddListener(onClick);
            Label(rt, label, fontSize, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, 6f, false);
            return b;
        }

        public void Init(Game g)
        {
            game = g;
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
            Color panel = Palette.A(Palette.UiPanel, 0.82f);

            var left = Box(hudRoot, "Supply", panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(300, 96));
            Box(left, "Edge", Palette.Accent, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(4, 96), false);
            supplyCaption = Label(left, "SUPPLY", 18, Palette.UiDim, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -10), new Vector2(260, 24), 10f, false);
            supplyText = Label(left, "0", 44, Palette.Accent, TextAlignmentOptions.Left, new Vector2(0, 0), new Vector2(0, 0), new Vector2(22, 6), new Vector2(170, 56), 2f);
            forceText = Label(left, "FORCE 0/60", 18, Palette.UiText, TextAlignmentOptions.Right, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 14), new Vector2(190, 24), 2f, false);

            var mid = Box(hudRoot, "Wave", panel, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(520, 96));
            waveText = Label(mid, "", 34, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(500, 44), 8f);
            waveSub = Label(mid, "", 20, Palette.UiDim, TextAlignmentOptions.Center, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(500, 28), 4f, false);

            var right = Box(hudRoot, "Status", panel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(340, 96));
            killsText = Label(right, "KILLS 0", 22, Palette.UiText, TextAlignmentOptions.Right, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -10), new Vector2(300, 30), 5f, false);
            hqText = Label(right, "COMMAND POST", 16, Palette.UiDim, TextAlignmentOptions.Left, new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 34), new Vector2(300, 22), 6f, false);
            var bar = Box(right, "HqBack", Palette.A(Palette.Shadow, 0.9f), new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 14), new Vector2(304, 16), false);
            hqFill = Box(bar, "HqFill", Palette.Good, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(2, 0), new Vector2(300, 12), false);

            // Bottom console: minimap, selection read-out, command card.
            var console = Box(hudRoot, "Console", Palette.A(Palette.UiPanel, 0.92f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 196));
            console.anchorMin = new Vector2(0, 0);
            console.anchorMax = new Vector2(1, 0);
            console.sizeDelta = new Vector2(0, 196);
            var rim = Box(console, "Rim", Palette.Accent, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 2), false);
            rim.anchorMin = new Vector2(0, 1);
            rim.anchorMax = new Vector2(1, 1);
            rim.sizeDelta = new Vector2(0, 2);
            var mapFrame = Box(console, "MapFrame", Palette.A(Palette.Shadow, 1f), new Vector2(0, 0), new Vector2(0, 0), new Vector2(12, 10), new Vector2(178, 178));
            var mapBox = Box(mapFrame, "Minimap", Color.clear, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(172, 172));
            var raw = mapBox.gameObject.AddComponent<RawImage>();
            mapBox.gameObject.AddComponent<Minimap>().Init(game, raw);
            selText = Label(console, "", 22, Palette.UiText, TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(214, -18), new Vector2(700, 160), 3f, false);
            selText.enableAutoSizing = false;
            selText.lineSpacing = 18;
            float w = 150, gap = 8;
            var barRoot = Box(console, "Commands", Color.clear, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 12), new Vector2(4 * w + 3 * gap, 172), false);
            for (int i = 0; i < 11; i++)
            {
                int idx = i;
                var rt = Box(barRoot, CmdName[i], panel, new Vector2(0, 0), new Vector2(0, 0), new Vector2((i % 4) * (w + gap), (2 - i / 4) * 58), new Vector2(w, 54));
                cmdBg[i] = rt.GetComponent<Image>();
                cmdGroup[i] = rt.gameObject.AddComponent<CanvasGroup>();
                var b = rt.gameObject.AddComponent<Button>();
                var colors = b.colors;
                colors.highlightedColor = Color.Lerp(Color.white, Palette.Accent, 0.5f);
                colors.pressedColor = Palette.Accent;
                colors.selectedColor = Color.white;
                colors.fadeDuration = 0.08f;
                b.colors = colors;
                b.onClick.AddListener(() => game.ctrl.Command(idx));
                Box(rt, "Edge", i == 5 || i == 6 ? Palette.Danger : Palette.Accent, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(w, 3), false);
                Label(rt, CmdKey[i], 15, Palette.Accent, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -5), new Vector2(30, 18), 0, false);
                Label(rt, CmdName[i], 15, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8, 6), new Vector2(w - 30, 20), 2f, false);
                cmdCost[i] = Label(rt, CmdCost[i].ToString(), 14, Palette.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(w - 8, 18), 2f, false);
            }

            hintText = Label(hudRoot, "", 20, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 212), new Vector2(1300, 28), 3f);
            toastText = Label(hudRoot, "", 26, Palette.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 250), new Vector2(1200, 36), 6f);

            bannerRoot = Box(hudRoot, "Banner", Color.clear, new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 160), false);
            bannerTitle = Label(bannerRoot, "", 78, Palette.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(1400, 96), 14f);
            bannerSub = Label(bannerRoot, "", 26, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(1400, 36), 5f);
            bannerRoot.gameObject.SetActive(false);

            selBox = Box(canvasRect, "Selection", Palette.A(Palette.Accent, 0.12f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), Vector2.zero, Vector2.zero, false);
            foreach (var edge in new[] { new Vector2(0.5f, 0), new Vector2(0.5f, 1) })
            {
                var e = Box(selBox, "Edge", Palette.Accent, edge, edge, Vector2.zero, new Vector2(0, 2), false);
                e.anchorMin = new Vector2(0, edge.y);
                e.anchorMax = new Vector2(1, edge.y);
                e.sizeDelta = new Vector2(0, 2);
            }
            foreach (var edge in new[] { new Vector2(0, 0.5f), new Vector2(1, 0.5f) })
            {
                var e = Box(selBox, "Edge", Palette.Accent, edge, edge, Vector2.zero, new Vector2(2, 0), false);
                e.anchorMin = new Vector2(edge.x, 0);
                e.anchorMax = new Vector2(edge.x, 1);
                e.sizeDelta = new Vector2(2, 0);
            }
            selBox.gameObject.SetActive(false);
        }

        void BuildTitle()
        {
            titleRoot = Stretch(canvasRect, "Title", Palette.A(Palette.Shadow, 0.45f), true);
            MakeButton(titleRoot, "PLAY  ENDLESS", new Vector2(0.5f, 0.36f), Vector2.zero, new Vector2(420, 72), () => game.StartRun(), 30);
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                MakeButton(titleRoot, "QUIT", new Vector2(0.5f, 0.36f), new Vector2(0, -90), new Vector2(420, 56), () => Application.Quit(), 24);
            Label(titleRoot, "HORDE.EXE", 170, Palette.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 200), 18f);
            Label(titleRoot, "HOLD THE CORDON. ENDLESS SIEGE. NO RELIEF.", 26, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.49f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 40), 12f);
            promptText = Label(titleRoot, "OR PRESS ENTER", 20, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.19f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 36), 14f);
            Label(titleRoot,
                "DRAG  select     RIGHT-CLICK  move     WASD  pan     WHEEL  zoom     [ ]  rotate     V  street view     T  cut away buildings     F  select all     H  command post\n" +
                "Z X C  reinforce     B N M  defences     G  secure building     J  roof snipers     K  forward base on rubble     Q  airstrike (R rotates)     E  demolish     CTRL+1-9  set group     1-9  recall     SPACE  call the wave     ESC  pause",
                17, Palette.UiDim, TextAlignmentOptions.Center, new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 80), 3f, false);
        }

        void BuildPause()
        {
            pauseRoot = Stretch(canvasRect, "Pause", Palette.A(Palette.Shadow, 0.72f), true);
            Label(pauseRoot, "PAUSED", 96, Palette.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 0.7f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 120), 20f);
            MakeButton(pauseRoot, "RESUME", new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(360, 64), () => game.TogglePause());
            MakeButton(pauseRoot, "RESTART", new Vector2(0.5f, 0.52f), new Vector2(0, -80), new Vector2(360, 64), () => StartCoroutine(FadeThen(() => game.Restart())));
            volText = Label(pauseRoot, "", 22, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(360, 30), 6f, false);
            MakeButton(pauseRoot, "-", new Vector2(0.5f, 0.52f), new Vector2(-150, -220), new Vector2(60, 52), () => SetVolume(-0.1f), 34);
            MakeButton(pauseRoot, "+", new Vector2(0.5f, 0.52f), new Vector2(150, -220), new Vector2(60, 52), () => SetVolume(0.1f), 34);
            SetVolume(0);
        }

        void SetVolume(float delta)
        {
            Sfx.Master = Mathf.Clamp01(Mathf.Round((Sfx.Master + delta) * 10f) / 10f);
            volText.text = "VOLUME  " + Mathf.RoundToInt(Sfx.Master * 100) + "%";
            if (delta != 0) game.sfx.Ui(game.sfx.click);
        }

        void BuildEnd()
        {
            endRoot = Stretch(canvasRect, "End", Palette.A(Palette.Shadow, 0.74f), true);
            endTitle = Label(endRoot, "", 120, Palette.Accent, TextAlignmentOptions.Center, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 150), 18f);
            endStats = Label(endRoot, "", 28, Palette.UiText, TextAlignmentOptions.Center, new Vector2(0.5f, 0.47f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 180), 6f, false);
            endStats.lineSpacing = 30;
            MakeButton(endRoot, "REDEPLOY", new Vector2(0.5f, 0.24f), Vector2.zero, new Vector2(380, 68), () => StartCoroutine(FadeThen(() => game.Restart())));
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
            endStats.text = "HOSTILES DOWN   " + game.horde.kills + "\nWAVES SURVIVED   " + Mathf.Max(0, game.wave - 1) +
                            "\nTROOPS LOST   " + game.lost + "\nTIME   " + m + ":" + sec.ToString("00");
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
            flash.color = Palette.A(c, 0.35f);
            StartCoroutine(Pulse(flash, 0.35f, 0.12f));
            yield return Ease.Tween(0.35f, k => bannerRoot.localScale = Vector3.one * k, Ease.OutBack);
            yield return new WaitForSecondsRealtime(hold);
            yield return Ease.Tween(0.2f, k => bannerRoot.localScale = Vector3.one * (1f - k), Ease.OutCubic);
            bannerRoot.gameObject.SetActive(false);
        }

        public void Toast(string text)
        {
            toastText.text = text.ToUpperInvariant();
            toastT = 2.2f;
            toastText.rectTransform.localScale = Vector3.one * 1.15f;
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
                c.a = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3.9f);
                promptText.color = c;
                return;
            }

            shownSupply = Mathf.MoveTowards(shownSupply, game.supply, Mathf.Max(60f, Mathf.Abs(game.supply - shownSupply) * 6f) * dt);
            supplyText.text = Mathf.RoundToInt(shownSupply).ToString();
            float hq = Mathf.Clamp01(game.hq.hp / game.hq.maxHp);
            shownHq = Mathf.Lerp(shownHq, hq, 1f - Mathf.Exp(-8f * dt));
            hqFill.sizeDelta = new Vector2(300f * shownHq, 12);
            hqFill.GetComponent<Image>().color = Color.Lerp(Palette.Danger, Palette.Good, shownHq);

            toastT -= dt;
            toastText.rectTransform.localScale = Vector3.Lerp(toastText.rectTransform.localScale, Vector3.one, 1f - Mathf.Exp(-12f * dt));
            Color tc = toastText.color;
            tc.a = Mathf.Clamp01(toastT * 2f);
            toastText.color = tc;

            refresh -= dt;
            if (refresh > 0) return;
            refresh = 0.1f;
            forceText.text = "FORCE " + game.Population + "/" + Game.PopCap;
            supplyCaption.text = game.incomeRate > 0 ? "SUPPLY  +" + game.incomeRate.ToString("0.#") + "/S" : "SUPPLY";
            killsText.text = "KILLS " + game.horde.kills;
            if (game.waveActive)
            {
                waveText.text = "WAVE " + game.wave;
                waveSub.text = (game.horde.count + game.toSpawn) + " HOSTILES REMAINING";
                waveSub.color = Palette.Danger;
            }
            else
            {
                waveText.text = game.wave == 0 ? "PREPARE" : "WAVE " + game.wave + " CLEARED";
                waveSub.text = "NEXT WAVE IN " + Mathf.CeilToInt(Mathf.Max(0, game.waveTimer)) + "   [SPACE] CALL IT EARLY";
                waveSub.color = Palette.UiDim;
            }

            // Selection read-out: counts by type and overall condition.
            var sel = game.ctrl.selected;
            if (sel.Count == 0) selText.text = "<color=#8B8878>NO SELECTION</color>\nDrag a box over your troops, or press F to select everyone.";
            else
            {
                int r = 0, fl = 0, tr = 0;
                float hp = 0, max = 0;
                foreach (var u in sel)
                {
                    if (u == null) continue;
                    if (u.type == UnitType.Rifle) r++; else if (u.type == UnitType.Flamer) fl++; else tr++;
                    hp += Mathf.Max(0, u.hp);
                    max += u.maxHp;
                }
                string t = "<color=#E8B84A>" + sel.Count + " SELECTED</color>   CONDITION " + Mathf.RoundToInt(100f * hp / Mathf.Max(1f, max)) + "%\n";
                if (r > 0) t += r + " RIFLEMEN     ";
                if (fl > 0) t += fl + " FLAMETHROWERS     ";
                if (tr > 0) t += tr + " GUN TRUCKS";
                selText.text = t + "\n<color=#8B8878>Right-click to move.  Ctrl+number stores this group.</color>";
            }
            var mode = game.ctrl.mode;
            for (int i = 0; i < 11; i++)
            {
                bool afford = game.supply >= CmdCost[i];
                bool ready = i != 5 || game.airstrikeReady <= 0;
                cmdGroup[i].alpha = afford && ready ? 1f : 0.45f;
                bool active = (i == 3 && mode == OrderMode.Sandbag) || (i == 4 && mode == OrderMode.Wire) || (i == 5 && mode == OrderMode.Airstrike) || (i == 6 && mode == OrderMode.Demolish) || (i == 7 && mode == OrderMode.Nest) || (i == 8 && mode == OrderMode.Secure) || (i == 9 && mode == OrderMode.Snipers) || (i == 10 && mode == OrderMode.Fob);
                cmdBg[i].color = active ? Palette.A(Color.Lerp(Palette.UiPanelLight, Palette.Accent, 0.35f), 0.95f) : Palette.A(Palette.UiPanel, 0.82f);
                cmdCost[i].text = i == 5 && game.airstrikeReady > 0 ? "REARMING " + Mathf.CeilToInt(game.airstrikeReady) : CmdCost[i].ToString();
            }
            switch (mode)
            {
                case OrderMode.Sandbag: hintText.text = "CLICK OR DRAG TO STACK SANDBAGS.  THEY BLOCK THE HORDE; YOUR TROOPS FIRE OVER THEM.  RIGHT-CLICK TO STOP."; break;
                case OrderMode.Wire: hintText.text = "CLICK OR DRAG TO LAY RAZOR WIRE.  IT SLOWS AND CUTS WHATEVER WALKS THROUGH.  RIGHT-CLICK TO STOP."; break;
                case OrderMode.Secure: hintText.text = "CLICK A STANDING BUILDING NEXT TO YOUR TROOPS TO HOLD IT AS A SUPPLY DEPOT.  +1.5 SUPPLY PER SECOND."; break;
                case OrderMode.Snipers: hintText.text = "CLICK A STANDING BUILDING TO PUT A SNIPER TEAM ON ITS ROOF."; break;
                case OrderMode.Fob: hintText.text = "CLICK THE RUBBLE OF A DEMOLISHED BUILDING TO RAISE A FORWARD BASE THERE."; break;
                case OrderMode.Nest: hintText.text = "CLICK TO DIG IN A MACHINE-GUN NEST.  IT FIRES ON ITS OWN AT ANYTHING IN SIGHT.  RIGHT-CLICK TO STOP."; break;
                case OrderMode.Airstrike: hintText.text = "CLICK TO CALL THE STRIKE.  [R] ROTATES IT.  KEEP YOUR OWN TROOPS CLEAR."; break;
                case OrderMode.Demolish: hintText.text = "CLICK A BUILDING TO BRING IT DOWN ON EVERYTHING AROUND IT."; break;
                default: hintText.text = ""; break;
            }
        }
    }
}
