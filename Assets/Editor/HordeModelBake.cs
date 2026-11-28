using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Horde.EditorTools
{
    // Turns the Meshy FBX files in Assets/Models into game-ready assets: tinted materials,
    // per-frame baked zombie meshes for the instanced horde, and soldier / truck prefabs.
    public static class HordeModelBake
    {
        const string Models = "Assets/Models", Baked = "Assets/Resources/Baked", Prefabs = "Assets/Resources/Prefabs", MatDir = "Assets/Resources/Mat";
        static readonly System.Text.StringBuilder log = new System.Text.StringBuilder();

        [MenuItem("Horde/Bake Models")]
        public static void BakeMenu() { Debug.Log(Bake()); }

        public static string Bake()
        {
            log.Clear();
            Directory.CreateDirectory(Baked);
            Directory.CreateDirectory(Prefabs);
            AssetDatabase.DeleteAsset(Models + "/Textures");
            Directory.CreateDirectory(Models + "/Textures");
            AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Models }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                bool truck = path.Contains("Truck");
                imp.animationType = truck ? ModelImporterAnimationType.None : ModelImporterAnimationType.Legacy;
                imp.importAnimation = !truck;
                imp.importBlendShapes = false;
                imp.importCameras = false;
                imp.importLights = false;
                imp.isReadable = true;
                imp.meshCompression = ModelImporterMeshCompression.Off;
                // One folder per character: every Meshy file names its texture the same way.
                string texDir = Models + "/Textures/" + Path.GetFileNameWithoutExtension(path).Split((char)64)[0];
                Directory.CreateDirectory(texDir);
                imp.ExtractTextures(texDir);
                imp.SaveAndReimport();
            }
            AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Models + "/Textures" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                // Deliberately modest texture sizes: the reference footage is low-fi and chunky.
                ti.maxTextureSize = 1024;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Tex" }))
            {
                var ti = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                if (ti == null) continue;
                ti.maxTextureSize = 1024;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 8;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.SaveAndReimport();
            }
            MakeDecal();
            BuildProp("Sedan", 4.5f, 'z');
            BuildProp("Van", 5.6f, 'z');
            BuildProp("Tree", 7.5f, 'h');
            BuildProp("Tent", 9.6f, 'x');
            BuildProp("Sandbags", 2.05f, 'x');
            BuildProp("Rifle", 0.92f, 'z');

            BuildTruck();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return log.ToString();
        }

        static Texture TexFor(string character, GameObject model)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Models + "/Textures/" + character }))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
            return MainTexture(model);
        }

        static Texture MainTexture(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                foreach (string prop in new[] { "_BaseMap", "_MainTex" })
                    if (m.HasProperty(prop) && m.GetTexture(prop) != null) return m.GetTexture(prop);
            }
            return null;
        }

        static Material MakeMat(string name, Texture tex, Color tint)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", 0.08f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            if (tex == null && name != "Gun") log.AppendLine("WARNING no texture for " + name);
            return m;
        }

        // Alpha-blended lit material for blood and scorch marks on the ground.
        static void MakeDecal()
        {
            string path = MatDir + "/Decal.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", 5);
            m.SetFloat("_DstBlend", 10);
            m.SetFloat("_SrcBlendAlpha", 1);
            m.SetFloat("_DstBlendAlpha", 10);
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_Smoothness", 0.6f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }

        // Normalises a Meshy prop: scaled to a real-world size, standing on the ground, centred,
        // long axis along Z ('z'), along X ('x'), or sized by height ('h').
        static void BuildProp(string name, float size, char mode)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "/Env_" + name + ".fbx");
            if (src == null) { log.AppendLine("MISSING Env_" + name); return; }
            var tex = TexFor("Env_" + name, src);
            var mat = MakeMat("Env" + name, tex, Color.white);
            var root = new GameObject(name);
            var model = (GameObject)Object.Instantiate(src, root.transform);
            model.name = "Model";
            Bounds b = new Bounds();
            bool first = true;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            bool alongX = b.size.x > b.size.z;
            Quaternion turn = Quaternion.identity;
            if (mode == 'z' && alongX) turn = Quaternion.Euler(0, -90, 0);
            if (mode == 'x' && !alongX) turn = Quaternion.Euler(0, 90, 0);
            float measure = mode == 'h' ? b.size.y : Mathf.Max(b.size.x, b.size.z);
            float s = size / Mathf.Max(0.001f, measure);
            model.transform.localScale = model.transform.localScale * s;
            model.transform.localRotation = turn * model.transform.localRotation;
            Vector3 c = turn * (b.center * s);
            model.transform.localPosition = new Vector3(-c.x, -b.min.y * s, -c.z);
            log.AppendLine("prop " + name + " raw=" + b.size + " scale=" + s.ToString("0.00") + " tex=" + AssetDatabase.GetAssetPath(tex));
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/" + name + ".prefab");
            Object.DestroyImmediate(root);
        }

        static List<AnimationClip> Clips(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();
        }

        static void BuildTruck()
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "/Truck.fbx");
            if (src == null) { log.AppendLine("MISSING Truck.fbx"); return; }
            var tex = TexFor("Truck", src);
            var mat = MakeMat("Truck", tex, Color.white);
            var root = new GameObject("Truck");
            var model = (GameObject)Object.Instantiate(src, root.transform);
            model.name = "Model";
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            Bounds b = new Bounds();
            bool first = true;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            bool alongX = b.size.x > b.size.z;
            float len = Mathf.Max(b.size.x, b.size.z);
            float s = 5.4f / Mathf.Max(0.001f, len);
            model.transform.localScale = model.transform.localScale * s;
            Quaternion turn = alongX ? Quaternion.Euler(0, -90, 0) : Quaternion.identity;
            model.transform.localRotation = turn * model.transform.localRotation;
            Vector3 c = turn * (b.center * s);
            model.transform.localPosition = new Vector3(-c.x, -b.min.y * s, -c.z);
            log.AppendLine("truck raw bounds=" + b.size + " alongX=" + alongX + " scale=" + s.ToString("0.000") + " tex=" + (tex ? tex.name : "null"));
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/Truck.prefab");
            Object.DestroyImmediate(root);
        }
    }
}
