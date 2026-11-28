using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Horde.EditorTools
{
    // Builds the environment library: PBR surfaces from Assets/Env/Tex, the sky, and static models
    // converted outside Unity into ArtSource/env (see Tools/env).
    public static class EnvImport
    {
        const string TexDir = "Assets/Env/Tex", MatDir = "Assets/Env/Mat", SkyPath = "Assets/Env/Sky/sky_partly_cloudy.hdr";
        const string ModelDir = "Assets/Env/Models", LibPath = "Assets/Resources/Env/Library.asset";

        [Serializable] class JMat { public string name, albedo, normal, mask; public float[] color; public float metallic, roughness; public bool cutout, twoSided; }
        [Serializable] class JPart { public string mesh; public int[] materials; }
        [Serializable] class JModel { public string name; public JPart[] lods; public JMat[] materials; public float[] size; }
        [Serializable] class JModels { public JModel[] models; }

        static string Source => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "ArtSource", "env");

        [MenuItem("Horde/Import Environment")]
        public static void Run()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Path.GetDirectoryName(LibPath));
            AssetDatabase.Refresh();
            var lib = ScriptableObject.CreateInstance<EnvLibrary>();
            lib.surfaces = ImportSurfaces();
            ImportSky(lib);
            lib.models = ImportModels();
            if (File.Exists(LibPath)) AssetDatabase.DeleteAsset(LibPath);
            AssetDatabase.CreateAsset(lib, LibPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Environment import: " + lib.surfaces.Length + " surfaces, " + lib.models.Length + " models, sky " + (lib.sky != null));
        }

        static void Configure(string path, Action<TextureImporter> set)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            string before = EditorJsonUtility.ToJson(ti);
            set(ti);
            if (EditorJsonUtility.ToJson(ti) != before) ti.SaveAndReimport();
        }

        static EnvSurface[] ImportSurfaces()
        {
            var list = new List<EnvSurface>();
            if (!Directory.Exists(TexDir)) return list.ToArray();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (string file in Directory.GetFiles(TexDir, "*_d.jpg"))
            {
                string name = Path.GetFileName(file).Replace("_d.jpg", "");
                string d = TexDir + "/" + name + "_d.jpg", n = TexDir + "/" + name + "_n.jpg", m = TexDir + "/" + name + "_m.png";
                Configure(d, ti => { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 8; ti.maxTextureSize = 1024; ti.textureCompression = TextureImporterCompression.CompressedHQ; });
                Configure(n, ti => { ti.textureType = TextureImporterType.NormalMap; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 4; ti.maxTextureSize = 1024; ti.textureCompression = TextureImporterCompression.CompressedHQ; });
                Configure(m, ti => { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 2; ti.maxTextureSize = 1024; ti.textureCompression = TextureImporterCompression.CompressedHQ; });
                var mat = LitMaterial(MatDir + "/" + name + ".mat", lit,
                    AssetDatabase.LoadAssetAtPath<Texture2D>(d), AssetDatabase.LoadAssetAtPath<Texture2D>(n), AssetDatabase.LoadAssetAtPath<Texture2D>(m), Color.white, 0f, 0.5f, false, false);
                list.Add(new EnvSurface { name = name, material = mat, average = Average(file) });
            }
            return list.ToArray();
        }

        static Color Average(string file)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(file));
            var px = t.GetPixels32();
            long r = 0, g = 0, b = 0;
            for (int i = 0; i < px.Length; i += 7) { r += px[i].r; g += px[i].g; b += px[i].b; }
            int n = (px.Length + 6) / 7;
            UnityEngine.Object.DestroyImmediate(t);
            return new Color(r / (255f * n), g / (255f * n), b / (255f * n), 1f);
        }

        static Material LitMaterial(string path, Shader lit, Texture2D albedo, Texture2D normal, Texture2D mask, Color color, float metallic, float smoothness, bool cutout, bool twoSided)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = lit;
            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            Toggle(mat, "_NORMALMAP", normal != null);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 1f);
            Toggle(mat, "_METALLICSPECGLOSSMAP", mask != null);
            Toggle(mat, "_OCCLUSIONMAP", mask != null);
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.SetTexture("_OcclusionMap", mask);
            mat.SetFloat("_OcclusionStrength", 1f);
            mat.SetFloat("_Metallic", mask != null ? 1f : metallic);
            mat.SetFloat("_Smoothness", mask != null ? 1f : smoothness);
            mat.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            mat.SetFloat("_Cutoff", 0.45f);
            Toggle(mat, "_ALPHATEST_ON", cutout);
            mat.SetFloat("_Cull", twoSided ? 0f : 2f);
            mat.doubleSidedGI = twoSided;
            mat.renderQueue = cutout ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : (int)UnityEngine.Rendering.RenderQueue.Geometry;
            mat.SetOverrideTag("RenderType", cutout ? "TransparentCutout" : "Opaque");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Toggle(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword);
            else m.DisableKeyword(keyword);
        }

        static void ImportSky(EnvLibrary lib)
        {
            if (!File.Exists(SkyPath)) return;
            var ti = AssetImporter.GetAtPath(SkyPath) as TextureImporter;
            if (ti == null) return;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            bool dirty = s.textureShape != TextureImporterShape.TextureCube || s.cubemapConvolution != TextureImporterCubemapConvolution.Specular || ti.maxTextureSize != 1024;
            if (dirty)
            {
                s.textureShape = TextureImporterShape.TextureCube;
                s.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
                s.cubemapConvolution = TextureImporterCubemapConvolution.Specular;
                s.mipmapEnabled = true;
                s.sRGBTexture = false;
                ti.SetTextureSettings(s);
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }
            lib.sky = AssetDatabase.LoadAssetAtPath<Cubemap>(SkyPath);
            string mp = "Assets/Env/Sky/Sky.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Skybox/Cubemap"));
                AssetDatabase.CreateAsset(mat, mp);
            }
            mat.SetTexture("_Tex", lib.sky);
            mat.SetFloat("_Exposure", 1f);
            EditorUtility.SetDirty(mat);
            lib.skyMaterial = mat;
            // Where the sun sits in this sky (measured from the image: brightest pixel).
            lib.skySunAzimuth = 0.5947f * 360f;
            lib.skySunElevation = 48f;
        }

        static EnvModel[] ImportModels()
        {
            var list = new List<EnvModel>();
            string json = Path.Combine(Source, "models.json");
            if (!File.Exists(json)) return list.ToArray();
            var table = JsonUtility.FromJson<JModels>(File.ReadAllText(json));
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Directory.CreateDirectory(ModelDir);
            string prefabDir = "Assets/Resources/Env/Models";
            Directory.CreateDirectory(prefabDir);

            // Textures first.
            var copied = new HashSet<string>();
            foreach (var m in table.models)
                foreach (var jm in m.materials)
                    foreach (string t in new[] { jm.albedo, jm.normal, jm.mask })
                        if (!string.IsNullOrEmpty(t) && copied.Add(t)) File.Copy(Path.Combine(Source, t), ModelDir + "/" + t, true);
            AssetDatabase.Refresh();
            foreach (var m in table.models)
                foreach (var jm in m.materials)
                {
                    if (!string.IsNullOrEmpty(jm.albedo)) Configure(ModelDir + "/" + jm.albedo, ti => { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.maxTextureSize = 1024; ti.alphaIsTransparency = false; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.mipMapsPreserveCoverage = jm.cutout; });
                    if (!string.IsNullOrEmpty(jm.normal)) Configure(ModelDir + "/" + jm.normal, ti => { ti.textureType = TextureImporterType.NormalMap; ti.mipmapEnabled = true; ti.maxTextureSize = 1024; ti.textureCompression = TextureImporterCompression.CompressedHQ; });
                    if (!string.IsNullOrEmpty(jm.mask)) Configure(ModelDir + "/" + jm.mask, ti => { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; ti.mipmapEnabled = true; ti.maxTextureSize = 1024; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false; ti.textureCompression = TextureImporterCompression.CompressedHQ; });
                }

            foreach (var m in table.models)
            {
                var mats = new Material[m.materials.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    var jm = m.materials[i];
                    Color c = jm.color != null && jm.color.Length >= 3 ? new Color(jm.color[0], jm.color[1], jm.color[2], 1f) : Color.white;
                    mats[i] = LitMaterial(ModelDir + "/" + m.name + "_" + i + ".mat", lit,
                        string.IsNullOrEmpty(jm.albedo) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(ModelDir + "/" + jm.albedo),
                        string.IsNullOrEmpty(jm.normal) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(ModelDir + "/" + jm.normal),
                        string.IsNullOrEmpty(jm.mask) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(ModelDir + "/" + jm.mask),
                        c, jm.metallic, 1f - jm.roughness, jm.cutout, jm.twoSided);
                }
                var root = new GameObject(m.name);
                var lods = new List<LOD>();
                for (int k = 0; k < m.lods.Length; k++)
                {
                    var part = m.lods[k];
                    var mesh = ReadMesh(Path.Combine(Source, part.mesh));
                    mesh.name = m.name + "_lod" + k;
                    string mp = ModelDir + "/" + mesh.name + ".asset";
                    AssetDatabase.DeleteAsset(mp);
                    AssetDatabase.CreateAsset(mesh, mp);
                    var go = new GameObject("LOD" + k);
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    var use = new Material[part.materials.Length];
                    for (int i = 0; i < use.Length; i++) use[i] = mats[part.materials[i]];
                    mr.sharedMaterials = use;
                    lods.Add(new LOD(k == m.lods.Length - 1 ? 0.008f : (k == 0 ? 0.16f : 0.05f), new Renderer[] { mr }));
                }
                if (m.lods.Length > 1)
                {
                    var group = root.AddComponent<LODGroup>();
                    group.SetLODs(lods.ToArray());
                    group.RecalculateBounds();
                }
                string pp = prefabDir + "/" + m.name + ".prefab";
                AssetDatabase.SaveAssets();
                PrefabUtility.SaveAsPrefabAsset(root, pp);
                UnityEngine.Object.DestroyImmediate(root);
                list.Add(new EnvModel { name = m.name, prefab = null, size = m.size != null && m.size.Length == 3 ? new Vector3(m.size[0], m.size[1], m.size[2]) : Vector3.one });
            }
            // Prefabs saved in the same pass as the meshes they use can come out with empty references:
            // import them again now that every mesh asset is on disk, then pick up the finished prefabs.
            AssetDatabase.SaveAssets();
            foreach (var e in list)
            {
                string pp = prefabDir + "/" + e.name + ".prefab";
                AssetDatabase.ImportAsset(pp, ImportAssetOptions.ForceUpdate);
                e.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(pp);
                var mf = e.prefab != null ? e.prefab.GetComponentInChildren<MeshFilter>() : null;
                if (mf == null || mf.sharedMesh == null) Debug.LogError("Environment import: prefab without a mesh: " + e.name);
            }
            return list.ToArray();
        }

        // Static mesh file: 'SMSH', vertex count, index count, submesh count, then per submesh (start, count),
        // then positions, normals, tangents (4), uv0, and 32-bit indices.
        static Mesh ReadMesh(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            if (data[0] != 'S' || data[1] != 'M' || data[2] != 'S' || data[3] != 'H') throw new Exception("not a static mesh file: " + path);
            int vc = BitConverter.ToInt32(data, 4), ic = BitConverter.ToInt32(data, 8), sc = BitConverter.ToInt32(data, 12);
            int o = 16;
            var sub = new int[sc * 2];
            Buffer.BlockCopy(data, o, sub, 0, sc * 8);
            o += sc * 8;
            var f = new float[vc * 12];
            Buffer.BlockCopy(data, o, f, 0, f.Length * 4);
            o += f.Length * 4;
            var idx = new int[ic];
            Buffer.BlockCopy(data, o, idx, 0, ic * 4);
            var pos = new Vector3[vc];
            var nrm = new Vector3[vc];
            var tan = new Vector4[vc];
            var uv = new Vector2[vc];
            int pO = 0, nO = vc * 3, tO = vc * 6, uO = vc * 10;
            for (int i = 0; i < vc; i++)
            {
                pos[i] = new Vector3(f[pO + i * 3], f[pO + i * 3 + 1], f[pO + i * 3 + 2]);
                nrm[i] = new Vector3(f[nO + i * 3], f[nO + i * 3 + 1], f[nO + i * 3 + 2]);
                tan[i] = new Vector4(f[tO + i * 4], f[tO + i * 4 + 1], f[tO + i * 4 + 2], f[tO + i * 4 + 3]);
                uv[i] = new Vector2(f[uO + i * 2], f[uO + i * 2 + 1]);
            }
            var mesh = new Mesh { indexFormat = vc > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = sc;
            for (int s = 0; s < sc; s++)
            {
                var tri = new int[sub[s * 2 + 1]];
                Array.Copy(idx, sub[s * 2], tri, 0, tri.Length);
                mesh.SetTriangles(tri, s);
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
