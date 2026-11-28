using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horde
{
    // One soldier or vehicle under the player's command. Moves along grid paths, picks its own targets,
    // fires, reloads, and can be ordered into a building, where it climbs to the roof and fights from there.
    public class Unit : MonoBehaviour
    {
        enum Post { None, Walking, Inside, Roof, Leaving }

        public UnitType type;
        public UnitSpec spec;
        public float hp, maxHp, speed, range, radius;
        public bool selected, dead;
        public Unit nextInCell;
        public Building house;

        Game game;
        List<Vector3> path = new List<Vector3>();
        int pathI, ammo, postSlot;
        Transform body, barRoot, barFill;
        SoldierActor actor;
        GameObject ring;
        Vector3 muzzleLocal, doorPos, leaveTo;
        float cd, yaw, aimYaw, flameTick, barShow, combat, reloading, postT, throwCd, throwT, holdYaw = float.NaN, recheck, ram;
        Vector3 throwAt;
        bool firing, leaving;
        Post post;

        public bool Moving { get { return pathI < path.Count; } }
        // Out of reach of anything on the ground.
        public bool Sheltered { get { return post == Post.Inside || post == Post.Roof || post == Post.Leaving; } }
        public bool OnRoof { get { return post == Post.Roof; } }
        public bool Infantry { get { return type != UnitType.Humvee; } }

        public void Init(Game g, UnitType t)
        {
            game = g;
            type = t;
            spec = UnitSpec.Of(t);
            hp = maxHp = spec.hp;
            speed = spec.speed;
            range = spec.range;
            radius = spec.radius;
            ammo = spec.magazine;
            throwCd = Random.Range(1f, 3f);
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            float height = 1.8f;
            if (Infantry) actor = SoldierActor.Create(body, spec);
            else
            {
                var prefab = Resources.Load<GameObject>("Prefabs/Truck");
                if (prefab != null) Instantiate(prefab, body);
                muzzleLocal = new Vector3(0, 2.75f, 0.2f);
                height = 2.7f;
            }

            ring = new GameObject("Ring");
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0, 0.07f, 0);
            ring.AddComponent<MeshFilter>().sharedMesh = MeshGen.Ring(radius + 0.2f, radius + 0.26f);
            var rr = ring.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Mats.Unlit(Palette.Good, 1.1f);
            rr.shadowCastingMode = ShadowCastingMode.Off;
            ring.SetActive(false);

            barRoot = new GameObject("Bar").transform;
            barRoot.SetParent(transform, false);
            barRoot.localPosition = new Vector3(0, height + 0.5f, 0);
            MakeBar("Back", Mats.Unlit(Palette.Shadow), new Vector3(Full + 0.06f, 0.1f, 0.02f), 0.01f);
            barFill = MakeBar("Fill", Mats.Unlit(Palette.Good, 1.1f), new Vector3(Full, 0.06f, 0.02f), 0f);
            barRoot.gameObject.SetActive(false);
            yaw = aimYaw = transform.eulerAngles.y;
        }

        float Full { get { return Infantry ? 0.7f : 1.8f; } }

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
            ring.SetActive(on && !dead && post != Post.Inside && post != Post.Leaving);
        }

        // ---- orders ----------------------------------------------------------------------------

        public void MoveTo(Vector3 dest, float faceYaw = float.NaN)
        {
            holdYaw = faceYaw;
            if (post == Post.Roof || post == Post.Inside)
            {
                leaveTo = dest;
                post = Post.Leaving;
                postT = 0.8f + (post == Post.Inside ? 0 : house.height * 0.06f);
                Show(false);
                return;
            }
            if (post == Post.Leaving) { leaveTo = dest; return; }
            LeaveHouse();
            path = game.grid.FindPath(transform.position, dest);
            pathI = 0;
        }

        // Walk to the building's door, go in, climb, and come out on the roof.
        public bool Garrison(Building b)
        {
            if (!Infantry || dead || b == null || b.destroyed) return false;
            if (house == b && post != Post.None) return true;
            if (Sheltered || b.garrison.Count >= Building.MaxGarrison) return false;
            if (!game.DoorOf(b, transform.position, out Vector3 door)) return false;
            LeaveHouse();
            house = b;
            b.garrison.Add(this);
            doorPos = door;
            post = Post.Walking;
            holdYaw = float.NaN;
            path = game.grid.FindPath(transform.position, door);
            pathI = 0;
            return true;
        }

        void LeaveHouse()
        {
            if (house != null) house.garrison.Remove(this);
            house = null;
            post = Post.None;
        }

        void Show(bool on)
        {
            body.gameObject.SetActive(on);
            ring.SetActive(on && selected && !dead);
        }

        // Thrown out (the door gave way, or the building is coming down): back on the street at the door.
        public void Evict(float hurt)
        {
            if (house == null) return;
            bool wasIn = Sheltered;
            Vector3 d = doorPos;
            LeaveHouse();
            if (wasIn)
            {
                transform.position = d;
                Show(true);
            }
            path.Clear();
            pathI = 0;
            if (hurt > 0) Damage(hurt);
        }

        public void Damage(float d)
        {
            if (dead) return;
            hp -= d;
            barShow = 4f;
            if (hp > 0) return;
            dead = true;
            Vector3 p = transform.position;
            bool hidden = post == Post.Inside || post == Post.Leaving;
            if (house != null) house.garrison.Remove(this);
            house = null;
            ring.SetActive(false);
            barRoot.gameObject.SetActive(false);
            if (!Infantry)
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
            else if (!hidden)
            {
                game.fx.Blood(p + Vector3.up);
                if (p.y < 0.5f) game.horde.AddBlood(p.x, p.z, 1.5f);
                if (actor != null) actor.Die();
                game.sfx.Play(game.sfx.death, p, 0.8f, Random.Range(0.9f, 1.1f));
                game.sfx.Loss();
            }
            game.OnUnitDied(this);
        }

        // ---- every step ------------------------------------------------------------------------

        public void Tick(float dt)
        {
            if (post == Post.Inside || post == Post.Leaving)
            {
                postT -= dt;
                if (postT > 0) { Bar(dt); return; }
                if (post == Post.Inside)
                {
                    if (house == null || house.destroyed) { Evict(0); return; }
                    post = Post.Roof;
                    postSlot = house.garrison.IndexOf(this);
                    transform.position = RoofPoint(Vector3.forward);
                    recheck = 0;
                    Show(true);
                }
                else
                {
                    transform.position = doorPos;
                    Vector3 go = leaveTo;
                    LeaveHouse();
                    Show(true);
                    MoveTo(go, holdYaw);
                }
                return;
            }
            if (post == Post.Roof) TickRoof(dt);
            else TickStreet(dt);
            Bar(dt);
        }

        // Places along the parapet on the side that faces the threat.
        Vector3 RoofPoint(Vector3 toward)
        {
            float hw = house.width * 0.5f - 0.75f, hd = house.depth * 0.5f - 0.75f;
            bool alongX = Mathf.Abs(toward.z) * hw > Mathf.Abs(toward.x) * hd;
            int n = Mathf.Max(1, house.garrison.Count);
            float off = (postSlot - (n - 1) * 0.5f) * 1.7f;
            Vector3 p = alongX
                ? new Vector3(Mathf.Clamp(toward.x * hd + off, -hw, hw), 0, Mathf.Sign(toward.z) * hd)
                : new Vector3(Mathf.Sign(toward.x) * hw, 0, Mathf.Clamp(toward.z * hw + off, -hd, hd));
            p += house.center;
            p.y = house.height + 0.02f;
            return p;
        }

        Vector3 roofGoal;

        void TickRoof(float dt)
        {
            if (house == null || house.destroyed) { Evict(40f); return; }
            Vector3 p = transform.position;
            float reach = range * 1.3f;
            recheck -= dt;
            if (recheck <= 0)
            {
                recheck = 1.2f + Random.value;
                postSlot = house.garrison.IndexOf(this);
                int far = game.horde.FindNearest(house.center.x, house.center.z, reach + 10f, false);
                Vector3 toward = far >= 0 ? new Vector3(game.horde.px[far] - house.center.x, 0, game.horde.pz[far] - house.center.z).normalized : Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                if (far < 0 && roofGoal == Vector3.zero) toward = (house.center - game.hq.pos).normalized;
                roofGoal = RoofPoint(toward);
            }
            Vector3 d = roofGoal - p;
            d.y = 0;
            bool moving = d.sqrMagnitude > 0.16f;
            float want = yaw;
            if (moving)
            {
                p += d.normalized * Mathf.Min(d.magnitude, 3.4f * dt);
                p.y = house.height + 0.02f;
                transform.position = p;
                want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
            cd -= dt;
            firing = false;
            if (!moving) Fight(dt, p, reach, ref want);
            Pose(dt, moving, want, 3.4f, "kneel");
        }

        void TickStreet(float dt)
        {
            var grid = game.grid;
            Vector3 p = transform.position, old = p;
            float wantYaw = yaw;
            bool moving = false;
            if (pathI < path.Count)
            {
                Vector3 t = path[pathI];
                float dx = t.x - p.x, dz = t.z - p.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < (Infantry ? 0.3f : 1.0f)) pathI++;
                else
                {
                    float step = Mathf.Min(d, speed * dt);
                    p.x += dx / d * step;
                    p.z += dz / d * step;
                    wantYaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                    moving = true;
                }
            }
            else if (post == Post.Walking)
            {
                Vector3 d = doorPos - p;
                d.y = 0;
                if (house == null || house.destroyed) LeaveHouse();
                else if (d.magnitude < 3.2f)
                {
                    post = Post.Inside;
                    postT = 0.8f + house.height * 0.09f;
                    Show(false);
                    return;
                }
                else LeaveHouse();
            }
            else if (!float.IsNaN(holdYaw)) wantYaw = holdYaw;

            var units = game.units;
            for (int i = 0; i < units.Count; i++)
            {
                var o = units[i];
                if (o == this || o.dead || o.Sheltered) continue;
                Vector3 op = o.transform.position;
                float dx = p.x - op.x, dz = p.z - op.z, min = radius + o.radius + 0.1f, d2 = dx * dx + dz * dz;
                if (d2 >= min * min) continue;
                float d = Mathf.Sqrt(d2);
                if (d < 0.001f) { dx = Random.value - 0.5f; dz = Random.value - 0.5f; d = 0.5f; }
                float push = (min - d) * (moving ? 2f : 5f) * dt;
                if (!Infantry && o.Infantry) push *= 0.15f;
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
            p.y = 0;
            transform.position = p;

            // A moving truck runs people over.
            if (!Infantry && moving && (ram -= dt) <= 0)
            {
                ram = 0.12f;
                Vector3 nose = p + transform.forward * 2.2f;
                game.horde.DamageRadius(nose.x, nose.z, 1.7f, 60f);
            }
            cd -= dt;
            firing = false;
            // Only submachine guns and the truck can fire while moving.
            if (!moving || !Infantry || type == UnitType.Assault || type == UnitType.Breacher) Fight(dt, p, range, ref wantYaw, moving);
            Pose(dt, moving, wantYaw, speed, spec.stance);
        }

        void Fight(float dt, Vector3 p, float reach, ref float wantYaw, bool moving = false)
        {
            var horde = game.horde;
            bool sight = !OnRoof;
            if (throwT > 0)
            {
                throwT -= dt;
                wantYaw = aimYaw;
                if (throwT <= 0) game.ThrowGrenade(p + Vector3.up * 1.9f + transform.forward * 0.4f, throwAt);
                combat = 1f;
                return;
            }
            if (reloading > 0)
            {
                reloading -= dt;
                combat = 1f;
                if (reloading <= 0) ammo = spec.magazine;
                return;
            }
            if (type == UnitType.Flamer)
            {
                int ft = horde.FindNearest(p.x, p.z, reach, sight);
                if (ft < 0) return;
                firing = true;
                Vector3 to = new Vector3(horde.px[ft] - p.x, 0, horde.pz[ft] - p.z).normalized;
                aimYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                if (!moving) wantYaw = aimYaw;
                Vector3 mz = actor != null ? actor.Muzzle : p + Vector3.up * 1.3f;
                Vector3 jet = OnRoof ? (new Vector3(horde.px[ft], 0.8f, horde.pz[ft]) - mz).normalized : to;
                game.fx.FlameJet(mz, jet, dt);
                flameTick -= dt;
                if (flameTick <= 0)
                {
                    flameTick = 0.1f;
                    horde.DamageCone(p.x, p.z, to.x, to.z, reach + 1.5f, 0.9f, 9f, 3f);
                    game.fx.Glow(mz + jet * 4f, Palette.Fire, 26f, 15f, 0.16f);
                }
                game.sfx.flameHeat = 1f;
                return;
            }
            if (type == UnitType.Grenadier && !moving)
            {
                throwCd -= dt;
                if (throwCd <= 0 && game.Thickest(p, 9f, reach, out Vector3 spot))
                {
                    throwCd = Random.Range(4.5f, 6f);
                    throwAt = spot;
                    aimYaw = Mathf.Atan2(spot.x - p.x, spot.z - p.z) * Mathf.Rad2Deg;
                    throwT = 0.75f;
                    if (actor != null) actor.Play("throw", 0.12f, 1.5f);
                    return;
                }
            }
            if (cd > 0) { if (combat > 0.4f && !moving) wantYaw = aimYaw; return; }
            int t = horde.FindNearest(p.x, p.z, reach, sight);
            if (t < 0) { cd = 0.12f + Random.value * 0.08f; if (ammo < spec.magazine / 2 && combat <= 0) StartReload(); return; }
            firing = true;
            Vector3 tp = new Vector3(horde.px[t], 1.15f, horde.pz[t]);
            aimYaw = Mathf.Atan2(tp.x - p.x, tp.z - p.z) * Mathf.Rad2Deg;
            if (!moving) wantYaw = aimYaw;
            // Bring the gun round before the first shot.
            if (!moving && Infantry && Mathf.Abs(Mathf.DeltaAngle(yaw, aimYaw)) > 25f) { combat = 1f; return; }
            Vector3 muzzle = actor != null ? actor.Muzzle : transform.TransformPoint(muzzleLocal);
            Vector3 dir = (tp - muzzle).normalized;
            if (actor != null) actor.Kick();
            cd = spec.interval * Random.Range(0.9f, 1.15f);
            if (type == UnitType.Rifle && ammo % 4 == 1) cd += Random.Range(0.25f, 0.5f);
            ammo--;
            switch (type)
            {
                case UnitType.Breacher:
                    horde.DamageBlast(p.x, p.z, dir.x, dir.z, reach + 1f, 0.94f, spec.damage, 5);
                    for (int i = 0; i < 5; i++) game.fx.Tracer(muzzle, muzzle + Quaternion.Euler(Random.Range(-3f, 3f), Random.Range(-12f, 12f), 0) * dir * Random.Range(5f, 10f));
                    game.sfx.Play(game.sfx.heavy ?? game.sfx.shot, p, 0.4f, Random.Range(1.2f, 1.4f), 0.05f);
                    break;
                case UnitType.Sniper:
                    horde.DamageLine(p.x, p.z, dir.x, dir.z, reach + 8f, 0.55f, spec.damage, spec.pierce + 1, t);
                    game.fx.Tracer(muzzle, muzzle + dir * Mathf.Min(reach, (tp - muzzle).magnitude + 6f));
                    game.sfx.Play(game.sfx.heavy ?? game.sfx.shot, p, 0.5f, Random.Range(1.0f, 1.12f), 0.1f);
                    break;
                default:
                    if (Random.value > spec.spread)
                    {
                        if (spec.pierce > 0) horde.DamageLine(p.x, p.z, dir.x, dir.z, (tp - p).magnitude + 5f, 0.4f, spec.damage, spec.pierce + 1, t);
                        else horde.Damage(t, spec.damage);
                    }
                    else tp += new Vector3(Random.Range(-1f, 1f), -1f, Random.Range(-1f, 1f));
                    game.fx.Tracer(muzzle, tp);
                    bool big = type == UnitType.Humvee || type == UnitType.Gunner;
                    game.sfx.Play(big ? game.sfx.mg : game.sfx.shot, p, big ? 0.32f : 0.28f, type == UnitType.Assault ? Random.Range(1.15f, 1.3f) : Random.Range(0.92f, 1.1f), 0.06f);
                    break;
            }
            game.fx.Muzzle(muzzle, type == UnitType.Sniper || type == UnitType.Breacher ? 1.15f : !Infantry ? 0.95f : 0.6f, dir);
            if (ammo <= 0) StartReload();
        }

        void StartReload()
        {
            reloading = spec.reloadTime * Random.Range(0.9f, 1.1f);
            cd = 0;
        }

        string Stance(string wanted)
        {
            // Lying down behind a parapet would mean shooting the wall: on a roof they kneel at it.
            return OnRoof ? "kneel" : wanted;
        }

        void Pose(float dt, bool moving, float wantYaw, float pace, string stance)
        {
            if (firing) combat = 1.3f;
            combat -= dt;
            yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, (Infantry ? 540f : 150f) * dt);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (actor == null) return;
            stance = Stance(stance);
            if (throwT > 0) return;
            if (moving)
            {
                if (firing || combat > 0.8f) actor.Move("run_aim", pace);
                else actor.Move("run", pace);
            }
            else if (reloading > 0)
            {
                string r = OnRoof ? "kneel_reload" : spec.reload;
                actor.Play(r, 0.2f, actor.Length(r) / Mathf.Max(0.5f, spec.reloadTime));
            }
            else if (combat > 0) actor.Play(stance, 0.25f);
            else actor.Play(OnRoof ? "kneel" : "idle", 0.35f);
        }

        void Bar(float dt)
        {
            barShow -= dt;
            bool show = (selected || barShow > 0) && post != Post.Inside && post != Post.Leaving;
            if (barRoot.gameObject.activeSelf != show) barRoot.gameObject.SetActive(show);
            if (!show) return;
            barRoot.rotation = game.cam.transform.rotation;
            Vector3 s = barFill.localScale;
            s.x = Full * Mathf.Clamp01(hp / maxHp);
            barFill.localScale = s;
            barFill.localPosition = new Vector3(-(Full - s.x) * 0.5f, 0, 0);
        }
    }
}
