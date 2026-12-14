using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Horde.EditorTools
{
    // The browser build. Textures get web-only import settings (the desktop ones are untouched), everything is
    // Brotli compressed, and vercel.json tells the host to say so.
    public static class WebBuild
    {
        const string Out = "Builds/Web";

        [MenuItem("Horde/Web/1 Prepare Textures")]
        public static void Prepare()
        {
            int changed = 0, seen = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var g in AssetDatabase.FindAssets("t:Texture", new[] { "Assets" }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null || p.Contains("/TextMesh Pro/") || p.Contains("/TutorialInfo/")) continue;
                    seen++;
                    // Interface art and effect stills keep their size; walls, props and bodies are seen from far above.
                    bool ui = p.Contains("/Resources/UI/"), fx = p.Contains("/Fx/");
                    int size = ui ? 256 : Mathf.Min(1024, ti.maxTextureSize);
                    if (p.Contains("/Crowd/Tex") || p.Contains("asphalt") || p.Contains("grass")) size = Mathf.Min(1024, ti.maxTextureSize);
                    if (p.EndsWith("_m.png") || p.EndsWith("_n.png") || p.EndsWith("_n.jpg") || p.EndsWith("_m.jpg")) size = p.Contains("_n.") ? 512 : 256;
                    var s = ti.GetPlatformTextureSettings("WebGL");
                    var fmt = s.format;
                    if (s.overridden && s.maxTextureSize == size && s.crunchedCompression && s.compressionQuality == 85) continue;
                    s.overridden = true;
                    s.maxTextureSize = size;
                    s.format = TextureImporterFormat.Automatic;
                    s.textureCompression = TextureImporterCompression.Compressed;
                    s.crunchedCompression = true;
                    s.compressionQuality = 85;
                    ti.SetPlatformTextureSettings(s);
                    ti.SaveAndReimport();
                    changed++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            Debug.Log("[Horde] web textures: " + changed + " of " + seen + " changed");
        }

        static void Set(SerializedObject o, string name, object v)
        {
            var p = o.FindProperty(name);
            if (p == null) { Debug.LogWarning("[Horde] no " + name); return; }
            if (v is bool b) p.boolValue = b; else if (v is float f) p.floatValue = f; else p.intValue = (int)v;
        }

        [MenuItem("Horde/Web/0 Make Renderer")]
        public static void MakeRenderer()
        {
            const string A = "Assets/Settings/Web_RPAsset.asset", R = "Assets/Settings/Web_Renderer.asset";
            AssetDatabase.DeleteAsset(A);
            AssetDatabase.DeleteAsset(R);
            AssetDatabase.CopyAsset("Assets/Settings/PC_RPAsset.asset", A);
            AssetDatabase.CopyAsset("Assets/Settings/PC_Renderer.asset", R);
            var rend = AssetDatabase.LoadAssetAtPath<ScriptableObject>(R);
            var ro = new SerializedObject(rend);
            Set(ro, "m_RenderingMode", 0);          // forward: no light clusters
            Set(ro, "m_DepthPrimingMode", 0);
            ro.FindProperty("m_RendererFeatures").ClearArray();
            ro.FindProperty("m_RendererFeatureMap").ClearArray();
            ro.ApplyModifiedPropertiesWithoutUndo();
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(R)) if (sub != null && sub != rend) AssetDatabase.RemoveObjectFromAsset(sub);
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(A);
            var ao = new SerializedObject(asset);
            ao.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = rend;
            Set(ao, "m_RequireDepthTexture", false);
            Set(ao, "m_RequireOpaqueTexture", false);
            Set(ao, "m_MSAA", 2);
            Set(ao, "m_MainLightShadowmapResolution", 2048);
            Set(ao, "m_AdditionalLightsPerObjectLimit", 2);
            Set(ao, "m_AdditionalLightShadowsSupported", false);
            Set(ao, "m_ReflectionProbeBlending", false);
            Set(ao, "m_ReflectionProbeBoxProjection", false);
            Set(ao, "m_ReflectionProbeAtlas", false);
            Set(ao, "m_ShadowCascadeCount", 2);
            Set(ao, "m_SoftShadowQuality", 1);
            Set(ao, "m_SupportsLightCookies", false);
            Set(ao, "m_SupportsLightLayers", false);
            ao.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            // The browser uses the Mobile level with this renderer; the desktop level is left out of its build.
            var q = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = q.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++)
            {
                var l = levels.GetArrayElementAtIndex(i);
                var ex = l.FindPropertyRelative("excludedTargetPlatforms");
                if (l.FindPropertyRelative("name").stringValue == "Mobile") l.FindPropertyRelative("customRenderPipeline").objectReferenceValue = asset;
                else
                {
                    bool has = false;
                    for (int k = 0; k < ex.arraySize; k++) has |= ex.GetArrayElementAtIndex(k).stringValue == "WebGL";
                    if (!has) { ex.arraySize++; ex.GetArrayElementAtIndex(ex.arraySize - 1).stringValue = "WebGL"; }
                }
            }
            q.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("[Horde] web renderer made");
        }

        [MenuItem("Horde/Web/2 Build")]
        public static void Build()
        {
            var web = NamedBuildTarget.WebGL;
            // URP picks the shader variants to keep from the active platform's quality levels. With another platform
            // active (an Editor reopened on Windows) it keeps the desktop Forward+ ones, which the web renderer's
            // filtering then removes, and the city and ground are not drawn at all.
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.wasm2023 = true;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.Medium);
            // Lives in the WebGL module, which scripts do not reference directly.
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType("UnityEditor.WebGL.UserBuildSettings");
                var f = t != null ? t.GetProperty("codeOptimization") : null;
                if (f == null) continue;
                f.SetValue(null, System.Enum.Parse(f.PropertyType, "RuntimeSpeed"));
                Debug.Log("[Horde] wasm optimisation: " + f.GetValue(null));
            }
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Main.unity" }, locationPathName = Out, target = BuildTarget.WebGL, options = BuildOptions.None });
            if (r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                foreach (var old in new[] { "Web.data", "Web.framework.js", "Web.wasm" }) if (File.Exists(Out + "/Build/" + old)) File.Delete(Out + "/Build/" + old);
                foreach (var f in Directory.GetFiles("Tools/web/page"))
                {
                    string to = Path.Combine(Out, Path.GetFileName(f));
                    // config.js holds the deploy's server, relay and build id (see its header): keep the
                    // one already in the output, or every build would ship the 'dev' id and the live
                    // server would refuse ranked tickets.
                    if (Path.GetFileName(f) == "config.js" && File.Exists(to)) continue;
                    File.Copy(f, to, true);
                }
            }
            string line = r.summary.result + " " + r.summary.totalErrors + " errors, " + (r.summary.totalSize >> 20) + " MB in " + (int)r.summary.totalTime.TotalSeconds + " s";
            File.WriteAllText("Builds/web_result.txt", line);
            Debug.Log("[Horde] web build: " + line);
        }
    }
}
