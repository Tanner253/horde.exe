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

            BakeZombie();
            BuildSoldier();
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

        // Samples a clip on its own FBX and returns one static mesh per frame.
        static Mesh[] BakeClip(string fbx, int clipIndex, int frames, bool inPlace, string label, ref float scale, ref float yMin, bool measure)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var clips = Clips(fbx);
            log.AppendLine(label + ": " + fbx + " clips=[" + string.Join(", ", clips.Select(c => c.name + " " + c.length.ToString("0.00") + "s")) + "]");
            if (src == null || clips.Count <= clipIndex) { log.AppendLine("  MISSING clip " + clipIndex); return new Mesh[0]; }
            var clip = clips[clipIndex];
            var go = Object.Instantiate(src);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            var result = new Mesh[frames];
            Vector3 firstCentre = Vector3.zero;
            for (int f = 0; f < frames; f++)
            {
                float t = clip.length * (inPlace ? f / (float)frames : f / (float)(frames - 1));
                clip.SampleAnimation(go, t);
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                var v = baked.vertices;
                var n = baked.normals;
                for (int i = 0; i < v.Length; i++)
                {
                    v[i] = m.MultiplyPoint3x4(v[i]);
                    n[i] = m.MultiplyVector(n[i]).normalized;
                }
                if (measure && f == 0)
                {
                    float lo = float.MaxValue, hi = float.MinValue;
                    foreach (var p in v) { lo = Mathf.Min(lo, p.y); hi = Mathf.Max(hi, p.y); }
                    scale = 1.78f / Mathf.Max(0.001f, hi - lo);
                    yMin = lo;
                    log.AppendLine("  raw height=" + (hi - lo).ToString("0.000") + " scale=" + scale.ToString("0.000") + " verts=" + v.Length + " bounds=" + baked.bounds.size);
                }
                Vector3 centre = Vector3.zero;
                foreach (var p in v) centre += p;
                centre /= v.Length;
                if (f == 0) firstCentre = centre;
                Vector3 shift = inPlace ? new Vector3(centre.x, 0, centre.z) : new Vector3(firstCentre.x, 0, firstCentre.z);
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = v[i] - shift;
                    p.y -= yMin;
                    v[i] = p * scale;
                }
                var mesh = new Mesh { name = label + "_" + f };
                mesh.vertices = v;
                mesh.normals = n;
                mesh.uv = baked.uv;
                mesh.triangles = baked.triangles;
                mesh.RecalculateBounds();
                string path = Baked + "/" + label + "_" + f.ToString("00") + ".asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                result[f] = mesh;
                Object.DestroyImmediate(baked);
            }
            Object.DestroyImmediate(go);
            return result;
        }

        static int[] clusterOf, loTris;
        static int clusterCount;
        static Vector2[] loUv;

        static void BuildClusters(Mesh reference, float cell)
        {
            var v = reference.vertices;
            var uv = reference.uv;
            var map = new Dictionary<long, int>();
            clusterOf = new int[v.Length];
            var uvs = new List<Vector2>();
            for (int i = 0; i < v.Length; i++)
            {
                long kx = Mathf.FloorToInt(v[i].x / cell) + 512, ky = Mathf.FloorToInt(v[i].y / cell) + 512, kz = Mathf.FloorToInt(v[i].z / cell) + 512;
                long key = (kx << 40) | (ky << 20) | kz;
                if (!map.TryGetValue(key, out int c))
                {
                    c = uvs.Count;
                    map[key] = c;
                    uvs.Add(uv[i]);
                }
                clusterOf[i] = c;
            }
            clusterCount = uvs.Count;
            loUv = uvs.ToArray();
            var src = reference.triangles;
            var tris = new List<int>();
            var seen = new HashSet<long>();
            for (int t = 0; t < src.Length; t += 3)
            {
                int a = clusterOf[src[t]], b = clusterOf[src[t + 1]], c = clusterOf[src[t + 2]];
                if (a == b || b == c || a == c) continue;
                int lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c)), mid = a + b + c - lo - hi;
                long key = ((long)lo << 42) | ((long)mid << 21) | (long)hi;
                if (!seen.Add(key)) continue;
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
            loTris = tris.ToArray();
        }

        static Mesh Lo(Mesh src, string name)
        {
            var v = src.vertices;
            var n = src.normals;
            var pos = new Vector3[clusterCount];
            var nor = new Vector3[clusterCount];
            var cnt = new int[clusterCount];
            for (int i = 0; i < v.Length; i++)
            {
                int c = clusterOf[i];
                pos[c] += v[i];
                nor[c] += n[i];
                cnt[c]++;
            }
            for (int c = 0; c < clusterCount; c++)
            {
                pos[c] /= Mathf.Max(1, cnt[c]);
                nor[c] = nor[c].sqrMagnitude > 0.0001f ? nor[c].normalized : Vector3.up;
            }
            var m = new Mesh { name = name, vertices = pos, normals = nor, uv = loUv, triangles = loTris };
            m.RecalculateBounds();
            string path = Baked + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void BakeZombie()
        {
            float scale = 1f, yMin = 0f;
            var set = ScriptableObject.CreateInstance<BakedAnimSet>();
            // Zombie@Actions holds, in order: stagger walk, injured walk, two-fisted lunge, fall-back death.
            // A steady forward walk reads as a mass advancing; the stagger clip read as individuals wobbling.
            set.walk = BakeClip(Models + "/Zombie@Walk.fbx", 0, 12, true, "ZWalk", ref scale, ref yMin, true);
            set.run = BakeClip(Models + "/Zombie@Run.fbx", 0, 12, true, "ZRun", ref scale, ref yMin, false);
            set.attack = BakeClip(Models + "/Zombie@Actions.fbx", 2, 12, true, "ZAttack", ref scale, ref yMin, false);
            set.death = BakeClip(Models + "/Zombie@Actions.fbx", 3, 14, false, "ZDeath", ref scale, ref yMin, false);
            // Distant zombies: the same animated model with vertices merged on a coarse grid.
            if (set.walk.Length > 0 && set.attack.Length > 0 && set.death.Length > 0 && set.walk[0].vertexCount == set.attack[0].vertexCount && set.walk[0].vertexCount == set.death[0].vertexCount)
            {
                BuildClusters(set.walk[0], 0.125f);
                var wl = new List<Mesh>();
                for (int f = 0; f < set.walk.Length; f += 2) wl.Add(Lo(set.walk[f], "ZWalkLo_" + wl.Count));
                var al = new List<Mesh>();
                for (int f = 0; f < set.attack.Length; f += 2) al.Add(Lo(set.attack[f], "ZAttackLo_" + al.Count));
                set.walkLo = wl.ToArray();
                set.attackLo = al.ToArray();
                set.corpseLo = Lo(set.death[set.death.Length - 1], "ZCorpseLo");
                log.AppendLine("zombie lo: tris=" + loTris.Length / 3 + " verts=" + clusterCount + " (from " + set.walk[0].triangles.Length / 3 + " tris)");
            }
            else log.AppendLine("WARNING zombie lo skipped: vertex counts differ");
            var tex = TexFor("Zombie", AssetDatabase.LoadAssetAtPath<GameObject>(Models + "/Zombie.fbx"));
            set.materials = new[]
            {
                MakeMat("Zombie0", tex, Color.white),
                MakeMat("Zombie1", tex, new Color(0.78f, 0.70f, 0.62f)),
                MakeMat("Zombie2", tex, new Color(0.62f, 0.72f, 0.80f))
            };
            AssetDatabase.DeleteAsset(Baked + "/ZombieSet.asset");
            AssetDatabase.CreateAsset(set, Baked + "/ZombieSet.asset");
            log.AppendLine("zombie set: walk=" + set.walk.Length + " run=" + set.run.Length + " attack=" + set.attack.Length + " death=" + set.death.Length + " tex=" + AssetDatabase.GetAssetPath(tex));
        }

        static Transform FindBone(Transform root, params string[] names)
        {
            foreach (string n in names)
                foreach (var t in root.GetComponentsInChildren<Transform>())
                    if (t.name.ToLowerInvariant().Contains(n)) return t;
            return null;
        }

        static void BuildSoldier()
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "/Soldier.fbx");
            if (src == null) { log.AppendLine("MISSING Soldier.fbx"); return; }
            var tex = TexFor("Soldier", src);
            var mats = new[] { MakeMat("Soldier", tex, new Color(1.5f, 1.5f, 1.45f)), MakeMat("SoldierFlamer", tex, new Color(1.0f, 0.95f, 0.9f)) };
            var actions = Clips(Models + "/Soldier@Actions.fbx");
            var run = Clips(Models + "/Soldier@Run.fbx");
            var fire = Clips(Models + "/Soldier@Fire.fbx");
            log.AppendLine("soldier clips: actions=[" + string.Join(", ", actions.Select(c => c.name)) + "] run=" + run.Count + " fire=[" + string.Join(", ", fire.Select(c => c.name)) + "]");
            for (int k = 0; k < 2; k++)
            {
                var root = new GameObject(k == 0 ? "Soldier" : "Flamer");
                var model = (GameObject)Object.Instantiate(src, root.transform);
                model.name = "Model";
                var smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
                smr.sharedMaterial = mats[k];
                smr.updateWhenOffscreen = true;
                var b = smr.bounds;
                float s = 1.82f / Mathf.Max(0.001f, b.size.y);
                model.transform.localScale = model.transform.localScale * s;
                model.transform.localPosition = new Vector3(0, -b.min.y * s, 0);
                if (k == 0) log.AppendLine("soldier raw bounds=" + b.size + " scale=" + s.ToString("0.000") + " bones=" + string.Join(",", smr.bones.Take(14).Select(x => x.name)));
                var anim = model.GetComponent<Animation>();
                if (anim == null) anim = model.AddComponent<Animation>();
                var old = new List<AnimationClip>();
                foreach (AnimationState st in anim) old.Add(st.clip);
                foreach (var c in old) anim.RemoveClip(c);
                if (actions.Count > 0) anim.AddClip(actions[0], "idle");
                if (actions.Count > 1) anim.AddClip(actions[1], "run");
                else if (run.Count > 0) anim.AddClip(run[0], "run");
                if (actions.Count > 2) anim.AddClip(actions[2], "death");
                if (fire.Count > 0) anim.AddClip(fire[0], "fire");
                anim.clip = anim.GetClip("idle");
                anim.playAutomatically = true;
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                var rig = model.AddComponent<SoldierRig>();
                rig.anim = anim;
                rig.hips = FindBone(model.transform, "hips", "pelvis", "root");
                rig.chest = FindBone(model.transform, "spine2", "chest", "spine1", "spine");
                // Weapon: a simple dark prop held in front of the chest.
                var mb = new MeshBuilder();
                if (k == 0)
                {
                    mb.Box(new Vector3(0, 0, 0.30f), new Vector3(0.055f, 0.09f, 0.62f));
                    mb.Box(new Vector3(0, -0.10f, 0.12f), new Vector3(0.045f, 0.16f, 0.07f));
                    mb.Box(new Vector3(0, -0.03f, -0.12f), new Vector3(0.05f, 0.11f, 0.26f));
                    mb.Box(new Vector3(0, 0.0f, 0.70f), new Vector3(0.028f, 0.028f, 0.26f));
                }
                else
                {
                    mb.Box(new Vector3(0, 0, 0.35f), new Vector3(0.07f, 0.09f, 0.75f));
                    mb.Box(new Vector3(0, 0.0f, 0.85f), new Vector3(0.045f, 0.045f, 0.35f));
                    mb.Box(new Vector3(-0.12f, 0.05f, -0.48f), new Vector3(0.36f, 0.5f, 0.2f));
                }
                var wmesh = mb.Build(k == 0 ? "RifleProp" : "FlamerProp");
                string wpath = Baked + "/" + wmesh.name + ".asset";
                AssetDatabase.DeleteAsset(wpath);
                AssetDatabase.CreateAsset(wmesh, wpath);
                var w = new GameObject("Weapon");
                w.transform.SetParent(root.transform, false);
                var gun = MakeMat("Gun", null, new Color(0.09f, 0.095f, 0.09f));
                var riflePrefab = k == 0 ? AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/Rifle.prefab") : null;
                if (riflePrefab != null)
                {
                    var rifle = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab, w.transform);
                    rifle.transform.localPosition = new Vector3(0, -0.14f, 0.22f);
                }
                else
                {
                    w.AddComponent<MeshFilter>().sharedMesh = wmesh;
                    w.AddComponent<MeshRenderer>().sharedMaterial = gun;
                }
                rig.weapon = w.transform;
                PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/" + root.name + ".prefab");
                Object.DestroyImmediate(root);
            }
            log.AppendLine("soldier prefabs written, tex=" + AssetDatabase.GetAssetPath(tex));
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
