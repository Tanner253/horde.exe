using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Horde
{
    // One pixel per map cell: terrain and buildings as a fixed backdrop, with the horde, your
    // forces and the camera's view redrawn a few times a second. Click or drag to move the camera.
    public class Minimap : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        const int S = MapGrid.N;
        Game game;
        Texture2D tex;
        Color32[] basePx, px;
        RectTransform rect;
        float timer;

        public void Init(Game g, RawImage image)
        {
            game = g;
            rect = (RectTransform)transform;
            tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            image.texture = tex;
            basePx = new Color32[S * S];
            px = new Color32[S * S];
            Color32 road = Palette.Asphalt * 0.8f, walk = Palette.Sidewalk * 0.55f, park = Palette.Grass * 0.7f, lot = Palette.Asphalt, wall = Palette.RoofProp;
            for (int i = 0; i < basePx.Length; i++)
            {
                byte gr = game.grid.ground[i];
                Color32 c = gr == MapGrid.Road ? road : gr == MapGrid.Walk ? walk : gr == MapGrid.Park ? park : lot;
                if (game.grid.buildingAt[i] >= 0) c = wall;
                c.a = 255;
                basePx[i] = c;
            }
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

        void Update()
        {
            if (game == null || game.state == GameState.Title) return;
            timer -= Time.unscaledDeltaTime;
            if (timer > 0) return;
            timer = 0.2f;
            System.Array.Copy(basePx, px, px.Length);
            Color32 red = Palette.Danger, green = Palette.Good, gold = Palette.Accent, white = Palette.UiText;
            var h = game.horde;
            for (int i = 0; i < h.count; i++) Plot(MapGrid.CX(h.px[i]), MapGrid.CY(h.pz[i]), red, 2);
            foreach (var s in game.structures)
                if (s.type != StructType.HQ) Plot(MapGrid.CX(s.pos.x), MapGrid.CY(s.pos.z), white, 1);
            Plot(MapGrid.CX(game.hq.pos.x) - 2, MapGrid.CY(game.hq.pos.z) - 2, gold, 5);
            if (Time.unscaledTime % 0.8f < 0.5f)
                foreach (var d in game.dropPoints) Plot(MapGrid.CX(d.x) - 2, MapGrid.CY(d.z) - 2, gold, 5);
            foreach (var u in game.units)
            {
                Vector3 p = u.transform.position;
                Plot(MapGrid.CX(p.x) - 1, MapGrid.CY(p.z) - 1, green, 3);
            }
            // Camera footprint.
            int x0 = MapGrid.CX(game.viewMin.x), x1 = MapGrid.CX(game.viewMax.x), y0 = MapGrid.CY(game.viewMin.y), y1 = MapGrid.CY(game.viewMax.y);
            for (int x = x0; x <= x1; x++) { px[y0 * S + x] = white; px[y1 * S + x] = white; }
            for (int y = y0; y <= y1; y++) { px[y * S + x0] = white; px[y * S + x1] = white; }
            tex.SetPixels32(px);
            tex.Apply(false);
        }

        void Jump(PointerEventData e)
        {
            if (game == null || game.state != GameState.Playing) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out Vector2 lp)) return;
            Rect r = rect.rect;
            float nx = Mathf.Clamp01((lp.x - r.xMin) / r.width), ny = Mathf.Clamp01((lp.y - r.yMin) / r.height);
            game.rig.MoveTo(new Vector3(-MapGrid.Half + nx * MapGrid.Half * 2f, 0, -MapGrid.Half + ny * MapGrid.Half * 2f));
        }

        public void OnPointerDown(PointerEventData e) { Jump(e); }
        public void OnDrag(PointerEventData e) { Jump(e); }
    }
}
