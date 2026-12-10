using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // How the gun truck is drawn: the one Truck model split into a body, the roof gun on its ring, and four wheels;
    // a gunner standing in the hatch; wheels that roll with the distance drawn and steer into turns; a body that
    // squats when it pulls away, dives when it brakes and leans out of turns; exhaust at the tail.
    // All of it is presentation: it reads where the unit is drawn and what the tick left (its gun's turn, its
    // ammunition, whether it is fighting) and writes only its own transforms and effects.
    public class TruckRig
    {
        // Measured from Assets/Models/Truck.fbx as the prefab places it: wheels of radius 0.535 m at x +-0.90,
        // y 0.537, z -1.59 (rear) and 1.80 (front); the hatch ring at z -0.35 on a roof at y 2.35; the gun on its
        // pedestal just ahead of it.
        static readonly Vector3[] WheelGuess =
        {
            new Vector3(-0.9f, 0.537f, 1.796f), new Vector3(0.9f, 0.537f, 1.796f),
            new Vector3(-0.9f, 0.537f, -1.59f), new Vector3(0.9f, 0.537f, -1.59f)
        };
        const float WheelReach = 0.56f, Axle = 0.55f;
        static readonly Vector3 Tailpipe = new Vector3(-0.78f, 0.42f, -2.72f);

        static Mesh bodyMesh, gunMesh;
        static Mesh[] wheelMeshes;
        static Vector3[] wheelAt;
        static float wheelRadius = 0.535f;

        public Transform turret;
        readonly Transform view, body, wheels;
        readonly Transform[] wheel = new Transform[4];
        SoldierActor gunner;

        Vector3 lastPos, outWorld;
        float lastYaw, speed, accel, yawRate, spin, steer, pitch, pitchV, roll, rollV, smokeT, idleSmokeT;
        bool has, wrecked;
        int lastAmmo = int.MinValue;

        TruckRig(Transform view, Transform body)
        {
            this.view = view;
            this.body = body;
            wheels = new GameObject("Wheels").transform;
            wheels.SetParent(view, false);
        }

        // Builds the truck under body (which tilts) and its wheels under view (which does not). turretAt is the
        // simulation's ring point, where the gun pivot goes.
        public static TruckRig Create(Transform view, Transform body, Vector3 turretAt)
        {
            var prefab = Resources.Load<GameObject>("Prefabs/Truck");
            if (prefab == null) return null;
            var truck = Object.Instantiate(prefab, body).transform;
            var model = truck.Find("Model");
            var mf = model != null ? model.GetComponent<MeshFilter>() : null;
            var mr = model != null ? model.GetComponent<MeshRenderer>() : null;
            // Only what the old turret split needed decides whether there is a turret (the fight reads `turret != null`
            // through Unit.GunAt; see the report): a missing renderer is drawn with no materials instead of failing.
            if (mf == null || mf.sharedMesh == null) return null;
            if (bodyMesh == null) Split(mf.sharedMesh, Matrix4x4.TRS(model.localPosition, model.localRotation, model.localScale));
            var r = new TruckRig(view, body);
            mf.sharedMesh = bodyMesh;
            var mats = mr != null ? mr.sharedMaterials : new Material[0];

            r.turret = new GameObject("Turret").transform;
            r.turret.SetParent(truck, false);
            r.turret.localPosition = turretAt;
            Part(r.turret, model, turretAt, gunMesh, mats, "Gun");

            if (wheelMeshes != null)
                for (int i = 0; i < 4; i++)
                {
                    var w = new GameObject("Wheel" + i).transform;
                    w.SetParent(r.wheels, false);
                    w.localPosition = wheelAt[i];
                    Part(w, model, wheelAt[i], wheelMeshes[i], mats, "Tyre");
                    r.wheel[i] = w;
                }

            // The gunner stands in the ring behind the gun, hands at its grips, cut off at the hips by the roof.
            r.gunner = Bench.Blind ? null : SoldierActor.Create(r.turret, UnitSpec.Of(UnitType.Gunner), true);
            if (r.gunner != null)
            {
                r.gunner.transform.localPosition = new Vector3(0f, -0.85f, -0.5f);
                r.gunner.Play("aim", 0f);
            }
            return r;
        }

        // A piece of the model hung from a pivot at `at` (truck space), drawn exactly where it was in the model.
        static void Part(Transform pivot, Transform model, Vector3 at, Mesh mesh, Material[] mats, string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(pivot, false);
            g.localPosition = model.localPosition - at;
            g.localRotation = model.localRotation;
            g.localScale = model.localScale;
            g.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.gameObject.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }

        // Once for every truck: the gun is what stands above the roof over the ring; a wheel is every triangle within
        // a wheel's reach of its hub, on its side. If the wheels do not come out whole, they stay in the body.
        static void Split(Mesh m, Matrix4x4 M)
        {
            var v = m.vertices;
            var tris = m.triangles;
            var w = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) w[i] = M.MultiplyPoint3x4(v[i]);
            var bodyT = new List<int>();
            var gunT = new List<int>();
            var wheelT = new List<int>[4];
            for (int k = 0; k < 4; k++) wheelT[k] = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = w[tris[i]], b = w[tris[i + 1]], c = w[tris[i + 2]];
                Vector3 mid = (a + b + c) / 3f;
                List<int> to = bodyT;
                if (mid.y > 2.36f && Mathf.Abs(mid.x) < 1.0f && mid.z > -1.3f && mid.z < 1.3f) to = gunT;
                else
                    for (int k = 0; k < 4; k++)
                        if (OnWheel(a, WheelGuess[k]) && OnWheel(b, WheelGuess[k]) && OnWheel(c, WheelGuess[k])) { to = wheelT[k]; break; }
                to.Add(tris[i]); to.Add(tris[i + 1]); to.Add(tris[i + 2]);
            }
            bool whole = true;
            for (int k = 0; k < 4; k++) whole &= wheelT[k].Count >= 300;
            if (!whole)
            {
                for (int k = 0; k < 4; k++) bodyT.AddRange(wheelT[k]);
            }
            else
            {
                wheelMeshes = new Mesh[4];
                wheelAt = new Vector3[4];
                float rad = 0f;
                for (int k = 0; k < 4; k++)
                {
                    // The hub is the middle of what was found, which also corrects the measured guess.
                    var bb = new Bounds(w[wheelT[k][0]], Vector3.zero);
                    foreach (int t in wheelT[k]) bb.Encapsulate(w[t]);
                    wheelAt[k] = bb.center;
                    rad += bb.extents.y * 0.25f;
                    wheelMeshes[k] = Subset(m, wheelT[k], "TruckWheel" + k);
                }
                wheelRadius = Mathf.Clamp(rad, 0.35f, 0.8f);
            }
            bodyMesh = Subset(m, bodyT, "TruckBody");
            gunMesh = Subset(m, gunT, "TruckGun");
        }

        static bool OnWheel(Vector3 p, Vector3 hub)
        {
            if (Mathf.Sign(p.x) != Mathf.Sign(hub.x) || Mathf.Abs(p.x) < 0.6f) return false;
            float dy = p.y - hub.y, dz = p.z - hub.z;
            return dy * dy + dz * dz < WheelReach * WheelReach;
        }

        // A mesh of only these triangles and the vertices they use.
        static Mesh Subset(Mesh src, List<int> tris, string name)
        {
            var map = new Dictionary<int, int>();
            var idx = new int[tris.Count];
            var order = new List<int>();
            for (int i = 0; i < tris.Count; i++)
            {
                if (!map.TryGetValue(tris[i], out int j)) { j = order.Count; map[tris[i]] = j; order.Add(tris[i]); }
                idx[i] = j;
            }
            var m = new Mesh { name = name };
            if (order.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            var sv = src.vertices;
            var nv = new Vector3[order.Count];
            for (int i = 0; i < order.Count; i++) nv[i] = sv[order[i]];
            m.vertices = nv;
            var sn = src.normals;
            if (sn != null && sn.Length == sv.Length)
            {
                var nn = new Vector3[order.Count];
                for (int i = 0; i < order.Count; i++) nn[i] = sn[order[i]];
                m.normals = nn;
            }
            var st = src.tangents;
            if (st != null && st.Length == sv.Length)
            {
                var nt = new Vector4[order.Count];
                for (int i = 0; i < order.Count; i++) nt[i] = st[order[i]];
                m.tangents = nt;
            }
            var sc = src.colors32;
            if (sc != null && sc.Length == sv.Length)
            {
                var nc = new Color32[order.Count];
                for (int i = 0; i < order.Count; i++) nc[i] = sc[order[i]];
                m.colors32 = nc;
            }
            var uvs = new List<Vector2>();
            for (int ch = 0; ch < 2; ch++)
            {
                src.GetUVs(ch, uvs);
                if (uvs.Count != sv.Length) continue;
                var nu = new List<Vector2>(order.Count);
                for (int i = 0; i < order.Count; i++) nu.Add(uvs[order[i]]);
                m.SetUVs(ch, nu);
            }
            m.SetTriangles(idx, 0);
            m.RecalculateBounds();
            return m;
        }

        // Coming out of a door: drawn this far (world axes) from where the unit is; the caller closes it to nothing.
        public void Out(Vector3 world) { outWorld = world; }

        // Burnt out: nobody in the hatch, nothing from the exhaust.
        public void Wreck()
        {
            wrecked = true;
            if (gunner != null) gunner.gameObject.SetActive(false);
        }

        // Every frame, after the unit's view has been placed. turretYaw is the gun's drawn heading in the world.
        public void Draw(float turretYaw, bool fighting, int ammo, Fx fx)
        {
            if (wrecked) return;
            float dt = Time.deltaTime;
            Vector3 p = view.position;
            float yaw = view.eulerAngles.y;
            if (dt > 0f)
            {
                Vector3 d = p - lastPos;
                d.y = 0;
                // A jump (placed somewhere) is not a drive.
                if (!has || d.sqrMagnitude > 16f) d = Vector3.zero;
                float fwd = Vector3.Dot(d, view.forward);
                float v = fwd / dt;
                float k = 1f - Mathf.Exp(-dt * 10f);
                float was = speed;
                speed = Mathf.Lerp(speed, v, k);
                accel = Mathf.Lerp(accel, (speed - was) / dt, 1f - Mathf.Exp(-dt * 6f));
                float turn = has ? Mathf.DeltaAngle(lastYaw, yaw) / dt : 0f;
                yawRate = Mathf.Lerp(yawRate, turn, k);
                // Wheels roll the distance drawn; the front pair steer into the turn.
                spin = Mathf.Repeat(spin + fwd / wheelRadius * Mathf.Rad2Deg, 360f);
                float steerWant = Mathf.Abs(speed) > 0.5f ? Mathf.Clamp(yawRate * 0.3f, -28f, 28f) : steer;
                steer = Mathf.MoveTowards(steer, steerWant, dt * 90f);
                // The body on its springs: squat pulling away, dive braking, lean out of a turn. At most 3 degrees.
                float pitchWant = Mathf.Clamp(-accel * 0.55f, -3f, 3f);
                float rollWant = Mathf.Clamp(speed * yawRate * Mathf.Deg2Rad * 0.45f, -3f, 3f);
                pitchV += ((pitchWant - pitch) * 70f - pitchV * 8f) * dt;
                rollV += ((rollWant - roll) * 70f - rollV * 8f) * dt;
                pitch = Mathf.Clamp(pitch + pitchV * dt, -3f, 3f);
                roll = Mathf.Clamp(roll + rollV * dt, -3f, 3f);
                Exhaust(dt, fx);
            }
            lastPos = p;
            lastYaw = yaw;
            has = true;

            var tilt = Quaternion.Euler(pitch, 0, roll);
            Vector3 pivot = new Vector3(0, Axle, 0);
            Vector3 off = outWorld.sqrMagnitude > 0 ? Quaternion.Inverse(view.rotation) * outWorld : Vector3.zero;
            body.localRotation = tilt;
            body.localPosition = off + pivot - tilt * pivot;
            wheels.localPosition = off;
            for (int i = 0; i < 4; i++)
                if (wheel[i] != null) wheel[i].localRotation = Quaternion.Euler(0, i < 2 ? steer : 0f, 0) * Quaternion.Euler(spin, 0, 0);
            if (turret != null) turret.rotation = body.rotation * Quaternion.Euler(0, Mathf.DeltaAngle(yaw, turretYaw), 0);

            if (gunner == null) return;
            // The gunner leans into his gun when it fires and stands easy when there is nothing about.
            if (lastAmmo != int.MinValue && ammo < lastAmmo) gunner.Kick();
            lastAmmo = ammo;
            if (fighting || Mathf.Abs(speed) > 1f) gunner.Play("aim", 0.3f);
            else gunner.Play("aim", 0.5f, 0.5f);
        }

        void Exhaust(float dt, Fx fx)
        {
            if (fx == null) return;
            Vector3 pipe = body.TransformPoint(Tailpipe);
            bool moving = Mathf.Abs(speed) > 0.6f, pulling = accel > 2.5f;
            smokeT -= dt;
            idleSmokeT -= dt;
            if (moving || pulling)
            {
                if (smokeT > 0f) return;
                // Pulling away: heavier puffs, closer together.
                smokeT = pulling ? 0.18f : 0.25f;
                if (pulling) fx.Exhaust(pipe, Random.Range(0.8f, 1.1f), Random.Range(1.1f, 1.5f));
                else fx.Exhaust(pipe, Random.Range(0.45f, 0.65f), Random.Range(0.7f, 1f));
            }
            else if (idleSmokeT <= 0f)
            {
                // Idling: a thin wisp now and then.
                idleSmokeT = Random.Range(1.2f, 2f);
                fx.Exhaust(pipe, 0.35f, 0.8f);
            }
        }
    }
}
