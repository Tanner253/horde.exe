using UnityEngine;

namespace Horde
{
    // Keeps the merged street furniture and park dressing honest while the game runs: a bench, bin or market stall
    // whose cell a wall, gun or building of yours now stands on folds away, as the props in CityInfo.loose do.
    // It only reads the grid, a few hundred cells every half second, and rewrites a merged mesh only when
    // something actually went.
    public class CityDressView : MonoBehaviour
    {
        public struct Item
        {
            public int chunk, v0, v1, c0, c1;
            public bool gone;
        }

        MapGrid grid;
        Item[] items;
        Mesh[] meshes;
        Vector3[][] verts;
        bool[] dirty;
        float next;

        public void Init(MapGrid g, Item[] it, Mesh[] m, Vector3[][] v)
        {
            grid = g;
            items = it;
            meshes = m;
            verts = v;
            dirty = new bool[m.Length];
        }

        bool Taken(int c)
        {
            return c >= 0 && (grid.structAt[c] != null || grid.solid[c] == MapGrid.Built);
        }

        void Update()
        {
            if (grid == null || items == null || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.45f;
            bool any = false;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].gone) continue;
                if (!Taken(items[i].c0) && !Taken(items[i].c1)) continue;
                items[i].gone = true;
                var v = verts[items[i].chunk];
                if (v == null) continue;
                Vector3 p = v[items[i].v0];
                for (int k = items[i].v0; k < items[i].v1; k++) v[k] = p;
                dirty[items[i].chunk] = true;
                any = true;
            }
            if (!any) return;
            for (int k = 0; k < meshes.Length; k++)
            {
                if (!dirty[k]) continue;
                dirty[k] = false;
                if (meshes[k] != null) meshes[k].vertices = verts[k];
            }
        }
    }
}
