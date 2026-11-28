using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Horde
{
    public enum OrderMode { None, Sandbag, Wire, Airstrike, Demolish, Nest, Secure, Snipers, Fob }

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
            ghostOk = Mats.Alpha(null, Palette.A(Palette.Accent, 0.22f));
            ghostBad = Mats.Alpha(null, Palette.A(Palette.Danger, 0.25f));
            ghost = go.transform;
            go.SetActive(false);
        }

        public void Cancel()
        {
            mode = OrderMode.None;
            dragging = false;
            if (ghost != null) ghost.gameObject.SetActive(false);
            game.hud.SetSelectionBox(false, Vector2.zero, Vector2.zero);
        }

        // 0 squad, 1 flamer, 2 humvee, 3 sandbags, 4 wire, 5 airstrike, 6 demolition
        public void Command(int i)
        {
            if (game.state != GameState.Playing) return;
            game.sfx.Ui(game.sfx.click, 0.5f);
            switch (i)
            {
                case 0: game.Buy(UnitType.Rifle); break;
                case 1: game.Buy(UnitType.Flamer); break;
                case 2: game.Buy(UnitType.Humvee); break;
                case 3: mode = mode == OrderMode.Sandbag ? OrderMode.None : OrderMode.Sandbag; break;
                case 4: mode = mode == OrderMode.Wire ? OrderMode.None : OrderMode.Wire; break;
                case 5: mode = mode == OrderMode.Airstrike ? OrderMode.None : OrderMode.Airstrike; break;
                case 6: mode = mode == OrderMode.Demolish ? OrderMode.None : OrderMode.Demolish; break;
                case 7: mode = mode == OrderMode.Nest ? OrderMode.None : OrderMode.Nest; break;
                case 8: mode = mode == OrderMode.Secure ? OrderMode.None : OrderMode.Secure; break;
                case 9: mode = mode == OrderMode.Snipers ? OrderMode.None : OrderMode.Snipers; break;
                case 10: mode = mode == OrderMode.Fob ? OrderMode.None : OrderMode.Fob; break;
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
        }

        void ClearSelection()
        {
            foreach (var u in selected) if (u != null) u.SetSelected(false);
            selected.Clear();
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
            if (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame)
            {
                if (mode != OrderMode.None && game.state == GameState.Playing) Cancel();
                else game.TogglePause();
            }
            if (game.state != GameState.Playing) return;

            if (k.zKey.wasPressedThisFrame) Command(0);
            if (k.xKey.wasPressedThisFrame) Command(1);
            if (k.cKey.wasPressedThisFrame) Command(2);
            if (k.bKey.wasPressedThisFrame) Command(3);
            if (k.nKey.wasPressedThisFrame) Command(4);
            if (k.mKey.wasPressedThisFrame) Command(7);
            if (k.gKey.wasPressedThisFrame) Command(8);
            if (k.jKey.wasPressedThisFrame) Command(9);
            if (k.kKey.wasPressedThisFrame) Command(10);
            if (k.vKey.wasPressedThisFrame) game.rig.ToggleStreet();
            if (k.tKey.wasPressedThisFrame) game.cutawayAll = !game.cutawayAll;
            UpdateGroups(k);
            if (k.yKey.wasPressedThisFrame) Command(5);
            if (k.uKey.wasPressedThisFrame) Command(6);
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

            if (m.rightButton.wasPressedThisFrame && !overUi && hasGround && selected.Count > 0)
                MoveSelected(gp);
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
                    bool ok = game.airstrikeReady <= 0 && game.supply >= Game.CostAirstrike;
                    ghost.position = new Vector3(gp.x, 0.3f, gp.z);
                    ghost.localScale = strikeAlongZ ? new Vector3(14f, 0.4f, 50f) : new Vector3(50f, 0.4f, 14f);
                    ghostRenderer.sharedMaterial = ok ? ghostBad : ghostOk;
                    if (click && game.CallAirstrike(gp, strikeAlongZ)) Cancel();
                    break;
                }
                case OrderMode.Secure:
                case OrderMode.Snipers:
                case OrderMode.Fob:
                {
                    var b = game.BuildingAny(gp);
                    bool ok = b != null && (mode == OrderMode.Fob ? b.rubble && b.fob == null : !b.destroyed && (mode == OrderMode.Secure ? !b.secured : !b.snipers));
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
                        bool done = ok && (mode == OrderMode.Secure ? game.Secure(b) : mode == OrderMode.Snipers ? game.PostSnipers(b) : game.BuildFob(b));
                        if (done) Cancel();
                        else if (!ok) game.sfx.Ui(game.sfx.deny, 0.4f);
                    }
                    break;
                }
                case OrderMode.Demolish:
                {
                    var b = game.BuildingAt(gp);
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
