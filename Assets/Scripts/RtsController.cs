using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Horde
{
    public enum OrderMode { None, Sandbag, Wire, Airstrike, Demolish, Nest, Secure, Fob, Gunship, Spectre }

    // Mouse and keyboard: box selection, move orders, placing defences and aiming support.
    public class RtsController : MonoBehaviour
    {
        public readonly List<Unit> selected = new List<Unit>();
        public OrderMode mode;

        Game game;
        Vector2 dragStart;
        bool dragging, strikeAlongZ;
        int lastPlacedCell = -1;
        float lastClickTime, lastGroupTime;
        int lastGroup = -1;
        readonly List<Unit>[] groups = new List<Unit>[9];
        Transform ghost;
        MeshRenderer ghostRenderer;
        Material ghostOk, ghostBad;

        public void Init(Game g)
        {
            game = g;
            var go = new GameObject("Ghost");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = g.meshCube;
            ghostRenderer = go.AddComponent<MeshRenderer>();
            ghostRenderer.shadowCastingMode = ShadowCastingMode.Off;
            ghostOk = Mats.Alpha(null, Palette.A(Palette.Accent, 0.05f));
            ghostBad = Mats.Alpha(null, Palette.A(Palette.Danger, 0.07f));
            ghost = go.transform;
            go.SetActive(false);
        }

        public void Cancel()
        {
            mode = OrderMode.None;
            dragging = false;
            rightDown = false;
            ShowMarks(false);
            if (ghost != null) ghost.gameObject.SetActive(false);
            game.hud.SetSelectionBox(false, Vector2.zero, Vector2.zero);
        }

        // Commands 0-7 recruit a unit type; the rest are orders, in this sequence.
        public const int Recruits = 10;
        public static readonly OrderMode[] Orders = { OrderMode.Sandbag, OrderMode.Wire, OrderMode.Nest, OrderMode.Airstrike, OrderMode.Demolish, OrderMode.Secure, OrderMode.Fob, OrderMode.Gunship, OrderMode.Spectre };

        public void Command(int i)
        {
            if (game.state != GameState.Playing) return;
            game.sfx.Ui(game.sfx.click, 0.5f);
            if (i < Recruits) game.Buy((UnitType)i);
            else
            {
                var m = Orders[i - Recruits];
                mode = mode == m ? OrderMode.None : m;
            }
            if (mode == OrderMode.None) ghost.gameObject.SetActive(false);
            lastPlacedCell = -1;
        }

        void Select(Unit u, bool add)
        {
            if (!add) ClearSelection();
            if (u == null || selected.Contains(u)) return;
            selected.Add(u);
            u.SetSelected(true);
            game.didSelect = true;
        }

        public void SelectOnly(List<Unit> us)
        {
            ClearSelection();
            foreach (var u in us) Select(u, true);
        }

        void ClearSelection()
        {
            foreach (var u in selected) if (u != null) u.SetSelected(false);
            selected.Clear();
            rightDown = false;
            ShowMarks(false);
        }

        void Update()
        {
            if (game == null) return;
            var k = Keyboard.current;
            var m = Mouse.current;
            if (k == null || m == null) return;

            if (game.state == GameState.Title)
            {
                if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) game.StartRun();
                return;
            }
            if (game.spectre != null) return;
            if (k.escapeKey.wasPressedThisFrame)
            {
                if (mode != OrderMode.None && game.state == GameState.Playing) Cancel();
                else game.TogglePause();
            }
            if (game.state != GameState.Playing) return;

            var cmd = new[] { k.zKey, k.xKey, k.cKey, k.vKey, k.bKey, k.nKey, k.mKey, k.commaKey, k.periodKey, k.slashKey, k.gKey, k.jKey, k.kKey, k.yKey, k.uKey, k.iKey, k.oKey, k.pKey, k.semicolonKey };
            for (int i = 0; i < cmd.Length; i++) if (cmd[i].wasPressedThisFrame) Command(i);
            if (k.lKey.wasPressedThisFrame) game.CycleSpeed();
            if (k.tabKey.wasPressedThisFrame) game.rig.ToggleStreet();
            if (k.tKey.wasPressedThisFrame) game.cutawayAll = !game.cutawayAll;
            UpdateGroups(k);
            if (k.spaceKey.wasPressedThisFrame) game.CallNextWave();
            // Debug keys are for desktop testing only; the wave-100 jump is too heavy for a browser.
            bool debugKeys = Application.platform != RuntimePlatform.WebGLPlayer;
            if (debugKeys && k.f10Key.wasPressedThisFrame) { game.autopilot = !game.autopilot; game.hud.Toast(game.autopilot ? "Autopilot on" : "Autopilot off"); }
            if (debugKeys && k.f9Key.wasPressedThisFrame) game.DebugWave(100, 13000);
            if (k.hKey.wasPressedThisFrame) game.rig.Focus(game.hq.pos + new Vector3(0, 0, 6f), 80f);
            if (k.fKey.wasPressedThisFrame)
            {
                ClearSelection();
                foreach (var u in game.units) Select(u, true);
            }
            if (k.rKey.wasPressedThisFrame) strikeAlongZ = !strikeAlongZ;

            Vector2 mp = m.position.ReadValue();
            bool overUi = game.hud.PointerOverUi();
            bool hasGround = game.GroundPoint(mp, out Vector3 gp);

            if (mode != OrderMode.None)
            {
                UpdateOrderMode(m, overUi, hasGround, gp);
                return;
            }

            if (m.leftButton.wasPressedThisFrame && !overUi)
            {
                dragging = true;
                dragStart = mp;
            }
            if (dragging)
            {
                bool box = (mp - dragStart).magnitude > 8f;
                game.hud.SetSelectionBox(box, dragStart, mp);
                if (m.leftButton.wasReleasedThisFrame)
                {
                    dragging = false;
                    game.hud.SetSelectionBox(false, dragStart, mp);
                    bool add = k.shiftKey.isPressed;
                    if (box)
                    {
                        if (!add) ClearSelection();
                        Rect r = Rect.MinMaxRect(Mathf.Min(dragStart.x, mp.x), Mathf.Min(dragStart.y, mp.y), Mathf.Max(dragStart.x, mp.x), Mathf.Max(dragStart.y, mp.y));
                        foreach (var u in game.units)
                        {
                            Vector3 sp = game.cam.WorldToScreenPoint(u.transform.position + Vector3.up);
                            if (sp.z > 0 && r.Contains(sp)) Select(u, true);
                        }
                    }
                    else
                    {
                        Unit best = null;
                        float bestD = 34f;
                        foreach (var u in game.units)
                        {
                            Vector3 sp = game.cam.WorldToScreenPoint(u.transform.position + Vector3.up);
                            float d = ((Vector2)sp - mp).magnitude - (u.type == UnitType.Humvee ? 20f : 0f);
                            if (sp.z > 0 && d < bestD) { bestD = d; best = u; }
                        }
                        bool dbl = Time.unscaledTime - lastClickTime < 0.3f;
                        lastClickTime = Time.unscaledTime;
                        if (best != null && dbl)
                        {
                            ClearSelection();
                            foreach (var u in game.units)
                            {
                                Vector3 vp = game.cam.WorldToViewportPoint(u.transform.position);
                                if (u.type == best.type && vp.x > 0 && vp.x < 1 && vp.y > 0 && vp.y < 1) Select(u, true);
                            }
                        }
                        else Select(best, add);
                    }
                    if (selected.Count > 0) game.sfx.Ui(game.sfx.click, 0.35f, 1.3f);
                }
            }

            UpdateRight(m, overUi, hasGround, gp, mp);
        }

        // ---- right button: a click moves (or sends troops into a building); held and dragged, it
        // draws the line they will form, facing away from where they stand now.
        bool rightDown;
        Vector3 lineFrom;
        Vector2 rightAt;
        readonly List<Vector3> slots = new List<Vector3>();
        readonly List<Transform> marks = new List<Transform>();
        Transform arrow;
        float lineYaw;

        void UpdateRight(Mouse m, bool overUi, bool hasGround, Vector3 gp, Vector2 mp)
        {
            bool infantry = false;
            foreach (var u in selected) if (u != null && u.Infantry && !u.dead) { infantry = true; break; }
            var under = infantry && !overUi && !rightDown && !dragging ? game.BuildingUnder(game.cam.ScreenPointToRay(mp)) : null;
            // Light up a building the selected troops could go into.
            if (under != null && mode == OrderMode.None)
            {
                if (ghost.gameObject.activeSelf) ghost.gameObject.SetActive(false);
                Outline(under);
                game.hud.Hover(under.garrison.Count + " / " + Building.MaxGarrison + "   Right-click to occupy");
            }
            else
            {
                if (mode == OrderMode.None && ghost.gameObject.activeSelf) ghost.gameObject.SetActive(false);
                game.hud.Hover(null);
                Outline(null);
            }

            if (m.rightButton.wasPressedThisFrame && !overUi && selected.Count > 0)
            {
                if (under != null) { game.OrderGarrison(under, selected); return; }
                if (!hasGround) return;
                rightDown = true;
                lineFrom = gp;
                rightAt = mp;
            }
            if (!rightDown) return;
            bool line = (mp - rightAt).magnitude > 14f && hasGround;
            if (line) PlanLine(lineFrom, gp);
            ShowMarks(line);
            if (!m.rightButton.wasReleasedThisFrame) return;
            rightDown = false;
            ShowMarks(false);
            if (line) OrderLine();
            else MoveSelected(lineFrom);
        }

        Transform outline;
        Building outlined;

        // A thin frame round the roof and down the corners.
        void Outline(Building b)
        {
            if (b == outlined) return;
            outlined = b;
            if (outline != null) Destroy(outline.gameObject);
            outline = null;
            if (b == null) return;
            var mb = new MeshBuilder();
            float w = b.width * 0.5f + 0.45f, d = b.depth * 0.5f + 0.45f, h = b.height + 0.95f, t = 0.14f;
            foreach (float y in new[] { h, 0.1f })
            {
                mb.Box(new Vector3(0, y, d), new Vector3(w * 2 + t, t, t));
                mb.Box(new Vector3(0, y, -d), new Vector3(w * 2 + t, t, t));
                mb.Box(new Vector3(w, y, 0), new Vector3(t, t, d * 2));
                mb.Box(new Vector3(-w, y, 0), new Vector3(t, t, d * 2));
            }
            foreach (float x in new[] { -w, w })
            foreach (float z in new[] { -d, d })
                mb.Box(new Vector3(x, h * 0.5f, z), new Vector3(t, h, t));
            var go = new GameObject("Outline");
            go.transform.SetParent(transform, false);
            go.transform.position = b.center;
            go.AddComponent<MeshFilter>().sharedMesh = mb.Build("Outline");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mats.Unlit(Palette.Good, 1.5f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            outline = go.transform;
        }

        void PlanLine(Vector3 a, Vector3 b)
        {
            slots.Clear();
            a.y = b.y = 0;
            Vector3 dir = b - a;
            float len = Mathf.Max(0.5f, dir.magnitude);
            dir /= len;
            Vector3 centre = Vector3.zero;
            float widest = 0.45f;
            foreach (var u in selected) { centre += u.transform.position; widest = Mathf.Max(widest, u.radius); }
            centre /= selected.Count;
            Vector3 fwd = new Vector3(-dir.z, 0, dir.x);
            // A line faces away from the base it stands in front of. Men falling back still face the enemy.
            Vector3 mid = (a + b) * 0.5f, home = game.hq.pos;
            foreach (var st in game.structures)
                if (st.type == StructType.Fob && (st.pos - mid).sqrMagnitude < (home - mid).sqrMagnitude) home = st.pos;
            if (Vector3.Dot(fwd, mid - home) < 0) fwd = -fwd;
            lineYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            float tight = widest > 1f ? 4.4f : 1.15f;
            int perRow = Mathf.Max(1, Mathf.Min(selected.Count, Mathf.FloorToInt(len / tight) + 1));
            for (int i = 0; i < selected.Count; i++)
            {
                int row = i / perRow, col = i % perRow, inRow = Mathf.Min(perRow, selected.Count - row * perRow);
                float t = inRow == 1 ? 0.5f : col / (float)(inRow - 1);
                slots.Add(a + dir * (len * t) - fwd * (row * (tight + 0.4f)));
            }
        }

        void ShowMarks(bool on)
        {
            while (on && marks.Count < slots.Count)
            {
                var go = new GameObject("Mark");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = MeshGen.Ring(0.3f, 0.42f);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Mats.Unlit(Palette.Good, 1.6f);
                r.shadowCastingMode = ShadowCastingMode.Off;
                marks.Add(go.transform);
            }
            for (int i = 0; i < marks.Count; i++)
            {
                bool show = on && i < slots.Count;
                if (marks[i].gameObject.activeSelf != show) marks[i].gameObject.SetActive(show);
                if (show) marks[i].position = slots[i] + Vector3.up * 0.1f;
            }
            if (arrow == null)
            {
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0, 0, 1.1f), new Vector3(0.16f, 0.05f, 2.2f));
                mb.Box(new Vector3(0.35f, 0, 1.95f), new Vector3(0.16f, 0.05f, 1.1f), Quaternion.Euler(0, -45, 0));
                mb.Box(new Vector3(-0.35f, 0, 1.95f), new Vector3(0.16f, 0.05f, 1.1f), Quaternion.Euler(0, 45, 0));
                arrow = new GameObject("Facing").transform;
                arrow.SetParent(transform, false);
                arrow.gameObject.AddComponent<MeshFilter>().sharedMesh = mb.Build("Arrow");
                var r = arrow.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = Mats.Unlit(Palette.Good, 1.6f);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
            if (!on || slots.Count == 0) return;
            Vector3 mid = Vector3.zero;
            int front = 0;
            foreach (var s in slots) { mid += s; front++; }
            arrow.position = mid / front + Vector3.up * 0.15f;
            arrow.rotation = Quaternion.Euler(0, lineYaw, 0);
        }

        // Each place goes to the nearest man still without one, so nobody crosses the line.
        void OrderLine()
        {
            game.didLine = true;
            var left = new List<Unit>(selected);
            foreach (var s in slots)
            {
                Unit best = null;
                float bd = float.MaxValue;
                foreach (var u in left)
                {
                    float d = (u.transform.position - s).sqrMagnitude;
                    if (d < bd) { bd = d; best = u; }
                }
                if (best == null) break;
                left.Remove(best);
                best.MoveTo(s, lineYaw);
            }
            game.sfx.Ui(game.sfx.click, 0.4f, 0.8f);
            game.sfx.Ack();
        }

        // Ctrl+1..9 stores the selection, 1..9 recalls it, a double tap jumps the camera to it.
        void UpdateGroups(Keyboard k)
        {
            var keys = new[] { k.digit1Key, k.digit2Key, k.digit3Key, k.digit4Key, k.digit5Key, k.digit6Key, k.digit7Key, k.digit8Key, k.digit9Key };
            for (int i = 0; i < 9; i++)
            {
                if (!keys[i].wasPressedThisFrame) continue;
                if (k.ctrlKey.isPressed)
                {
                    groups[i] = new List<Unit>(selected);
                    game.hud.Toast("Group " + (i + 1) + " set");
                    continue;
                }
                if (groups[i] == null) continue;
                groups[i].RemoveAll(u => u == null || u.dead);
                if (groups[i].Count == 0) continue;
                ClearSelection();
                foreach (var u in groups[i]) Select(u, true);
                if (lastGroup == i && Time.unscaledTime - lastGroupTime < 0.35f)
                {
                    Vector3 c = Vector3.zero;
                    foreach (var u in groups[i]) c += u.transform.position;
                    game.rig.MoveTo(c / groups[i].Count);
                }
                lastGroup = i;
                lastGroupTime = Time.unscaledTime;
            }
        }

        void MoveSelected(Vector3 dest)
        {
            Vector3 centre = Vector3.zero;
            bool heavy = false;
            foreach (var u in selected)
            {
                centre += u.transform.position;
                heavy |= u.type == UnitType.Humvee;
            }
            centre /= selected.Count;
            Vector3 fwd = dest - centre;
            fwd.y = 0;
            fwd = fwd.sqrMagnitude < 0.01f ? Vector3.forward : fwd.normalized;
            Vector3 right = new Vector3(fwd.z, 0, -fwd.x);
            int cols = Mathf.CeilToInt(Mathf.Sqrt(selected.Count));
            float gap = heavy ? 4.2f : 1.7f;
            for (int i = 0; i < selected.Count; i++)
            {
                int col = i % cols, row = i / cols;
                Vector3 slot = dest + right * ((col - (cols - 1) * 0.5f) * gap) - fwd * (row * gap);
                selected[i].MoveTo(slot);
            }
            game.fx.Ping(dest);
            game.sfx.Ui(game.sfx.click, 0.4f, 0.8f);
            game.sfx.Ack();
        }

        void UpdateOrderMode(Mouse m, bool overUi, bool hasGround, Vector3 gp)
        {
            if (m.rightButton.wasPressedThisFrame)
            {
                Cancel();
                return;
            }
            if (!hasGround || overUi)
            {
                ghost.gameObject.SetActive(false);
                return;
            }
            ghost.gameObject.SetActive(true);
            ghost.rotation = Quaternion.identity;
            bool click = m.leftButton.wasPressedThisFrame;
            switch (mode)
            {
                case OrderMode.Sandbag:
                case OrderMode.Wire:
                case OrderMode.Nest:
                {
                    int cx = MapGrid.CX(gp.x), cy = MapGrid.CY(gp.z);
                    var t = mode == OrderMode.Sandbag ? StructType.Sandbag : mode == OrderMode.Nest ? StructType.Nest : StructType.Wire;
                    int cost = mode == OrderMode.Sandbag ? Game.CostSandbag : mode == OrderMode.Nest ? Game.CostNest : Game.CostWire;
                    bool ok = game.CanPlace(t, cx, cy) && game.supply >= cost;
                    ghost.position = MapGrid.Center(cx, cy) + Vector3.up * 0.5f;
                    ghost.localScale = new Vector3(2f, 1f, 2f);
                    ghostRenderer.sharedMaterial = ok ? ghostOk : ghostBad;
                    int cell = cy * MapGrid.N + cx;
                    if (!m.leftButton.isPressed) lastPlacedCell = -1;
                    else if (cell != lastPlacedCell)
                    {
                        lastPlacedCell = cell;
                        if (!game.TryPlace(t, cx, cy) && click) game.sfx.Ui(game.sfx.deny, 0.4f);
                    }
                    break;
                }
                case OrderMode.Airstrike:
                {
                    bool ok = game.airstrikeReady <= 0 && game.supply >= game.AirstrikePrice;
                    ghost.position = new Vector3(gp.x, 0.3f, gp.z);
                    ghost.localScale = strikeAlongZ ? new Vector3(14f, 0.4f, 50f) : new Vector3(50f, 0.4f, 14f);
                    ghostRenderer.sharedMaterial = ok ? ghostBad : ghostOk;
                    if (click && game.CallAirstrike(gp, strikeAlongZ)) Cancel();
                    break;
                }
                case OrderMode.Spectre:
                {
                    ghost.position = new Vector3(gp.x, 0.3f, gp.z);
                    ghost.localScale = new Vector3(70f, 0.3f, 70f);
                    ghostRenderer.sharedMaterial = game.spectreReady <= 0 && game.supply >= game.SpectrePrice ? ghostOk : ghostBad;
                    if (click && !game.CallSpectre(gp)) game.sfx.Ui(game.sfx.deny, 0.4f);
                    break;
                }
                case OrderMode.Gunship:
                {
                    ghost.position = new Vector3(gp.x, 0.3f, gp.z);
                    ghost.localScale = new Vector3(44f, 0.3f, 44f);
                    ghostRenderer.sharedMaterial = game.gunshipReady <= 0 && game.supply >= game.GunshipPrice ? ghostOk : ghostBad;
                    if (click)
                    {
                        if (game.CallGunship(gp)) Cancel();
                        else game.sfx.Ui(game.sfx.deny, 0.4f);
                    }
                    break;
                }
                case OrderMode.Secure:
                case OrderMode.Fob:
                {
                    if (mode == OrderMode.Fob)
                    {
                        bool can = game.CanFob(gp, out Building rb, out _, out _);
                        ghost.position = rb != null ? rb.center + Vector3.up * 0.8f : MapGrid.Center(MapGrid.CX(gp.x), MapGrid.CY(gp.z)) + new Vector3(1f, 0.8f, 0);
                        ghost.localScale = rb != null ? new Vector3(rb.width, 1.6f, rb.depth) : new Vector3(12f, 1.6f, 10f);
                        ghostRenderer.sharedMaterial = can && game.supply >= Game.CostFob ? ghostOk : ghostBad;
                        if (click)
                        {
                            if (can && game.BuildFobAt(gp)) Cancel();
                            else game.sfx.Ui(game.sfx.deny, 0.4f);
                        }
                        break;
                    }
                    var b = mode == OrderMode.Fob ? game.BuildingAny(gp) : game.BuildingUnder(game.cam.ScreenPointToRay(m.position.ReadValue()));
                    bool ok = b != null && (mode == OrderMode.Fob ? b.rubble && b.fob == null : !b.destroyed && !b.secured);
                    if (b == null)
                    {
                        ghost.position = new Vector3(gp.x, 0.3f, gp.z);
                        ghost.localScale = new Vector3(3f, 0.4f, 3f);
                    }
                    else
                    {
                        float h = mode == OrderMode.Fob ? 2f : b.height;
                        ghost.position = b.center + Vector3.up * (h * 0.5f + 0.2f);
                        ghost.localScale = new Vector3(b.width + 0.8f, h + 0.6f, b.depth + 0.8f);
                    }
                    ghostRenderer.sharedMaterial = ok ? ghostOk : ghostBad;
                    if (click)
                    {
                        bool done = ok && (mode == OrderMode.Secure ? game.Secure(b) : game.BuildFob(b));
                        if (done) Cancel();
                        else if (!ok) game.sfx.Ui(game.sfx.deny, 0.4f);
                    }
                    break;
                }
                case OrderMode.Demolish:
                {
                    var b = game.BuildingUnder(game.cam.ScreenPointToRay(m.position.ReadValue()));
                    if (b == null)
                    {
                        ghost.position = new Vector3(gp.x, 0.3f, gp.z);
                        ghost.localScale = new Vector3(3f, 0.4f, 3f);
                        ghostRenderer.sharedMaterial = ghostOk;
                        if (click) game.sfx.Ui(game.sfx.deny, 0.4f);
                    }
                    else
                    {
                        ghost.position = b.center + Vector3.up * (b.height * 0.5f + 0.2f);
                        ghost.localScale = new Vector3(b.width + 0.8f, b.height + 0.6f, b.depth + 0.8f);
                        ghostRenderer.sharedMaterial = ghostBad;
                        if (click && game.Demolish(b)) Cancel();
                    }
                    break;
                }
            }
        }
    }
}
