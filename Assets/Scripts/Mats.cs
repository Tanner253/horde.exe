using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // Material factory. Base materials are assets (so builds keep their shader variants);
    // everything at runtime is a tinted copy of one of them.
    public static class Mats
    {
        static Material lit, emissive, unlit, additive, alpha, decal;
        public static bool HasDecal { get { return decal != null; } }
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static void Load()
        {
            cache.Clear();
            lit = Resources.Load<Material>("Mat/Lit");
            emissive = Resources.Load<Material>("Mat/LitEmissive");
            unlit = Resources.Load<Material>("Mat/Unlit");
            additive = Resources.Load<Material>("Mat/PartAdd");
            alpha = Resources.Load<Material>("Mat/PartAlpha");
            decal = Resources.Load<Material>("Mat/Decal");
            if (lit == null || emissive == null || unlit == null || additive == null || alpha == null)
                Debug.LogError("[Horde] Base materials missing. Run Horde > Setup Project in the Editor.");
        }

        public static Material Lit(Color c, float smooth = 0.12f, Texture tex = null)
        {
            string key = "L" + ColorUtility.ToHtmlStringRGB(c) + smooth + (tex ? tex.GetInstanceID().ToString() : "");
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(lit) { name = key };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            if (tex) m.SetTexture("_BaseMap", tex);
            m.enableInstancing = true;
            cache[key] = m;
            return m;
        }

        public static Material Emissive(Color baseColor, Color glow, float intensity, Texture baseTex = null, Texture glowTex = null)
        {
            string key = "E" + ColorUtility.ToHtmlStringRGB(baseColor) + ColorUtility.ToHtmlStringRGB(glow) + intensity +
                         (baseTex ? baseTex.GetInstanceID().ToString() : "") + (glowTex ? glowTex.GetInstanceID().ToString() : "");
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(emissive) { name = key };
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_EmissionColor", glow * intensity);
            if (baseTex) m.SetTexture("_BaseMap", baseTex);
            if (glowTex) m.SetTexture("_EmissionMap", glowTex);
            m.EnableKeyword("_EMISSION");
            m.enableInstancing = true;
            cache[key] = m;
            return m;
        }

        public static Material Unlit(Color c, float intensity = 1f)
        {
            string key = "U" + ColorUtility.ToHtmlStringRGB(c) + intensity;
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(unlit) { name = key };
            m.SetColor("_BaseColor", c * intensity);
            m.enableInstancing = true;
            cache[key] = m;
            return m;
        }

        // Alpha-blended, lit ground decal (blood, scorch).
        static Material flatTemplate;

        static Material Flat(Texture tex, Color c, bool light)
        {
            var sh = Application.platform == RuntimePlatform.WebGLPlayer ? Resources.Load<Shader>("FlatWeb") : null;
            if (sh == null) return null;
            // Made from a material asset with instancing on (Resources/Mat/FlatWebInstanced): with none in the build,
            // the build strips the shader's instancing variants and every instanced draw with it (blood, scorch,
            // the team rings) silently drew nothing in the browser.
            if (flatTemplate == null) flatTemplate = Resources.Load<Material>("Mat/FlatWebInstanced");
            var m = flatTemplate != null ? new Material(flatTemplate) : new Material(sh);
            m.enableInstancing = true;
            if (tex) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Lit", light ? 1f : 0f);
            if (!light) { m.SetFloat("_Src", 1); m.SetFloat("_Dst", 0); m.SetFloat("_Z", 1); m.renderQueue = 2450; }
            return m;
        }

        public static Material Tracer(Color c, float intensity)
        {
            var w = Flat(null, c * intensity, false);
            return w != null ? w : Unlit(c, intensity);
        }

        public static Material Decal(Texture tex, Color c)
        {
            var w = Flat(tex, c, true);
            if (w != null) return w;
            var m = new Material(decal);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.1f);
            m.enableInstancing = true;
            return m;
        }

        public static Material Additive(Texture tex, Color tint)
        {
            return Tinted(additive, tex, tint);
        }

        public static Material Alpha(Texture tex, Color tint)
        {
            return Tinted(alpha, tex, tint);
        }

        // Legacy particle shaders double their tint; the sprite fallback does not.
        static Material Tinted(Material source, Texture tex, Color tint)
        {
            var m = new Material(source);
            if (tex) m.mainTexture = tex;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", tint);
            else m.color = new Color(tint.r * 2f, tint.g * 2f, tint.b * 2f, Mathf.Clamp01(tint.a * 2f));
            return m;
        }
    }
}
