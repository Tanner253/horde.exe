using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Horde.EditorTools
{
    // Brings in the effect art copied from the Zona project (ArtSource/fx): the flame photographs, the puff
    // sheet, the muzzle flames, and the thrown-ground explosion with its table of motion.
    public static class FxImport
    {
        const string Dir = "Assets/Resources/Fx";

        [MenuItem("Horde/Import Effects")]
        public static void Run()
        {
            Directory.CreateDirectory(Dir);
            string src = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "ArtSource", "fx");
            foreach (string f in new[] { "flames.png", "blast.png", "muzzle_side.png" }) File.Copy(Path.Combine(src, f), Dir + "/" + f, true);
            AssetDatabase.Refresh();
            Tex("flames.png", true, TextureImporterFormat.RGBA32, 1024);
            Tex("blast.png", false, TextureImporterFormat.R8, 2048);
            Tex("muzzle_side.png", false, TextureImporterFormat.R8, 1024);

            byte[] d = File.ReadAllBytes(Path.Combine(src, "burst.bin"));
            // Byte offsets and counts from blast.json.
            const int points = 48509, pieces = 1381, frames = 91;
            int posAt = 0, uvAt = 291054, whoAt = 485090, idxAt = 679126, idxN = 80478, motionAt = 840082;
            var pos = new Vector3[points];
            var uv = new Vector2[points];
            var who = new Vector2[points];
            for (int i = 0; i < points; i++)
            {
                // Right-handed to left-handed: x turns over.
                pos[i] = new Vector3(-S(d, posAt + i * 6), S(d, posAt + i * 6 + 2), S(d, posAt + i * 6 + 4)) / 32767f;
                uv[i] = new Vector2(Mathf.Lerp(-0.1131f, 0.7071f, BitConverter.ToUInt16(d, uvAt + i * 4) / 65535f), Mathf.Lerp(-0.1131f, 0.7071f, BitConverter.ToUInt16(d, uvAt + i * 4 + 2) / 65535f));
                who[i] = new Vector2(BitConverter.ToUInt16(d, whoAt + i * 4), BitConverter.ToUInt16(d, whoAt + i * 4 + 2));
            }
            var idx = new int[idxN];
            for (int i = 0; i < idxN; i++) idx[i] = BitConverter.ToUInt16(d, idxAt + i * 2);
            var mesh = new Mesh { name = "Burst" };
            mesh.SetVertices(pos);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, who);
            mesh.SetTriangles(idx, 0);
            mesh.bounds = new Bounds(new Vector3(0, 3, 0), new Vector3(40, 14, 40));
            Save(mesh, Dir + "/burst.asset");

            var motion = new Texture2D(frames * 2, pieces, TextureFormat.RGBAHalf, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "burst_motion" };
            var px = new ushort[frames * 2 * pieces * 4];
            Buffer.BlockCopy(d, motionAt, px, 0, px.Length * 2);
            for (int p = 0; p < frames * 2 * pieces; p++)
            {
                int o = p * 4;
                if (p % 2 == 0) px[o] ^= 0x8000;                                  // position: x
                else { px[o + 1] ^= 0x8000; px[o + 2] ^= 0x8000; }                // turn: y and z
            }
            motion.SetPixelData(px, 0);
            motion.Apply(false, true);
            Save(motion, Dir + "/burst_motion.asset");
            Mat("Card", "Horde/FxCard");
            Mat("Burst", "Horde/FxBurst");
            AssetDatabase.SaveAssets();
            Debug.Log("Effects imported");
        }

        static float S(byte[] d, int at) { return BitConverter.ToInt16(d, at); }

        static void Save(UnityEngine.Object o, string path)
        {
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(o, path);
        }

        static void Mat(string name, string shader)
        {
            var m = new Material(Shader.Find(shader));
            Save(m, Dir + "/" + name + ".mat");
            if (name == "Card")
            {
                m.SetTexture("_Flames", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/flames.png"));
                m.SetTexture("_Sheet", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/blast.png"));
                m.SetTexture("_Muzzle", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/muzzle_side.png"));
            }
            else m.SetTexture("_Motion", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/burst_motion.asset"));
            EditorUtility.SetDirty(m);
        }

        static void Tex(string file, bool srgb, TextureImporterFormat format, int size)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(Dir + "/" + file);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.alphaIsTransparency = false;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = size;
            var ps = ti.GetDefaultPlatformTextureSettings();
            ps.format = format;
            ps.maxTextureSize = size;
            ti.SetPlatformTextureSettings(ps);
            ti.SaveAndReimport();
        }
    }
}
