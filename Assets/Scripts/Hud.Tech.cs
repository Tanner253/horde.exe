using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Horde
{
    // The tech tree: one screen, left to right, of what each building needs and what it gives. Every node says in
    // words whether it is built, can be built (and for how much), or what it is waiting for; tapping one that can be
    // built starts placing it. Opened from a locked card, the way to that card is lit. The fight waits while it is open.
    public partial class Hud
    {
        class TechNode
        {
            public string key;
            public Btn el;
            public Glyph glyph;
            public Label name, state, text;
            public bool later, path;
        }

        VisualElement techRoot, techBoard, techWires, techFoot;
        Label techPath, techSub, techSupply, techFootText;
        Btn techTab, techGo;
        Slide techSlide;
        // On a touch screen a tap on a node picks it, and the button under the tree does what it says.
        TechNode techSel;
        readonly List<TechNode> techNodes = new List<TechNode>();
        readonly Dictionary<string, TechNode> techAt = new Dictionary<string, TechNode>();
        // Lines between nodes: needs on the left, gives on the right; add-ons hang under their building.
        static readonly string[][] TechLinks =
        {
            new[] { "post", "barracks" }, new[] { "barracks", "armory" }, new[] { "barracks", "comms" },
            new[] { "armory", "motor" }, new[] { "motor", "helipad" },
            new[] { "barracks", "annex" }, new[] { "annex", "bay" }, new[] { "motor", "motoradd" }, new[] { "post", "depot" },
        };
        string techFor;
        float techT;

        // Where a kind of soldier is unlocked, as a node of the tree (or a path of nodes, for the Grenadier and Flamer).
        public static string TechFor(UnitType t)
        {
            switch (t)
            {
                case UnitType.Rifle: return "post";
                case UnitType.Assault: case UnitType.Medic: return "barracks";
                case UnitType.Breacher: case UnitType.Gunner: case UnitType.Sniper: return "annex";
                case UnitType.Grenadier: case UnitType.Flamer: return "annex armory";
                case UnitType.Humvee: return "motor";
            }
            return "helipad";
        }

        public static string TechFor(StructType t)
        {
            switch (t)
            {
                case StructType.Depot: return "depot";
                case StructType.Barracks: return "barracks";
                case StructType.Armory: case StructType.Mortar: return "armory";
            }
            return "post";
        }

        // Everything on the way to these nodes.
        static readonly Dictionary<string, string> TechParent = new Dictionary<string, string>
        {
            { "barracks", "post" }, { "depot", "post" }, { "annex", "barracks" }, { "bay", "barracks" }, { "armory", "barracks" },
            { "comms", "barracks" }, { "motor", "armory" }, { "motoradd", "motor" }, { "helipad", "motor" },
        };

        void BuildTech()
        {
            techRoot = Ui.Box(root, "fill tech");
            techRoot.pickingMode = PickingMode.Position;
            var head = Ui.Box(techRoot, "tech-head");
            var titles = Ui.Box(head, "tech-titles");
            Ui.Text(titles, "TECH TREE", "tech-title display");
            techSub = Ui.Text(titles, "", "tech-sub dim");
            // What there is to spend, since every node has a price.
            techSupply = Ui.Text(head, "", "tech-supply num amber");
            var close = Ui.Button(head, "CLOSE", "tech-close", () => OpenTech(false));
            Ui.Text(close, "Y", "key name dim");
            techPath = Ui.Text(techRoot, "", "tech-path amber");
            // The tree slides up and down where it does not fit, as on a phone.
            techSlide = new Slide(false);
            techSlide.AddToClassList("tech-slide");
            techRoot.Add(techSlide);
            techBoard = Ui.Box(techSlide.inner, "tech-board");
            techWires = new VisualElement { pickingMode = PickingMode.Ignore };
            techWires.AddToClassList("tech-wires");
            techWires.generateVisualContent += DrawWires;
            techBoard.Add(techWires);

            var c0 = Column();
            Node(c0, "post", "post", "COMMAND POST", "Trains Riflemen. Force +20.");
            Node(c0, "depot", "depot", "DEPOT", "Force +8 for each one, up to 120.");
            var c1 = Column();
            Node(c1, "barracks", "barracks", "BARRACKS", "Trains Rifleman, Assault, Medic. Takes one add-on, below.");
            Ui.Text(c1, "ADD-ON: ONE OF THESE", "tech-addons dim");
            Node(c1, "annex", "annex", "TECH ANNEX", "Unlocks Breacher, Machine Gunner, Sniper. With an Armory: Grenadier, Flamer.", true);
            Node(c1, "bay", "bay", "DOUBLE BAY", "Every order trains two men in the time of one.", true);
            var c2 = Column();
            Node(c2, "armory", "armory", "ARMORY", "Unlocks Grenadier and Flamer at a Barracks with a Tech Annex, and the Mortar pit.");
            Node(c2, "comms", "comms", "COMMS TOWER", "Airstrike call. Research: Gunship, then AC-130 support.").later = true;
            var c3 = Column();
            Node(c3, "motor", "motor", "MOTOR POOL", "Trains Gun Trucks. Takes one add-on.").later = true;
            Node(c3, "motoradd", "annex", "MOTOR POOL ADD-ON", "Tech Annex: truck armour and twin guns. Double Bay: two trucks an order.", true).later = true;
            var c4 = Column();
            c4.AddToClassList("last");
            Node(c4, "helipad", "helipad", "HELIPAD", "Trains Light Helicopters. With a Comms Tower: the AC-130.").later = true;
            foreach (var n in techNodes) n.el.RegisterCallback<GeometryChangedEvent>(e => techWires.MarkDirtyRepaint());
            techFoot = Ui.Plate(techRoot, "tech-foot touch-only");
            techFootText = Ui.Text(techFoot, "", "tech-foot-text");
            techGo = Ui.Button(techFoot, " ", "tech-go", () => { if (techSel != null && !techSel.later) TechPress(techSel); });
            Ui.Show(techRoot, false);
        }

        VisualElement Column() { return Ui.Box(techBoard, "tech-col"); }

        TechNode Node(VisualElement col, string key, string glyph, string name, string text, bool small = false)
        {
            var n = new TechNode { key = key };
            n.el = Ui.Button(col, "", "tech-node" + (small ? " small" : ""), () => { if (Ui.Touch) TechSelect(n); else TechPress(n); });
            var head = Ui.Box(n.el, "tech-node-head");
            n.glyph = new Glyph(glyph, 0);
            n.glyph.AddToClassList("tech-glyph");
            head.Add(n.glyph);
            n.name = Ui.Text(head, name, "tech-name name");
            n.state = Ui.Text(n.el, "", "tech-state name");
            n.text = Ui.Text(n.el, text, "tech-text dim");
            techNodes.Add(n);
            techAt[key] = n;
            return n;
        }

        // Open the tree; from a locked card, with the way to it lit.
        public void OpenTech(bool on, string lit = null)
        {
            // Not over the opening film either: Y there would freeze the film under its own voice.
            if (on && (game.state != GameState.Playing || game.Drafting || game.spectre != null || Intro.Running)) return;
            if (techRoot == null) return;
            techFor = on ? lit : null;
            Ui.Show(techRoot, on);
            if (on != game.techOpen) game.sfx.Ui(game.sfx.click, 0.45f, on ? 1.1f : 0.9f);
            game.ShowTech(on);
            techRoot.style.paddingLeft = 16 + Ui.Safe.x;
            techRoot.style.paddingRight = 16 + Ui.Safe.y;
            techRoot.style.paddingTop = (Ui.Compact ? 6 : 26) + Ui.Safe.z;
            // The footer's button stays above the home bar.
            techRoot.style.paddingBottom = (Ui.Compact ? 6 : 16) + Ui.Safe.w;
            techT = 0;
            Ui.Set(techSub, Ui.Touch ? "What each building needs and unlocks. Tap one to see what it does. Paused."
                : "What each building needs and unlocks. Click one you can build to place it. The fight waits while this is open.");
            if (on)
            {
                // Opened from a locked card: the node it was opened for starts picked.
                techSel = null;
                if (!string.IsNullOrEmpty(lit)) techAt.TryGetValue(lit.Split(' ')[lit.Split(' ').Length - 1], out techSel);
                techSlide.Nudge(10000f);
                RefreshTech();
            }
        }

        // The nodes on the way to the lit ones.
        void TechPath(string lit, HashSet<string> into)
        {
            into.Clear();
            if (string.IsNullOrEmpty(lit)) return;
            foreach (var k in lit.Split(' '))
            {
                string at = k;
                while (at != null)
                {
                    into.Add(at);
                    TechParent.TryGetValue(at, out at);
                }
            }
        }

        readonly HashSet<string> onPath = new HashSet<string>();

        void UpdateTech()
        {
            if (techRoot == null) return;
            // A draft card offer that comes up while it is open takes the screen: the tree closes under it.
            bool want = game.techOpen && game.state == GameState.Playing && game.spectre == null && !game.Drafting;
            if (!want && Ui.Shown(techRoot)) { Ui.Show(techRoot, false); if (game.techOpen) game.ShowTech(false); }
            if (!want) return;
            if ((techT -= Time.unscaledDeltaTime) > 0) return;
            techT = 0.25f;
            RefreshTech();
        }

        int Count(StructType t)
        {
            int n = 0;
            foreach (var s in game.structures) if (s.type == t && !s.dead && s.works != null && s.works.Done) n++;
            return n;
        }

        int Count(AddOn a)
        {
            int n = 0;
            foreach (var s in game.structures) if (s.works != null && !s.dead && s.works.Has(a)) n++;
            return n;
        }

        // A finished building that could take an add-on now, nearest the post.
        Structure FreePad()
        {
            foreach (var s in game.structures)
                if (s.works != null && !s.dead && s.works.Done && s.works.spec.Pad && s.works.addon == AddOn.None) return s;
            return null;
        }

        void RefreshTech()
        {
            TechPath(techFor, onPath);
            foreach (var n in techNodes)
            {
                string state;
                bool built = false, can = false, locked = false;
                switch (n.key)
                {
                    case "post": state = "BUILT"; built = true; break;
                    case "depot": case "barracks": case "armory":
                    {
                        var t = n.key == "depot" ? StructType.Depot : n.key == "barracks" ? StructType.Barracks : StructType.Armory;
                        var sp = SiteSpec.Of(t);
                        int have = Count(t);
                        string need = game.SiteNeeds(t, false);
                        float rising = game.Rising(t);
                        built = have > 0;
                        locked = need != null;
                        can = !locked;
                        state = locked ? need.ToUpperInvariant() : (have > 0 ? "BUILT" + (have > 1 ? " x" + have : "") + "   ·   " : rising >= 0 ? "GOING UP " + Mathf.CeilToInt(rising) + " s   ·   " : game.Lost(t) ? "DESTROYED   ·   " : "") + "BUILD " + sp.cost;
                        break;
                    }
                    case "annex": case "bay":
                    {
                        var a = n.key == "annex" ? AddOn.Annex : AddOn.Bay;
                        var sp = AddOnSpec.Of(a);
                        int have = Count(a);
                        float rising = game.Rising(a);
                        built = have > 0;
                        bool barracks = game.Done(StructType.Barracks);
                        var free = FreePad();
                        can = free != null;
                        locked = !barracks;
                        state = !barracks ? "NEEDS A BARRACKS"
                            : (have > 0 ? "ON " + have + " BARRACKS" + (can ? "   ·   " : "") : rising >= 0 ? "GOING UP " + Mathf.CeilToInt(rising) + " s" + (can ? "   ·   " : "") : "")
                              + (can ? "ADD " + sp.cost : have > 0 || rising >= 0 ? "" : "SWAP ON A BARRACKS CARD");
                        break;
                    }
                    default: state = "NEXT UPDATE"; break;
                }
                Ui.Set(n.state, state);
                n.path = onPath.Contains(n.key);
                n.el.EnableInClassList("built", built);
                n.el.EnableInClassList("can", can && !built);
                n.el.EnableInClassList("locked", locked || n.later);
                n.el.EnableInClassList("path", n.path);
                n.state.style.color = n.later || locked ? Dim : built ? Green : game.supply < Cost(n.key) ? Red : Amber;
            }
            Ui.Set(techSupply, "SUPPLY  " + game.supply);
            if (Ui.Touch) RefreshTechFoot();
            Ui.Show(techPath, !string.IsNullOrEmpty(techFor));
            if (!string.IsNullOrEmpty(techFor)) Ui.Set(techPath, PathWords());
            techWires.MarkDirtyRepaint();
        }

        int Cost(string key)
        {
            switch (key)
            {
                case "depot": return SiteSpec.Of(StructType.Depot).cost;
                case "barracks": return SiteSpec.Of(StructType.Barracks).cost;
                case "armory": return SiteSpec.Of(StructType.Armory).cost;
                case "annex": return AddOnSpec.Annex.cost;
                case "bay": return AddOnSpec.Bay.cost;
            }
            return 0;
        }

        // "The way: Barracks (built) > Tech Annex > Armory", from the post outwards.
        string PathWords()
        {
            var steps = new List<string>();
            foreach (var key in new[] { "barracks", "depot", "annex", "bay", "armory", "comms", "motor", "motoradd", "helipad" })
            {
                if (!onPath.Contains(key)) continue;
                var n = techAt[key];
                bool done = n.el.ClassListContains("built");
                // A building that is not in the game yet says so on the way too, so nobody hunts for it.
                steps.Add(n.name.text.Substring(0, 1) + n.name.text.Substring(1).ToLowerInvariant().Replace("annex", "Annex").Replace("bay", "Bay").Replace("pool", "Pool").Replace("tower", "Tower") + (done ? " (done)" : n.later ? " (next update)" : ""));
            }
            return steps.Count == 0 ? "" : "THE WAY THERE:   " + string.Join("   >   ", steps);
        }

        void TechSelect(TechNode n)
        {
            game.sfx.Ui(game.sfx.click, 0.4f, 1.15f);
            techSel = n;
            RefreshTech();
        }

        // The line under the tree: what the picked node is, and one button that says exactly what it will do.
        void RefreshTechFoot()
        {
            foreach (var o in techNodes) o.el.EnableInClassList("sel", o == techSel);
            var n = techSel;
            if (n == null)
            {
                Ui.Set(techFootText, "Tap a building to see what it does and how to get it.");
                Ui.Show(techGo, false);
                return;
            }
            Ui.Show(techGo, true);
            string go;
            bool can = !n.later;
            switch (n.key)
            {
                case "post": go = "SHOW ME THE COMMAND POST"; break;
                case "depot": case "barracks": case "armory":
                {
                    var t = n.key == "depot" ? StructType.Depot : n.key == "barracks" ? StructType.Barracks : StructType.Armory;
                    string need = game.SiteNeeds(t, false);
                    can = need == null;
                    go = need != null ? need.ToUpperInvariant() : "BUILD " + n.name.text + "   " + SiteSpec.Of(t).cost;
                    break;
                }
                case "annex": case "bay":
                    can = game.Done(StructType.Barracks);
                    go = !can ? "NEEDS A BARRACKS" : FreePad() != null ? "PICK A BARRACKS FOR THE " + n.name.text : "SHOW ME THE BARRACKS";
                    break;
                default: go = "NOT IN THE GAME YET"; break;
            }
            Ui.Set(techFootText, n.text.text);
            Ui.Set(techGo.label, go);
            techGo.EnableInClassList("off", !can);
        }

        void TechPress(TechNode n)
        {
            game.sfx.Ui(game.sfx.click, 0.5f);
            if (n.later) { Toast(n.name.text.Substring(0, 1) + n.name.text.Substring(1).ToLowerInvariant() + ": coming in the next update"); return; }
            switch (n.key)
            {
                case "post":
                    OpenTech(false);
                    ctrl.Pick(game.hq);
                    game.rig.MoveTo(game.hq.pos);
                    return;
                case "depot": case "barracks": case "armory":
                {
                    var t = n.key == "depot" ? StructType.Depot : n.key == "barracks" ? StructType.Barracks : StructType.Armory;
                    string need = game.SiteNeeds(t, false);
                    if (need != null) { game.sfx.Ui(game.sfx.deny, 0.5f); Toast(need); techFor = n.key; RefreshTech(); return; }
                    OpenTech(false);
                    ctrl.Place(t);
                    return;
                }
                default:
                {
                    // An add-on goes on a Barracks's pad: go to one that has room and open its card.
                    if (!game.Done(StructType.Barracks)) { game.sfx.Ui(game.sfx.deny, 0.5f); Toast("Needs a Barracks first: the add-on goes on the strip beside it"); techFor = n.key; RefreshTech(); return; }
                    var s = FreePad();
                    if (s == null)
                    {
                        foreach (var o in game.structures) if (o.type == StructType.Barracks && !o.dead && o.works.Done) { s = o; break; }
                        Toast("Every Barracks has an add-on: swap one on its card, or build another Barracks");
                    }
                    else Toast("Pick " + (n.key == "annex" ? "Tech Annex" : "Double Bay") + " on the Barracks card");
                    OpenTech(false);
                    if (s != null) { ctrl.Pick(s); game.rig.MoveTo(s.pos); }
                    return;
                }
            }
        }

        // The lines between nodes, behind them. Lit where both ends are built or on the way being shown.
        void DrawWires(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            Rect me = techWires.worldBound;
            if (float.IsNaN(me.width)) return;
            foreach (var l in TechLinks)
            {
                if (!techAt.TryGetValue(l[0], out TechNode a) || !techAt.TryGetValue(l[1], out TechNode b)) continue;
                if (!Ui.Shown(a.el) || !Ui.Shown(b.el)) continue;
                Rect ra = a.el.worldBound, rb = b.el.worldBound;
                if (float.IsNaN(ra.width) || float.IsNaN(rb.width)) continue;
                bool down = Mathf.Abs(ra.center.x - rb.center.x) < ra.width * 0.5f;
                Vector2 from, to;
                if (down)
                {
                    float x = Mathf.Min(ra.xMin, rb.xMin) + 10f;
                    from = new Vector2(x, ra.yMax);
                    to = new Vector2(x, rb.yMin);
                }
                else
                {
                    from = new Vector2(ra.xMax, ra.center.y);
                    to = new Vector2(rb.xMin, rb.center.y);
                }
                from -= me.position;
                to -= me.position;
                bool lit = a.path && b.path, done = a.el.ClassListContains("built") && b.el.ClassListContains("built");
                p.strokeColor = lit ? Amber : done ? new Color(Green.r, Green.g, Green.b, 0.8f) : new Color(Bone.r, Bone.g, Bone.b, 0.22f);
                p.lineWidth = lit ? 3f : 1.6f;
                p.BeginPath();
                p.MoveTo(from);
                if (down) p.LineTo(to);
                else
                {
                    float mx = (from.x + to.x) * 0.5f;
                    p.LineTo(new Vector2(mx, from.y));
                    p.LineTo(new Vector2(mx, to.y));
                    p.LineTo(to);
                }
                p.Stroke();
            }
        }
    }
}
