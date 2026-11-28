using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // A tileable PBR surface (albedo, normal, metal/occlusion/smoothness) from the texture library.
    [Serializable]
    public class EnvSurface
    {
        public string name;
        public Material material;
        public Color average;   // mean albedo, for matching tints and far-away fallbacks
    }

    // A static model made into a prefab by Horde > Import Environment.
    [Serializable]
    public class EnvModel
    {
        public string name;
        public GameObject prefab;
        public Vector3 size;
    }

    // Built by Horde > Import Environment: every surface and model the city is assembled from.
    public class EnvLibrary : ScriptableObject
    {
        public EnvSurface[] surfaces = new EnvSurface[0];
        public EnvModel[] models = new EnvModel[0];
        public Cubemap sky;
        public Material skyMaterial;
        public float skySunAzimuth, skySunElevation;

        static EnvLibrary instance;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static EnvLibrary Get()
        {
            if (instance == null)
            {
                instance = Resources.Load<EnvLibrary>("Env/Library");
                cache.Clear();
            }
            return instance;
        }

        // A copy of a library surface with its own tint and texture scale (metres per repeat).
        public static Material Surface(string name, Color tint, float metresPerTile = 3f, float smoothness = 1f)
        {
            var lib = Get();
            string key = name + ColorUtility.ToHtmlStringRGB(tint) + metresPerTile + "/" + smoothness;
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            Material source = null;
            if (lib != null)
                foreach (var s in lib.surfaces) if (s.name == name) { source = s.material; break; }
            if (source == null)
            {
                Debug.LogWarning("EnvLibrary: no surface '" + name + "'. Run Horde > Import Environment.");
                m = Mats.Lit(tint * 0.5f, 0.1f);
                cache[key] = m;
                return m;
            }
            m = new Material(source) { name = key };
            m.SetColor("_BaseColor", tint);
            // Meshes carry UVs in metres, so the texture scale is one over the size of a repeat.
            m.SetTextureScale("_BaseMap", Vector2.one / Mathf.Max(0.01f, metresPerTile));
            m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            cache[key] = m;
            return m;
        }

        public static GameObject Model(string name)
        {
            var lib = Get();
            if (lib == null) return null;
            foreach (var mdl in lib.models) if (mdl.name == name) return mdl.prefab;
            return null;
        }

        public static Vector3 ModelSize(string name)
        {
            var lib = Get();
            if (lib == null) return Vector3.one;
            foreach (var mdl in lib.models) if (mdl.name == name) return mdl.size;
            return Vector3.one;
        }
    }
}
