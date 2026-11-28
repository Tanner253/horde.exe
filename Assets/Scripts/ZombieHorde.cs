using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // Every zombie lives in flat arrays and is drawn with GPU instancing, so thousands of them cost
    // a handful of draw calls and no GameObjects. Corpses and blood stay where they fell.
    public class ZombieHorde : MonoBehaviour
    {
        public const int Max = 20000;
        const int N = MapGrid.N;
        const int MaxCorpses = 4092, MaxBlood = 3069, MaxHi = 900, HiPer = 160;

        // Detailed, animated models for whatever is near the camera; the rest use a cheap stand-in.
        BakedAnimSet set;
        Mesh[] frames;
        int frameTotal, walkN, runN, atkN, deathN;
        Matrix4x4[][] hi;
        int[] hiCount = new int[0];
        readonly bool[] attacking = new bool[Max];
        readonly float[] cX = new float[MaxCorpses], cZ = new float[MaxCorpses], cFace = new float[MaxCorpses], cBirth = new float[MaxCorpses];
        readonly byte[] cVar = new byte[MaxCorpses];
        readonly Matrix4x4[] corpseLo = new Matrix4x4[MaxCorpses];
        readonly Matrix4x4[][] deadFinal = { new Matrix4x4[1023], new Matrix4x4[1023], new Matrix4x4[1023] };
        readonly int[] deadFinalCount = new int[3];

        public int count;
        public int kills;
        public float[] px = new float[Max], pz = new float[Max], hp = new float[Max], spd = new float[Max];
        float[] phase = new float[Max], atk = new float[Max], burn = new float[Max], face = new float[Max];
        byte[] variant = new byte[Max];
        float[] size = new float[Max];
        int maxHi = MaxHi;
        Material[] darkMats;
        // Distant zombies: simplified model, bucketed by tint and animation frame.
        Mesh[] loFrames;
        int walkLoN, atkLoN, loTotal;
        Matrix4x4[][] loM;
        int[] loN = new int[0];
        readonly Matrix4x4[] corpseFar = new Matrix4x4[MaxCorpses];

        void AddLo(int b, Matrix4x4 m)
        {
            if (loN[b] == loM[b].Length) System.Array.Resize(ref loM[b], loM[b].Length * 2);
            loM[b][loN[b]++] = m;
        }

        readonly int[] head = new int[N * N];
        readonly int[] next = new int[Max];

        Game game;
        MapGrid grid;
        Mesh mesh;
        Mesh[] splats;
        Material[] clothMats;
        Material skinMat, corpseMat, bloodMat;
        Material[] bloodMats;
        Mesh decalQuad;
        readonly Matrix4x4[][] batch = new Matrix4x4[3][];
        readonly int[] batchCount = new int[3];
        readonly Matrix4x4[] corpses = new Matrix4x4[MaxCorpses];
        readonly Matrix4x4[][] blood = new Matrix4x4[3][];
        readonly int[] bloodCount = new int[3], bloodHead = new int[3];
        int corpseCount, corpseHead;
        ShadowCastingMode shadows;
        float groanTimer;
        Bounds world = new Bounds(Vector3.zero, new Vector3(700, 120, 700));

        public void Init(Game g)
        {
            game = g;
            grid = g.grid;
            mesh = MeshGen.Zombie();
            splats = new[] { MeshGen.Splat(1), MeshGen.Splat(2), MeshGen.Splat(3) };
            clothMats = new Material[3];
            for (int i = 0; i < 3; i++)
            {
                clothMats[i] = Mats.Lit(Palette.ZombieCloth[i], 0.05f);
                batch[i] = new Matrix4x4[Max];
                blood[i] = new Matrix4x4[MaxBlood / 3];
            }
            skinMat = Mats.Lit(Palette.ZombieSkin, 0.15f);
            corpseMat = Mats.Lit(Palette.Corpse, 0.1f);
            bloodMat = Mats.Lit(Palette.Blood, 0.75f);
            if (Mats.HasDecal)
            {
                decalQuad = MeshGen.GroundQuad(2.6f);
                bloodMats = new Material[3];
                for (int i = 0; i < 3; i++) bloodMats[i] = Mats.Decal(TexGen.Splatter(40 + i), Palette.A(Palette.Blood * 1.35f, 0.92f));
            }
            shadows = ShadowCastingMode.On;
            for (int i = 0; i < head.Length; i++) head[i] = -1;

            if (Application.platform == RuntimePlatform.WebGLPlayer) maxHi = 320;
            set = Resources.Load<BakedAnimSet>("Baked/ZombieSet");
            if (set != null && set.materials != null)
            {
                // Darken the horde so a packed street reads as one dark mass, as in the reference.
                var dark = new Material[set.materials.Length];
                for (int m = 0; m < dark.Length; m++)
                {
                    dark[m] = new Material(set.materials[m]);
                    Color c = dark[m].GetColor("_BaseColor");
                    dark[m].SetColor("_BaseColor", new Color(c.r * 0.9f, c.g * 0.86f, c.b * 0.82f, 1f));
                    dark[m].enableInstancing = true;
                }
                darkMats = dark;
            }
            if (set != null && (set.walk == null || set.walk.Length == 0 || set.death == null || set.death.Length == 0 || set.materials == null || set.materials.Length < 3)) set = null;
            if (set != null)
            {
                walkN = set.walk.Length;
                runN = Mathf.Max(1, set.run.Length);
                atkN = Mathf.Max(1, set.attack.Length);
                deathN = set.death.Length;
                frameTotal = walkN + runN + atkN + deathN;
                frames = new Mesh[frameTotal];
                for (int f = 0; f < walkN; f++) frames[f] = set.walk[f];
                for (int f = 0; f < runN; f++) frames[walkN + f] = set.run.Length > 0 ? set.run[f] : set.walk[0];
                for (int f = 0; f < atkN; f++) frames[walkN + runN + f] = set.attack.Length > 0 ? set.attack[f] : set.walk[0];
                for (int f = 0; f < deathN; f++) frames[walkN + runN + atkN + f] = set.death[f];
                if (set.walkLo != null && set.walkLo.Length > 0 && set.corpseLo != null)
                {
                    walkLoN = set.walkLo.Length;
                    atkLoN = set.attackLo != null ? set.attackLo.Length : 0;
                    loTotal = walkLoN + atkLoN;
                    loFrames = new Mesh[loTotal];
                    for (int f = 0; f < walkLoN; f++) loFrames[f] = set.walkLo[f];
                    for (int f = 0; f < atkLoN; f++) loFrames[walkLoN + f] = set.attackLo[f];
                    loM = new Matrix4x4[loTotal * 3][];
                    loN = new int[loTotal * 3];
                    for (int b = 0; b < loM.Length; b++) loM[b] = new Matrix4x4[256];
                }
                hi = new Matrix4x4[frameTotal * 3][];
                hiCount = new int[frameTotal * 3];
                for (int b = 0; b < hi.Length; b++) hi[b] = new Matrix4x4[HiPer];
            }
        }

        public bool Spawn(float x, float z, float health, float speed, float bodySize = 1f)
        {
            if (count >= Max) return false;
            int i = count++;
            px[i] = x;
            pz[i] = z;
            hp[i] = health;
            spd[i] = speed;
            phase[i] = Random.value * 10f;
            atk[i] = Random.value * 0.5f;
            burn[i] = 0;
            face[i] = Random.value * 360f;
            variant[i] = (byte)Random.Range(0, 3);
            size[i] = bodySize;
            return true;
        }

        void Remove(int i)
        {
            int last = --count;
            if (i == last) return;
            px[i] = px[last]; pz[i] = pz[last]; hp[i] = hp[last]; spd[i] = spd[last];
            phase[i] = phase[last]; atk[i] = atk[last]; burn[i] = burn[last]; face[i] = face[last];
            variant[i] = variant[last];
            attacking[i] = attacking[last];
            size[i] = size[last];
        }

        void Kill(int i, bool gore)
        {
            float x = px[i], z = pz[i];
            corpses[corpseHead] = Matrix4x4.TRS(new Vector3(x, 0.13f, z), Quaternion.Euler(Random.value < 0.5f ? -90 : 90, face[i] + Random.Range(-40f, 40f), 0), new Vector3(1, 1, 1));
            cX[corpseHead] = x;
            cZ[corpseHead] = z;
            cFace[corpseHead] = face[i];
            cBirth[corpseHead] = Time.time;
            cVar[corpseHead] = variant[i];
            corpseHead = (corpseHead + 1) % MaxCorpses;
            if (corpseCount < MaxCorpses) corpseCount++;
            if (gore) AddBlood(x + Random.Range(-0.5f, 0.5f), z + Random.Range(-0.5f, 0.5f), Random.Range(0.6f, 1.7f));
            if (gore) game.fx.Blood(new Vector3(x, 1.1f, z));
            game.sfx.ZombieDie(new Vector3(x, 0, z));
            kills++;
            game.OnZombieKilled(x, z);
            Remove(i);
        }

        public void AddBlood(float x, float z, float size)
        {
            int k = Random.Range(0, 3);
            int cap = blood[k].Length;
            int slot = bloodHead[k];
            blood[k][slot] = Matrix4x4.TRS(new Vector3(x, 0.02f + (slot % 20) * 0.0015f, z), Quaternion.Euler(0, Random.value * 360f, 0), new Vector3(size, 1, size * Random.Range(0.6f, 1.2f)));
            bloodHead[k] = (slot + 1) % cap;
            if (bloodCount[k] < cap) bloodCount[k]++;
        }

        public void Damage(int i, float dmg, bool gore = true)
        {
            if (i < 0 || i >= count) return;
            hp[i] -= dmg;
            if (hp[i] <= 0) Kill(i, gore);
        }

        // Nearest zombie within range that the shooter can actually see. Returns -1 if none.
        public int FindNearest(float x, float z, float range, bool needSight)
        {
            int r = Mathf.CeilToInt(range / MapGrid.Cell);
            int cx = MapGrid.CX(x), cy = MapGrid.CY(z);
            float best = range * range;
            int bestI = -1;
            for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(N - 1, cy + r); y++)
            for (int xx = Mathf.Max(0, cx - r); xx <= Mathf.Min(N - 1, cx + r); xx++)
            {
                for (int j = head[y * N + xx]; j >= 0; j = next[j])
                {
                    if (j >= count) break;
                    float dx = px[j] - x, dz = pz[j] - z;
                    float d = dx * dx + dz * dz;
                    if (d >= best) continue;
                    if (needSight && !grid.LineOfSight(x, z, px[j], pz[j])) continue;
                    best = d;
                    bestI = j;
                }
            }
            return bestI;
        }

        public int DamageRadius(float x, float z, float radius, float dmg, float burnTime = 0)
        {
            int hit = 0;
            float r2 = radius * radius;
            for (int i = count - 1; i >= 0; i--)
            {
                float dx = px[i] - x, dz = pz[i] - z;
                float d = dx * dx + dz * dz;
                if (d > r2) continue;
                hit++;
                if (burnTime > 0) burn[i] = Mathf.Max(burn[i], burnTime);
                hp[i] -= dmg * (1f - 0.5f * d / r2);
                if (hp[i] <= 0) Kill(i, dmg < 500);
            }
            return hit;
        }

        public void DamageCone(float x, float z, float dirX, float dirZ, float range, float cosHalf, float dmg, float burnTime)
        {
            float r2 = range * range;
            for (int i = count - 1; i >= 0; i--)
            {
                float dx = px[i] - x, dz = pz[i] - z;
                float d = dx * dx + dz * dz;
                if (d > r2 || d < 0.01f) continue;
                float inv = 1f / Mathf.Sqrt(d);
                if ((dx * dirX + dz * dirZ) * inv < cosHalf) continue;
                burn[i] = Mathf.Max(burn[i], burnTime);
                hp[i] -= dmg;
                if (hp[i] <= 0) Kill(i, false);
            }
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < head.Length; i++) head[i] = -1;
            System.Array.Clear(grid.crowd, 0, grid.crowd.Length);
            for (int i = 0; i < count; i++)
            {
                int c = MapGrid.CY(pz[i]) * N + MapGrid.CX(px[i]);
                if (grid.crowd[c] < 30) grid.crowd[c]++;
                next[i] = head[c];
                head[c] = i;
            }

            var zones = game.fireZones;
            float lim = MapGrid.Half - 0.6f;
            for (int i = count - 1; i >= 0; i--)
            {
                float x = px[i], z = pz[i];
                int cx = MapGrid.CX(x), cy = MapGrid.CY(z);
                int ci = cy * N + cx;

                if (burn[i] > 0)
                {
                    burn[i] -= dt;
                    hp[i] -= 16f * dt;
                    if (Random.value < dt * 2.5f) game.fx.Flame(new Vector3(x, 1.2f, z), 0.7f);
                    if (hp[i] <= 0) { Kill(i, false); continue; }
                }
                for (int k = 0; k < zones.Count; k++)
                {
                    var fz = zones[k];
                    float fdx = x - fz.pos.x, fdz = z - fz.pos.z;
                    if (fdx * fdx + fdz * fdz < fz.radius * fz.radius) { burn[i] = 2.5f; break; }
                }

                float slowF = 1f;
                if (grid.slow[ci] > 0)
                {
                    slowF = grid.slow[ci];
                    var ws = grid.structAt[ci];
                    hp[i] -= 5f * dt;
                    if (ws != null) game.DamageStructure(ws, 7f * dt);
                    if (hp[i] <= 0) { Kill(i, true); continue; }
                }

                // Bite whatever is in reach.
                Unit prey = game.UnitNear(x, z, 1.25f);
                float mx = 0, mz = 0;
                bool biting = false;
                if (prey != null)
                {
                    biting = true;
                    mx = prey.transform.position.x - x;
                    mz = prey.transform.position.z - z;
                    atk[i] -= dt;
                    if (atk[i] <= 0)
                    {
                        atk[i] = 0.75f + Random.value * 0.35f;
                        prey.Damage((size[i] > 1.3f ? 34f : 12f) * (1f + game.wave * 0.04f));
                        game.sfx.ZombieAttack(new Vector3(x, 0, z));
                    }
                }
                else
                {
                    int ni = grid.FlowNextSpread(cx, cy, (int)(phase[i] * 977f) + cx * 31 + cy * 17);
                    if (ni >= 0)
                    {
                        Vector3 t = MapGrid.Center(ni);
                        mx = t.x - x;
                        mz = t.z - z;
                        if (grid.solid[ni] == MapGrid.Open)
                        {
                            // Each zombie aims for its own spot in the cell, not the dead centre.
                            mx += (phase[i] % 1f - 0.5f) * 1.6f;
                            mz += ((phase[i] * 7.31f) % 1f - 0.5f) * 1.6f;
                        }
                        if (grid.solid[ni] == MapGrid.Built)
                        {
                            float d2 = mx * mx + mz * mz;
                            if (d2 < 3.4f)
                            {
                                biting = true;
                                atk[i] -= dt;
                                if (atk[i] <= 0)
                                {
                                    atk[i] = 0.75f + Random.value * 0.35f;
                                    var s = grid.structAt[ni];
                                    if (s != null) game.DamageStructure(s, size[i] > 1.3f ? 60f : 9f);
                                }
                            }
                        }
                    }
                }

                float len = Mathf.Sqrt(mx * mx + mz * mz);
                float vx = 0, vz = 0;
                if (len > 0.001f)
                {
                    mx /= len;
                    mz /= len;
                    float want = Mathf.Atan2(mx, mz) * Mathf.Rad2Deg;
                    face[i] = Mathf.MoveTowardsAngle(face[i], want, 360f * dt);
                    if (!biting)
                    {
                        // Far from any defender the horde covers ground quickly, then slows to a shamble.
                        int far = grid.dist[ci];
                        float hurry = far > 320 && far != int.MaxValue ? Mathf.Lerp(1f, 5f, Mathf.Clamp01((far - 320) / 350f)) : 1f;
                        float s = spd[i] * slowF * hurry * game.rush * (0.85f + 0.3f * Mathf.Sin(phase[i] + Time.time * 3f));
                        vx = mx * s;
                        vz = mz * s;
                    }
                }

                // Shoulder past the neighbours.
                int checks = 0;
                for (int oy = -1; oy <= 1 && checks < 14; oy++)
                {
                    int yy = cy + oy;
                    if (yy < 0 || yy >= N) continue;
                    for (int ox = -1; ox <= 1 && checks < 14; ox++)
                    {
                        int xx = cx + ox;
                        if (xx < 0 || xx >= N) continue;
                        for (int j = head[yy * N + xx]; j >= 0 && checks < 14; j = next[j])
                        {
                            if (j == i || j >= count) continue;
                            checks++;
                            float dx = x - px[j], dz = z - pz[j];
                            float d2 = dx * dx + dz * dz;
                            if (d2 > 0.2f || d2 < 0.0001f) continue;
                            float d = Mathf.Sqrt(d2);
                            float push = (0.447f - d) * 4f / d;
                            vx += dx * push;
                            vz += dz * push;
                        }
                    }
                }

                float nx = Mathf.Clamp(x + vx * dt, -lim, lim), nz = Mathf.Clamp(z + vz * dt, -lim, lim);
                if (grid.solid[MapGrid.CY(nz) * N + MapGrid.CX(nx)] == MapGrid.Open) { x = nx; z = nz; }
                else if (grid.solid[cy * N + MapGrid.CX(nx)] == MapGrid.Open) x = nx;
                else if (grid.solid[MapGrid.CY(nz) * N + cx] == MapGrid.Open) z = nz;
                px[i] = x;
                pz[i] = z;
                attacking[i] = biting;
            }

            groanTimer -= dt;
            if (groanTimer <= 0 && count > 0)
            {
                groanTimer = Mathf.Lerp(2.2f, 0.25f, Mathf.Clamp01(count / 900f)) * Random.Range(0.7f, 1.3f);
                int g = Random.Range(0, count);
                game.sfx.Groan(new Vector3(px[g], 0, pz[g]));
            }
        }

        void LateUpdate()
        {
            if (game == null) return;
            float x0 = game.viewMin.x - 3, x1 = game.viewMax.x + 3, z0 = game.viewMin.y - 3, z1 = game.viewMax.y + 3;
            float time = Time.time;
            Vector3 focus = game.rig.transform.position;
            bool useHi = set != null && game.rig.distance < 170f;
            float hiR = Mathf.Lerp(120f, 70f, Mathf.InverseLerp(40f, 170f, game.rig.distance));
            float hiR2 = hiR * hiR;
            int hiTotal = 0;
            // From high up, bulk the stand-ins slightly so the horde reads as one dark mass.
            float farScale = Mathf.Lerp(1f, 1.45f, Mathf.InverseLerp(90f, 210f, game.rig.distance));
            float yaw = set != null ? set.yawOffset : 0f;
            for (int b = 0; b < hiCount.Length; b++) hiCount[b] = 0;
            for (int b = 0; b < loN.Length; b++) loN[b] = 0;
            int loAll = 0, farCorpses = 0;
            deadFinalCount[0] = deadFinalCount[1] = deadFinalCount[2] = 0;
            batchCount[0] = batchCount[1] = batchCount[2] = 0;
            for (int i = 0; i < count; i++)
            {
                float x = px[i], z = pz[i];
                if (x < x0 || x > x1 || z < z0 || z > z1) continue;
                int v = variant[i];
                if (useHi && hiTotal < maxHi)
                {
                    float dx = x - focus.x, dz = z - focus.z;
                    if (dx * dx + dz * dz < hiR2)
                    {
                        int f, off;
                        if (attacking[i]) { off = walkN + runN; f = (int)(((phase[i] + time * 1.1f) % 1f) * atkN); }
                        else if (spd[i] > 3.2f) { off = walkN; f = (int)(((phase[i] + time * 1.5f) % 1f) * runN); }
                        else { off = 0; f = (int)(((phase[i] + time * spd[i] * 0.42f) % 1f) * walkN); }
                        int b = v * frameTotal + off + f;
                        if (hiCount[b] < HiPer)
                        {
                            hi[b][hiCount[b]++] = Matrix4x4.TRS(new Vector3(x, 0, z), Quaternion.Euler(0, face[i] + yaw, 0), Vector3.one * size[i]);
                            hiTotal++;
                            continue;
                        }
                    }
                }
                if (loFrames != null)
                {
                    int lf = attacking[i] && atkLoN > 0 ? walkLoN + (int)(((phase[i] + time * 1.1f) % 1f) * atkLoN) : (int)(((phase[i] + time * spd[i] * 0.42f) % 1f) * walkLoN);
                    AddLo(v * loTotal + lf, Matrix4x4.TRS(new Vector3(x, 0, z), Quaternion.Euler(0, face[i] + yaw, 0), Vector3.one * (size[i] * farScale)));
                    loAll++;
                    continue;
                }
                float ph = phase[i] + time * spd[i] * 2.6f;
                float sway = Mathf.Sin(ph) * 7f;
                batch[v][batchCount[v]++] = Matrix4x4.TRS(
                    new Vector3(x, Mathf.Abs(Mathf.Sin(ph)) * 0.05f, z),
                    Quaternion.Euler(4f + Mathf.Sin(ph * 0.5f) * 5f, face[i], sway),
                    new Vector3(farScale, 0.94f + (phase[i] % 1f) * 0.14f, farScale) * size[i]);
            }

            // Corpses: the ones near the camera play the death animation and keep its last frame.
            int lo = 0;
            for (int k = 0; k < corpseCount; k++)
            {
                float x = cX[k], z = cZ[k];
                if (x < x0 || x > x1 || z < z0 || z > z1) continue;
                if (useHi)
                {
                    float dx = x - focus.x, dz = z - focus.z;
                    if (dx * dx + dz * dz < hiR2)
                    {
                        int v = cVar[k];
                        float age = (time - cBirth[k]) / 1.15f;
                        if (age < 1f)
                        {
                            int b = v * frameTotal + walkN + runN + atkN + Mathf.Min(deathN - 1, (int)(age * deathN));
                            if (hiCount[b] < HiPer)
                            {
                                hi[b][hiCount[b]++] = Matrix4x4.TRS(new Vector3(x, 0, z), Quaternion.Euler(0, cFace[k] + yaw, 0), Vector3.one);
                                continue;
                            }
                        }
                        else if (deadFinalCount[v] < 1023)
                        {
                            deadFinal[v][deadFinalCount[v]++] = Matrix4x4.TRS(new Vector3(x, 0, z), Quaternion.Euler(0, cFace[k] + yaw, 0), Vector3.one);
                            continue;
                        }
                    }
                }
                if (loFrames != null) corpseFar[farCorpses++] = Matrix4x4.TRS(new Vector3(x, 0, z), Quaternion.Euler(0, cFace[k] + yaw, 0), Vector3.one);
                else corpseLo[lo++] = corpses[k];
            }

            var rp = new RenderParams(skinMat) { worldBounds = world, shadowCastingMode = shadows, receiveShadows = true };
            for (int v = 0; v < 3; v++)
            {
                for (int start = 0; start < batchCount[v]; start += 1023)
                {
                    int n = Mathf.Min(1023, batchCount[v] - start);
                    rp.material = clothMats[v];
                    Graphics.RenderMeshInstanced(rp, mesh, 0, batch[v], n, start);
                    rp.material = skinMat;
                    Graphics.RenderMeshInstanced(rp, mesh, 1, batch[v], n, start);
                }
            }
            if (loFrames != null)
            {
                // Past a few thousand on screen the shadows cost more than they add.
                var lp = new RenderParams(darkMats[0]) { worldBounds = world, shadowCastingMode = loAll < 4500 ? shadows : ShadowCastingMode.Off, receiveShadows = true };
                for (int b = 0; b < loN.Length; b++)
                {
                    if (loN[b] == 0) continue;
                    lp.material = darkMats[b / loTotal];
                    for (int start = 0; start < loN[b]; start += 1023)
                        Graphics.RenderMeshInstanced(lp, loFrames[b % loTotal], 0, loM[b], Mathf.Min(1023, loN[b] - start), start);
                }
                lp.shadowCastingMode = ShadowCastingMode.Off;
                lp.material = darkMats[1];
                for (int start = 0; start < farCorpses; start += 1023)
                    Graphics.RenderMeshInstanced(lp, set.corpseLo, 0, corpseFar, Mathf.Min(1023, farCorpses - start), start);
            }
            if (set != null)
            {
                for (int b = 0; b < hiCount.Length; b++)
                {
                    if (hiCount[b] == 0) continue;
                    rp.material = darkMats[b / frameTotal];
                    Graphics.RenderMeshInstanced(rp, frames[b % frameTotal], 0, hi[b], hiCount[b], 0);
                }
                for (int v = 0; v < 3; v++)
                {
                    if (deadFinalCount[v] == 0) continue;
                    rp.material = darkMats[v];
                    Graphics.RenderMeshInstanced(rp, frames[frameTotal - 1], 0, deadFinal[v], deadFinalCount[v], 0);
                }
            }
            var flat = new RenderParams(corpseMat) { worldBounds = world, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
            for (int start = 0; start < lo; start += 1023)
            {
                int n = Mathf.Min(1023, lo - start);
                Graphics.RenderMeshInstanced(flat, mesh, 0, corpseLo, n, start);
                Graphics.RenderMeshInstanced(flat, mesh, 1, corpseLo, n, start);
            }
            for (int k = 0; k < 3; k++)
            {
                if (bloodCount[k] == 0) continue;
                flat.material = bloodMats != null ? bloodMats[k] : bloodMat;
                Graphics.RenderMeshInstanced(flat, bloodMats != null ? decalQuad : splats[k], 0, blood[k], bloodCount[k], 0);
            }
        }
    }
}
