using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // The whole battlefield as a 150 x 150 grid of 2 m cells: what blocks movement, where the horde
    // flows, and paths for the player's units.
    public class MapGrid
    {
        public const int N = 210;
        public const float Cell = 2f;
        public const float Half = N * Cell * 0.5f;

        public const byte Open = 0, Wall = 1, Built = 2;
        public const byte Road = 0, Walk = 1, Park = 2, Lot = 3;

        public readonly byte[] solid = new byte[N * N];
        public readonly byte[] ground = new byte[N * N];
        public readonly float[] slow = new float[N * N];
        public readonly int[] buildingAt = new int[N * N], doorOf = new int[N * N];
        public readonly Structure[] structAt = new Structure[N * N];
        public readonly int[] dist = new int[N * N];
        // The same, toward your troops alone: what strays and stragglers follow, so they come for the men and
        // not for the buildings (a woken stray used to walk to the nearest Barracks and chew it).
        public readonly int[] hunt = new int[N * N];
        // Zombies per cell last frame; the flow field treats packed cells as slower, so the horde
        // spreads across the whole street instead of queueing down one line.
        public readonly byte[] crowd = new byte[N * N];

        readonly int[] queue = new int[N * N];
        readonly bool[] inQueue = new bool[N * N];
        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] DY = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public MapGrid()
        {
            for (int i = 0; i < buildingAt.Length; i++) buildingAt[i] = doorOf[i] = -1;
        }

        public static bool In(int x, int y) { return x >= 0 && y >= 0 && x < N && y < N; }
        public static int CX(float wx) { return Mathf.Clamp((int)((wx + Half) / Cell), 0, N - 1); }
        public static int CY(float wz) { return Mathf.Clamp((int)((wz + Half) / Cell), 0, N - 1); }
        public static Vector3 Center(int x, int y) { return new Vector3(-Half + (x + 0.5f) * Cell, 0, -Half + (y + 0.5f) * Cell); }
        public static Vector3 Center(int i) { return Center(i % N, i / N); }
        public bool Walkable(int x, int y) { return In(x, y) && solid[y * N + x] == Open; }
        public bool WalkableWorld(float wx, float wz)
        {
            if (wx <= -Half || wz <= -Half || wx >= Half || wz >= Half) return false;
            return solid[CY(wz) * N + CX(wx)] == Open;
        }

        // Distance field the horde walks down. Sources are the things zombies want to reach.
        public void ComputeFlow(List<int> cells, List<int> costs) { ComputeFlow(cells, costs, cells.Count, dist); }

        // From the first n sources only, into the given field.
        public void ComputeFlow(List<int> cells, List<int> costs, int n, int[] dist)
        {
            for (int i = 0; i < dist.Length; i++) dist[i] = int.MaxValue;
            int head = 0, tail = 0, count = 0;
            for (int i = 0; i < n; i++)
            {
                int c = cells[i];
                if (costs[i] >= dist[c]) continue;
                dist[c] = costs[i];
                if (!inQueue[c]) { inQueue[c] = true; queue[tail] = c; tail = (tail + 1) % queue.Length; count++; }
            }
            while (count > 0)
            {
                int c = queue[head];
                head = (head + 1) % queue.Length;
                count--;
                inQueue[c] = false;
                int d = dist[c], x = c % N, y = c / N;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + DX[k], ny = y + DY[k];
                    if (!In(nx, ny)) continue;
                    int ni = ny * N + nx;
                    if (solid[ni] != Open) continue;
                    if (k >= 4 && (solid[y * N + nx] != Open || solid[ny * N + x] != Open)) continue;
                    int nd = d + (k >= 4 ? 14 : 10) + (slow[ni] > 0 ? 12 : 0) + crowd[ni] * 2;
                    if (nd >= dist[ni]) continue;
                    dist[ni] = nd;
                    if (!inQueue[ni]) { inQueue[ni] = true; queue[tail] = ni; tail = (tail + 1) % queue.Length; count++; }
                }
            }
        }

        // The neighbouring cell a zombie in (x, y) should head for, or -1 if it is already there
        // or cut off.
        public int FlowNext(int x, int y, int[] dist = null)
        {
            if (dist == null) dist = this.dist;
            int best = dist[y * N + x], bestI = -1;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + DX[k], ny = y + DY[k];
                if (!In(nx, ny)) continue;
                int ni = ny * N + nx;
                int d = dist[ni];
                if (d >= best) continue;
                // No diagonal step between two blocked cells, whoever built them: the same rule the field is made with,
                // so a slanted line of sandbags is as solid as it looks.
                if (k >= 4 && (solid[y * N + nx] != Open || solid[ny * N + x] != Open)) continue;
                best = d;
                bestI = ni;
            }
            return bestI;
        }

        // Like FlowNext, but picks among every neighbour that is nearly as good as the best one,
        // using a per-zombie number. Parallel lanes down a street are near-equal, so the horde
        // fills the whole width instead of filing along one line.
        public int FlowNextSpread(int x, int y, int pick, int[] dist = null)
        {
            if (dist == null) dist = this.dist;
            int self = dist[y * N + x], best = self;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + DX[k], ny = y + DY[k];
                if (!In(nx, ny)) continue;
                int d = dist[ny * N + nx];
                if (d < best) best = d;
            }
            if (best >= self) return -1;
            int count = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                int want = pass == 1 ? (pick & 0x7fffffff) % count : -1, seen = 0;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + DX[k], ny = y + DY[k];
                    if (!In(nx, ny)) continue;
                    int ni = ny * N + nx;
                    int d = dist[ni];
                    if (d >= self || d > best + 9) continue;
                    if (k >= 4 && (solid[y * N + nx] != Open || solid[ny * N + x] != Open)) continue;
                    if (pass == 0) count++;
                    else if (seen++ == want) return ni;
                }
                if (count == 0) return FlowNext(x, y, dist);
            }
            return FlowNext(x, y, dist);
        }

        // Buildings block sight; sandbags and wire do not.
        public bool LineOfSight(float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            int steps = Mathf.CeilToInt(len);
            if (steps <= 1) return true;
            dx /= steps;
            dz /= steps;
            for (int i = 1; i < steps; i++)
            {
                float x = ax + dx * i, z = az + dz * i;
                if (solid[CY(z) * N + CX(x)] == Wall) return false;
            }
            return true;
        }

        bool ClearLine(Vector3 a, Vector3 b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            int steps = Mathf.CeilToInt(len / 0.5f);
            if (steps <= 1) return true;
            float px = -dz / len * 0.55f, pz = dx / len * 0.55f;
            dx /= steps;
            dz /= steps;
            for (int i = 1; i <= steps; i++)
            {
                float x = a.x + dx * i, z = a.z + dz * i;
                if (!WalkableWorld(x, z) || !WalkableWorld(x + px, z + pz) || !WalkableWorld(x - px, z - pz)) return false;
            }
            return true;
        }

        readonly int[] goal = new int[N * N];
        int goalId;

        // Whether every goal cell can still be walked to from one open cell, with a box of cells counted as solid,
        // and (with far above zero) whether the walk also gets further than far cells from the start, so it is not
        // shut in. Four-way steps, stopping as soon as all of that is found.
        public bool Reaches(int from, List<int> goals, RectInt box, int far)
        {
            if (from < 0) return false;
            goalId++;
            int left = 0;
            foreach (int g in goals)
            {
                if (g < 0) return false;
                if (goal[g] != goalId) { goal[g] = goalId; left++; }
            }
            bool outside = far <= 0;
            int fx = from % N, fy = from / N;
            stampId++;
            int head = 0, tail = 0;
            queue[tail++] = from;
            stamp[from] = stampId;
            while (head < tail)
            {
                int c = queue[head++];
                int x = c % N, y = c / N;
                if (goal[c] == goalId) { goal[c] = 0; left--; }
                if (!outside && (Math.Abs(x - fx) > far || Math.Abs(y - fy) > far)) outside = true;
                if (left == 0 && outside) return true;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + DX[k], ny = y + DY[k];
                    if (!In(nx, ny)) continue;
                    int ni = ny * N + nx;
                    if (stamp[ni] == stampId || solid[ni] != Open) continue;
                    if (nx >= box.xMin && nx < box.xMax && ny >= box.yMin && ny < box.yMax) continue;
                    stamp[ni] = stampId;
                    queue[tail++] = ni;
                }
            }
            return false;
        }

        public int NearestOpen(int x, int y, int radius = 8)
        {
            if (Walkable(x, y)) return y * N + x;
            for (int r = 1; r <= radius; r++)
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                if (Walkable(x + dx, y + dy)) return (y + dy) * N + x + dx;
            }
            return -1;
        }

        // A* scratch
        readonly int[] gCost = new int[N * N];
        readonly int[] came = new int[N * N];
        readonly int[] stamp = new int[N * N];
        readonly byte[] closed = new byte[N * N];
        int stampId;
        readonly List<long> heap = new List<long>();

        void HeapPush(long v)
        {
            heap.Add(v);
            int i = heap.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (heap[p] <= heap[i]) break;
                long t = heap[p]; heap[p] = heap[i]; heap[i] = t;
                i = p;
            }
        }

        long HeapPop()
        {
            long top = heap[0];
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = i * 2 + 1, r = l + 1, m = i;
                if (l < heap.Count && heap[l] < heap[m]) m = l;
                if (r < heap.Count && heap[r] < heap[m]) m = r;
                if (m == i) break;
                long t = heap[m]; heap[m] = heap[i]; heap[i] = t;
                i = m;
            }
            return top;
        }

        public List<Vector3> FindPath(Vector3 from, Vector3 to)
        {
            var result = new List<Vector3>();
            int start = NearestOpen(CX(from.x), CY(from.z));
            int goal = NearestOpen(CX(to.x), CY(to.z));
            if (start < 0 || goal < 0) return result;
            bool exactGoal = goal == CY(to.z) * N + CX(to.x);
            if (start == goal)
            {
                result.Add(exactGoal ? new Vector3(to.x, 0, to.z) : Center(goal));
                return result;
            }
            stampId++;
            heap.Clear();
            int gx = goal % N, gy = goal / N;
            stamp[start] = stampId;
            gCost[start] = 0;
            came[start] = -1;
            closed[start] = 0;
            HeapPush(start);
            bool found = false;
            while (heap.Count > 0)
            {
                int c = (int)(HeapPop() & 0xFFFFF);
                if (closed[c] == 1) continue;
                closed[c] = 1;
                if (c == goal) { found = true; break; }
                int x = c % N, y = c / N;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + DX[k], ny = y + DY[k];
                    if (!In(nx, ny)) continue;
                    int ni = ny * N + nx;
                    if (solid[ni] != Open) continue;
                    if (k >= 4 && (solid[y * N + nx] != Open || solid[ny * N + x] != Open)) continue;
                    int ng = gCost[c] + (k >= 4 ? 14 : 10) + (slow[ni] > 0 ? 40 : 0);
                    if (stamp[ni] == stampId && (closed[ni] == 1 || ng >= gCost[ni])) continue;
                    stamp[ni] = stampId;
                    closed[ni] = 0;
                    gCost[ni] = ng;
                    came[ni] = c;
                    int hx = Math.Abs(nx - gx), hy = Math.Abs(ny - gy);
                    int h = 10 * (hx + hy) - 6 * Math.Min(hx, hy);
                    HeapPush(((long)(ng + h) << 20) | (uint)ni);
                }
            }
            if (!found) return result;
            var cells = new List<Vector3>();
            for (int c = goal; c != -1; c = came[c]) cells.Add(Center(c));
            cells.Reverse();
            if (exactGoal) cells[cells.Count - 1] = new Vector3(to.x, 0, to.z);
            // String-pull: skip waypoints that can be reached in a straight line.
            Vector3 anchor = new Vector3(from.x, 0, from.z);
            int idx = 0;
            while (idx < cells.Count)
            {
                int far = idx;
                for (int j = cells.Count - 1; j > idx; j--)
                {
                    if (ClearLine(anchor, cells[j])) { far = j; break; }
                }
                result.Add(cells[far]);
                anchor = cells[far];
                idx = far + 1;
            }
            return result;
        }
    }
}
