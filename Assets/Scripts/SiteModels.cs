using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // How each building of yours looks: told apart by shape, not by colour. Shipping containers stacked for a Depot,
    // two long tents behind a sandbagged gate for a Barracks, a pitched steel roof over a U of containers full of
    // racks for an Armory. On the pad: a site cabin with a mast and a dish for a Tech Annex, an open canopy with
    // two gates for a Double Bay. While one is going up it rises inside a scaffold.
    public static class SiteModels
    {
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static Material metal, paint, pipe, stripe, glass, cabin, lamp;

        static Material Surf(string name, Color tint, float tile) { return EnvLibrary.Surface(name, tint, tile, 0.4f); }

        public static void Dress(Game g, Structure s, Transform world)
        {
            var w = s.works;
            if (metal == null)
            {
                metal = Surf("rusty_painted_metal", new Color(0.42f, 0.42f, 0.4f), 2f);
                paint = Mats.Lit(new Color(0.78f, 0.72f, 0.5f), 0.2f);
                pipe = Mats.Lit(new Color(0.52f, 0.53f, 0.52f), 0.45f);
                stripe = Mats.Lit(new Color(0.6f, 0.13f, 0.1f), 0.25f);
                glass = Mats.Lit(new Color(0.07f, 0.09f, 0.11f), 0.85f);
                cabin = Mats.Lit(new Color(0.72f, 0.72f, 0.68f), 0.25f);
                lamp = Mats.Unlit(new Color(1f, 0.25f, 0.15f), 2f);
            }
            var go = new GameObject(w.spec.name);
            go.transform.SetParent(world, false);
            go.transform.position = s.pos;
            go.transform.rotation = Quaternion.Euler(0, w.rot * 90f, 0);
            s.go = go;
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            w.body = body;
            if (s.type == StructType.Depot) Depot(body);
            else if (s.type == StructType.Barracks) Barracks(body, go.transform, w.spec);
            else if (s.type == StructType.Armory) Armory(body);
            if (!w.Done)
            {
                w.scaffold = Part(go.transform, "Scaffold", Scaffold(w.spec), pipe).transform;
                Rise(w);
            }
        }

        // ---- add-ons on the pad ------------------------------------------------------------------

        // The add-on's own frame: the middle of the three by three at the front of the strip.
        static Vector3 PadLocal(SiteSpec spec) { return new Vector3(spec.body, 0, spec.d - 3f); }

        public static void DressAddon(Structure s)
        {
            var w = s.works;
            if (s.go == null) return;
            ClearAddon(w);
            var root = new GameObject("Addon " + w.addon).transform;
            root.SetParent(s.go.transform, false);
            root.localPosition = PadLocal(w.spec);
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            w.addonBody = body;
            if (w.addon == AddOn.Annex) Annex(body);
            else Bay(body);
            w.addonScaffold = Part(root, "Scaffold", ScaffoldBox("ScaffoldAddon", 0, 2.7f, 2.6f, 3.8f), pipe).transform;
            RiseAddon(w);
        }

        public static void RiseAddon(Works w)
        {
            if (w.addonBody == null) return;
            float k = Mathf.Clamp01(w.addonBuilt);
            w.addonBody.localScale = new Vector3(1f, Mathf.Lerp(0.03f, 1f, k * k * (3f - 2f * k)), 1f);
        }

        public static void FinishAddon(Works w)
        {
            if (w.addonScaffold != null) Object.Destroy(w.addonScaffold.gameObject);
            w.addonScaffold = null;
            if (w.addonBody != null) w.addonBody.localScale = Vector3.one;
        }

        public static void ClearAddon(Works w)
        {
            if (w.addonBody != null) Object.Destroy(w.addonBody.parent.gameObject);
            w.addonBody = null;
            w.addonScaffold = null;
        }

        // A disc of thin wedges: a dish, seen from the camera.
        static void Disc(MeshBuilder mb, Vector3 c, Quaternion face, float r, int sub)
        {
            const int n = 12;
            float wedge = 2f * Mathf.PI * r / n * 0.55f;
            for (int i = 0; i < n; i++)
            {
                var q = face * Quaternion.Euler(0, 0, i * 360f / n);
                // Wedges lean back a little towards the rim, so it reads as a bowl.
                mb.Box(c + q * new Vector3(0, r * 0.5f, -r * 0.08f), new Vector3(wedge, r, 0.05f), q * Quaternion.Euler(-12f, 0, 0), sub);
            }
        }

        // Tech Annex: a white prefab site cabin with windows all round, steps and an air unit, a radio mast and a
        // big dish on its roof, and a cable run to the Barracks. Seen from above: a pale block with a dish.
        static void Annex(Transform body)
        {
            if (!meshes.TryGetValue("Annex", out Mesh m))
            {
                var mb = new MeshBuilder { metric = true };
                mb.Reserve(5);
                // Footing and steps.
                mb.Box(new Vector3(0, 0.15f, -0.4f), new Vector3(5.5f, 0.3f, 4.2f), 0);
                mb.Box(new Vector3(1.55f, 0.16f, 2.05f), new Vector3(1.3f, 0.3f, 0.7f), 0);
                // The cabin, its frame, and a pale roof with a lip.
                mb.Box(new Vector3(0, 1.6f, -0.5f), new Vector3(5.0f, 2.6f, 2.8f), 1);
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    mb.Box(new Vector3(sx * 2.5f, 1.6f, -0.5f + sz * 1.4f), new Vector3(0.14f, 2.7f, 0.14f), 2);
                mb.Box(new Vector3(0, 3.0f, -0.5f), new Vector3(5.4f, 0.2f, 3.2f), 1);
                mb.Box(new Vector3(0, 2.92f, -0.5f), new Vector3(5.5f, 0.1f, 3.3f), 2);
                mb.Box(new Vector3(0, 0.36f, -0.5f), new Vector3(5.1f, 0.14f, 2.9f), 2);
                // Windows front and back, and a door.
                foreach (float z in new[] { 0.92f, -1.92f })
                {
                    mb.Box(new Vector3(-1.45f, 1.95f, z), new Vector3(1.2f, 0.8f, 0.06f), 3);
                    mb.Box(new Vector3(-0.05f, 1.95f, z), new Vector3(1.2f, 0.8f, 0.06f), 3);
                }
                mb.Box(new Vector3(1.4f, 1.95f, -1.92f), new Vector3(1.2f, 0.8f, 0.06f), 3);
                mb.Box(new Vector3(1.55f, 1.35f, 0.92f), new Vector3(0.95f, 2.0f, 0.07f), 2);
                // Air unit on the end, a box on the roof, a cable tray running to the Barracks.
                mb.Box(new Vector3(-2.82f, 2.0f, -0.6f), new Vector3(0.5f, 0.7f, 0.9f), 2);
                mb.Box(new Vector3(1.4f, 3.35f, -1.0f), new Vector3(1.1f, 0.5f, 0.8f), 2);
                mb.Box(new Vector3(-3.4f, 2.55f, -1.2f), new Vector3(1.4f, 0.12f, 0.35f), 2);
                // A radio mast: three legs braced, three arms, a lamp on top.
                Vector3 mast = new Vector3(-1.7f, 3.1f, -1.3f);
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 120f * Mathf.Deg2Rad;
                    mb.Box(mast + new Vector3(Mathf.Cos(a) * 0.22f, 2.8f, Mathf.Sin(a) * 0.22f), new Vector3(0.07f, 5.6f, 0.07f), 2);
                }
                for (float y = 0.6f; y < 5.6f; y += 0.9f) mb.Box(mast + new Vector3(0, y, 0), new Vector3(0.5f, 0.05f, 0.5f), 2);
                for (int k = 0; k < 3; k++) mb.Box(mast + new Vector3(0, 3.2f + k * 0.8f, 0), new Vector3(1.4f - k * 0.3f, 0.05f, 0.05f), 2);
                mb.Box(mast + new Vector3(0, 5.75f, 0), new Vector3(0.18f, 0.22f, 0.18f), 4);
                // A big white dish on a stand on the roof, turned to the sky.
                Vector3 dish = new Vector3(0.2f, 3.1f, -0.2f);
                mb.Box(dish + new Vector3(0, 0.35f, 0), new Vector3(0.14f, 0.7f, 0.14f), 2);
                Disc(mb, dish + new Vector3(0, 1.05f, 0.1f), Quaternion.Euler(-58f, 20f, 0), 1.05f, 1);
                mb.Box(dish + new Vector3(0.12f, 1.55f, 0.7f), new Vector3(0.05f, 0.05f, 0.9f), Quaternion.Euler(-30f, 20f, 0), 2);
                meshes["Annex"] = m = mb.Build("Annex");
            }
            Part(body, "Cabin", m,
                Surf("concrete_floor_worn_001", new Color(0.66f, 0.65f, 0.6f), 3f),
                cabin, metal, glass, lamp);
            Prop("utility_box_01", body, new Vector3(2.65f, 0.3f, -1.6f), -90, 1f);
            Prop("portable_generator", body, new Vector3(2.4f, 0f, 1.9f), 200, 1.1f);
            Prop("wooden_military_crate", body, new Vector3(-2.3f, 0f, 1.8f), 12, 1.1f);
        }

        // Double Bay: two small tents side by side, each behind its own gate, so men come out two at a time.
        static void Bay(Transform body)
        {
            if (!meshes.TryGetValue("Bay", out Mesh m))
            {
                var mb = new MeshBuilder { metric = true };
                mb.Reserve(2);
                // Plank floor, and a gate in front of each tent.
                mb.Box(new Vector3(0, 0.12f, -0.2f), new Vector3(5.7f, 0.24f, 5.2f), 0);
                foreach (float x in new[] { -1.42f, 1.42f })
                {
                    mb.Box(new Vector3(x - 0.72f, 1.3f, 2.55f), new Vector3(0.16f, 2.6f, 0.16f), 1);
                    mb.Box(new Vector3(x + 0.72f, 1.3f, 2.55f), new Vector3(0.16f, 2.6f, 0.16f), 1);
                    mb.Box(new Vector3(x, 2.5f, 2.55f), new Vector3(1.66f, 0.22f, 0.22f), 1);
                }
                meshes["Bay"] = m = mb.Build("Bay");
            }
            Part(body, "Floor", m, Surf("weathered_planks", new Color(0.6f, 0.54f, 0.44f), 2.5f), Surf("weathered_planks", new Color(0.45f, 0.4f, 0.32f), 2f));
            foreach (float x in new[] { -1.42f, 1.42f })
            {
                var t = Prop("tent_military", body, new Vector3(x, 0.24f, -0.35f), 0, 1f);
                if (t != null) t.transform.localScale = new Vector3(0.43f, 0.66f, 0.58f);
            }
            var bags = Resources.Load<GameObject>("Prefabs/Sandbags");
            if (bags != null)
                foreach (float x in new[] { -2.55f, 0f, 2.55f })
                {
                    var o = Object.Instantiate(bags, body);
                    o.transform.localPosition = new Vector3(x, 0.24f, 2.75f);
                    o.transform.localScale = new Vector3(0.3f, 1f, 1f);
                }
            Prop("weapons_case", body, new Vector3(-2.35f, 0.24f, 1.6f), 90, 0.9f);
        }

        // ---- Armory: a U of containers round a yard of weapon racks, a red band round each, a gantry over the yard --

        // A red band round a container lying along local x, at a distance along it.
        static void Band(MeshBuilder mb, Vector3 c, float yaw, float along, int sub)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            const float W = 2.44f, H = 2.59f, B = 0.7f;
            mb.Box(c + q * new Vector3(along, H + 0.01f, 0), new Vector3(B, 0.04f, W + 0.04f), q, sub);
            mb.Box(c + q * new Vector3(along, H * 0.5f, W * 0.5f + 0.01f), new Vector3(B, H, 0.04f), q, sub);
            mb.Box(c + q * new Vector3(along, H * 0.5f, -W * 0.5f - 0.01f), new Vector3(B, H, 0.04f), q, sub);
        }

        static void Armory(Transform body)
        {
            if (!meshes.TryGetValue("Armory", out Mesh m))
            {
                var mb = new MeshBuilder { metric = true };
                mb.Reserve(6);
                mb.Box(new Vector3(0, 0.07f, 0), new Vector3(11.7f, 0.14f, 11.7f), 0);
                Vector3 left = new Vector3(-4.5f, 0.14f, -1.6f), right = new Vector3(4.5f, 0.14f, -1.6f), back = new Vector3(0, 0.14f, -4.45f);
                Container(mb, left, 90, 1, 4);
                Container(mb, right, -90, 1, 4);
                Container(mb, back, 0, 1, 4);
                Band(mb, left, 90, -1.6f, 5);
                Band(mb, right, -90, -1.6f, 5);
                Band(mb, back, 0, 0f, 5);
                // A gantry over the yard: an A-frame on each side container, a beam across, a hoist with a crate on it.
                foreach (float x in new[] { -4.5f, 4.5f })
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                        mb.Box(new Vector3(x, 4.05f, 0.2f + sz * 0.55f), new Vector3(0.22f, 2.75f, 0.22f), Quaternion.Euler(sz * -12f, 0, 0), 4);
                    mb.Box(new Vector3(x, 2.84f, 0.2f), new Vector3(0.3f, 0.12f, 1.8f), 4);
                }
                mb.Box(new Vector3(0, 5.45f, 0.2f), new Vector3(9.6f, 0.4f, 0.3f), 4);
                mb.Box(new Vector3(0.9f, 5.05f, 0.2f), new Vector3(0.5f, 0.45f, 0.45f), 4);
                mb.Box(new Vector3(0.9f, 4.0f, 0.2f), new Vector3(0.05f, 1.7f, 0.05f), 4);
                mb.Box(new Vector3(0.9f, 2.9f, 0.2f), new Vector3(1.3f, 0.6f, 0.7f), 3);
                // Weapon racks along the inside of both side containers, a bench in the middle.
                foreach (float x in new[] { -3.0f, 3.0f })
                {
                    var q = Quaternion.Euler(0, x < 0 ? 90 : -90, 0);
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 c = new Vector3(x, 0, -3.0f + k * 2.6f);
                        mb.Box(c + q * new Vector3(0, 0.55f, 0), new Vector3(2.2f, 0.1f, 0.5f), q, 3);
                        mb.Box(c + q * new Vector3(0, 1.55f, -0.12f), new Vector3(2.2f, 0.1f, 0.14f), q, 3);
                        mb.Box(c + q * new Vector3(-1.05f, 0.85f, -0.1f), new Vector3(0.1f, 1.7f, 0.1f), q, 4);
                        mb.Box(c + q * new Vector3(1.05f, 0.85f, -0.1f), new Vector3(0.1f, 1.7f, 0.1f), q, 4);
                    }
                }
                mb.Box(new Vector3(0, 0.85f, -1.6f), new Vector3(3.0f, 0.1f, 1.1f), 3);
                foreach (float x in new[] { -1.35f, 1.35f })
                    foreach (float z in new[] { -2.05f, -1.15f })
                        mb.Box(new Vector3(x, 0.47f, z), new Vector3(0.1f, 0.7f, 0.1f), 4);
                // The gate: posts and a red and white boom across the way in.
                mb.Box(new Vector3(-1.9f, 0.6f, 5.3f), new Vector3(0.3f, 1.0f, 0.3f), 4);
                for (int k = 0; k < 6; k++) mb.Box(new Vector3(-1.45f + k * 0.62f, 1.0f, 5.3f), new Vector3(0.6f, 0.14f, 0.14f), k % 2 == 0 ? 5 : 2);
                meshes["Armory"] = m = mb.Build("Armory");
            }
            Part(body, "Armory", m,
                Surf("concrete_floor_worn_001", new Color(0.66f, 0.65f, 0.61f), 3f),
                Surf("corrugated_iron", new Color(0.42f, 0.45f, 0.34f), 1.6f),
                Mats.Lit(new Color(0.85f, 0.83f, 0.78f), 0.2f),
                Surf("weathered_planks", new Color(0.55f, 0.48f, 0.38f), 2f),
                metal, stripe);
            // Rifles standing in the racks, cases on the bench, ammunition stacked about the yard.
            foreach (float x in new[] { -3.0f, 3.0f })
                for (int k = 0; k < 2; k++)
                    for (int r = 0; r < 5; r++)
                    {
                        var gun = Prop(r % 2 == 0 ? "w_ak" : "w_m32", body, new Vector3(x + (x < 0 ? 0.12f : -0.12f), 0.62f, -3.85f + k * 2.6f + r * 0.42f), 0, 1.25f);
                        if (gun != null) gun.transform.localRotation = Quaternion.Euler(-78f, x < 0 ? 90f : -90f, 0);
                    }
            Prop("weapons_case", body, new Vector3(-0.7f, 0.92f, -1.6f), 0, 1f);
            Prop("weapons_case", body, new Vector3(0.8f, 0.92f, -1.5f), 10, 1f);
            Prop("wooden_military_crate", body, new Vector3(-1.6f, 0.14f, 1.6f), 5, 1.15f);
            Prop("wooden_military_crate", body, new Vector3(-1.55f, 0.72f, 1.55f), -8, 1.15f);
            Prop("wooden_military_crate", body, new Vector3(-0.3f, 0.14f, 1.8f), 80, 1.15f);
            Prop("old_military_crate", body, new Vector3(1.8f, 0.14f, 2.2f), 0, 1.1f);
            Prop("old_military_crate", body, new Vector3(4.6f, 0.14f, 3.4f), 90, 1.1f);
            Prop("barrel_03", body, new Vector3(4.9f, 0.14f, 4.9f), 30, 1.1f);
            Prop("barrel_03", body, new Vector3(4.2f, 0.14f, 5.1f), 70, 1.1f);
            Prop("concrete_road_barrier", body, new Vector3(-4.6f, 0.14f, 5.0f), 0, 1f);
            var bags = Resources.Load<GameObject>("Prefabs/Sandbags");
            if (bags != null)
                foreach (float x in new[] { -3.3f, 2.6f })
                {
                    var o = Object.Instantiate(bags, body);
                    o.transform.localPosition = new Vector3(x, 0.14f, 5.25f);
                    o.transform.localScale = new Vector3(0.6f, 1f, 1f);
                }
        }

        public static void Rise(Works w)
        {
            if (w.body == null) return;
            float k = Mathf.Clamp01(w.built);
            w.body.localScale = new Vector3(1f, Mathf.Lerp(0.03f, 1f, k * k * (3f - 2f * k)), 1f);
        }

        public static void Finish(Works w)
        {
            if (w.scaffold != null) Object.Destroy(w.scaffold.gameObject);
            w.scaffold = null;
            if (w.body != null) w.body.localScale = Vector3.one;
        }

        static GameObject Part(Transform parent, string name, Mesh m, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        static GameObject Prop(string model, Transform parent, Vector3 at, float turn, float size)
        {
            var pf = EnvLibrary.Model(model);
            if (pf == null) return null;
            var o = Object.Instantiate(pf, parent);
            o.transform.localPosition = at;
            o.transform.localRotation = Quaternion.Euler(0, turn, 0);
            o.transform.localScale = Vector3.one * size;
            return o;
        }

        // ---- Depot: stacked shipping containers on a slab ----------------------------------------

        // A twenty-foot container lying along local x. Walls go to one submesh, the frame and doors to another.
        static void Container(MeshBuilder mb, Vector3 c, float yaw, int skin, int frame)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            const float L = 6.06f, W = 2.44f, H = 2.59f;
            mb.Box(c + q * new Vector3(0, H * 0.5f, 0), new Vector3(L - 0.12f, H - 0.1f, W - 0.1f), q, skin);
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                mb.Box(c + q * new Vector3(sx * (L * 0.5f - 0.08f), H * 0.5f, sz * (W * 0.5f - 0.08f)), new Vector3(0.17f, H, 0.17f), q, frame);
            foreach (float y in new[] { 0.08f, H - 0.08f })
            {
                for (int sz = -1; sz <= 1; sz += 2) mb.Box(c + q * new Vector3(0, y, sz * (W * 0.5f - 0.07f)), new Vector3(L, 0.16f, 0.15f), q, frame);
                for (int sx = -1; sx <= 1; sx += 2) mb.Box(c + q * new Vector3(sx * (L * 0.5f - 0.07f), y, 0), new Vector3(0.15f, 0.16f, W), q, frame);
            }
            // Door end: the seam and four locking bars.
            mb.Box(c + q * new Vector3(L * 0.5f - 0.03f, H * 0.5f, 0), new Vector3(0.06f, H - 0.2f, 0.05f), q, frame);
            for (int k = 0; k < 4; k++)
                mb.Box(c + q * new Vector3(L * 0.5f, H * 0.5f, -0.95f + k * 0.63f), new Vector3(0.06f, H - 0.35f, 0.05f), q, frame);
        }

        static void Depot(Transform body)
        {
            if (!meshes.TryGetValue("Depot", out Mesh m))
            {
                var mb = new MeshBuilder { metric = true };
                mb.Box(new Vector3(0, 0.07f, 0), new Vector3(7.7f, 0.14f, 7.7f), 0);
                Container(mb, new Vector3(0.3f, 0.14f, -1.32f), 0, 1, 4);
                Container(mb, new Vector3(-0.3f, 0.14f, 1.32f), 180, 2, 4);
                Container(mb, new Vector3(-0.55f, 2.73f, -1.32f), 0, 3, 4);
                // A ladder up the side and a lamp on top.
                for (int k = 0; k < 7; k++) mb.Box(new Vector3(3.48f, 0.5f + k * 0.7f, -1.32f), new Vector3(0.05f, 0.05f, 0.5f), 4);
                mb.Box(new Vector3(3.48f, 2.6f, -1.57f), new Vector3(0.05f, 4.9f, 0.05f), 4);
                mb.Box(new Vector3(3.48f, 2.6f, -1.07f), new Vector3(0.05f, 4.9f, 0.05f), 4);
                mb.Box(new Vector3(-2.9f, 6.1f, -2.2f), new Vector3(0.08f, 1.4f, 0.08f), 4);
                mb.Box(new Vector3(-2.9f, 6.85f, -2.2f), new Vector3(0.35f, 0.18f, 0.25f), 4);
                meshes["Depot"] = m = mb.Build("Depot");
            }
            Part(body, "Containers", m,
                Surf("concrete_floor_worn_001", new Color(0.7f, 0.68f, 0.63f), 3f),
                Surf("corrugated_iron", new Color(0.55f, 0.58f, 0.44f), 1.6f),
                Surf("corrugated_iron", new Color(0.62f, 0.4f, 0.3f), 1.6f),
                Surf("corrugated_iron", new Color(0.45f, 0.52f, 0.56f), 1.6f),
                metal);
            Prop("wooden_military_crate", body, new Vector3(2.6f, 0.14f, 3.3f), 8, 1.2f);
            Prop("wooden_military_crate", body, new Vector3(2.55f, 0.72f, 3.25f), -6, 1.2f);
            Prop("weapons_case", body, new Vector3(1.0f, 0.14f, 3.4f), 90, 1.1f);
            Prop("barrel_03", body, new Vector3(-3.1f, 0.14f, 3.2f), 20, 1.1f);
            Prop("barrel_03", body, new Vector3(-2.4f, 0.14f, 3.45f), 70, 1.1f);
            Prop("old_military_crate", body, new Vector3(-3.0f, 0.14f, -3.4f), 0, 1.1f);
        }

        // ---- Barracks: two long tents behind a sandbagged gate, a pad kept clear beside them -----

        static void Barracks(Transform body, Transform root, SiteSpec spec)
        {
            float bx = spec.body - spec.w, half = spec.d;
            if (!meshes.TryGetValue("Barracks", out Mesh m))
            {
                var mb = new MeshBuilder { metric = true };
                // Plank floor under the tents.
                mb.Box(new Vector3(bx, 0.14f, -0.6f), new Vector3(13.6f, 0.28f, 10.4f), 0);
                // The gate between the tents: two posts and a beam, where new men come out.
                mb.Box(new Vector3(bx - 1.3f, 1.6f, half - 0.9f), new Vector3(0.22f, 3.2f, 0.22f), 1);
                mb.Box(new Vector3(bx + 1.3f, 1.6f, half - 0.9f), new Vector3(0.22f, 3.2f, 0.22f), 1);
                mb.Box(new Vector3(bx, 3.1f, half - 0.9f), new Vector3(3.1f, 0.3f, 0.26f), 1);
                // A flag on a tall pole.
                mb.Box(new Vector3(bx - 6.2f, 3.9f, half - 0.8f), new Vector3(0.12f, 7.8f, 0.12f), 2);
                mb.Box(new Vector3(bx - 5.35f, 7.05f, half - 0.8f), new Vector3(1.6f, 1.0f, 0.04f), 3);
                // Rifle racks along the front.
                for (int k = 0; k < 2; k++)
                {
                    float x = bx + (k == 0 ? -4.1f : 4.1f);
                    mb.Box(new Vector3(x, 0.75f, half - 1.0f), new Vector3(1.8f, 0.08f, 0.35f), 1);
                    mb.Box(new Vector3(x, 1.35f, half - 1.1f), new Vector3(1.8f, 0.08f, 0.12f), 1);
                    for (int r = 0; r < 6; r++) mb.Box(new Vector3(x - 0.75f + r * 0.3f, 1.05f, half - 1.02f), new Vector3(0.05f, 0.95f, 0.05f), Quaternion.Euler(-12, 0, 0), 2);
                }
                meshes["Barracks"] = m = mb.Build("Barracks");
            }
            Part(body, "Frame", m,
                Surf("weathered_planks", new Color(0.62f, 0.56f, 0.46f), 2.5f),
                Surf("weathered_planks", new Color(0.5f, 0.44f, 0.36f), 2f),
                metal,
                Mats.Lit(new Color(0.42f, 0.44f, 0.3f), 0.1f));
            for (int k = -1; k <= 1; k += 2)
            {
                var t = Prop("tent_military", body, new Vector3(bx + k * 3.45f, 0.28f, -0.7f), 0, 1f);
                if (t != null) t.transform.localScale = new Vector3(1.02f, 1.12f, 1.22f);
            }
            var bags = Resources.Load<GameObject>("Prefabs/Sandbags");
            if (bags != null)
            {
                foreach (float x in new[] { -2.5f, 2.5f })
                {
                    var o = Object.Instantiate(bags, body);
                    o.transform.localPosition = new Vector3(bx + x, 0.28f, half - 0.5f);
                    o.transform.localScale = new Vector3(1.0f, 1f, 1f);
                    var o2 = Object.Instantiate(bags, body);
                    o2.transform.localPosition = new Vector3(bx + x, 0.86f, half - 0.5f);
                    o2.transform.localScale = new Vector3(0.95f, 1f, 1f);
                }
            }
            Prop("wooden_military_crate", body, new Vector3(bx + 6.0f, 0.28f, 3.0f), 90, 1.15f);
            Prop("weapons_case", body, new Vector3(bx + 6.1f, 0.28f, 1.6f), 80, 1.1f);
            Prop("portable_generator", body, new Vector3(bx - 6.2f, 0.28f, -4.8f), 30, 1.2f);
            Prop("barrel_03", body, new Vector3(bx - 6.2f, 0.28f, -3.7f), 0, 1.1f);
            // The strip for the add-on: gravel, with a painted pad at the front. It stays flat while the rest rises.
            if (!meshes.TryGetValue("Pad", out Mesh pad))
            {
                var mb = new MeshBuilder { metric = true };
                float px = spec.body, wide = (spec.w - spec.body) * MapGrid.Cell;
                mb.Box(new Vector3(px, 0.03f, 0), new Vector3(wide - 0.2f, 0.06f, half * 2f - 0.2f), 0);
                mb.Box(new Vector3(px, 0.08f, half - 3f), new Vector3(5.6f, 0.08f, 5.6f), 1);
                // Dashed border round the pad.
                for (int k = 0; k < 6; k++)
                {
                    float a = -2.4f + k * 0.96f;
                    mb.Box(new Vector3(px + a, 0.13f, half - 3f - 2.62f), new Vector3(0.6f, 0.02f, 0.14f), 2);
                    mb.Box(new Vector3(px + a, 0.13f, half - 3f + 2.62f), new Vector3(0.6f, 0.02f, 0.14f), 2);
                    mb.Box(new Vector3(px - 2.62f, 0.13f, half - 3f + a), new Vector3(0.14f, 0.02f, 0.6f), 2);
                    mb.Box(new Vector3(px + 2.62f, 0.13f, half - 3f + a), new Vector3(0.14f, 0.02f, 0.6f), 2);
                }
                meshes["Pad"] = pad = mb.Build("Pad");
            }
            var p = Part(root, "Pad", pad, Surf("sandy_gravel_02", new Color(0.5f, 0.5f, 0.48f), 3f), Surf("concrete_floor_worn_001", new Color(0.72f, 0.7f, 0.66f), 3f), paint);
            p.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---- scaffold: pipes round the body while it goes up -------------------------------------

        static Mesh Scaffold(SiteSpec spec)
        {
            return ScaffoldBox("Scaffold" + spec.type, spec.body - spec.w, spec.body * MapGrid.Cell * 0.5f - 0.2f, spec.d - 0.2f, spec.height + 0.6f);
        }

        static Mesh ScaffoldBox(string key, float bx, float hw, float hd, float h)
        {
            if (meshes.TryGetValue(key, out Mesh m)) return m;
            var mb = new MeshBuilder();
            int nx = Mathf.Max(2, Mathf.RoundToInt(hw * 2f / 3.4f)), nz = Mathf.Max(2, Mathf.RoundToInt(hd * 2f / 3.4f));
            for (int i = 0; i <= nx; i++)
                foreach (float z in new[] { -hd, hd })
                    mb.Box(new Vector3(bx - hw + i * hw * 2f / nx, h * 0.5f, z), new Vector3(0.1f, h, 0.1f));
            for (int i = 1; i < nz; i++)
                foreach (float x in new[] { -hw, hw })
                    mb.Box(new Vector3(bx + x, h * 0.5f, -hd + i * hd * 2f / nz), new Vector3(0.1f, h, 0.1f));
            for (float y = 0.3f; y < h; y += 1.7f)
            {
                foreach (float z in new[] { -hd, hd }) mb.Box(new Vector3(bx, y, z), new Vector3(hw * 2f, 0.08f, 0.08f));
                foreach (float x in new[] { -hw, hw }) mb.Box(new Vector3(bx + x, y, 0), new Vector3(0.08f, 0.08f, hd * 2f));
            }
            // A brace in each bay of the long sides.
            float bay = hw * 2f / nx, len = Mathf.Sqrt(bay * bay + 1.7f * 1.7f), ang = Mathf.Atan2(1.7f, bay) * Mathf.Rad2Deg;
            for (int i = 0; i < nx; i++)
                foreach (float z in new[] { -hd, hd })
                    mb.Box(new Vector3(bx - hw + (i + 0.5f) * bay, 1.15f, z), new Vector3(len, 0.06f, 0.06f), Quaternion.Euler(0, 0, (i % 2 == 0 ? ang : -ang)));
            meshes[key] = m = mb.Build(key);
            return m;
        }
    }
}
