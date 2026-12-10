using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // How each building of yours looks: told apart by shape, not by colour. Shipping containers stacked for a Depot,
    // two long tents behind a sandbagged gate for a Barracks, a pitched steel roof over a U of containers full of
    // racks for an Armory, a tall lattice mast with dishes and a blinking light for a Comms Tower, an open steel
    // hangar with a jeep under it for a Motor Pool, a painted H in a ring of lights for a Helipad. On the pad: a site
    // cabin with a mast and a dish for a Tech Annex, an open canopy with two gates for a Double Bay. While one is
    // going up it comes up out of the ground inside a scaffold, on a dark slab, with two men working at its front;
    // the loose things on it are put down one by one at the end (WorksView draws it, from how far the work has got).
    public static class SiteModels
    {
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static Material metal, paint, pipe, plank, slab, stripe, glass, cabin, lamp, white, green;

        static Material Surf(string name, Color tint, float tile) { return EnvLibrary.Surface(name, tint, tile, 0.4f); }

        // How a building goes up, for the draw pass. Nothing here is simulation: the work done is Works.built.
        public class Raise
        {
            public Transform body;
            // How far down the body starts, and how much of the work one prop's pop takes.
            public float sink, span;
            public Transform[] props;
            public Vector3[] scales;
            public SoldierActor[] workers = new SoldierActor[0];
            public GameObject site;
            public float soundT, workT;
            // The scaffold's lifts, bottom first: each shows once the work has risen near it, so the frame goes up
            // with the building instead of standing full height over an empty slab.
            public Transform[] lifts = new Transform[0];
        }

        public static void Dress(Game g, Structure s, Transform world)
        {
            WorksView.Ensure();
            var w = s.works;
            if (metal == null)
            {
                metal = Surf("rusty_painted_metal", new Color(0.42f, 0.42f, 0.4f), 2f);
                paint = Mats.Lit(new Color(0.78f, 0.72f, 0.5f), 0.2f);
                pipe = Mats.Lit(new Color(0.2f, 0.2f, 0.19f), 0.3f);
                plank = Surf("weathered_planks", new Color(0.58f, 0.5f, 0.38f), 2f);
                slab = Mats.Lit(new Color(0.2f, 0.2f, 0.19f), 0.08f);
                stripe = Mats.Lit(new Color(0.6f, 0.13f, 0.1f), 0.25f);
                glass = Mats.Lit(new Color(0.07f, 0.09f, 0.11f), 0.85f);
                cabin = Mats.Lit(new Color(0.72f, 0.72f, 0.68f), 0.25f);
                lamp = Mats.Unlit(new Color(1f, 0.25f, 0.15f), 2f);
                white = Mats.Lit(new Color(0.86f, 0.85f, 0.8f), 0.15f);
                green = Mats.Unlit(new Color(0.12f, 0.85f, 0.25f), 1.2f);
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
            else if (s.type == StructType.Comms) w.lamp = Comms(body);
            else if (s.type == StructType.Motor) Motor(body, go.transform, w.spec);
            else if (s.type == StructType.Helipad) Helipad(body);
            if (!w.Done)
            {
                Transform[] lifts;
                w.scaffold = Scaffold(go.transform, w.spec, out lifts);
                var rig = go.AddComponent<WorkRig>();
                float hw = w.spec.body * MapGrid.Cell * 0.5f, hd = w.spec.d, bx = w.spec.body - w.spec.w;
                rig.raise = NewRaise(go.transform, body, w.spec.time, "Slab" + s.type, new Vector3(bx, 0, 0), new Vector3(hw * 2f + 0.3f, 0.05f, hd * 2f + 0.3f));
                rig.raise.lifts = lifts;
                // Two men on the first lift's boards at the front, inside the frame, facing the work: one kneeling,
                // one standing.
                float sw = w.spec.body * MapGrid.Cell * 0.5f - 0.2f, sd = w.spec.d - 0.2f, deck = LiftH + 0.09f;
                var a = GunKit.Man(go.transform, UnitType.Rifle, new Vector3(bx - sw * 0.45f, deck, sd - 0.3f), 180f, "kneel_reload", false, rig.crew);
                var b = GunKit.Man(go.transform, UnitType.Medic, new Vector3(bx + sw * 0.35f, deck, sd - 0.3f), 180f, "reload", false, rig.crew);
                rig.raise.workers = new[] { a, b };
                Prop("wooden_military_crate", rig.raise.site.transform, new Vector3(bx - hw * 0.55f + 1.0f, 0, hd + 1.3f), 20, 0.9f);
                Prop("old_military_crate", rig.raise.site.transform, new Vector3(bx + hw + 1.1f, 0, hd * 0.3f + 1.1f), 75, 0.9f);
                Rise(rig.raise, w.built);
            }
        }

        // The slab and the work's own clutter go under `site`; the body is pulled down by its full height to start.
        static Raise NewRaise(Transform root, Transform body, float time, string key, Vector3 at, Vector3 size)
        {
            var r = new Raise { body = body, span = 0.25f / Mathf.Max(1f, time), sink = Top(body) + 0.3f };
            var site = new GameObject("Works");
            site.transform.SetParent(root, false);
            r.site = site;
            if (!meshes.TryGetValue(key, out Mesh m))
            {
                var mb = new MeshBuilder { metric = true };
                mb.Box(new Vector3(at.x, size.y * 0.5f, at.z), size);
                meshes[key] = m = mb.Build(key);
            }
            Part(site.transform, "Slab", m, slab).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // The loose things on it (crates, drums, tents, rifles in racks) are put down one by one at the end.
            var props = new List<Transform>();
            for (int i = 0; i < body.childCount; i++)
            {
                var c = body.GetChild(i);
                if (c.name.EndsWith("(Clone)")) props.Add(c);
            }
            r.props = props.ToArray();
            r.scales = new Vector3[r.props.Length];
            for (int i = 0; i < r.props.Length; i++) r.scales[i] = r.props[i].localScale;
            return r;
        }

        // The highest point of everything under a part, in its own space.
        static float Top(Transform t)
        {
            float top = 0.5f;
            var inv = t.worldToLocalMatrix;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var m = inv * mf.transform.localToWorldMatrix;
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    top = Mathf.Max(top, m.MultiplyPoint3x4(c).y);
                }
            }
            return top;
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
            Transform[] lifts;
            w.addonScaffold = ScaffoldLifts(root, "ScaffoldAddon", 0, 2.7f, 2.6f, 3.8f, out lifts);
            var rig = RigOf(s.go);
            rig.addon = NewRaise(root, body, AddOnSpec.Of(w.addon).time, "SlabAddon", Vector3.zero, new Vector3(5.7f, 0.05f, 5.5f));
            rig.addon.lifts = lifts;
            RiseAddon(w, rig, w.addonBuilt);
        }

        public static WorkRig RigOf(GameObject go)
        {
            var rig = go.GetComponent<WorkRig>();
            if (rig == null) rig = go.AddComponent<WorkRig>();
            return rig;
        }

        // Drawn from WorksView every frame while it goes up (never from the tick), with the part of a tick's work the
        // frame is past the last tick.
        public static void RiseAddon(Works w, WorkRig rig, float k)
        {
            if (w.addonBody == null || rig == null) return;
            Rise(rig.addon, k);
        }

        public static void FinishAddon(Works w)
        {
            if (w.addonScaffold != null) Object.Destroy(w.addonScaffold.gameObject);
            w.addonScaffold = null;
            if (w.addonBody == null) return;
            var rig = w.addonBody.parent.parent != null ? w.addonBody.parent.parent.GetComponent<WorkRig>() : null;
            if (rig != null && rig.addon != null) { Rise(rig.addon, 1f); EndRaise(rig, rig.addon); rig.addon = null; }
            w.addonBody.localScale = Vector3.one;
            w.addonBody.localPosition = Vector3.zero;
        }

        public static void ClearAddon(Works w)
        {
            if (w.addonBody != null)
            {
                var root = w.addonBody.parent;
                var rig = root.parent != null ? root.parent.GetComponent<WorkRig>() : null;
                if (rig != null) rig.addon = null;
                Object.Destroy(root.gameObject);
            }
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

        // The body comes up out of the ground at full size (no squashing) over most of the work, then its loose things
        // pop into place one after another. `k` is how far the work has got, 0 to 1.
        public static void Rise(Raise r, float k)
        {
            if (r == null || r.body == null) return;
            float kb = Mathf.Clamp01((k - 0.04f) / 0.7f), e = kb * kb * (3f - 2f * kb);
            r.body.localScale = Vector3.one;
            r.body.localPosition = new Vector3(0, -r.sink * (1f - e), 0);
            // A lift shows once the top of the work is within a lift of its boards (the first from the start).
            float risen = (r.sink - 0.3f) - r.sink * (1f - e);
            for (int i = 0; i < r.lifts.Length; i++)
                if (r.lifts[i] != null) r.lifts[i].gameObject.SetActive(i == 0 || risen > i * LiftH - 0.6f);
            int n = r.props.Length;
            for (int i = 0; i < n; i++)
            {
                if (r.props[i] == null) continue;
                float at = 0.76f + 0.2f * (n > 1 ? i / (float)(n - 1) : 0f), p = Mathf.Clamp01((k - at) / r.span);
                r.props[i].localScale = p <= 0f ? Vector3.zero : r.scales[i] * Ease.OutBack(p);
            }
        }

        public static void Finish(Works w)
        {
            if (w.scaffold != null) Object.Destroy(w.scaffold.gameObject);
            w.scaffold = null;
            if (w.body == null) return;
            var rig = w.body.parent != null ? w.body.parent.GetComponent<WorkRig>() : null;
            if (rig != null && rig.raise != null) { Rise(rig.raise, 1f); EndRaise(rig, rig.raise); rig.raise = null; }
            w.body.localScale = Vector3.one;
            w.body.localPosition = Vector3.zero;
        }

        // The work's slab, clutter and men go once it stands.
        static void EndRaise(WorkRig rig, Raise r)
        {
            if (r.site != null) Object.Destroy(r.site);
            foreach (var man in r.workers)
            {
                if (man == null) continue;
                rig.crew.Remove(man);
                Object.Destroy(man.gameObject);
            }
            r.workers = new SoldierActor[0];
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
            Strip(root, spec);
        }

        // The strip for the add-on: gravel, with a painted pad at the front. It stays flat while the rest rises.
        static void Strip(Transform root, SiteSpec spec)
        {
            float half = spec.d;
            if (!meshes.TryGetValue("Pad" + spec.type, out Mesh pad))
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
                meshes["Pad" + spec.type] = pad = mb.Build("Pad");
            }
            var p = Part(root, "Pad", pad, Surf("sandy_gravel_02", new Color(0.5f, 0.5f, 0.48f), 3f), Surf("concrete_floor_worn_001", new Color(0.72f, 0.7f, 0.66f), 3f), paint);
            p.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---- Comms Tower: a lattice mast with dishes and a light that blinks, a radio cabin at its foot --------

        // A strut from one point to another.
        static void Beam(MeshBuilder mb, Vector3 a, Vector3 b, float t, int sub)
        {
            Vector3 d = b - a;
            mb.Box((a + b) * 0.5f, new Vector3(t, d.magnitude, t), Quaternion.FromToRotation(Vector3.up, d), sub);
        }

        static Transform Comms(Transform body)
        {
            const float H = 22f;
            Vector3 foot = new Vector3(-1.3f, 0.14f, -1.3f);
            if (!meshes.TryGetValue("Comms", out Mesh m))
            {
                var mb = new MeshBuilder { metric = true };
                mb.Reserve(5);
                mb.Box(new Vector3(0, 0.07f, 0), new Vector3(7.7f, 0.14f, 7.7f), 0);
                // Four legs leaning in, a ring every two metres, crossed braces on every face.
                System.Func<float, int, Vector3> leg = (y, k) =>
                {
                    float r = Mathf.Lerp(1.35f, 0.32f, y / H);
                    return foot + new Vector3((k == 0 || k == 3) ? -r : r, y, k < 2 ? -r : r);
                };
                for (int k = 0; k < 4; k++) Beam(mb, leg(0, k), leg(H, k), 0.16f, 2);
                for (float y = 0f; y < H - 0.1f; y += 2f)
                    for (int k = 0; k < 4; k++)
                    {
                        Beam(mb, leg(y + 2f, k), leg(y + 2f, (k + 1) % 4), 0.08f, 2);
                        Beam(mb, leg(y, k), leg(y + 2f, (k + 1) % 4), 0.06f, 2);
                        Beam(mb, leg(y, (k + 1) % 4), leg(y + 2f, k), 0.06f, 2);
                    }
                // Two platforms with rails, and a ladder up one face.
                foreach (float y in new[] { 9f, 15f })
                {
                    float r = Mathf.Lerp(1.35f, 0.32f, y / H) + 0.55f;
                    mb.Box(foot + new Vector3(0, y, 0), new Vector3(r * 2f, 0.1f, r * 2f), 3);
                    mb.Box(foot + new Vector3(0, y + 0.9f, r), new Vector3(r * 2f, 0.06f, 0.06f), 2);
                    mb.Box(foot + new Vector3(0, y + 0.9f, -r), new Vector3(r * 2f, 0.06f, 0.06f), 2);
                    mb.Box(foot + new Vector3(r, y + 0.9f, 0), new Vector3(0.06f, 0.06f, r * 2f), 2);
                    mb.Box(foot + new Vector3(-r, y + 0.9f, 0), new Vector3(0.06f, 0.06f, r * 2f), 2);
                }
                for (float y = 0.4f; y < 15f; y += 0.45f)
                {
                    float r = Mathf.Lerp(1.35f, 0.32f, y / H);
                    mb.Box(foot + new Vector3(0, y, r + 0.05f), new Vector3(0.5f, 0.04f, 0.04f), 2);
                }
                // Dishes on arms, panel aerials near the top, a whip aerial over it all.
                Vector3 d1 = foot + new Vector3(1.6f, 12f, 0.5f), d2 = foot + new Vector3(-0.6f, 17.2f, 1.5f);
                Beam(mb, foot + new Vector3(0.6f, 12f, 0.5f), d1, 0.1f, 2);
                Disc(mb, d1 + new Vector3(0.25f, 0, 0), Quaternion.Euler(0, 90f, 0) * Quaternion.Euler(-10f, 0, 0), 1.2f, 1);
                Beam(mb, foot + new Vector3(-0.2f, 17.2f, 0.4f), d2, 0.1f, 2);
                Disc(mb, d2 + new Vector3(0, 0, 0.25f), Quaternion.Euler(-20f, 0, 0), 0.85f, 1);
                for (int k = 0; k < 4; k++)
                {
                    var q = Quaternion.Euler(0, k * 90f + 45f, 0);
                    mb.Box(foot + new Vector3(0, 19.6f, 0) + q * new Vector3(0, 0, 0.75f), new Vector3(0.45f, 1.8f, 0.12f), q, 1);
                }
                mb.Box(foot + new Vector3(0, H + 1.6f, 0), new Vector3(0.07f, 3.2f, 0.07f), 2);
                // The radio cabin at its foot: a box with a door, a window, an air unit and a cable tray to the mast.
                Vector3 c = new Vector3(1.9f, 0.14f, 2.0f);
                mb.Box(c + new Vector3(0, 1.25f, 0), new Vector3(3.4f, 2.5f, 2.6f), 1);
                mb.Box(c + new Vector3(0, 2.58f, 0), new Vector3(3.7f, 0.16f, 2.9f), 2);
                mb.Box(c + new Vector3(-0.8f, 1.05f, 1.31f), new Vector3(0.9f, 1.9f, 0.05f), 2);
                mb.Box(c + new Vector3(0.75f, 1.6f, 1.31f), new Vector3(1.0f, 0.7f, 0.05f), 4);
                mb.Box(c + new Vector3(1.85f, 1.4f, 0), new Vector3(0.45f, 0.8f, 1.0f), 2);
                mb.Box(c + new Vector3(-1.95f, 2.2f, -1.6f), new Vector3(0.3f, 0.1f, 2.2f), Quaternion.Euler(0, 45f, 0), 2);
                meshes["Comms"] = m = mb.Build("Comms");
            }
            Part(body, "Mast", m,
                Surf("concrete_floor_worn_001", new Color(0.68f, 0.67f, 0.62f), 3f),
                cabin, metal, Surf("rusty_painted_metal", new Color(0.55f, 0.52f, 0.48f), 1.5f), glass);
            // Red and white bands near the top, so the mast reads as a mast from far off.
            if (!meshes.TryGetValue("CommsBands", out Mesh bands))
            {
                var mb = new MeshBuilder();
                for (int k = 0; k < 3; k++)
                {
                    float y = 17.6f + k * 1.4f, r = Mathf.Lerp(1.35f, 0.32f, y / H) + 0.05f;
                    mb.Box(foot + new Vector3(0, y, 0), new Vector3(r * 2f, 0.5f, r * 2f), 0);
                }
                meshes["CommsBands"] = bands = mb.Build("CommsBands");
            }
            Part(body, "Bands", bands, stripe);
            var light = Part(body, "Lamp", Cube(), lamp).transform;
            light.localPosition = foot + new Vector3(0, H + 0.15f, 0);
            light.localScale = new Vector3(0.38f, 0.3f, 0.38f);
            Prop("portable_generator", body, new Vector3(-2.6f, 0.14f, 2.5f), 30, 1.15f);
            Prop("utility_box_01", body, new Vector3(3.3f, 0.14f, -0.4f), -90, 1f);
            Prop("barrel_03", body, new Vector3(-3.1f, 0.14f, 3.3f), 10, 1.1f);
            var bags = Resources.Load<GameObject>("Prefabs/Sandbags");
            if (bags != null)
            {
                var o = Object.Instantiate(bags, body);
                o.transform.localPosition = new Vector3(-1.3f, 0.14f, 1.4f);
                o.transform.localScale = new Vector3(0.55f, 1f, 1f);
            }
            return light;
        }

        static Mesh cube;
        static Mesh Cube()
        {
            if (cube != null) return cube;
            var mb = new MeshBuilder();
            mb.Box(Vector3.zero, Vector3.one);
            return cube = mb.Build("Cube");
        }

        // ---- Motor Pool: an open steel hangar over two painted bays, a jeep in one, the add-on strip beside it ---

        static void Motor(Transform body, Transform root, SiteSpec spec)
        {
            float bx = spec.body - spec.w, half = spec.d, hw = spec.body - 0.6f;
            if (!meshes.TryGetValue("Motor", out Mesh m))
            {
                var mb = new MeshBuilder { metric = true };
                mb.Reserve(6);
                // Concrete floor, two yellow bay lines and a stop line at the back of each bay.
                mb.Box(new Vector3(bx, 0.08f, 0), new Vector3(hw * 2f + 0.6f, 0.16f, half * 2f - 0.3f), 0);
                foreach (float x in new[] { -5.2f, 0f, 5.2f }) mb.Box(new Vector3(bx + x, 0.17f, 0.4f), new Vector3(0.18f, 0.02f, 10.5f), 4);
                foreach (float x in new[] { -2.6f, 2.6f }) mb.Box(new Vector3(bx + x, 0.17f, -4.6f), new Vector3(3.2f, 0.02f, 0.3f), 4);
                // Steel portal frames: posts, rafters up to the ridge, a beam along each eave.
                const float eave = 5.2f, ridge = 7.0f;
                float[] frames = { -5.9f, -2.0f, 2.0f, 5.9f };
                foreach (float z in frames)
                {
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        mb.Box(new Vector3(bx + sx * hw, eave * 0.5f, z), new Vector3(0.32f, eave, 0.36f), 2);
                        Beam(mb, new Vector3(bx + sx * hw, eave, z), new Vector3(bx, ridge, z), 0.3f, 2);
                        // Knee brace.
                        Beam(mb, new Vector3(bx + sx * hw, eave - 1.2f, z), new Vector3(bx + sx * (hw - 1.4f), eave + 0.3f, z), 0.14f, 2);
                    }
                }
                foreach (float sx in new[] { -1f, 1f }) mb.Box(new Vector3(bx + sx * hw, eave, 0), new Vector3(0.26f, 0.3f, 12.2f), 2);
                // Corrugated roof over the back half only, two slopes with an overhang; the front half is bare frame
                // with purlins across it, so the bays and what stands in them show from above.
                float run = hw + 0.5f, rise = (ridge - eave) * run / hw, len = Mathf.Sqrt(run * run + rise * rise), ang = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
                foreach (float sx in new[] { -1f, 1f })
                {
                    mb.Box(new Vector3(bx + sx * run * 0.5f, ridge - rise * 0.5f + 0.22f, -3.2f), new Vector3(len, 0.1f, 7.2f), Quaternion.Euler(0, 0, -sx * ang), 1);
                    foreach (float f in new[] { 0.12f, 0.42f, 0.72f, 0.98f })
                        mb.Box(new Vector3(bx + sx * f * hw, ridge - (ridge - eave) * f + 0.2f, 3.3f), new Vector3(0.16f, 0.16f, 6.2f), 2);
                }
                mb.Box(new Vector3(bx, ridge + 0.3f, -3.2f), new Vector3(0.7f, 0.12f, 7.3f), 2);
                // A closed back wall to the eaves, a low block wall down the left, a fascia over the open front.
                mb.Box(new Vector3(bx, eave * 0.5f, -6.25f), new Vector3(hw * 2f, eave, 0.12f), 1);
                for (int k = 0; k < 6; k++)
                {
                    float a = -1f + k * 0.4f;
                    mb.Box(new Vector3(bx + a * hw * 0.5f, eave + (ridge - eave) * (1f - Mathf.Abs(a) * 0.5f) * 0.5f, -6.25f), new Vector3(hw * 0.4f + 0.02f, (ridge - eave) * (1f - Mathf.Abs(a) * 0.5f) + 0.02f, 0.12f), 1);
                }
                mb.Box(new Vector3(bx - hw - 0.05f, 0.75f, -0.6f), new Vector3(0.3f, 1.5f, 11f), 0);
                mb.Box(new Vector3(bx, eave - 0.35f, 6.15f), new Vector3(hw * 2f + 0.3f, 0.7f, 0.14f), 1);
                // Hazard stripes along the fascia, floodlights under it.
                for (int k = 0; k < 14; k++) mb.Box(new Vector3(bx - hw + 0.7f + k * 1.08f, eave - 0.35f, 6.24f), new Vector3(0.5f, 0.68f, 0.04f), Quaternion.Euler(0, 0, 35f), 4);
                foreach (float x in new[] { -4f, 4f }) mb.Box(new Vector3(bx + x, eave - 0.85f, 5.95f), new Vector3(0.7f, 0.3f, 0.4f), 5);
                // A workbench and shelving along the back wall, an engine hoist in the empty bay.
                mb.Box(new Vector3(bx + 2.6f, 0.95f, -5.7f), new Vector3(4.2f, 0.12f, 0.9f), 3);
                foreach (float x in new[] { 0.7f, 4.5f }) mb.Box(new Vector3(bx + x, 0.5f, -5.7f), new Vector3(0.1f, 0.9f, 0.8f), 2);
                for (int k = 0; k < 3; k++) mb.Box(new Vector3(bx - 5f, 0.6f + k * 0.8f, -5.75f), new Vector3(3.2f, 0.08f, 0.7f), 3);
                foreach (float x in new[] { -6.5f, -3.5f }) mb.Box(new Vector3(bx + x, 1.4f, -5.75f), new Vector3(0.08f, 2.6f, 0.7f), 2);
                Beam(mb, new Vector3(bx + 1.6f, 0.2f, -1.4f), new Vector3(bx + 2.4f, 3.3f, -1.4f), 0.14f, 2);
                Beam(mb, new Vector3(bx + 3.2f, 0.2f, -1.4f), new Vector3(bx + 2.4f, 3.3f, -1.4f), 0.14f, 2);
                Beam(mb, new Vector3(bx + 2.4f, 3.3f, -1.4f), new Vector3(bx + 2.4f, 3.0f, 0.6f), 0.12f, 2);
                mb.Box(new Vector3(bx + 2.4f, 2.4f, 0.6f), new Vector3(0.03f, 1.2f, 0.03f), 2);
                meshes["Motor"] = m = mb.Build("Motor");
            }
            Part(body, "Hangar", m,
                Surf("concrete_floor_worn_001", new Color(0.62f, 0.61f, 0.58f), 3f),
                Surf("corrugated_iron", new Color(0.62f, 0.64f, 0.64f), 1.6f),
                metal,
                Surf("weathered_planks", new Color(0.5f, 0.45f, 0.36f), 2f),
                paint, Mats.Unlit(new Color(1f, 0.92f, 0.7f), 1.4f));
            // A jeep in the left bay, nose out; tyres, drums and gas bottles round the walls.
            Prop("uaz_469", body, new Vector3(bx - 2.6f, 0.16f, 0.6f), 0, 1f);
            Prop("old_tyre", body, new Vector3(bx + 6.6f, 0.16f, -4.6f), 0, 1.1f);
            Prop("old_tyre", body, new Vector3(bx + 6.6f, 0.42f, -4.6f), 30, 1.1f);
            Prop("old_tyre", body, new Vector3(bx + 6.6f, 0.68f, -4.6f), 70, 1.1f);
            Prop("old_tyre", body, new Vector3(bx + 6.5f, 0.16f, -3.5f), 10, 1.1f);
            Prop("barrel_03", body, new Vector3(bx - 6.6f, 0.16f, 4.9f), 20, 1.1f);
            Prop("barrel_03", body, new Vector3(bx - 5.9f, 0.16f, 5.3f), 70, 1.1f);
            Prop("barrel_01", body, new Vector3(bx - 6.7f, 0.16f, 4.0f), 0, 1.1f);
            Prop("propane_tank", body, new Vector3(bx + 6.7f, 0.16f, 1.5f), 90, 1f);
            Prop("utility_box_01", body, new Vector3(bx - 1.0f, 0.16f, -5.9f), 0, 1f);
            Prop("wooden_military_crate", body, new Vector3(bx + 4.8f, 0.16f, -4.4f), 15, 1.15f);
            Prop("portable_generator", body, new Vector3(bx + 0.2f, 0.16f, -4.5f), 200, 1.1f);
            Strip(root, spec);
        }

        // ---- Helipad: a raised concrete pad, a yellow ring and a white H, lights round it, a windsock -----------

        static void Helipad(Transform body)
        {
            if (!meshes.TryGetValue("Helipad", out Mesh m))
            {
                var mb = new MeshBuilder { metric = true };
                mb.Reserve(6);
                // The pad, with a kerb round it and a step down on each side.
                mb.Box(new Vector3(0, 0.2f, 0), new Vector3(13.4f, 0.4f, 13.4f), 0);
                foreach (float s in new[] { -1f, 1f })
                {
                    mb.Box(new Vector3(s * 6.6f, 0.47f, 0), new Vector3(0.22f, 0.14f, 13.4f), 1);
                    mb.Box(new Vector3(0, 0.47f, s * 6.6f), new Vector3(13.4f, 0.14f, 0.22f), 1);
                }
                // A yellow ring and a white H.
                const int n = 28;
                for (int k = 0; k < n; k++)
                {
                    float a = k * 360f / n;
                    var q = Quaternion.Euler(0, a, 0);
                    mb.Box(q * new Vector3(0, 0.41f, 5.0f), new Vector3(2f * Mathf.PI * 5f / n + 0.05f, 0.02f, 0.4f), q, 2);
                }
                mb.Box(new Vector3(-1.3f, 0.41f, 0), new Vector3(0.75f, 0.02f, 4.6f), 3);
                mb.Box(new Vector3(1.3f, 0.41f, 0), new Vector3(0.75f, 0.02f, 4.6f), 3);
                mb.Box(new Vector3(0, 0.41f, 0), new Vector3(1.9f, 0.02f, 0.7f), 3);
                // Edge lights on short posts, eight round the pad.
                for (int k = 0; k < 8; k++)
                {
                    float a = k * 45f * Mathf.Deg2Rad;
                    Vector3 at = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 6.1f;
                    if (k % 2 == 1) at *= 1.15f;
                    mb.Box(at + new Vector3(0, 0.6f, 0), new Vector3(0.12f, 0.45f, 0.12f), 1);
                    mb.Box(at + new Vector3(0, 0.9f, 0), new Vector3(0.26f, 0.2f, 0.26f), 4);
                }
                // A windsock on a mast at one corner, the sock blown out in bands.
                Vector3 pole = new Vector3(-6.3f, 0, -6.3f);
                mb.Box(pole + new Vector3(0, 2.6f, 0), new Vector3(0.12f, 5.2f, 0.12f), 1);
                mb.Box(pole + new Vector3(0, 5.0f, 0.15f), new Vector3(0.7f, 0.06f, 0.06f), 1);
                for (int k = 0; k < 4; k++)
                {
                    float r = 0.38f - k * 0.06f;
                    mb.Box(pole + new Vector3(0.45f + k * 0.42f, 4.9f - k * 0.08f, 0.15f), new Vector3(0.42f, r * 2f, r * 2f), Quaternion.Euler(0, 0, -6f), k % 2 == 0 ? 5 : 3);
                }
                meshes["Helipad"] = m = mb.Build("Helipad");
            }
            Part(body, "Pad", m,
                Surf("concrete_floor_worn_001", new Color(0.6f, 0.6f, 0.58f), 4f),
                metal,
                Mats.Lit(new Color(0.85f, 0.66f, 0.15f), 0.2f),
                white, green,
                Mats.Lit(new Color(0.85f, 0.35f, 0.12f), 0.2f));
            // A fuel bowser and drums by one corner, a crate of rotor parts by another, sandbags on the windward side.
            Prop("propane_tank", body, new Vector3(5.6f, 0.4f, -6.0f), 0, 1.1f);
            Prop("barrel_03", body, new Vector3(6.3f, 0.4f, -4.9f), 20, 1.1f);
            Prop("barrel_03", body, new Vector3(5.6f, 0.4f, -4.7f), 70, 1.1f);
            Prop("old_military_crate", body, new Vector3(-5.8f, 0.4f, 5.6f), 10, 1.1f);
            Prop("weapons_case", body, new Vector3(-4.9f, 0.4f, 6.1f), 90, 1f);
        }

        // ---- scaffold: pipes round the body while it goes up -------------------------------------

        const float LiftH = 1.7f;

        static Transform Scaffold(Transform parent, SiteSpec spec, out Transform[] lifts)
        {
            return ScaffoldLifts(parent, "Scaffold" + spec.type, spec.body - spec.w, spec.body * MapGrid.Cell * 0.5f - 0.2f, spec.d - 0.2f, spec.height + 0.6f, out lifts);
        }

        // A pipe frame round the body in lifts of 1.7 m: the standards and ledgers of each lift, a brace in each bay of
        // the long sides, and boards 0.6 m wide all round the inside of the frame at the top of each lift (a working
        // deck at its edge, not a floor across the building). Each lift is its own part (one mesh, two materials) so
        // the frame can go up with the work.
        static Transform ScaffoldLifts(Transform parent, string key, float bx, float hw, float hd, float h, out Transform[] lifts)
        {
            var root = new GameObject("Scaffold").transform;
            root.SetParent(parent, false);
            int n = Mathf.Max(1, Mathf.CeilToInt((h - 0.2f) / LiftH));
            lifts = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                string k = key + "_" + i;
                if (!meshes.TryGetValue(k, out Mesh m)) meshes[k] = m = Lift(k, bx, hw, hd, h, i, n);
                lifts[i] = Part(root, "Scaffold", m, pipe, plank).transform;
            }
            return root;
        }

        static Mesh Lift(string key, float bx, float hw, float hd, float h, int i, int n)
        {
            var mb = new MeshBuilder();
            mb.Reserve(2);
            float y0 = i * LiftH, y1 = Mathf.Min(h, (i + 1) * LiftH), tall = y1 - y0;
            int nx = Mathf.Max(2, Mathf.RoundToInt(hw * 2f / 3.4f)), nz = Mathf.Max(2, Mathf.RoundToInt(hd * 2f / 3.4f));
            // Standards for this lift.
            for (int s = 0; s <= nx; s++)
                foreach (float z in new[] { -hd, hd })
                    mb.Box(new Vector3(bx - hw + s * hw * 2f / nx, y0 + tall * 0.5f, z), new Vector3(0.1f, tall, 0.1f));
            for (int s = 1; s < nz; s++)
                foreach (float x in new[] { -hw, hw })
                    mb.Box(new Vector3(bx + x, y0 + tall * 0.5f, -hd + s * hd * 2f / nz), new Vector3(0.1f, tall, 0.1f));
            // Ledgers round it at the top of the lift (and at the foot of the first).
            foreach (float y in i == 0 ? new[] { 0.3f, y1 } : new[] { y1 })
            {
                foreach (float z in new[] { -hd, hd }) mb.Box(new Vector3(bx, y, z), new Vector3(hw * 2f, 0.08f, 0.08f));
                foreach (float x in new[] { -hw, hw }) mb.Box(new Vector3(bx + x, y, 0), new Vector3(0.08f, 0.08f, hd * 2f));
            }
            // A brace in each bay of the long sides, alternating.
            float bay = hw * 2f / nx, len = Mathf.Sqrt(bay * bay + tall * tall), ang = Mathf.Atan2(tall, bay) * Mathf.Rad2Deg;
            for (int s = 0; s < nx; s++)
                foreach (float z in new[] { -hd, hd })
                    mb.Box(new Vector3(bx - hw + (s + 0.5f) * bay, y0 + tall * 0.5f, z), new Vector3(len, 0.06f, 0.06f), Quaternion.Euler(0, 0, ((s + i) % 2 == 0 ? ang : -ang)));
            // The deck at the top of the lift: boards round the inside of the frame, not on the last (a guard rail
            // there instead, at waist height).
            if (i < n - 1 || n == 1)
            {
                const float W = 0.6f;
                float y = y1 + 0.04f;
                foreach (float z in new[] { -hd + W * 0.5f, hd - W * 0.5f }) mb.Box(new Vector3(bx, y, z), new Vector3(hw * 2f, 0.05f, W), 1);
                foreach (float x in new[] { -hw + W * 0.5f, hw - W * 0.5f }) mb.Box(new Vector3(bx + x, y, 0), new Vector3(W, 0.05f, hd * 2f - W * 2f), 1);
            }
            else
            {
                foreach (float z in new[] { -hd, hd }) mb.Box(new Vector3(bx, y1 + 0.9f, z), new Vector3(hw * 2f, 0.06f, 0.06f));
                foreach (float x in new[] { -hw, hw }) mb.Box(new Vector3(bx + x, y1 + 0.9f, 0), new Vector3(0.06f, 0.06f, hd * 2f));
                for (int s = 0; s <= nx; s++)
                    foreach (float z in new[] { -hd, hd })
                        mb.Box(new Vector3(bx - hw + s * hw * 2f / nx, y1 + 0.45f, z), new Vector3(0.08f, 0.9f, 0.08f));
            }
            return mb.Build(key);
        }
    }
}
