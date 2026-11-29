using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Horde
{
    // How the interface is drawn. Everything is laid out in units that stay the same size to the eye: the panel's
    // scale follows the window, so a desktop always has at least 1000 x 650 of them and a phone at least 640 x 360.
    // Type is drawn at the screen's full resolution whatever the 3D scene is being rendered at.
    public class Ui : MonoBehaviour
    {
        public static Ui I;
        public static VisualElement Root;
        public static float Scale = 1f;      // screen pixels to one unit
        public static bool Compact;          // a phone, or a window as small as one
        public static bool Touch;            // the last thing used was a finger
        public static Vector2 Size;          // of the screen, in units
        public static event Action Changed;

        // For trying other screens in the Editor: how many pixels this one packs into a point.
        public static float TestDpr = 0;
        public static bool TestTouch;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern float HordeDpr();
        [DllImport("__Internal")] static extern float HordeInset(int side);
        [DllImport("__Internal")] static extern int HordeCoarse();
        [DllImport("__Internal")] static extern int HordeCanFull();
        [DllImport("__Internal")] static extern void HordeFull();
#else
        static float HordeDpr() { return 1f; }
        static float HordeInset(int side) { return 0f; }
        static int HordeCoarse() { return 0; }
        static int HordeCanFull() { return 1; }
        static void HordeFull() { Screen.fullScreen = !Screen.fullScreen; }
#endif

        public static bool CanFullscreen { get { return HordeCanFull() != 0; } }
        public static void Fullscreen() { HordeFull(); }

        PanelSettings settings;
        UIDocument doc;
        Vector2Int was;
        float checkT, dprWas;
        // How the 3D scene keeps up: fewer of its pixels when frames run long, back again when they do not.
        float quality = 1f, slowT, fastT;
        public static float QualityLimit = 1f;

        public static void Boot()
        {
            if (I != null) { I.Make(); return; }
            var go = new GameObject("Ui");
            DontDestroyOnLoad(go);
            I = go.AddComponent<Ui>();
            QualityLimit = PlayerPrefs.GetFloat("quality", 1f);
            Touch = HordeCoarse() != 0;
            I.Make();
        }

        void Make()
        {
            if (doc == null)
            {
                settings = Instantiate(Resources.Load<PanelSettings>("UI/HudPanel"));
                settings.scaleMode = PanelScaleMode.ConstantPixelSize;
                settings.sortingOrder = 100;
                doc = gameObject.AddComponent<UIDocument>();
                doc.panelSettings = settings;
            }
            Root = doc.rootVisualElement;
            Root.Clear();
            Root.AddToClassList("root");
            Root.pickingMode = PickingMode.Ignore;
            was = Vector2Int.zero;
            Fit();
        }

        void Fit()
        {
            float dpr = TestDpr > 0 ? TestDpr : Mathf.Max(0.5f, HordeDpr());
            was = new Vector2Int(Screen.width, Screen.height);
            dprWas = dpr;
            float w = Screen.width / dpr, h = Screen.height / dpr;
            float wide = Mathf.Clamp(Mathf.Min(h / 820f, w / 1300f), 0.8f, 3f);
            Compact = h / wide < 600f || w / wide < 960f;
            float s = Compact ? Mathf.Clamp(Mathf.Min(h / 390f, w / 740f), 0.6f, 2f) : wide;
            Scale = s * dpr;
            settings.scale = Scale;
            Size = new Vector2(Screen.width, Screen.height) / Scale;
            // Clear of a notch or a rounded corner.
            float l = HordeInset(0) / s, r = HordeInset(1) / s, t = HordeInset(2) / s, b = HordeInset(3) / s;
            Safe = new Vector4(l, r, t, b);
            Classes();
            Resolution();
            if (Changed != null) Changed();
        }

        public static Vector4 Safe;

        void Classes()
        {
            Root.EnableInClassList("compact", Compact);
            Root.EnableInClassList("wide", !Compact);
            Root.EnableInClassList("touch", Touch);
            Root.EnableInClassList("mouse", !Touch);
        }

        // The scene itself never draws more than about two million pixels; the type on top of it draws them all.
        void Resolution()
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer) return;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            float budget = Touch ? 1.0e6f : 2.4e6f, px = Mathf.Max(1f, Screen.width * (float)Screen.height);
            float v = Mathf.Min(1f, Mathf.Sqrt(budget / px)) * quality * QualityLimit;
            v = Mathf.Clamp(Mathf.Round(v * 20f) / 20f, 0.3f, 1f);
            if (Mathf.Abs(urp.renderScale - v) > 0.01f) urp.renderScale = v;
        }

        public static void SetQuality(float v)
        {
            QualityLimit = v;
            PlayerPrefs.SetFloat("quality", v);
            I.quality = 1f;
            I.Resolution();
        }

        void Update()
        {
            checkT -= Time.unscaledDeltaTime;
            if (was.x != Screen.width || was.y != Screen.height || checkT <= 0)
            {
                checkT = 1f;
                float dpr = TestDpr > 0 ? TestDpr : Mathf.Max(0.5f, HordeDpr());
                if (was.x != Screen.width || was.y != Screen.height || Mathf.Abs(dpr - dprWas) > 0.01f) Fit();
            }
            // Whichever was used last is what the interface speaks to.
            bool touch = Touch;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed) touch = true;
            else if (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 9f && (ts == null || Time.unscaledTime - lastTouch > 1f)) touch = false;
            if (ts != null && ts.primaryTouch.press.isPressed) lastTouch = Time.unscaledTime;
            if (TestTouch) touch = true;
            if (touch != Touch)
            {
                Touch = touch;
                Classes();
                Resolution();
                if (Changed != null) Changed();
            }
            // Half a second of frames under 34 a second takes a step down; five good seconds take one back up.
            float dt = Time.unscaledDeltaTime;
            if (Application.platform != RuntimePlatform.WebGLPlayer || dt > 0.25f || WebWarm.Busy) return;
            if (dt > 1f / 34f) { slowT += dt; fastT = 0; } else { slowT = Mathf.Max(0, slowT - dt); fastT = dt < 1f / 50f ? fastT + dt : 0; }
            if (slowT > 0.6f && quality > 0.55f) { quality -= 0.1f; slowT = 0; Resolution(); }
            if (fastT > 6f && quality < 1f) { quality += 0.05f; fastT = 0; Resolution(); }
        }

        float lastTouch;

        // ---- questions about the screen ----------------------------------------------------------

        // Input positions run up from the bottom left in pixels; the panel runs down from the top left in units.
        public static Vector2 ToPanel(Vector2 screen) { return new Vector2(screen.x, Screen.height - screen.y) / Scale; }

        public static VisualElement Under(Vector2 screen)
        {
            return Root == null || Root.panel == null ? null : Root.panel.Pick(ToPanel(screen));
        }

        public static bool Over(Vector2 screen)
        {
            var e = Under(screen);
            return e != null && e != Root;
        }

        // A distance on screen that feels the same on any device.
        public static float Px(float units) { return units * Scale; }

        // ---- making things -----------------------------------------------------------------------

        public static VisualElement Box(VisualElement parent, string classes)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            Put(e, parent, classes);
            return e;
        }

        public static Plate Plate(VisualElement parent, string classes)
        {
            var e = new Plate();
            Put(e, parent, classes);
            return e;
        }

        public static Label Text(VisualElement parent, string text, string classes)
        {
            var e = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = true };
            Put(e, parent, classes);
            return e;
        }

        public static VisualElement Icon(VisualElement parent, Texture2D tex, string classes)
        {
            var e = Box(parent, "icon " + classes);
            e.style.backgroundImage = tex;
            return e;
        }

        public static Btn Button(VisualElement parent, string text, string classes, Action click)
        {
            var e = new Btn(text, click);
            Put(e, parent, "btn " + classes);
            return e;
        }

        static void Put(VisualElement e, VisualElement parent, string classes)
        {
            foreach (var c in classes.Split(' ')) if (c.Length > 0) e.AddToClassList(c);
            if (parent != null) parent.Add(e);
        }

        public static void Show(VisualElement e, bool on)
        {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d) e.style.display = d;
        }

        public static bool Shown(VisualElement e) { return e.style.display != DisplayStyle.None; }

        public static void Set(Label l, string s) { if (l.text != s) l.text = s; }
    }

    // A panel with two corners cut off, drawn as lines so that it is sharp at any size. Its colours come from the
    // style sheet: --fill, --edge, --cut.
    public class Plate : VisualElement
    {
        static readonly CustomStyleProperty<Color> Fill = new CustomStyleProperty<Color>("--fill"), Edge = new CustomStyleProperty<Color>("--edge");
        static readonly CustomStyleProperty<float> Cut = new CustomStyleProperty<float>("--cut"), Line = new CustomStyleProperty<float>("--line");
        Color fill = new Color(0, 0, 0, 0.8f), edge = new Color(1, 1, 1, 0.2f);
        float cut = 10f, line = 1.2f;

        public Plate()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(e =>
            {
                if (e.customStyle.TryGetValue(Fill, out Color f)) fill = f;
                if (e.customStyle.TryGetValue(Edge, out Color d)) edge = d;
                if (e.customStyle.TryGetValue(Cut, out float c)) cut = c;
                if (e.customStyle.TryGetValue(Line, out float l)) line = l;
                MarkDirtyRepaint();
            });
        }

        void Draw(MeshGenerationContext ctx)
        {
            float w = layout.width, h = layout.height;
            if (w < 2 || h < 2 || float.IsNaN(w)) return;
            float c = Mathf.Min(cut, Mathf.Min(w, h) * 0.4f), o = line * 0.5f;
            var p = ctx.painter2D;
            p.fillColor = fill;
            p.strokeColor = edge;
            p.lineWidth = line;
            p.BeginPath();
            p.MoveTo(new Vector2(o, o));
            p.LineTo(new Vector2(w - c, o));
            p.LineTo(new Vector2(w - o, c));
            p.LineTo(new Vector2(w - o, h - o));
            p.LineTo(new Vector2(c, h - o));
            p.LineTo(new Vector2(o, h - c));
            p.ClosePath();
            p.Fill();
            if (line > 0) p.Stroke();
        }
    }

    // A button. It acts when the press ends on it, for a mouse or any finger, and never takes the keyboard.
    public class Btn : Plate
    {
        public readonly Label label;
        public Action click, dbl;
        public Action<bool> hover;
        int held = -1;
        float lastT;

        public Btn(string text, Action onClick)
        {
            click = onClick;
            focusable = false;
            label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("btn-text");
            if (!string.IsNullOrEmpty(text)) Add(label);
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.pointerType == UnityEngine.UIElements.PointerType.mouse && e.button != 0) return;
                held = e.pointerId;
                this.CapturePointer(e.pointerId);
                AddToClassList("down");
                e.StopPropagation();
            });
            RegisterCallback<PointerUpEvent>(e =>
            {
                if (held != e.pointerId) return;
                bool on = ContainsPoint(this.WorldToLocal(e.position));
                Drop();
                this.ReleasePointer(e.pointerId);
                e.StopPropagation();
                if (!on || !enabledSelf) return;
                if (dbl != null && Time.unscaledTime - lastT < 0.32f) { lastT = 0; dbl(); return; }
                lastT = Time.unscaledTime;
                if (click != null) click();
            });
            RegisterCallback<PointerCancelEvent>(e => Drop());
            RegisterCallback<PointerCaptureOutEvent>(e => Drop());
            RegisterCallback<PointerEnterEvent>(e => { if (hover != null) hover(true); });
            RegisterCallback<PointerLeaveEvent>(e => { if (hover != null) hover(false); });
        }

        void Drop()
        {
            held = -1;
            RemoveFromClassList("down");
        }
    }

    // A row or column that can be pushed along with a finger, the wheel or a drag, for when there is more than fits.
    // Presses go through to what is inside it unless they turn into a drag.
    public class Slide : VisualElement
    {
        public readonly VisualElement inner;
        readonly bool across;
        float at, from, start;
        int id = -1;
        bool moved;

        public Slide(bool horizontal)
        {
            across = horizontal;
            AddToClassList("slide");
            inner = new VisualElement { pickingMode = PickingMode.Ignore };
            inner.AddToClassList("slide-inner");
            inner.style.flexDirection = across ? FlexDirection.Row : FlexDirection.Column;
            Add(inner);
            pickingMode = PickingMode.Ignore;
            RegisterCallback<PointerDownEvent>(e => { id = e.pointerId; moved = false; start = across ? e.position.x : e.position.y; from = at; }, TrickleDown.TrickleDown);
            RegisterCallback<PointerMoveEvent>(e =>
            {
                if (id != e.pointerId) return;
                float d = (across ? e.position.x : e.position.y) - start;
                if (!moved && Mathf.Abs(d) > 9f && Room > 1f)
                {
                    moved = true;
                    this.CapturePointer(e.pointerId);
                }
                if (moved) Move(from + d);
            }, TrickleDown.TrickleDown);
            RegisterCallback<PointerUpEvent>(e => { if (id == e.pointerId) { id = -1; if (moved) this.ReleasePointer(e.pointerId); } }, TrickleDown.TrickleDown);
            RegisterCallback<PointerCancelEvent>(e => id = -1);
            RegisterCallback<WheelEvent>(e => { Move(at - e.delta.y * 14f); e.StopPropagation(); });
            RegisterCallback<GeometryChangedEvent>(e => Move(at));
            inner.RegisterCallback<GeometryChangedEvent>(e => Move(at));
        }

        float Room { get { return across ? inner.layout.width - layout.width : inner.layout.height - layout.height; } }

        void Move(float to)
        {
            float room = Room;
            if (float.IsNaN(room)) return;
            at = Mathf.Clamp(to, -Mathf.Max(0, room), 0);
            inner.style.translate = across ? new Translate(at, 0) : new Translate(0, at);
        }
    }
}
