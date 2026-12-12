using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Horde
{
    // Placing a building: a ghost snapped to the grid with its cells green where it can go and red where it cannot,
    // the door arrow and the add-on pad marked, the reason for red written under it, and the reach of your base
    // drawn faintly on the ground. Also the rally flag of a picked building.
    public partial class RtsController
    {
        public Structure hoverSite;
        Structure rallyFor;
        int siteRot;
        bool siteRotSet, siteAimed, siteDirty, sitePoor;
        Vector2Int siteCell;
        Vector3 dragOffset;
        float siteCheckT, reachT;
        string siteWhy;
        // What the label under the ghost says, where it goes, and whether it is a refusal.
        public string siteNote;
        public bool siteBad, siteShown;
        public Vector3 siteAt;

        readonly List<int> siteGood = new List<int>(), siteBadCells = new List<int>();
        readonly bool[] reachMask = new bool[MapGrid.N * MapGrid.N];
        MeshRenderer cellsOk, cellsNo, volume, frame, reachLine, rallyFlag;
        Mesh okMesh, noMesh, reachMesh;
        readonly Dictionary<StructType, Mesh> frames = new Dictionary<StructType, Mesh>();
        Material cellOkMat, cellNoMat, volOkMat, volNoMat, frameNoMat, reachMat;
        readonly List<Vector3> qv = new List<Vector3>();
        readonly List<int> qt = new List<int>();

        public bool Siting { get { return mode == OrderMode.Build && SiteSpec.Placeable(placing); } }

        // The picked building that trains men, if any.
        public Structure Trainer
        {
            get
            {
                if (picked.Count == 0) return null;
                var s = picked[0];
                return s.works != null && !s.dead && s.works.spec.trains.Length > 0 ? s : null;
            }
        }

        public void RallyMode(Structure s)
        {
            SetMode(OrderMode.Rally);
            if (mode == OrderMode.Rally) rallyFor = s;
        }

        void RallyClick(Vector2 screen, Vector3 gp)
        {
            var who = UnitAt(screen, 18f);
            var b = who == null ? game.BuildingUnder(game.cam.ScreenPointToRay(screen)) : null;
            game.OrderRally(Trainer, gp, b, who);
        }

        // ---- the ghost ---------------------------------------------------------------------------

        void StartSite()
        {
            if (!siteRotSet)
            {
                // The door faces the camera at first, so the arrow and the gate are in view.
                siteRot = Mathf.RoundToInt(Mathf.Repeat(game.rig.yaw + 180f, 360f) / 90f) & 3;
                siteRotSet = true;
            }
            siteDirty = true;
            reachT = 0;
            siteAimed = false;
            // On a phone the ghost starts in the middle of the open view, above the deck and the prompt bar, so it is clear
            // what is being placed and how big it is.
            // On a touch screen it starts behind the post, on the side away from where the next wave comes from, rather
            // than in front of it in the field of fire; the view slides there if that is out of sight.
            Vector2 start = Ui.Compact ? game.hud.FieldCentre() : new Vector2(Screen.width * 0.5f, Screen.height * 0.56f);
            if (Ui.Touch && game.GroundPoint(start, out Vector3 mid))
            {
                Vector3 at = game.hq != null && !game.hq.dead ? BehindPost() : mid;
                MoveSite(at);
                siteAimed = true;
                FreeSpot();
                game.hud.Frame(SiteCentre());
            }
        }

        // A spot 16 m from the post, away from the gates the next pushes are marked at (or towards the camera).
        Vector3 BehindPost()
        {
            Vector3 d = game.TowardPushes();
            if (d == Vector3.zero) { d = Quaternion.Euler(0, game.rig.yaw, 0) * Vector3.forward; d.y = 0; }
            return game.hq.pos - d.normalized * 16f;
        }

        // A ghost that would start on something (the Depot just put down, a wall) moves to the nearest spot it may
        // stand on, so a finger is not shown a red refusal before it has done anything. Once, as the ghost appears.
        void FreeSpot()
        {
            var s = SiteSpec.Of(placing);
            if (game.SiteProblem(s, siteCell.x, siteCell.y, siteRot, null, null, out bool poor) == null) return;
            // Refusals that hold anywhere are not helped by moving.
            if (game.SiteNeeds(s.type, false) != null || game.SiteCount >= Game.MaxSites) return;
            Vector2Int from = siteCell;
            for (int r = 1; r <= 8; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        int x = from.x + dx, y = from.y + dy;
                        if (game.SiteProblem(s, x, y, siteRot, null, null, out poor) != null) continue;
                        siteCell = new Vector2Int(x, y);
                        siteDirty = true;
                        return;
                    }
        }

        public string SitePrompt
        {
            get
            {
                var s = SiteSpec.Of(placing);
                string head = L.T(s.name) + "  " + s.cost + "  ·  " + L.F("{0} s.", s.time) + "  " + (Ui.Compact ? L.T(s.role) + "." : L.T(s.line));
                return head + "  " + (Ui.Touch ? L.T("Tap the ground to move it, drag it to adjust, then BUILD.") : L.T("Click to build. R turns it. Shift-click builds another."));
            }
        }

        void MoveSite(Vector3 p)
        {
            var c = new Vector2Int(MapGrid.CX(p.x), MapGrid.CY(p.z));
            if (c == siteCell && siteAimed) return;
            siteCell = c;
            siteDirty = true;
        }

        bool OnGhost(Vector3 p)
        {
            var s = SiteSpec.Of(placing);
            Game.SiteRect(s, siteCell.x, siteCell.y, siteRot, out int x0, out int y0, out int w, out int h);
            int cx = MapGrid.CX(p.x), cy = MapGrid.CY(p.z);
            return cx >= x0 - 1 && cx <= x0 + w && cy >= y0 - 1 && cy <= y0 + h;
        }

        void AimSite(Vector3 gp, bool hasGround, bool press, bool held, bool mouse)
        {
            if (mouse)
            {
                if (hasGround) { MoveSite(gp); siteAimed = true; }
                if (press && siteAimed)
                {
                    var k = Keyboard.current;
                    BuildSite(k != null && k.shiftKey.isPressed);
                    if (!Siting) return;
                }
            }
            else
            {
                if (press) dragOffset = SiteCentre() - gp;
                if (held && hasGround) { MoveSite(gp + dragOffset); siteAimed = true; }
                // On touch the ghost is drawn once a frame from Update.
                return;
            }
            DrawSite();
        }

        Vector3 SiteCentre()
        {
            var s = SiteSpec.Of(placing);
            Game.SiteRect(s, siteCell.x, siteCell.y, siteRot, out int x0, out int y0, out int w, out int h);
            return Game.SiteCentre(x0, y0, w, h);
        }

        // Put it down. With Shift (or a Depot on a phone, since depots come in runs) the next one is ready to place.
        void BuildSite(bool more)
        {
            var t = placing;
            // Checked here as the simulation will check it, then sent: the order runs at the next tick.
            var spec = SiteSpec.Of(t);
            string why = spec == null ? "" : game.SiteProblem(spec, siteCell.x, siteCell.y, siteRot, null, null, out bool poor);
            if (why == null && game.supply < spec.cost) why = L.T("Not enough supply");
            if (why != null) { game.sfx.Ui(game.sfx.deny, 0.5f); if (why.Length > 0) game.hud.Toast(why); return; }
            game.OrderSite(t, siteCell.x, siteCell.y, siteRot);
            if (more || Ui.Touch && t == StructType.Depot)
            {
                siteAimed = !Ui.Touch;
                siteDirty = true;
                reachT = 0;
                if (Ui.Touch) game.hud.Toast(L.T("Depot placed. Tap for another, or DONE"));
            }
            else Cancel();
        }

        void Check()
        {
            var s = SiteSpec.Of(placing);
            siteGood.Clear();
            siteBadCells.Clear();
            siteWhy = game.SiteProblem(s, siteCell.x, siteCell.y, siteRot, siteGood, siteBadCells, out sitePoor);
            // A refusal that is not about any one cell turns the whole ghost red.
            if (siteWhy != null && siteBadCells.Count == 0) { siteBadCells.AddRange(siteGood); siteGood.Clear(); }
            Quads(ref okMesh, siteGood, 0.07f);
            Quads(ref noMesh, siteBadCells, 0.075f);
            siteDirty = false;
            siteCheckT = Time.unscaledTime + 0.25f;
        }

        void Quads(ref Mesh m, List<int> list, float y)
        {
            if (m == null) { m = new Mesh { name = "SiteCells" }; m.MarkDynamic(); }
            qv.Clear();
            qt.Clear();
            foreach (int c in list)
            {
                Vector3 p = MapGrid.Center(c);
                int b = qv.Count;
                qv.Add(new Vector3(p.x - 0.9f, y, p.z - 0.9f)); qv.Add(new Vector3(p.x - 0.9f, y, p.z + 0.9f));
                qv.Add(new Vector3(p.x + 0.9f, y, p.z + 0.9f)); qv.Add(new Vector3(p.x + 0.9f, y, p.z - 0.9f));
                qt.Add(b); qt.Add(b + 1); qt.Add(b + 2); qt.Add(b); qt.Add(b + 2); qt.Add(b + 3);
            }
            m.Clear();
            m.SetVertices(qv);
            m.SetTriangles(qt, 0);
            m.RecalculateBounds();
        }

        void Materials()
        {
            if (cellOkMat != null) return;
            cellOkMat = Mats.Alpha(null, Palette.A(Palette.Good, 0.42f));
            cellNoMat = Mats.Alpha(null, Palette.A(Palette.Danger, 0.5f));
            volOkMat = Mats.Alpha(null, Palette.A(Palette.Good, 0.13f));
            volNoMat = Mats.Alpha(null, Palette.A(Palette.Danger, 0.16f));
            frameNoMat = Mats.Unlit(Palette.Danger, 1.4f);
            reachMat = Mats.Alpha(null, Palette.A(Palette.Accent, 0.55f));
            cellsOk = Piece("SiteOk", null, cellOkMat);
            cellsNo = Piece("SiteNo", null, cellNoMat);
            volume = Piece("SiteVolume", game.meshCube, volOkMat);
            frame = Piece("SiteFrame", null, markMat);
            reachLine = Piece("Reach", null, reachMat);
            foreach (var r in new[] { cellsOk, cellsNo, volume, frame, reachLine }) r.gameObject.SetActive(false);
        }

        void DrawSite()
        {
            Materials();
            if (!siteAimed) { HideSite(); return; }
            var s = SiteSpec.Of(placing);
            if (siteDirty || Time.unscaledTime > siteCheckT) Check();
            bool bad = siteWhy != null;
            cellsOk.GetComponent<MeshFilter>().sharedMesh = okMesh;
            cellsNo.GetComponent<MeshFilter>().sharedMesh = noMesh;
            Game.SiteRect(s, siteCell.x, siteCell.y, siteRot, out int x0, out int y0, out int w, out int h);
            Vector3 centre = Game.SiteCentre(x0, y0, w, h);
            var body = Game.SiteBody(s, x0, y0, siteRot);
            Vector3 bc = Game.SiteCentre(body.x, body.y, body.width, body.height);
            volume.sharedMaterial = bad ? volNoMat : volOkMat;
            volume.transform.position = bc + Vector3.up * s.height * 0.5f;
            volume.transform.rotation = Quaternion.identity;
            volume.transform.localScale = new Vector3(body.width * MapGrid.Cell - 0.3f, s.height, body.height * MapGrid.Cell - 0.3f);
            frame.GetComponent<MeshFilter>().sharedMesh = Frame(s);
            frame.sharedMaterial = bad ? frameNoMat : markMat;
            frame.transform.position = centre;
            frame.transform.rotation = Quaternion.Euler(0, siteRot * 90f, 0);
            Show(cellsOk, true); Show(cellsNo, true); Show(volume, true); Show(frame, true);
            DrawReach();
            // The words go under the ghost, on the side nearest the camera.
            Vector3 f = game.cam.transform.forward;
            f.y = 0;
            f = f.sqrMagnitude < 0.01f ? Vector3.forward : f.normalized;
            siteAt = centre - f * (Mathf.Max(w, h) * 0.5f * MapGrid.Cell + 1.5f);
            siteShown = true;
            siteBad = bad || sitePoor;
            siteNote = bad ? siteWhy : sitePoor ? L.Up(L.T(s.name)) + "  " + L.F("{0}   not enough supply", s.cost) : L.Up(L.T(s.name)) + "  " + s.cost + "  ·  " + L.F("{0} s", s.time);
        }

        public void HideSite()
        {
            siteShown = false;
            Show(cellsOk, false); Show(cellsNo, false); Show(volume, false); Show(frame, false); Show(reachLine, false);
        }

        static void Show(MeshRenderer r, bool on) { if (r != null && r.gameObject.activeSelf != on) r.gameObject.SetActive(on); }

        // The door arrow in front and the add-on pad outlined, in the building's own frame.
        Mesh Frame(SiteSpec s)
        {
            if (frames.TryGetValue(s.type, out Mesh m)) return m;
            var mb = new MeshBuilder();
            float fz = s.d, t = 0.16f;
            if (s.door)
            {
                float dx = (s.body / 2) * MapGrid.Cell + 1f - s.w;
                mb.Box(new Vector3(dx, 0.12f, fz + 1.1f), new Vector3(0.3f, 0.06f, 2.2f));
                mb.Box(new Vector3(dx + 0.55f, 0.12f, fz + 1.85f), new Vector3(0.3f, 0.06f, 1.5f), Quaternion.Euler(0, -45, 0));
                mb.Box(new Vector3(dx - 0.55f, 0.12f, fz + 1.85f), new Vector3(0.3f, 0.06f, 1.5f), Quaternion.Euler(0, 45, 0));
            }
            if (s.w > s.body)
            {
                // The add-on pad: three cells square at the front of the strip.
                float px = s.body, pz = s.d - 3f, hw = 2.9f;
                for (int k = 0; k < 5; k++)
                {
                    float a = -hw + 0.4f + k * 1.25f;
                    mb.Box(new Vector3(px + a, 0.12f, pz - hw), new Vector3(0.75f, 0.05f, t));
                    mb.Box(new Vector3(px + a, 0.12f, pz + hw), new Vector3(0.75f, 0.05f, t));
                    mb.Box(new Vector3(px - hw, 0.12f, pz + a), new Vector3(t, 0.05f, 0.75f));
                    mb.Box(new Vector3(px + hw, 0.12f, pz + a), new Vector3(t, 0.05f, 0.75f));
                }
            }
            // An outline round the whole footprint.
            float hx = s.w - 0.05f, hz = s.d - 0.05f;
            mb.Box(new Vector3(0, 0.1f, hz), new Vector3(hx * 2f, 0.04f, 0.1f));
            mb.Box(new Vector3(0, 0.1f, -hz), new Vector3(hx * 2f, 0.04f, 0.1f));
            mb.Box(new Vector3(hx, 0.1f, 0), new Vector3(0.1f, 0.04f, hz * 2f));
            mb.Box(new Vector3(-hx, 0.1f, 0), new Vector3(0.1f, 0.04f, hz * 2f));
            frames[s.type] = m = mb.Build("SiteFrame");
            return m;
        }

        // The edge of where a building may go, redrawn twice a second as men move.
        void DrawReach()
        {
            Show(reachLine, true);
            if (Time.unscaledTime < reachT) return;
            reachT = Time.unscaledTime + 0.5f;
            var a = game.ReachCells(reachMask);
            if (reachMesh == null) { reachMesh = new Mesh { name = "Reach" }; reachMesh.MarkDynamic(); }
            qv.Clear();
            qt.Clear();
            const int N = MapGrid.N;
            const float t = 0.14f, y = 0.09f;
            for (int cy = a.yMin; cy <= a.yMax; cy++)
            for (int cx = a.xMin; cx <= a.xMax; cx++)
            {
                int c = cy * N + cx;
                if (!reachMask[c]) continue;
                float x0 = -MapGrid.Half + cx * MapGrid.Cell, z0 = -MapGrid.Half + cy * MapGrid.Cell, x1 = x0 + MapGrid.Cell, z1 = z0 + MapGrid.Cell;
                if (!reachMask[c + 1]) Quad(x1 - t, z0, x1 + t, z1, y);
                if (!reachMask[c - 1]) Quad(x0 - t, z0, x0 + t, z1, y);
                if (!reachMask[c + N]) Quad(x0, z1 - t, x1, z1 + t, y);
                if (!reachMask[c - N]) Quad(x0, z0 - t, x1, z0 + t, y);
            }
            reachMesh.Clear();
            if (qv.Count > 65000) reachMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            reachMesh.SetVertices(qv);
            reachMesh.SetTriangles(qt, 0);
            reachMesh.RecalculateBounds();
            reachLine.GetComponent<MeshFilter>().sharedMesh = reachMesh;
        }

        void Quad(float x0, float z0, float x1, float z1, float y)
        {
            int b = qv.Count;
            qv.Add(new Vector3(x0, y, z0)); qv.Add(new Vector3(x0, y, z1)); qv.Add(new Vector3(x1, y, z1)); qv.Add(new Vector3(x1, y, z0));
            qt.Add(b); qt.Add(b + 1); qt.Add(b + 2); qt.Add(b); qt.Add(b + 2); qt.Add(b + 3);
        }

        // ---- the red line of a demolition waiting for its second press ----------------------------

        MeshRenderer danger;
        Building dangerFor;

        void ShowDanger()
        {
            var b = game.hud.DemolishArmed;
            if (b == null) { Show(danger, false); return; }
            if (danger == null) danger = Piece("Danger", null, Mats.Unlit(Palette.Danger, 1.5f));
            if (dangerFor != b)
            {
                dangerFor = b;
                var mb = new MeshBuilder();
                Game.DangerLine(mb, Game.BlastRect(b), 0.14f);
                var mf = danger.GetComponent<MeshFilter>();
                if (mf.sharedMesh != null) Destroy(mf.sharedMesh);
                mf.sharedMesh = mb.Build("Danger");
            }
            Show(danger, true);
        }

        // ---- the rally flag of the picked building -----------------------------------------------

        void ShowRally()
        {
            var s = Trainer;
            bool on = s != null && s.works.Done && mode == OrderMode.None && game.state == GameState.Playing;
            if (rallyFlag == null)
            {
                if (!on) return;
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0, 1.4f, 0), new Vector3(0.1f, 2.8f, 0.1f));
                mb.Box(new Vector3(0.55f, 2.45f, 0), new Vector3(1.0f, 0.65f, 0.05f));
                mb.Box(new Vector3(0, 0.06f, 0), new Vector3(1.4f, 0.04f, 0.12f));
                mb.Box(new Vector3(0, 0.06f, 0), new Vector3(0.12f, 0.04f, 1.4f));
                rallyFlag = Piece("RallyFlag", mb.Build("RallyFlag"), markMat);
            }
            if (rallyFlag.gameObject.activeSelf != on) rallyFlag.gameObject.SetActive(on);
            if (!on) return;
            Vector3 p = game.RallyPoint(s);
            rallyFlag.transform.position = new Vector3(p.x, 0, p.z);
            rallyFlag.transform.rotation = Quaternion.Euler(0, game.rig.yaw, 0);
        }
    }
}
