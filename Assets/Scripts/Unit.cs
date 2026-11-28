using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    public enum UnitType { Rifle, Flamer, Humvee }

    // One soldier or vehicle under the player's command. Moves along grid paths, picks its own
    // targets and fires whenever something is in range and in sight.
    public class Unit : MonoBehaviour
    {
        public UnitType type;
        public float hp, maxHp, speed, range, radius;
        public bool selected, dead;
        public Unit nextInCell;

        Game game;
        List<Vector3> path = new List<Vector3>();
        int pathI;
        Transform body, turret, barRoot, barFill;
        SoldierActor actor;
        GameObject ring;
        Vector3 muzzleLocal;
        float cd, yaw, aimYaw, flameTick, bobT, barShow, combat;
        int burst;
        bool firing;

        public bool Moving { get { return pathI < path.Count; } }

        public void Init(Game g, UnitType t)
        {
            game = g;
            type = t;
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            string prefabName = t == UnitType.Rifle ? "Prefabs/Soldier" : t == UnitType.Flamer ? "Prefabs/Flamer" : "Prefabs/Truck";
            if (t != UnitType.Humvee) actor = SoldierActor.Create(body, t == UnitType.Flamer);
            var prefab = actor != null ? null : Resources.Load<GameObject>(prefabName);
            MeshFilter mf = null;
            MeshRenderer mr = null;
            if (prefab != null)
            {
                var model = Instantiate(prefab, body);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
            }
            else if (actor == null)
            {
                mf = body.gameObject.AddComponent<MeshFilter>();
                mr = body.gameObject.AddComponent<MeshRenderer>();
            }
            float height = 1.8f;
            switch (t)
            {
                case UnitType.Rifle:
                    maxHp = 100; speed = 4.4f; range = 25f; radius = 0.45f;
                    if (mf != null)
                    {
                        mf.sharedMesh = game.meshRifle;
                        mr.sharedMaterials = new[] { Mats.Lit(Palette.Uniform, 0.05f), Mats.Lit(Palette.Gear, 0.2f), Mats.Lit(Palette.Skin, 0.2f) };
                    }
                    muzzleLocal = new Vector3(0.12f, 1.32f, 1.1f);
                    break;
                case UnitType.Flamer:
                    maxHp = 140; speed = 3.9f; range = 10.5f; radius = 0.45f;
                    if (mf != null)
                    {
                        mf.sharedMesh = game.meshFlamer;
                        mr.sharedMaterials = new[] { Mats.Lit(Palette.Uniform, 0.05f), Mats.Lit(Palette.Gear, 0.2f), Mats.Lit(Palette.Skin, 0.2f) };
                    }
                    muzzleLocal = new Vector3(0.12f, 1.32f, 1.3f);
                    break;
                case UnitType.Humvee:
                    maxHp = 750; speed = 8.5f; range = 31f; radius = 2.0f;
                    height = 2.7f;
                    if (mf != null)
                    {
                        mf.sharedMesh = game.meshHumvee;
                        mr.sharedMaterials = new[] { Mats.Lit(Palette.VehicleTan, 0.15f), Mats.Lit(Palette.Gear, 0.3f) };
                        turret = new GameObject("Turret").transform;
                        turret.SetParent(transform, false);
                        turret.localPosition = new Vector3(0, 2.1f, -0.3f);
                        turret.gameObject.AddComponent<MeshFilter>().sharedMesh = game.meshTurret;
                        turret.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(Palette.Gear, 0.3f);
                        muzzleLocal = new Vector3(0, 0.3f, 1.35f);
                    }
                    else muzzleLocal = new Vector3(0, 2.75f, 0.2f);
                    break;
            }
            hp = maxHp;

            ring = new GameObject("Ring");
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0, 0.07f, 0);
            ring.AddComponent<MeshFilter>().sharedMesh = MeshGen.Ring(radius + 0.28f, radius + 0.36f);
            var rr = ring.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Mats.Unlit(Palette.Accent, 1.6f);
            rr.shadowCastingMode = ShadowCastingMode.Off;
            ring.SetActive(false);

            barRoot = new GameObject("Bar").transform;
            barRoot.SetParent(transform, false);
            barRoot.localPosition = new Vector3(0, height + 0.5f, 0);
            float bw = t == UnitType.Humvee ? 1.8f : 0.7f;
            MakeBar("Back", Mats.Unlit(Palette.Shadow), new Vector3(bw + 0.06f, 0.12f, 0.02f), 0.01f);
            barFill = MakeBar("Fill", Mats.Unlit(Palette.Good, 1.3f), new Vector3(bw, 0.07f, 0.02f), 0f);
            barRoot.gameObject.SetActive(false);
            yaw = aimYaw = transform.eulerAngles.y;
        }

        Transform MakeBar(string n, Material m, Vector3 scale, float z)
        {
            var go = new GameObject(n);
            go.transform.SetParent(barRoot, false);
            go.transform.localScale = scale;
            go.transform.localPosition = new Vector3(0, 0, z);
            go.AddComponent<MeshFilter>().sharedMesh = game.meshCube;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        public void SetSelected(bool on)
        {
            selected = on;
            ring.SetActive(on && !dead);
        }

        public void MoveTo(Vector3 dest)
        {
            path = game.grid.FindPath(transform.position, dest);
            pathI = 0;
        }

        public void Damage(float d)
        {
            if (dead) return;
            hp -= d;
            barShow = 4f;
            if (hp > 0) return;
            dead = true;
            ring.SetActive(false);
            barRoot.gameObject.SetActive(false);
            Vector3 p = transform.position;
            if (type == UnitType.Humvee)
            {
                game.fx.Explosion(p + Vector3.up, 5f);
                var wreck = Mats.Lit(Palette.Scorch, 0.1f);
                foreach (var r in GetComponentsInChildren<MeshRenderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++) arr[i] = wreck;
                    r.sharedMaterials = arr;
                }
            }
            else
            {
                game.fx.Blood(p + Vector3.up);
                game.horde.AddBlood(p.x, p.z, 1.5f);
                if (actor != null) actor.Die();
                else
                {
                    body.localRotation = Quaternion.Euler(-88, 0, Random.Range(-30f, 30f));
                    body.localPosition = new Vector3(0, 0.16f, 0);
                }
                game.sfx.Play(game.sfx.death, p, 0.8f, Random.Range(0.9f, 1.1f));
                game.sfx.Loss();
            }
            game.OnUnitDied(this);
        }

        public void Tick(float dt)
        {
            var grid = game.grid;
            Vector3 p = transform.position;
            Vector3 old = p;
            float wantYaw = yaw;
            bool moving = false;

            if (pathI < path.Count)
            {
                Vector3 t = path[pathI];
                float dx = t.x - p.x, dz = t.z - p.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                float reach = type == UnitType.Humvee ? 1.0f : 0.3f;
                if (d < reach) pathI++;
                else
                {
                    float step = Mathf.Min(d, speed * dt);
                    p.x += dx / d * step;
                    p.z += dz / d * step;
                    wantYaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                    moving = true;
                }
            }

            var units = game.units;
            for (int i = 0; i < units.Count; i++)
            {
                var o = units[i];
                if (o == this || o.dead) continue;
                Vector3 op = o.transform.position;
                float dx = p.x - op.x, dz = p.z - op.z;
                float min = radius + o.radius + 0.15f;
                float d2 = dx * dx + dz * dz;
                if (d2 >= min * min) continue;
                float d = Mathf.Sqrt(d2);
                if (d < 0.001f) { dx = Random.value - 0.5f; dz = Random.value - 0.5f; d = 0.5f; }
                float push = (min - d) * (moving ? 2f : 5f) * dt;
                if (type == UnitType.Humvee && o.type != UnitType.Humvee) push *= 0.15f;
                p.x += dx / d * push;
                p.z += dz / d * push;
            }

            if (!grid.WalkableWorld(p.x, p.z))
            {
                if (grid.WalkableWorld(old.x, old.z)) p = old;
                else
                {
                    int c = grid.NearestOpen(MapGrid.CX(p.x), MapGrid.CY(p.z));
                    if (c >= 0) p = Vector3.MoveTowards(p, MapGrid.Center(c), 6f * dt);
                }
            }
            transform.position = p;

            cd -= dt;
            firing = false;
            var horde = game.horde;
            if (type == UnitType.Flamer)
            {
                flameTick -= dt;
                int t = horde.FindNearest(p.x, p.z, range, true);
                if (t >= 0)
                {
                    firing = true;
                    float dx = horde.px[t] - p.x, dz = horde.pz[t] - p.z;
                    float d = Mathf.Max(0.01f, Mathf.Sqrt(dx * dx + dz * dz));
                    dx /= d;
                    dz /= d;
                    aimYaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                    if (!moving) wantYaw = aimYaw;
                    Vector3 dir = new Vector3(dx, 0, dz);
                    Vector3 muzzle = actor != null ? actor.Muzzle : p + Quaternion.Euler(0, aimYaw, 0) * muzzleLocal;
                    game.fx.FlameJet(muzzle, dir, dt);
                    if (flameTick <= 0)
                    {
                        flameTick = 0.1f;
                        horde.DamageCone(p.x, p.z, dx, dz, range + 1.5f, 0.9f, 9f, 3f);
                        game.fx.Glow(muzzle + dir * 4f, Palette.Fire, 26f, 15f, 0.16f);
                    }
                    game.sfx.flameHeat = 1f;
                }
            }
            else if (cd <= 0)
            {
                int t = horde.FindNearest(p.x, p.z, range, true);
                if (t < 0) cd = 0.12f + Random.value * 0.08f;
                else
                {
                    firing = true;
                    Vector3 tp = new Vector3(horde.px[t], 1.15f, horde.pz[t]);
                    aimYaw = Mathf.Atan2(tp.x - p.x, tp.z - p.z) * Mathf.Rad2Deg;
                    Vector3 muzzle;
                    if (type == UnitType.Humvee)
                    {
                        if (turret != null)
                        {
                            turret.rotation = Quaternion.Euler(0, aimYaw, 0);
                            muzzle = turret.TransformPoint(muzzleLocal);
                        }
                        else muzzle = transform.TransformPoint(muzzleLocal);
                        cd = 0.085f;
                        horde.Damage(t, 22f);
                        game.sfx.Play(game.sfx.mg, p, 0.32f, Random.Range(0.92f, 1.08f), 0.07f);
                    }
                    else
                    {
                        if (!moving) wantYaw = aimYaw;
                        muzzle = actor != null ? actor.Muzzle : p + Quaternion.Euler(0, aimYaw, 0) * muzzleLocal;
                        if (actor != null) actor.Kick();
                        burst++;
                        if (burst >= 3) { burst = 0; cd = Random.Range(0.4f, 0.75f); }
                        else cd = 0.1f;
                        if (Random.value < 0.88f) horde.Damage(t, 14f);
                        else tp += new Vector3(Random.Range(-1f, 1f), -1f, Random.Range(-1f, 1f));
                        game.sfx.Play(game.sfx.shot, p, 0.3f, Random.Range(0.92f, 1.1f), 0.06f);
                    }
                    game.fx.Tracer(muzzle, tp);
                    game.fx.Muzzle(muzzle, type == UnitType.Humvee ? 0.5f : 0.32f);
                }
            }

            yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, (type == UnitType.Humvee ? 150f : 540f) * dt);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (firing) combat = 1.1f;
            combat -= dt;
            if (actor != null)
            {
                if (moving) actor.Move("run", speed);
                else actor.Play(combat > 0 ? "aim" : "idle", 0.2f);
            }
            else if (type != UnitType.Humvee)
            {
                bobT += dt * (moving ? 11f : 1.6f);
                body.localPosition = new Vector3(0, moving ? Mathf.Abs(Mathf.Sin(bobT)) * 0.07f : Mathf.Sin(bobT) * 0.012f, 0);
                body.localRotation = Quaternion.Euler(moving ? 7f : 0f, 0, 0);
            }

            barShow -= dt;
            bool show = selected || barShow > 0;
            if (barRoot.gameObject.activeSelf != show) barRoot.gameObject.SetActive(show);
            if (show)
            {
                barRoot.rotation = game.cam.transform.rotation;
                float f = Mathf.Clamp01(hp / maxHp);
                Vector3 s = barFill.localScale;
                float full = type == UnitType.Humvee ? 1.8f : 0.7f;
                s.x = full * f;
                barFill.localScale = s;
                barFill.localPosition = new Vector3(-(full - s.x) * 0.5f, 0, 0);
            }
        }
    }
}
