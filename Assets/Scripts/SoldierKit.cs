using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // What tells one kind of soldier from another at a glance: a pack, a hat, plates, a red cross. Each kind's kit is
    // one small mesh drawn by the crowd shader and bound to the soldier's own bones (the upper spine, the head, the
    // upper arms), so it bends, runs, kneels and falls with him on the GPU: one extra draw per man, nothing per frame.
    // Positions are in the soldier body's rest pose (Unity space, feet at 0, facing +Z), measured from
    // ArtSource/meshy/z2/rig/soldier.glb: back of the vest z -0.20 at chest height, top of the helmet y 1.82,
    // chest front z 0.20, upper arms from the shoulder (+-0.20, 1.42, -0.06) to the elbow (+-0.32, 1.21, -0.06).
    // Colours come from a 4 x 4 palette texture; the drawing is presentation only.
    public static class SoldierKit
    {
        // Joint numbers in the crowd skeleton (Tools/crowd/rig.py JOINTS), which are the bone columns of the
        // animation texture.
        const int Spine = 3, Head = 5, LeftArm = 9, RightArm = 13;
        const int White = 0, Red = 1, Olive = 2, Plate = 3, Black = 4, Brass = 5, Moss = 6, Tan = 7, Hazard = 8, Drab = 9, Strap = 10;
        // The ghillie's burlap: three shades of one dull olive brown, close in value, so from above it reads as one
        // shaggy mass with a grain to it, not as stripes.
        const int Burlap0 = 11, Burlap1 = 12, Burlap2 = 13;

        static readonly Color32[] Palette =
        {
            new Color32(232, 232, 226, 255), // white
            new Color32(196, 18, 14, 255),   // red
            new Color32(52, 56, 30, 255),    // olive drab (seen through the crowd shader, which lifts it)
            new Color32(44, 47, 49, 255),    // armour plate
            new Color32(18, 18, 18, 255),    // black
            new Color32(196, 150, 58, 255),  // brass
            new Color32(40, 44, 26, 255),    // ghillie moss
            new Color32(118, 98, 64, 255),   // tan
            new Color32(240, 158, 22, 255),  // hazard orange
            new Color32(82, 76, 50, 255),    // boonie drab
            new Color32(38, 36, 30, 255),    // webbing
            new Color32(54, 55, 34, 255),    // burlap, darkest (moss)
            new Color32(63, 62, 39, 255),    // burlap
            new Color32(72, 68, 44, 255),    // burlap, lightest (dry grass)
            new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255)
        };

        static Material mat;
        static readonly Dictionary<UnitType, Mesh> meshes = new Dictionary<UnitType, Mesh>();

        // The kit material: the body's own detailed crowd material (same skinning, same animation texture) with the
        // palette for its colours.
        public static Material Material(Material body)
        {
            if (mat != null || body == null) return mat;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "KitPalette" };
            tex.SetPixels32(Palette);
            tex.Apply(false, true);
            mat = new Material(body) { name = "SoldierKit", enableInstancing = true };
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            return mat;
        }

        // The kit for a kind of man, or null where the kind has none (riflemen, the most numerous, stay plain;
        // the flamer already carries his tanks).
        public static Mesh For(UnitSpec spec)
        {
            UnitType t = UnitType.Rifle;
            for (int i = 0; i < UnitSpec.Count; i++) if (UnitSpec.All[i] == spec) t = (UnitType)i;
            if (meshes.TryGetValue(t, out var m)) return m;
            var k = new Kit();
            switch (t)
            {
                case UnitType.Medic:
                    // White helmet cover and back panel, each with a red cross, white bands on both arms: the cross
                    // is what shows from above.
                    k.Box(Head, White, new Vector3(0, 1.805f, -0.012f), new Vector3(0.16f, 0.035f, 0.19f));
                    k.Box(Head, Red, new Vector3(0, 1.826f, -0.012f), new Vector3(0.13f, 0.012f, 0.045f));
                    k.Box(Head, Red, new Vector3(0, 1.826f, -0.012f), new Vector3(0.045f, 0.012f, 0.15f));
                    k.Box(Spine, White, new Vector3(0, 1.25f, -0.235f), new Vector3(0.30f, 0.32f, 0.07f));
                    k.Box(Spine, Red, new Vector3(0, 1.26f, -0.273f), new Vector3(0.22f, 0.065f, 0.012f));
                    k.Box(Spine, Red, new Vector3(0, 1.26f, -0.273f), new Vector3(0.065f, 0.22f, 0.012f));
                    k.Box(Spine, White, new Vector3(0, 1.43f, -0.21f), new Vector3(0.30f, 0.05f, 0.05f));
                    k.Band(RightArm, White, 1f);
                    k.Band(LeftArm, White, -1f);
                    break;
                case UnitType.Gunner:
                    // A heavy olive ammunition pack and a brass belt over the right shoulder.
                    k.Box(Spine, Olive, new Vector3(0, 1.2f, -0.29f), new Vector3(0.36f, 0.42f, 0.20f));
                    k.Box(Spine, Strap, new Vector3(0, 1.43f, -0.22f), new Vector3(0.34f, 0.06f, 0.06f));
                    k.Box(Spine, Brass, new Vector3(0.05f, 1.32f, 0.205f), new Vector3(0.055f, 0.3f, 0.03f), Quaternion.Euler(0, 0, -34f));
                    k.Box(Spine, Brass, new Vector3(0.02f, 1.27f, -0.4f), new Vector3(0.055f, 0.34f, 0.03f), Quaternion.Euler(0, 0, 30f));
                    k.Box(Spine, Brass, new Vector3(0.14f, 1.47f, -0.02f), new Vector3(0.06f, 0.03f, 0.40f));
                    break;
                case UnitType.Sniper:
                {
                    // A boonie hat: a low sixteen-sided crown and a wide brim (eight bars a side of a sixteen-sided
                    // disc wide, turned through half a turn, fill it exactly; turned squares leave teeth and read as a
                    // star or a box), so it reads round from the play camera.
                    for (int i = 0; i < 8; i++) k.Box(Head, Drab, new Vector3(0, 1.80f, -0.012f), new Vector3(0.23f, 0.07f, 0.23f * 0.3978f), Quaternion.Euler(0, i * 22.5f, 0));
                    for (int i = 0; i < 8; i++) k.Box(Head, Tan, new Vector3(0, 1.838f, -0.012f), new Vector3(0.19f, 0.012f, 0.19f * 0.3978f), Quaternion.Euler(0, i * 22.5f, 0));
                    for (int i = 0; i < 8; i++) k.Box(Head, Drab, new Vector3(0, 1.762f, -0.012f), new Vector3(0.36f, 0.014f, 0.36f * 0.3978f), Quaternion.Euler(0, i * 22.5f, 0));
                    // The ghillie cape: short tufts of burlap laid like shingles down the back in four staggered rows,
                    // each row offset by half a tuft so no line runs from shoulder to waist, each tuft narrow, a little
                    // turned and tilted its own way, in three close shades. From the play camera it reads as one shaggy,
                    // mottled hump; close up, as hanging strips. Its hem is ragged. A few lie over the shoulders.
                    int[] tone = { Burlap1, Burlap0, Burlap2, Burlap1, Burlap0, Burlap1, Burlap2, Burlap0, Burlap1, Burlap2, Burlap0 };
                    for (int row = 0; row < 4; row++)
                    {
                        int count = row == 0 ? 8 : 9;
                        float y = 1.43f - row * 0.11f, half = 0.2f - row * 0.012f, z = -0.24f - 0.012f * Mathf.Sin(row * 1.3f);
                        for (int i = 0; i < count; i++)
                        {
                            float u = (i + (row % 2 == 0 ? 0.5f : 0f)) / count;
                            float x = Mathf.Lerp(-half, half, u);
                            int h = row * 31 + i * 17;
                            float jit = ((h * 37) % 11) / 10f - 0.5f;
                            float len = 0.15f + 0.05f * (((h * 13) % 7) / 6f) + (row == 3 ? 0.06f * (((h * 7) % 5) / 4f) : 0f);
                            // Out over the shoulder blades, in at the small of the back.
                            float out1 = row == 1 ? 0.012f : row == 3 ? -0.008f : 0f;
                            k.Box(Spine, tone[h % tone.Length], new Vector3(x + jit * 0.012f, y - len * 0.45f, z - 0.01f * (i % 2) - out1),
                                new Vector3(0.042f + 0.008f * ((h % 3) / 2f), len, 0.018f), Quaternion.Euler(-6f - 4f * row + jit * 8f, jit * 10f, x * -40f + jit * 14f));
                        }
                    }
                    // Over the shoulders and the top of the back: short tufts lying front to back.
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -0.17f + i * 0.057f;
                        k.Box(Spine, tone[(i * 5) % tone.Length], new Vector3(x, 1.455f - Mathf.Abs(x) * 0.25f, -0.13f + 0.02f * (i % 2)), new Vector3(0.042f, 0.022f, 0.18f), Quaternion.Euler(-14f, (i - 3) * 4f, x * 60f));
                    }
                    k.Shoulder(RightArm, Burlap0, 1f, 0.12f);
                    k.Shoulder(LeftArm, Burlap2, -1f, 0.12f);
                    break;
                }
                case UnitType.Grenadier:
                    // A tan satchel with a hazard stripe across its top, and three grenades on the chest.
                    k.Box(Spine, Tan, new Vector3(0, 1.17f, -0.28f), new Vector3(0.32f, 0.30f, 0.16f));
                    k.Box(Spine, Hazard, new Vector3(0, 1.327f, -0.28f), new Vector3(0.33f, 0.022f, 0.165f));
                    k.Box(Spine, Hazard, new Vector3(0, 1.20f, -0.362f), new Vector3(0.33f, 0.05f, 0.012f));
                    k.Box(Spine, Strap, new Vector3(0, 1.18f, 0.205f), new Vector3(0.34f, 0.07f, 0.025f));
                    for (int i = -1; i <= 1; i++) k.Box(Spine, Olive, new Vector3(i * 0.1f, 1.19f, 0.235f), new Vector3(0.07f, 0.09f, 0.06f));
                    k.Band(RightArm, Hazard, 1f);
                    break;
                case UnitType.Breacher:
                    // Armour: a broad dark back plate, shoulder plates and a visor.
                    k.Box(Spine, Plate, new Vector3(0, 1.24f, -0.245f), new Vector3(0.40f, 0.44f, 0.09f));
                    k.Box(Spine, Plate, new Vector3(0, 1.31f, 0.215f), new Vector3(0.34f, 0.24f, 0.05f));
                    k.Shoulder(RightArm, Plate, 1f, 0.17f);
                    k.Shoulder(LeftArm, Plate, -1f, 0.17f);
                    k.Box(Head, Plate, new Vector3(0, 1.79f, -0.012f), new Vector3(0.2f, 0.05f, 0.25f));
                    k.Box(Head, Black, new Vector3(0, 1.665f, 0.135f), new Vector3(0.2f, 0.085f, 0.03f));
                    break;
                case UnitType.Assault:
                    // A small black assault pack.
                    k.Box(Spine, Black, new Vector3(0, 1.22f, -0.26f), new Vector3(0.26f, 0.32f, 0.12f));
                    k.Box(Spine, Strap, new Vector3(0, 1.42f, -0.2f), new Vector3(0.26f, 0.05f, 0.05f));
                    break;
                default:
                    meshes[t] = null;
                    return null;
            }
            m = k.Build("Kit_" + t);
            meshes[t] = m;
            return m;
        }

        // Boxes, each bound whole to one bone.
        class Kit
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Vector4> bones = new List<Vector4>(), weights = new List<Vector4>();
            readonly List<int> tris = new List<int>();

            public void Box(int bone, int colour, Vector3 c, Vector3 size) { Box(bone, colour, c, size, Quaternion.identity); }

            public void Box(int bone, int colour, Vector3 c, Vector3 size, Quaternion rot)
            {
                Vector3 h = size * 0.5f;
                Face(bone, colour, c, rot, Vector3.back, Vector3.right, Vector3.up, h.z, h.x, h.y);
                Face(bone, colour, c, rot, Vector3.forward, Vector3.left, Vector3.up, h.z, h.x, h.y);
                Face(bone, colour, c, rot, Vector3.right, Vector3.forward, Vector3.up, h.x, h.z, h.y);
                Face(bone, colour, c, rot, Vector3.left, Vector3.back, Vector3.up, h.x, h.z, h.y);
                Face(bone, colour, c, rot, Vector3.up, Vector3.right, Vector3.forward, h.y, h.x, h.z);
                Face(bone, colour, c, rot, Vector3.down, Vector3.right, Vector3.back, h.y, h.x, h.z);
            }

            // The upper arm in the rest pose, shoulder to elbow; side +1 right, -1 left.
            static void Arm(float side, out Vector3 mid, out Quaternion along)
            {
                Vector3 a = new Vector3(0.202f * side, 1.417f, -0.062f), b = new Vector3(0.316f * side, 1.208f, -0.058f);
                mid = (a + b) * 0.5f;
                along = Quaternion.FromToRotation(Vector3.up, a - b);
            }

            // A band round the upper arm.
            public void Band(int bone, int colour, float side)
            {
                Arm(side, out Vector3 mid, out Quaternion q);
                Box(bone, colour, mid, new Vector3(0.135f, 0.075f, 0.135f), q);
            }

            // A plate or drape over the top of the shoulder.
            public void Shoulder(int bone, int colour, float side, float width)
            {
                Arm(side, out Vector3 mid, out Quaternion q);
                Vector3 top = Vector3.Lerp(new Vector3(0.202f * side, 1.417f, -0.062f), mid, 0.3f) + q * new Vector3(0.03f * side, 0, 0);
                Box(bone, colour, top, new Vector3(0.13f, width * 0.55f, width), q);
            }

            // u x r must equal n (the winding MeshBuilder uses).
            void Face(int bone, int colour, Vector3 c, Quaternion rot, Vector3 nn, Vector3 r, Vector3 u, float hn, float hr, float hu)
            {
                int b = v.Count;
                Vector3 o = nn * hn;
                v.Add(c + rot * (o - r * hr - u * hu));
                v.Add(c + rot * (o - r * hr + u * hu));
                v.Add(c + rot * (o + r * hr + u * hu));
                v.Add(c + rot * (o + r * hr - u * hu));
                Vector3 wn = rot * nn;
                var t = new Vector2(((colour % 4) + 0.5f) / 4f, ((colour / 4) + 0.5f) / 4f);
                for (int i = 0; i < 4; i++)
                {
                    n.Add(wn);
                    uv.Add(t);
                    bones.Add(new Vector4(bone, bone, bone, bone));
                    weights.Add(new Vector4(1f, 0f, 0f, 0f));
                }
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetUVs(1, bones);
                m.SetUVs(2, weights);
                m.SetTriangles(tris, 0);
                // The bones carry it about: give it bounds as roomy as the body's (CrowdImport does the same).
                m.bounds = new Bounds(new Vector3(0, 1f, 0), new Vector3(4f, 3f, 4f));
                m.UploadMeshData(true);
                return m;
            }
        }
    }
}
