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

        // Its number in the run: handed out by the game in the order units are made, never reused. What orders and
        // the state hash name it by, and what breaks a tie wherever two units would otherwise be equal.
        public int id;
        public UnitType type;
        public UnitSpec spec;
        public float hp, maxHp, speed, range, radius;
        public bool selected, dead;
        public Unit nextInCell;
        public Building house;
        public int squad;

        Game game;
        List<Vector3> path = new List<Vector3>();
        int pathI, ammo, postSlot;
        Transform body, barRoot, barFill;
        // Everything drawn (model, ring, bar) hangs under view, which is blended between ticks; this transform is
        // where the simulation has the unit.
        Transform view;
        Smooth smooth;
        float turretWas;
        SoldierActor actor;
        GameObject ring;
        Vector3 muzzleLocal, doorPos, leaveTo;
        float cd, yaw, aimYaw, flameTick, barShow, combat, reloading, postT, throwCd, throwT, holdYaw = float.NaN, recheck, ram;
        Vector3 throwAt;
        float stuck;
        int tries;
        bool firing, leaving;
        Post post;

        public bool Moving { get { return pathI < path.Count || (Air && !dead && (new Vector3(airGoal.x - transform.position.x, 0, airGoal.z - transform.position.z)).sqrMagnitude > 9f); } }
        // Out of reach of anything on the ground.
        public bool Sheltered { get { return post == Post.Inside || post == Post.Roof || post == Post.Leaving || Air; } }
        // Taken off the field without dying.
        public void Discharge()
        {
            if (house != null) house.garrison.Remove(this);
            dead = true;
            Destroy(gameObject);
        }

        public Vector3 DoorStep { get { return doorPos; } }
        public bool OnRoof { get { return post == Post.Roof; } }
        float ringK = 1f;
        // The ring under a picked man drawn larger when the view is far out, so it shows on a small screen.
        public void RingScale(float k)
        {
            if (Mathf.Abs(k - ringK) < 0.02f || ring == null) return;
            ringK = k;
            ring.transform.localScale = new Vector3(k, 1f, k);
        }
        // Standing about with nothing to do: alive, not walking, not indoors or on a roof, and silent for five seconds.
        public bool Idle { get { return !dead && !Moving && house == null && post != Post.Inside && post != Post.Roof && post != Post.Leaving && combat < -3.7f; } }
        public bool Infantry { get { return type < UnitType.Humvee; } }
        public bool Air { get { return type == UnitType.Heli; } }
        HeliBody heli;
        Vector3 airGoal;
        float crash;

        Transform turret;
        float turretYaw;
        // The simulation's point on the truck's gun ring (GunAt). The drawn truck, its gun, wheels and gunner are
        // TruckRig's.
        static readonly Vector3 TurretAt = new Vector3(0f, 2.3f, -0.1f);
        TruckRig truckRig;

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
            throwCd = Rng.Sim.Range(1f, 3f);
            view = new GameObject("View").transform;
            view.SetParent(transform, false);
            smooth = new Smooth(transform, view);
            body = new GameObject("Body").transform;
            body.SetParent(view, false);
            float height = 1.8f;
            if (Infantry) actor = SoldierActor.Create(body, spec);
            else if (Air)
            {
                heli = HeliBody.Create(g, this, view);
                airGoal = transform.position;
                height = 2.5f;
            }
            else
            {
                truckRig = TruckRig.Create(view, body, TurretAt);
                if (truckRig != null) turret = truckRig.turret;
                muzzleLocal = new Vector3(0, 2.75f, 0.2f);
                height = 2.7f;
            }

            ring = new GameObject("Ring");
            ring.transform.SetParent(view, false);
            ring.transform.localPosition = new Vector3(0, 0.07f, 0);
            ring.AddComponent<MeshFilter>().sharedMesh = MeshGen.Ring(radius + 0.2f, radius + 0.26f);
            var rr = ring.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Mats.Unlit(Palette.Good, 1.1f);
            rr.shadowCastingMode = ShadowCastingMode.Off;
            ring.SetActive(false);

            barRoot = new GameObject("Bar").transform;
            barRoot.SetParent(view, false);
            barRoot.localPosition = new Vector3(0, height + 0.5f, 0);
            MakeBar("Back", Mats.Unlit(Palette.Shadow), new Vector3(Full + 0.08f, 0.17f, 0.02f), 0.01f);
            barFill = MakeBar("Fill", Mats.Unlit(Palette.Good, 1.1f), new Vector3(Full, 0.11f, 0.02f), 0f);
            barRoot.gameObject.SetActive(false);
            yaw = aimYaw = turretYaw = turretWas = transform.eulerAngles.y;
            idleRate = Random.Range(0.9f, 1.1f);
        }

        // This unit's part of the state hash (Game.Hash): what the next tick is decided from, nothing that is only drawn.
        public void Hash(ref Fnv f)
        {
            f.Add(id); f.Add((int)type); f.Add(squad); f.Add(dead);
            f.Add(transform.position); f.Add(yaw); f.Add(aimYaw); f.Add(turretYaw);
            f.Add(hp); f.Add(maxHp); f.Add(ammo); f.Add(cd); f.Add(reloading); f.Add(combat);
            f.Add((int)post); f.Add(postT); f.Add(postSlot); f.Add(house != null ? house.id : -2);
            f.Add(pathI); f.Add(path.Count); f.Add(stuck); f.Add(tries); f.Add(recheck); f.Add(ram);
            f.Add(throwCd); f.Add(throwT); f.Add(flameTick); f.Add(holdYaw); f.Add(firing); f.Add(leaving);
            if (heli != null) heli.Hash(ref f);
        }

        // At the start of a run, for a unit that was already on the field: what it rolled when it was made is
        // rolled again from the run's own dice.
        public void Fresh() { throwCd = Rng.Sim.Range(1f, 3f); }

        // ---- drawn between ticks ---------------------------------------------------------------

        // Where it is drawn this frame: for what follows the picture (picking with the pointer, markers on the screen).
        public Vector3 Drawn { get { return view.position; } }

        // The start of a tick: where it stands, before anything moves it. Once a tick (a helicopter shot down is
        // kept by the game's list of units in the tick it dies, and by its own fall from the next).
        int keptAt = -1;

        public void Keep()
        {
            if (keptAt == game.Tick) return;
            keptAt = game.Tick;
            smooth.Keep();
            turretWas = turretYaw;
            if (heli != null) heli.Keep();
        }

        // Put somewhere by hand (out of a door, onto a pad): drawn there at once. Only a trained unit is placed
        // (Game.TrainOut), facing out of its door: on the ground it is drawn coming out of the building instead of
        // appearing on the step (see DrawOut).
        public void Placed()
        {
            smooth.Keep();
            if (Air || Bench.Blind) return;
            outT = 0f;
            outFrom = -transform.forward * (Infantry ? 2.2f : 4.5f);
            if (Infantry)
            {
                if (doorSound == null) doorSound = Resources.Load<AudioClip>("Audio/door_open");
                game.sfx.Play(doorSound, transform.position, 0.3f, Random.Range(0.9f, 1.1f), 0.25f);
            }
        }

        // Every frame, a of the way from the last tick's start to its end: the body, the truck's gun on its ring,
        // the helicopter's lean and rotors, and the health bar turned to the camera.
        public void Draw(float a)
        {
            // A dead man or wreck lies where he fell; a helicopter is still drawn falling.
            if (dead && heli == null) return;
            smooth.Draw(a);
            if (heli != null) heli.Draw(a);
            if (dead) return;
            Vector3 outBy = DrawOut();
            if (truckRig != null)
            {
                truckRig.Out(outBy);
                truckRig.Draw(Mathf.LerpAngle(turretWas, turretYaw, a), firing || combat > 0, ammo, game.fx);
            }
            else if (turret != null) turret.rotation = Quaternion.Euler(0, Mathf.LerpAngle(turretWas, turretYaw, a), 0);
            if (actor != null) DrawMan(outBy);
            // Shown while he is hurt, picked, or in the thick of it (drawn only: nothing simulated reads barShow); gone
            // with the run.
            bool show = (selected || barShow > 0 || combat > 0) && post != Post.Inside && post != Post.Leaving && game.state != GameState.Ended;
            if (barRoot.gameObject.activeSelf != show) barRoot.gameObject.SetActive(show);
            if (!show) return;
            barRoot.rotation = game.cam.transform.rotation;
            Vector3 s = barFill.localScale;
            s.x = Full * Mathf.Clamp01(hp / maxHp);
            barFill.localScale = s;
            barFill.localPosition = new Vector3(-(Full - s.x) * 0.5f, 0, 0);
        }

        // Where a shot starts in the simulation: a fixed point at the man, or on the truck's gun ring from the
        // heading and the gun's turn the simulation holds. Never the drawn barrel, which follows the animation
        // and so differs from one machine's frames to another's.
        Vector3 GunAt(float height)
        {
            if (Infantry) return transform.position + Vector3.up * height;
            if (turret != null) return transform.position + Quaternion.Euler(0, yaw, 0) * TurretAt + Quaternion.Euler(0, turretYaw, 0) * new Vector3(0, 0.45f, 1.3f);
            return transform.TransformPoint(muzzleLocal);
        }

        // Where the shot is drawn leaving the barrel: for flashes and tracers only.
        Vector3 MuzzleAt(float height) { return actor != null ? transform.TransformPoint(actor.MuzzleLocal) : GunAt(height); }

        float Full { get { return Infantry ? 1.05f : 2.1f; } }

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

        readonly List<Vector3> then = new List<Vector3>();

        // Where it is headed: the last place it was told to go.
        public bool Goal(out Vector3 g)
        {
            g = Air ? airGoal : path.Count > 0 ? path[path.Count - 1] : transform.position;
            if (then.Count > 0) g = then[then.Count - 1];
            return !dead && (Air || !Sheltered) && (Moving || then.Count > 0);
        }

        // Go there after whatever it is doing now.
        public void Follow(Vector3 dest)
        {
            if (!Moving && then.Count == 0) MoveTo(dest);
            else if (then.Count < 8) then.Add(dest);
        }

        public void Stop()
        {
            then.Clear();
            if (Air) { airGoal = new Vector3(transform.position.x, 0, transform.position.z); return; }
            if (Sheltered) return;
            if (post == Post.Walking) LeaveHouse();
            path.Clear();
            pathI = 0;
        }

        public void MoveTo(Vector3 dest, float faceYaw = float.NaN)
        {
            then.Clear();
            Go(dest, faceYaw);
        }

        void Go(Vector3 dest, float faceYaw = float.NaN)
        {
            holdYaw = faceYaw;
            if (Air) { airGoal = new Vector3(dest.x, 0, dest.z); return; }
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
            if (!Infantry || dead || b == null || b.destroyed || b.Charged) return false;
            if (house == b && post != Post.None) return true;
            if (Sheltered || b.garrison.Count >= Building.MaxGarrison) return false;
            then.Clear();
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
            // Back in view somewhere else (a roof, a door): drawn there at once, not sliding over from where it went in.
            if (on) smooth.Keep();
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

        // Numbers as the upgrades taken have made them.
        float Reach { get { return range * game.up.reach[(int)type] * (OnRoof && game.up.roof > 1f ? 1.25f : 1f) * game.sight; } }
        float Power { get { return spec.damage * game.up.damage[(int)type] * (Infantry ? game.WeaponMult : 1f) * (OnRoof ? game.up.roof : 1f) * (game.up.lastMan && (Game.lastStandForce > 0 ? game.LastStand : game.units.Count <= 10) ? 2f : 1f); } }
        public float healT, kills;

        public void Heal(float amount)
        {
            if (dead || hp >= maxHp) return;
            hp = Mathf.Min(maxHp, hp + amount);
            barShow = 1.5f;
        }

        int healMark = -1;

        void TickCare(float dt)
        {
            // Body Armour for men on foot, Armour Plating for trucks.
            float want = spec.hp * game.up.health * (Infantry ? game.ArmourMult : type == UnitType.Humvee ? game.TruckHealth : 1f);
            if (maxHp < want) { hp += want - maxHp; maxHp = want; }
            healT -= dt;
            if (healT > 0) return;
            healT = 0.5f;
            if (game.up.regen > 0 && combat < -2f) Heal(game.up.regen * 0.5f);
            if (type != UnitType.Medic) return;
            // The three worst hurt at once.
            for (int n = 0; n < 3; n++)
            {
                Unit worst = null;
                float low = 0.995f;
                foreach (var u in game.units)
                {
                    if (u.dead || !u.Infantry || u.healMark == game.Tick || u.hp / u.maxHp >= low || (u.transform.position - transform.position).sqrMagnitude > 81f) continue;
                    low = u.hp / u.maxHp;
                    worst = u;
                }
                if (worst == null) return;
                worst.healMark = game.Tick;
                worst.Heal(spec.heal);
                game.fx.HealSpark(worst.transform.position + Vector3.up * 1.4f);
            }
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
            // He falls where the simulation has him.
            if (heli == null) smooth.Rest();
            if (heli != null)
            {
                // It falls on its own from here, and burns where it lands.
                heli.Crash();
                game.hud.Toast(L.T("Helicopter down"));
                game.Raise(p, L.T("HELI DOWN"));
            }
            else if (!Infantry)
            {
                // Nobody left in the hatch (and the crowd-drawn gunner must not take the wreck's material).
                if (truckRig != null) truckRig.Wreck();
                game.Blast(p + Vector3.up, 5f);
                // Burnt: darkened and greyed, still its own textures (flat black read as holes in the road).
                if (!WorksView.Char(gameObject, 0.25f))
                {
                    var wreck = Mats.Lit(Palette.Scorch, 0.1f);
                    foreach (var r in GetComponentsInChildren<MeshRenderer>())
                    {
                        var arr = r.sharedMaterials;
                        for (int i = 0; i < arr.Length; i++) arr[i] = wreck;
                        r.sharedMaterials = arr;
                    }
                }
            }
            else if (!hidden)
            {
                game.fx.Blood(p + Vector3.up);
                if (p.y < 0.5f) game.horde.AddBlood(p.x, p.z, 1.5f);
                if (actor != null) actor.Die();
                game.sfx.SoldierDown(p);
            }
            else game.sfx.SoldierDown(p);
            game.OnUnitDied(this);
        }

        // ---- every step ------------------------------------------------------------------------

        public void Tick(float dt)
        {
            TickCare(dt);
            if (then.Count > 0 && !Moving && (post == Post.None || post == Post.Roof)) { Vector3 d = then[0]; then.RemoveAt(0); Go(d); }
            if (Air) { TickAir(dt); Bar(dt); return; }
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
                    roofGoal = Vector3.zero;
                    house.roofT = 0;
                    recheck = 0;
                    Show(true);
                }
                else
                {
                    transform.position = doorPos;
                    Vector3 go = leaveTo;
                    LeaveHouse();
                    Show(true);
                    Go(go, holdYaw);
                }
                return;
            }
            if (post == Post.Roof) TickRoof(dt);
            else TickStreet(dt);
            Bar(dt);
        }

        void TickAir(float dt)
        {
            Vector3 p = transform.position;
            float reach = Reach;
            int t = game.horde.FindNearest(p.x, p.z, reach, false);
            Vector3 at = t >= 0 ? new Vector3(game.horde.px[t], 0.8f, game.horde.pz[t]) : Vector3.zero;
            bool travelling = Moving;
            heli.Fly(dt, airGoal, t >= 0 && !travelling, at, speed);
            cd -= dt;
            if (reloading > 0)
            {
                if ((reloading -= dt) <= 0) ammo = spec.magazine;
                return;
            }
            if ((rocketCd -= dt) <= 0 && !travelling && game.Thickest(p, 8f, reach, out Vector3 spot))
            {
                rocketCd = Rng.Sim.Range(7f, 10f);
                rockets = 2;
            }
            if (rockets > 0 && (rocketGap -= dt) <= 0 && game.Thickest(p, 6f, reach + 6f, out Vector3 aimAt))
            {
                rockets--;
                rocketGap = 0.28f;
                Vector3 pod = p + transform.right * (rockets % 2 == 0 ? 1.4f : -1.4f) - Vector3.up * 0.8f + transform.forward * 0.5f;
                game.fx.Muzzle(pod, 1.2f, transform.forward);
                game.LaunchRocket(pod, game.Lead(aimAt, 0.55f) + new Vector3(Rng.Sim.Range(-1.5f, 1.5f), 0, Rng.Sim.Range(-1.5f, 1.5f)));
                heli.Kick(1.5f);
            }
            if (t < 0 || cd > 0) return;
            if ((noiseT -= dt) <= 0) { noiseT = 0.5f; game.Noise(p, 65f); }
            Vector3 to = at - p;
            if (Vector3.Angle(new Vector3(to.x, 0, to.z), transform.forward) > 70f) return;
            cd = spec.interval;
            ammo--;
            Vector3 gun = p + transform.right * (ammo % 2 == 0 ? 0.9f : -0.9f) - Vector3.up * 0.9f + transform.forward * 0.6f;
            at += new Vector3(Rng.Sim.Range(-0.8f, 0.8f), 0, Rng.Sim.Range(-0.8f, 0.8f));
            game.horde.DamageRadius(at.x, at.z, spec.blast, Power);
            game.fx.Tracer(gun, at);
            if (ammo % 2 == 0) game.fx.Muzzle(gun, 0.8f, (at - gun).normalized);
            if (ammo % 4 == 0) game.sfx.Play(game.sfx.mg, p, 0.25f, Random.Range(1.15f, 1.3f), 0.05f);
            if (ammo <= 0) StartReload();
        }

        // The roof plan for the building: how many on each side, weighted by what is coming at that side. Shared by
        // everyone up there and redone every few seconds, so they hold places instead of chasing the nearest body.
        static readonly Vector3[] SideOut = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        void PlanRoof(Building b)
        {
            b.roofT = 3.5f;
            var up = new System.Collections.Generic.List<Unit>();
            foreach (var u in b.garrison) if (u.post == Post.Roof && !u.dead) up.Add(u);
            if (up.Count == 0) return;
            var h = game.horde;
            float[] w = new float[4];
            float reach = 34f;
            int cx = MapGrid.CX(b.center.x), cy = MapGrid.CY(b.center.z), r = Mathf.CeilToInt((reach + b.Radius) / MapGrid.Cell);
            for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(MapGrid.N - 1, cy + r); y += 2)
            for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(MapGrid.N - 1, cx + r); x += 2)
            {
                int n = game.grid.crowd[y * MapGrid.N + x];
                if (n == 0) continue;
                Vector3 d = MapGrid.Center(x, y) - b.center;
                float ax = Mathf.Abs(d.x) / Mathf.Max(1f, b.width), az = Mathf.Abs(d.z) / Mathf.Max(1f, b.depth);
                int side = az > ax ? (d.z > 0 ? 0 : 2) : (d.x > 0 ? 1 : 3);
                w[side] += n / Mathf.Max(4f, d.magnitude);
            }
            float total = w[0] + w[1] + w[2] + w[3];
            if (total < 0.01f)
            {
                // Nothing near: face away from the command post, where they will come from.
                Vector3 away = (b.center - game.hq.pos).normalized;
                for (int i = 0; i < 4; i++) w[i] = Mathf.Max(0.15f, Vector3.Dot(SideOut[i], away));
                total = w[0] + w[1] + w[2] + w[3];
            }
            // Largest share first, at least one on any side under real pressure.
            int[] seats = new int[4];
            int left = up.Count;
            for (int i = 0; i < 4 && left > 0; i++) if (w[i] / total > 0.18f) { seats[i]++; left--; }
            while (left > 0)
            {
                int best = 0;
                float bestNeed = -1;
                for (int i = 0; i < 4; i++) { float need = w[i] / total * up.Count - seats[i]; if (need > bestNeed) { bestNeed = need; best = i; } }
                seats[best]++;
                left--;
            }
            int k = 0;
            for (int side = 0; side < 4; side++)
                for (int j = 0; j < seats[side]; j++, k++)
                {
                    var u = up[k];
                    float hw = b.width * 0.5f - 0.75f, hd = b.depth * 0.5f - 0.75f;
                    float t = seats[side] == 1 ? 0.5f : 0.15f + 0.7f * j / (seats[side] - 1);
                    Vector3 q = side == 0 ? new Vector3(Mathf.Lerp(-hw, hw, t), 0, hd) : side == 2 ? new Vector3(Mathf.Lerp(-hw, hw, t), 0, -hd)
                        : side == 1 ? new Vector3(hw, 0, Mathf.Lerp(-hd, hd, t)) : new Vector3(-hw, 0, Mathf.Lerp(-hd, hd, t));
                    q += b.center;
                    q.y = b.height + 0.02f;
                    u.roofGoal = q;
                    u.roofFace = Mathf.Atan2(SideOut[side].x, SideOut[side].z) * Mathf.Rad2Deg;
                }
        }

        Vector3 RoofPoint(Vector3 toward)
        {
            Vector3 p = house.center + toward.normalized * 0.5f;
            p.y = house.height + 0.02f;
            return p;
        }

        Vector3 roofGoal;
        float roofFace;

        void TickRoof(float dt)
        {
            if (house == null || house.destroyed) { Evict(40f); return; }
            Vector3 p = transform.position;
            float reach = Reach * 1.3f;
            // Whoever is first in the list keeps the plan up to date for all of them.
            if (house.garrison.Count > 0 && house.garrison[0] == this && (house.roofT -= dt) <= 0) PlanRoof(house);
            if (roofGoal == Vector3.zero) PlanRoof(house);
            Vector3 d = roofGoal - p;
            d.y = 0;
            bool moving = d.sqrMagnitude > 0.09f;
            float want = roofFace;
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
                    float step = Mathf.Min(d, speed * game.up.speed * dt);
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
                if (d < 0.001f) { dx = Rng.Sim.Value() - 0.5f; dz = Rng.Sim.Value() - 0.5f; d = 0.5f; }
                float push = (min - d) * (moving ? 2f : 5f) * dt;
                if (!Infantry && o.Infantry) push *= 0.15f;
                p.x += dx / d * push;
                p.z += dz / d * push;
            }
            if (!grid.WalkableWorld(p.x, p.z))
            {
                if (grid.WalkableWorld(old.x, old.z))
                {
                    p = old;
                    // Something was built across its way: go round, or stop here if there is no way.
                    if (moving && (stuck += dt) > 0.35f)
                    {
                        stuck = 0;
                        Vector3 end = path[path.Count - 1];
                        path = grid.FindPath(p, end);
                        pathI = 0;
                        if (post == Post.None && (++tries > 2 || path.Count == 0)) { path.Clear(); tries = 0; }
                    }
                }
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
            if (!moving || !Infantry || type == UnitType.Assault || type == UnitType.Breacher || type == UnitType.Medic) Fight(dt, p, Reach, ref wantYaw, moving);
            Pose(dt, moving, wantYaw, speed * game.up.speed, spec.stance);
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
                if (type == UnitType.Grenadier && !moving && (throwCd -= dt) <= 0 && game.Thickest(p, 8f, 20f, out Vector3 toss))
                {
                    throwCd = 5f;
                    throwAt = toss;
                    aimYaw = Mathf.Atan2(toss.x - p.x, toss.z - p.z) * Mathf.Rad2Deg;
                    throwT = 0.75f;
                    if (actor != null) actor.Play("throw", 0.12f, 1.5f);
                }
                return;
            }
            if (type == UnitType.Grenadier)
            {
                if (cd > 0) { if (combat > 0.4f) wantYaw = aimYaw; return; }
                if (!game.Thickest(p, 4f, reach, out Vector3 spot))
                {
                    // No crowd: one man is worth a shell when nothing better offers.
                    int one = horde.FindNearest(p.x, p.z, reach, false);
                    if (one < 0) { cd = 0.2f; return; }
                    spot = new Vector3(horde.px[one], 0, horde.pz[one]);
                }
                aimYaw = Mathf.Atan2(spot.x - p.x, spot.z - p.z) * Mathf.Rad2Deg;
                wantYaw = aimYaw;
                firing = true;
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, aimYaw)) > 25f) return;
                cd = spec.interval;
                ammo--;
                Vector3 mzl = GunAt(1.4f);
                game.LaunchShell(mzl, game.Lead(spot, 0.35f + (spot - mzl).magnitude * 0.026f), Power, spec.blast);
                game.fx.Muzzle(MuzzleAt(1.4f), 0.7f, transform.forward);
                if (actor != null) actor.Kick();
                game.sfx.Play(game.sfx.heavy ?? game.sfx.shot, p, 0.35f, 1.7f, 0.05f);
                if (ammo <= 0) StartReload();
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
                Vector3 mz = MuzzleAt(1.3f);
                Vector3 jet = OnRoof ? (new Vector3(horde.px[ft], 0.8f, horde.pz[ft]) - mz).normalized : to;
                game.fx.FlameJet(mz, jet, dt);
                flameTick -= dt;
                if (flameTick <= 0)
                {
                    flameTick = 0.1f;
                    horde.DamageCone(p.x, p.z, to.x, to.z, reach + 1.5f, 0.9f, Power * game.up.fire, spec.burn * game.up.fire, spec.pierce);
                    if (--ammo <= 0) StartReload();
                    game.fx.Glow(mz + jet * 4f, Palette.Fire, 26f, 15f, 0.16f);
                }
                game.sfx.flameHeat = 1f;
                return;
            }
            if (cd > 0) { if (combat > 0.4f && !moving) wantYaw = aimYaw; return; }
            int t = -1;
            // Snipers take a brute, spitter or screamer in reach before anything else; a machine gunner looks for a
            // spitter twice a second and then keeps on whatever is beside where it stood.
            if (type == UnitType.Sniper) t = horde.FindSpecial(p.x, p.z, reach, sight, ZombieHorde.SniperPrey);
            else if (type == UnitType.Gunner)
            {
                if (game.elapsed >= specialAt)
                {
                    specialAt = game.elapsed + 0.5f;
                    int s = horde.FindSpecial(p.x, p.z, Mathf.Min(reach, 29f), sight, ZombieHorde.GunnerPrey);
                    hasSpecial = s >= 0;
                    if (hasSpecial) specialPos = new Vector3(horde.px[s], 0, horde.pz[s]);
                }
                if (hasSpecial) t = horde.FindSpecial(specialPos.x, specialPos.z, 4f, false, ZombieHorde.GunnerPrey);
            }
            if (t < 0) t = horde.FindNearest(p.x, p.z, reach, sight);
            if (t < 0) { cd = 0.12f + Rng.Sim.Value() * 0.08f; if (ammo < spec.magazine / 2 && combat <= 0) StartReload(); return; }
            firing = true;
            Vector3 tp = new Vector3(horde.px[t], 1.15f, horde.pz[t]);
            aimYaw = Mathf.Atan2(tp.x - p.x, tp.z - p.z) * Mathf.Rad2Deg;
            if (!moving) wantYaw = aimYaw;
            // Bring the gun round before the first shot.
            if (!moving && Infantry && Mathf.Abs(Mathf.DeltaAngle(yaw, aimYaw)) > 25f) { combat = 1f; return; }
            // The line of the shot is the simulation's (GunAt); the flash and the tracer start at the drawn barrel.
            Vector3 muzzle = MuzzleAt(1.4f);
            Vector3 dir = (tp - GunAt(1.4f)).normalized;
            if (actor != null) actor.Kick();
            cd = spec.interval * Rng.Sim.Range(0.9f, 1.15f);
            if (type == UnitType.Humvee) cd /= game.TruckFire;
            if (type == UnitType.Rifle && ammo % 4 == 1) cd += Rng.Sim.Range(0.25f, 0.5f);
            ammo--;
            switch (type)
            {
                case UnitType.Breacher:
                    horde.DamageBlast(p.x, p.z, dir.x, dir.z, reach + 1f, 0.94f, Power, 5, game.up.slugs ? 3f : 0f);
                    for (int i = 0; i < 5; i++) game.fx.Tracer(muzzle, muzzle + Quaternion.Euler(Random.Range(-3f, 3f), Random.Range(-12f, 12f), 0) * dir * Random.Range(5f, 10f));
                    game.sfx.Play(game.sfx.heavy ?? game.sfx.shot, p, 0.4f, Random.Range(1.2f, 1.4f), 0.05f);
                    break;
                case UnitType.Sniper:
                    horde.DamageLine(p.x, p.z, dir.x, dir.z, reach + 8f, 0.55f, Power, spec.pierce + 1, t, true, 0f, game.Piercing ? 1.25f : 1f);
                    if (game.up.tracers) { game.Blast(tp, 1.4f); horde.DamageRadius(tp.x, tp.z, 2.4f, 90f); }
                    game.fx.Tracer(muzzle, muzzle + dir * Mathf.Min(reach, (tp - muzzle).magnitude + 6f));
                    game.sfx.Play(game.sfx.heavy ?? game.sfx.shot, p, 0.5f, Random.Range(1.0f, 1.12f), 0.1f);
                    break;
                default:
                    if (Rng.Sim.Value() > spec.spread)
                    {
                        int through = spec.pierce + (type == UnitType.Rifle ? game.up.riflePierce : 0);
                        // Incendiary and armour-piercing rounds, once researched, for the rifle and the machine gun.
                        bool rounds = type == UnitType.Rifle || type == UnitType.Gunner;
                        bool ap = rounds && game.Piercing;
                        float burn = rounds && game.Incendiary ? 1f : 0f, brute = ap ? 1.25f : 1f;
                        if (through > 0) horde.DamageLine(p.x, p.z, dir.x, dir.z, (tp - p).magnitude + 5f, 0.4f, Power, through + 1, t, type == UnitType.Humvee || ap, burn, brute);
                        else horde.Damage(t, Power, true, ap, burn, brute);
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
            reloading = spec.reloadTime * game.up.reload * (game.NearBase(transform.position) ? 0.65f : 1f) * Rng.Sim.Range(0.9f, 1.1f);
            cd = 0;
        }

        string Stance(string wanted)
        {
            // Lying down behind a parapet would mean shooting the wall: on a roof they kneel at it.
            return OnRoof ? "kneel" : wanted;
        }

        float noiseT, rocketCd = 4f, rocketGap, specialAt;
        bool hasSpecial;
        Vector3 specialPos;
        int rockets;

        // How far the sound of this unit's weapon carries.
        float Loud
        {
            get
            {
                switch (type)
                {
                    case UnitType.Sniper: return 75f;
                    case UnitType.Gunner: case UnitType.Humvee: return 60f;
                    case UnitType.Breacher: case UnitType.Grenadier: return 50f;
                    case UnitType.Flamer: return 22f;
                    case UnitType.Medic: case UnitType.Assault: return 32f;
                    default: return 42f;
                }
            }
        }

        void Pose(float dt, bool moving, float wantYaw, float pace, string stance)
        {
            if (turret != null)
            {
                // The truck holds its heading when it stops; the gun swings to whatever it is shooting at.
                if (!moving) wantYaw = yaw;
                float aim = firing || combat > 0 ? aimYaw : yaw;
                turretYaw = Mathf.MoveTowardsAngle(turretYaw, aim, 260f * dt);
            }
            if (firing && (noiseT -= dt) <= 0) { noiseT = 0.5f; game.Noise(transform.position, Loud); }
            if (firing) combat = 1.3f;
            combat -= dt;
            yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, (Infantry ? 540f : 150f) * dt);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            // The turret is turned where it is drawn (Draw, through TruckRig), between ticks, never here.
            // How the man stands and moves is chosen where he is drawn (DrawMan), from what this step leaves.
        }

        // ---- drawn: the man's clips and the walk out of a door -------------------------------------------------
        // Everything below runs in LateUpdate (Draw), reads the tick's state and writes only the actor and these
        // draw-only fields, none of which the tick reads or the hash covers. Its dice are UnityEngine.Random.

        static AudioClip doorSound;
        float idleRate = 1f, drawnSpeed, settleIn = -1f, outT = -1f;
        Vector3 drawnLast, outFrom;
        bool drawnOnce;
        string settleTo;

        // The way out of a door: how far (world axes) the unit is drawn from where it is, closing to nothing.
        Vector3 DrawOut()
        {
            if (outT < 0f) return Vector3.zero;
            float dur = Infantry ? 0.6f : 1.1f;
            outT += Time.deltaTime;
            if (outT >= dur) { outT = -1f; return Vector3.zero; }
            float k = 1f - outT / dur;
            return outFrom * (k * k * (3f - 2f * k));
        }

        static bool Gait(string clip) { return clip == "run" || clip == "run_aim" || clip == "walk_aim"; }

        void DrawMan(Vector3 outBy)
        {
            float dt = Time.deltaTime;
            actor.offset = outBy.sqrMagnitude > 0f ? Quaternion.Inverse(body.rotation) * outBy : Vector3.zero;
            if (post == Post.Inside || post == Post.Leaving) return;
            // His speed as drawn: what the feet must keep up with.
            Vector3 p = view.position;
            if (dt > 0f)
            {
                Vector3 d = p - drawnLast;
                d.y = 0;
                float v = drawnOnce && d.sqrMagnitude < 16f ? d.magnitude / dt : 0f;
                drawnSpeed = Mathf.Lerp(drawnSpeed, v, 1f - Mathf.Exp(-dt * 8f));
            }
            drawnLast = p;
            drawnOnce = true;
            if (throwT > 0) { settleTo = null; actor.Scan(0f); return; }

            bool onRoof = OnRoof;
            bool going = onRoof ? (roofGoal != Vector3.zero && new Vector3(roofGoal.x - transform.position.x, 0, roofGoal.z - transform.position.z).sqrMagnitude > 0.09f) : pathI < path.Count;
            if (going && drawnSpeed > 0.25f)
            {
                // A shuffle is a walk; a soldier's own pace (3.4 to 5 m/s) the rifle-up jog, whose feet keep up to
                // about 4.3 m/s; faster, or nothing to shoot at a full run, the sprint.
                bool hot = firing || combat > 0.8f;
                string g = drawnSpeed < 0.9f ? "walk_aim" : hot || drawnSpeed < 4.2f ? "run_aim" : "run";
                actor.Move(g, drawnSpeed);
                settleTo = null;
                actor.Scan(0f);
                return;
            }
            if (reloading > 0)
            {
                string r = onRoof ? "kneel_reload" : spec.reload;
                actor.Play(r, 0.2f, actor.Length(r) / Mathf.Max(0.5f, spec.reloadTime * game.up.reload));
                settleTo = null;
                actor.Scan(0f);
                return;
            }
            // At rest: a few down on one knee, the heavy guns lying behind theirs, the rest standing easy.
            string want;
            if (combat > 0) want = Stance(spec.stance);
            else if (onRoof) want = "kneel";
            else if (spec.stance == "prone") want = "prone";
            else if ((squad * 7 + id) % 5 < 2 && type != UnitType.Medic) want = "kneel";
            // Standing easy is the rifle held ready (the aim clip's first frames, slowly), with his own breathing and
            // weight shift on top (SoldierActor.Life): the idle clip swings the rifle up past the head, which reads
            // from the high camera as a wave.
            else want = "aim";
            bool down = want == "kneel" || want == "prone";
            // With nothing to shoot in a wave, eyes on the street: a slow look either way.
            actor.Scan(combat <= 0 && game.waveActive ? (want == "prone" ? 8f : want == "kneel" ? 14f : 20f) : 0f);

            string now = actor.Clip;
            if (now == want)
            {
                // Shooting from the stance he rested in: at its own pace again.
                if (combat > 0 && want == "aim") actor.Play("aim", 0.3f, 1f);
                settleTo = null;
                return;
            }
            if (settleTo != want)
            {
                // Each man in his own time, so a squad does not drop or rise as one: a quick start when the
                // shooting starts, a stagger when they arrive, a slow ease when it stops.
                settleTo = want;
                settleIn = combat > 0 ? Random.Range(0f, 0.12f) : Gait(now) ? Random.Range(0.05f, 0.3f) : Random.Range(0.2f, 0.8f);
                // Off his feet at once: he stands while he waits to go down.
                if (Gait(now)) Stand(down ? "aim" : want);
            }
            if ((settleIn -= dt) > 0f) return;
            Stand(want);
            settleTo = null;
        }

        void Stand(string clip)
        {
            if (clip == "aim" && combat <= 0) actor.PlayAt("aim", 0.3f, idleRate * 0.5f, Random.value);
            else actor.Play(clip, 0.3f);
        }

        // How long the health bar still shows after a hit or a heal; it is drawn in Draw.
        void Bar(float dt) { barShow -= dt; }
    }
}
