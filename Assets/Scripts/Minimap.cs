using UnityEngine;
using UnityEngine.UIElements;

namespace Horde
{
    // One pixel per map cell: terrain and buildings as a fixed backdrop, with the horde, your
    // forces and the camera's view redrawn a few times a second. Click or drag to move the camera.
    public class Minimap : VisualElement
    {
        const int S = MapGrid.N;
        readonly Game game;
        float timer;
        bool down;
        Texture2D tex;
        Color32[] basePx, px;

        public Minimap(Game g)
        {
            game = g;
            AddToClassList("map-in");
            tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            style.backgroundImage = tex;
            schedule.Execute(Redraw).Every(60);
            RegisterCallback<PointerDownEvent>(e => { down = true; downAt = Time.unscaledTime; downPos = e.localPosition; this.CapturePointer(e.pointerId); Jump(e.localPosition); e.StopPropagation(); });
            RegisterCallback<PointerMoveEvent>(e => { if (down) Jump(e.localPosition); });
            // Held still on the map: a mark there for everyone (a ping).
            RegisterCallback<PointerUpEvent>(e => { if (down && Time.unscaledTime - downAt > 0.6f && ((Vector2)e.localPosition - downPos).sqrMagnitude < 100f) Ping(e.localPosition); down = false; this.ReleasePointer(e.pointerId); });
            RegisterCallback<PointerCancelEvent>(e => down = false);
            basePx = new Color32[S * S];
            px = new Color32[S * S];
            Repaint();
        }

        // The fixed backdrop, again when a building comes down and leaves open ground.
        public void Repaint()
        {
            Color32 road = Palette.Asphalt * 0.8f, walk = Palette.Sidewalk * 0.55f, park = Palette.Grass * 0.7f, lot = Palette.Asphalt, wall = Palette.RoofProp;
            for (int i = 0; i < basePx.Length; i++)
            {
                byte gr = game.grid.ground[i];
                Color32 c = gr == MapGrid.Road ? road : gr == MapGrid.Walk ? walk : gr == MapGrid.Park ? park : lot;
                if (game.grid.buildingAt[i] >= 0) c = wall;
                c.a = 255;
                basePx[i] = c;
            }
            // Cleared lots show pale, as open ground.
            Color32 clear = Palette.Sidewalk * 0.8f;
            clear.a = 255;
            foreach (var cl in game.lots)
                for (int y = cl.cells.yMin; y < cl.cells.yMax; y++)
                for (int x = cl.cells.xMin; x < cl.cells.xMax; x++)
                    basePx[y * S + x] = clear;
        }

        void Plot(int x, int y, Color32 c, int size)
        {
            for (int dy = 0; dy < size; dy++)
            for (int dx = 0; dx < size; dx++)
            {
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && yy >= 0 && xx < S && yy < S) px[yy * S + xx] = c;
            }
        }

        // A hollow square, r cells out from its middle.
        void Frame(int cx, int cy, int r, Color32 c)
        {
            for (int k = -r; k <= r; k++) { Plot(cx + k, cy - r, c, 1); Plot(cx + k, cy + r, c, 1); Plot(cx - r, cy + k, c, 1); Plot(cx + r, cy + k, c, 1); }
        }

        void Redraw()
        {
            if (game == null || game.state == GameState.Title) return;
            if (Time.unscaledTime < timer) return;
            timer = Time.unscaledTime + 0.2f;
            System.Array.Copy(basePx, px, px.Length);
            Color32 red = Palette.Danger, green = Palette.Good, gold = Palette.Accent, white = Palette.UiText;
            var h = game.horde;
            Color32 dull = new Color32(150, 70, 60, 255);
            for (int i = 0; i < h.count; i++) Plot(MapGrid.CX(h.px[i]), MapGrid.CY(h.pz[i]), h.Asleep(i) ? dull : red, h.Asleep(i) ? 1 : 2);
            // Where the next wave will come from.
            if (Time.unscaledTime % 0.9f < 0.6f)
                foreach (var g in game.pushes) if (!game.waveActive || g.left > 0) Plot(MapGrid.CX(g.at.x) - 4, MapGrid.CY(g.at.z) - 4, red, 9);
            if (game.rescue != null && Time.unscaledTime % 0.7f < 0.45f) Plot(MapGrid.CX(game.rescue.house.center.x) - 3, MapGrid.CY(game.rescue.house.center.z) - 3, green, 7);
            foreach (var s in game.structures)
            {
                if (s.works != null && s.type != StructType.HQ) foreach (int c in s.cells) Plot(c % MapGrid.N, c / MapGrid.N, white, 1);
                else if (s.type != StructType.HQ) Plot(MapGrid.CX(s.pos.x), MapGrid.CY(s.pos.z), white, 1);
            }
            Plot(MapGrid.CX(game.hq.pos.x) - 2, MapGrid.CY(game.hq.pos.z) - 2, gold, 5);
            if (Time.unscaledTime % 0.8f < 0.5f)
                foreach (var d in game.dropPoints) Plot(MapGrid.CX(d.x) - 2, MapGrid.CY(d.z) - 2, gold, 5);
            foreach (var u in game.units)
            {
                Vector3 p = u.transform.position;
                Plot(MapGrid.CX(p.x) - 1, MapGrid.CY(p.z) - 1, green, 3);
            }
            // Alarms: a flashing box round the place something of yours is being lost, in white and red so it is not
            // taken for the horde or for the solid red blocks of the next wave.
            if (Time.unscaledTime % 0.8f < 0.5f)
                foreach (var a in game.alarms)
                {
                    int ax = MapGrid.CX(a.pos.x), ay = MapGrid.CY(a.pos.z);
                    Frame(ax, ay, 6, white);
                    Frame(ax, ay, 5, red);
                    Frame(ax, ay, 4, white);
                }
            // Camera footprint.
            int x0 = MapGrid.CX(game.viewMin.x), x1 = MapGrid.CX(game.viewMax.x), y0 = MapGrid.CY(game.viewMin.y), y1 = MapGrid.CY(game.viewMax.y);
            for (int x = x0; x <= x1; x++) { px[y0 * S + x] = white; px[y1 * S + x] = white; }
            for (int y = y0; y <= y1; y++) { px[y * S + x0] = white; px[y * S + x1] = white; }
            tex.SetPixels32(px);
            tex.Apply(false);
        }

        float downAt;
        Vector2 downPos;

        void Ping(Vector2 p)
        {
            if (game.state != GameState.Playing || layout.width < 1) return;
            float nx = Mathf.Clamp01(p.x / layout.width), ny = 1f - Mathf.Clamp01(p.y / layout.height);
            game.OrderAt(Op.Ping, new Vector3(-MapGrid.Half + nx * MapGrid.Half * 2f, 0, -MapGrid.Half + ny * MapGrid.Half * 2f));
        }

        void Jump(Vector2 p)
        {
            if (game.state != GameState.Playing || layout.width < 1) return;
            float nx = Mathf.Clamp01(p.x / layout.width), ny = 1f - Mathf.Clamp01(p.y / layout.height);
            game.rig.MoveTo(new Vector3(-MapGrid.Half + nx * MapGrid.Half * 2f, 0, -MapGrid.Half + ny * MapGrid.Half * 2f));
        }
    }
}
