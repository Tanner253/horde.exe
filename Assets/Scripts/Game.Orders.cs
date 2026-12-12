using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Horde
{
    // What kind of run this is. Solo: the player's own, perks and film as he likes. Ranked: a seed from the server,
    // no perks, no film, web limits, and the order log sent at the end. Coop: the same rules, in step with other
    // players through the relay. Replay: an order log played back, as fast as it will go, with nobody at the keys.
    public enum Mode { Solo, Ranked, Coop, Replay }

    // Every way a player changes the fight. The numbers are written in logs and sent between players: never renumber.
    // Arguments are whole numbers: positions in millimetres (Game.Mm), yaws in thousandths of a degree (NoYaw for
    // none), troops and structures by id, buildings of the city by their index.
    public enum Op
    {
        None = 0,
        Sel = 1,        // append (0|1), unit ids...: the troops the next group order is for
        Move = 2,       // x, z, after (0|1): the group there in formation (after: once each is done)
        Line = 3,       // ax, az, bx, bz: the group in a line from a to b
        Go = 4,         // unit, x, z, yaw, after (0|1): one man
        Stop = 5,       // the group stops
        Back = 6,       // the group falls back to the nearest base
        Out = 7,        // those of the group inside a building come out
        Occupy = 8,     // the group's foot soldiers into the nearest building with room
        Enter = 9,      // building: the group into it
        EnterOne = 10,  // unit, building
        Empty = 11,     // building: everyone inside comes out
        Train = 12,     // structure, kind
        TrainAny = 13,  // kind: at whichever building trains it soonest
        Unqueue = 14,   // structure, place in the queue
        Repeat = 15,    // structure, on (0|1), kind (-1: keep the last)
        Rally = 16,     // structure (0: every building without its own), x, z, building (-1: none), unit (0: none)
        Arrive = 17,    // structure (0: the post): where recruits arrive under the old rules
        Site = 18,      // kind, cx, cy, rot: a building
        Place = 19,     // kind, cx, cy, yaw: one wall or gun
        Lay = 20,       // kind, more (0|1, plus 2 on a run's first part), cell, yaw, cell, yaw, cell, yaw: a run of walls in parts, put down when more is 0
        Undo = 21,
        Pick = 22,      // append (0|1), structure ids...: the pieces the next Repair, Improve or Remove is for
        Repair = 23,
        Improve = 24,
        Remove = 25,
        Restore = 26,
        Sell = 27,      // structure
        Cancel = 28,    // structure: stop building it
        Addon = 29,     // structure, add-on
        Unaddon = 30,   // structure
        Research = 31,  // structure, tech
        Unresearch = 32,// structure
        Fob = 33,       // building (rubble): a forward base on it
        FobAt = 34,     // x, z
        Secure = 35,    // building
        Charge = 36,    // building: demolition charges
        Disarm = 37,    // building
        Take = 38,      // card
        Reroll = 39,
        Later = 40,     // decide later: the cards are put away
        Wave = 41,      // call the next wave now
        Strike = 42,    // x, z, axis x, axis z (millionths)
        Gunship = 43,   // x, z
        Spectre = 44,   // x, z, yaw: the AC-130's orbit starts square to that view
        Shot = 45,      // x, z, gun, view x, view z: one round from the AC-130 at that street point, sighted from over the view
        Leave = 46,     // the AC-130 leaves station
        Buy = 47,       // kind: a squad under the old rules
        Ping = 48,      // x, z: a mark for the other players; changes nothing in the fight
        Quit = 49,      // the run is given up here
        Count = 50
    }

    // One order: its op and up to eight whole numbers, who gave it (a seat, 0 in solo) and, in a list, its tick or turn.
    // Text form "op,arg,..."; a log line is "tick,op,arg,...".
    public struct Order
    {
        public const int Max = 8;
        public Op op;
        public int player, at, n, a0, a1, a2, a3, a4, a5, a6, a7;

        public Order(Op op) : this() { this.op = op; }
        public Order(Op op, int a) : this(op) { Add(a); }
        public Order(Op op, int a, int b) : this(op, a) { Add(b); }
        public Order(Op op, int a, int b, int c) : this(op, a, b) { Add(c); }
        public Order(Op op, int a, int b, int c, int d) : this(op, a, b, c) { Add(d); }

        public int this[int i]
        {
            get { switch (i) { case 0: return a0; case 1: return a1; case 2: return a2; case 3: return a3; case 4: return a4; case 5: return a5; case 6: return a6; case 7: return a7; default: return 0; } }
            set { switch (i) { case 0: a0 = value; break; case 1: a1 = value; break; case 2: a2 = value; break; case 3: a3 = value; break; case 4: a4 = value; break; case 5: a5 = value; break; case 6: a6 = value; break; case 7: a7 = value; break; } }
        }

        public Order Add(int v) { if (n < Max) this[n++] = v; return this; }

        public void Write(StringBuilder sb) { sb.Append((int)op); for (int i = 0; i < n; i++) sb.Append(',').Append(this[i]); }

        public override string ToString() { var sb = new StringBuilder(); Write(sb); return sb.ToString(); }

        // Whole numbers and commas in s from 'from' up to 'to': the tick first when 'tick', then the op and its
        // arguments. Anything else (another character, an empty field, a number out of range, too many) is refused.
        public static bool Parse(string s, int from, int to, bool tick, out Order o)
        {
            o = default(Order);
            int k = tick ? -1 : 0, i = from;
            if (i >= to) return false;
            while (true)
            {
                long v = 0;
                bool neg = i < to && s[i] == '-', any = false;
                if (neg) i++;
                while (i < to && s[i] >= '0' && s[i] <= '9') { v = v * 10 + (s[i] - '0'); any = true; i++; if (v > 2147483648L) return false; }
                if (!any || v > (neg ? 2147483648L : 2147483647L)) return false;
                int x = (int)(neg ? -v : v);
                if (k == -1) o.at = x;
                else if (k == 0) { if (x <= 0 || x >= (int)Op.Count) return false; o.op = (Op)x; }
                else if (o.n < Max) o.Add(x);
                else return false;
                k++;
                if (i == to) break;
                if (s[i] != ',') return false;
                i++;
            }
            return o.op != Op.None;
        }
    }

    public partial class Game
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void HordeMenu(string what);
        [DllImport("__Internal")] static extern void HordeWave(string json);
        [DllImport("__Internal")] static extern void HordeRunEnd(string json);
        [DllImport("__Internal")] static extern void HordeCoopSend(string c);
        [DllImport("__Internal")] static extern void HordeCoopHash(int tick, string hash);
        [DllImport("__Internal")] static extern void HordeCoopAsk(string what);
        [DllImport("__Internal")] static extern void HordeReplayResult(string json);
        [DllImport("__Internal")] static extern int HordePage();
#else
        static void HordeMenu(string what) { }
        static void HordeWave(string json) { }
        static void HordeRunEnd(string json) { }
        static void HordeCoopSend(string c) { }
        static void HordeCoopHash(int tick, string hash) { }
        static void HordeCoopAsk(string what) { }
        static void HordeReplayResult(string json) { }
        static int HordePage() { return 0; }
#endif

        // ---- the mode -------------------------------------------------------------------------
        // Set before a scene load by the page's messages (or the bench), read once in Awake.
        public static Mode nextMode = Mode.Solo;
        public Mode mode { get; private set; }
        // Perks, the opening film and free rerolls belong to the player's own runs only.
        public bool Plain { get { return mode != Mode.Solo; } }
        // The page with RANKED, CO-OP and LEADERBOARD is there (the browser build, served with net.js and overlay.js).
        public static bool HasPage { get { return HordePage() != 0; } }
        public static void Menu(string what) { HordeMenu(what); }
        // The page has a screen of its own over the game: keys and the pointer are the page's until it closes.
        public static bool Covered;

        // ---- orders -----------------------------------------------------------------------------
        // NoYaw: no facing given. One above int.MinValue, which the server's log check (|n| <= 2^31-1) would refuse.
        public const int NoYaw = -2147483647, LogCap = 200000, Seats = 16;
        public static int Mm(float v) { return Mathf.RoundToInt(Mathf.Clamp(v, -1e6f, 1e6f) * 1000f); }
        // The one rule from millimetres back to metres: a correctly rounded division, the same on every machine.
        public static float Fm(int mm) { return mm / 1000f; }
        static int Md(float deg) { return float.IsNaN(deg) ? NoYaw : Mm(deg); }
        static float Fd(int md) { return md == NoYaw ? float.NaN : Fm(md); }
        static Vector3 Spot(int x, int z) { return new Vector3(Mathf.Clamp(Fm(x), -MapGrid.Half, MapGrid.Half), 0, Mathf.Clamp(Fm(z), -MapGrid.Half, MapGrid.Half)); }

        readonly List<Order> pending = new List<Order>();
        readonly StringBuilder orderLog = new StringBuilder();
        public int LogLines { get; private set; }
        public bool LogFull { get; private set; }
        public string OrderLog { get { return orderLog.ToString(); } }
        // Inside the tick: an order (the autopilot's) runs at once and is logged at this tick.
        bool inTick;

        // The only door into the fight. In solo and ranked the order waits for the start of the next tick; in co-op
        // it goes to the relay and runs when its turn comes back; a replay takes none. Given inside the tick (by the
        // autopilot) it runs at once, and what it did is returned.
        public bool Do(Order o)
        {
            if (mode == Mode.Replay) return false;
            if (mode == Mode.Coop)
            {
                if (inTick || state == GameState.Title) return false;
                coopText.Length = 0;
                o.Write(coopText);
                if (coopText.Length > 200) return false;
                if (Bench.Running) { coopOut.Add(coopText.ToString()); return true; }
                outbox.Enqueue(coopText.ToString());
                SendOutbox();
                return true;
            }
            o.player = 0;
            if (inTick) return Run(o);
            pending.Add(o);
            return true;
        }

        public bool Do(Op op) { return Do(new Order(op)); }
        public bool Do(Op op, int a) { return Do(new Order(op, a)); }
        public bool Do(Op op, int a, int b) { return Do(new Order(op, a, b)); }

        // What one seat may ask of the fight, so a log cannot do what no hand can (or keep the verifier busy for hours):
        // at most PerTick orders a tick, the rest dropped unlogged; and the men sent somewhere (each a path search)
        // from a budget of PathBurst that refills PathRate a tick, about ten whole-army orders in a burst and two a second.
        public const int PerTick = 64, PathBurst = 900, PathRate = 10;
        readonly int[] seatTick = new int[Seats], seatOrders = new int[Seats], seatPaths = new int[Seats], seatPathTick = new int[Seats];

        bool Paths(int p, int n)
        {
            int used = Mathf.Max(0, seatPaths[p] - (Tick - seatPathTick[p]) * PathRate);
            seatPathTick[p] = Tick;
            seatPaths[p] = used;
            if (used + n > PathBurst)
            {
                if (!Bench.Running && mode != Mode.Replay) hud.Toast(L.T("Too many orders at once"));
                return false;
            }
            seatPaths[p] = used + n;
            return true;
        }

        // The relay takes 40 commands a second from a player (a burst of 40) and drops the rest without a word. Orders
        // wait here and go out at 30 a second, so a big group's order or a long wall arrives whole, only a little later.
        readonly Queue<string> outbox = new Queue<string>();
        float sendTokens = 30f, sendAt;

        void SendOutbox()
        {
            float now = Time.unscaledTime;
            sendTokens = Mathf.Min(30f, sendTokens + (now - sendAt) * 30f);
            sendAt = now;
            while (outbox.Count > 0 && sendTokens >= 1f) { HordeCoopSend(outbox.Dequeue()); sendTokens -= 1f; }
        }

        // Written to the log, then run.
        bool Run(Order o)
        {
            int p = o.player;
            if (p < 0 || p >= Seats) return false;
            if (seatTick[p] != Tick) { seatTick[p] = Tick; seatOrders[p] = 0; }
            if (++seatOrders[p] > PerTick) return false;
            if (!LogFull)
            {
                if (LogLines >= LogCap)
                {
                    LogFull = true;
                    if (mode == Mode.Ranked) hud.Toast(L.T("Order log full: this run no longer counts for ranked"));
                }
                else
                {
                    orderLog.Append(Tick).Append(',');
                    o.Write(orderLog);
                    orderLog.Append('\n');
                    LogLines++;
                }
            }
            return Apply(o);
        }

        // At the start of every tick: the orders that are due, in the order they were given.
        void RunOrders()
        {
            if (mode == Mode.Replay)
            {
                while (replayAt < replay.Count && replay[replayAt].at <= Tick) Run(replay[replayAt++]);
                return;
            }
            if (mode == Mode.Coop)
            {
                int k = Tick - 1;
                if (k % coopTpt != 0) return;
                int turn = k / coopTpt;
                while (coopAt < coopIn.Count && coopIn[coopAt].at <= turn) Run(coopIn[coopAt++]);
                if (coopAt > 512) { coopIn.RemoveRange(0, coopAt); coopAt = 0; }
                return;
            }
            // A hand's own orders are never dropped for the cap: past PerTick they wait for the next tick.
            int n = Mathf.Min(pending.Count, PerTick);
            for (int i = 0; i < n; i++) Run(pending[i]);
            pending.RemoveRange(0, n);
        }

        // ---- who and what an order is about -------------------------------------------------------
        readonly List<int>[] seatUnits = new List<int>[Seats], seatPicks = new List<int>[Seats], seatLay = new List<int>[Seats];
        readonly List<Unit> crew = new List<Unit>();
        readonly List<Structure> pieces = new List<Structure>();
        readonly List<Vector2Int> layCells = new List<Vector2Int>();
        readonly List<float> layYaws = new List<float>();
        readonly List<Vector3> linePos = new List<Vector3>();
        readonly List<Unit> lineMen = new List<Unit>();

        static List<int> Seat(List<int>[] a, int p) { return a[p] ?? (a[p] = new List<int>()); }

        // The units list is in id order (ids are handed out as men are added, and removal keeps the order).
        public Unit UnitById(int id)
        {
            int lo = 0, hi = units.Count - 1;
            while (lo <= hi)
            {
                int m = (lo + hi) >> 1, k = units[m].id;
                if (k == id) return units[m].dead ? null : units[m];
                if (k < id) lo = m + 1; else hi = m - 1;
            }
            return null;
        }

        public Structure StructById(int id)
        {
            for (int i = 0; i < structures.Count; i++) if (structures[i].id == id) return structures[i].dead ? null : structures[i];
            return null;
        }

        public Building BuildingById(int id) { return id >= 0 && id < city.buildings.Count && city.buildings[id].id == id ? city.buildings[id] : null; }

        List<Unit> Crew(int p)
        {
            crew.Clear();
            var ids = seatUnits[p];
            if (ids == null) return crew;
            for (int i = 0; i < ids.Count; i++)
            {
                var u = UnitById(ids[i]);
                if (u != null && !crew.Contains(u)) crew.Add(u);
            }
            return crew;
        }

        // The picked pieces that are still there; for Remove, only walls and guns (never the post, a base or a building).
        List<Structure> Pieces(int p, bool remove)
        {
            pieces.Clear();
            var ids = seatPicks[p];
            if (ids == null) return pieces;
            for (int i = 0; i < ids.Count; i++)
            {
                var s = StructById(ids[i]);
                if (s == null || pieces.Contains(s)) continue;
                if (remove && (s.type == StructType.HQ || s.type == StructType.Fob || s.works != null)) continue;
                pieces.Add(s);
            }
            return pieces;
        }

        static bool Kind(int t) { return t >= 0 && t < UnitSpec.Count; }
        // The kinds laid as single pieces: walls, wire, guns, barrels and pits.
        static bool Piece(int t)
        {
            var k = (StructType)t;
            return k == StructType.Sandbag || k == StructType.Wire || k == StructType.Nest || k == StructType.Barrier || k == StructType.Barrel || k == StructType.Mortar;
        }

        // Every order, checked as if it came from someone out to break the game: what is not allowed does nothing.
        bool Apply(Order o)
        {
            int p = o.player;
            if (p < 0 || p >= Seats || state != GameState.Playing) return false;
            Structure s;
            Building b;
            Unit u;
            switch (o.op)
            {
                case Op.Sel:
                case Op.Pick:
                {
                    var l = Seat(o.op == Op.Sel ? seatUnits : seatPicks, p);
                    if (o.a0 == 0) l.Clear();
                    for (int i = 1; i < o.n && l.Count < 600; i++) l.Add(o[i]);
                    return true;
                }
                case Op.Move:
                    if (Crew(p).Count == 0 || !Paths(p, crew.Count)) return false;
                    SendCrew(crew, Spot(o.a0, o.a1), o.a2 != 0);
                    Marked(p, Spot(o.a0, o.a1));
                    return true;
                case Op.Line:
                {
                    if (Crew(p).Count == 0 || !Paths(p, crew.Count)) return false;
                    float yaw = PlanLine(crew, Spot(o.a0, o.a1), Spot(o.a2, o.a3), linePos, lineMen);
                    for (int i = 0; i < lineMen.Count; i++) lineMen[i].MoveTo(linePos[i], yaw);
                    Marked(p, Spot(o.a0, o.a1));
                    return true;
                }
                case Op.Go:
                    if ((u = UnitById(o.a0)) == null || !Paths(p, 1)) return false;
                    if (o.a4 != 0) u.Follow(Spot(o.a1, o.a2)); else u.MoveTo(Spot(o.a1, o.a2), Fd(o.a3));
                    return true;
                case Op.Stop:
                    foreach (var m in Crew(p)) m.Stop();
                    return crew.Count > 0;
                case Op.Back: return Crew(p).Count > 0 && Paths(p, crew.Count) && FallBack(crew);
                case Op.Out:
                    if (Crew(p).Count == 0 || !Paths(p, crew.Count)) return false;
                    foreach (var m in crew) if (m.house != null) m.MoveTo(m.DoorStep);
                    return true;
                case Op.Occupy: return Crew(p).Count > 0 && Paths(p, crew.Count) && Occupy(crew);
                case Op.Enter:
                    if ((b = BuildingById(o.a0)) == null || b.destroyed || Crew(p).Count == 0 || !Paths(p, crew.Count)) return false;
                    return OrderGarrison(b, crew) > 0;
                case Op.EnterOne:
                    return (u = UnitById(o.a0)) != null && (b = BuildingById(o.a1)) != null && !b.destroyed && Paths(p, 1) && u.Garrison(b);
                case Op.Empty:
                    if ((b = BuildingById(o.a0)) == null || b.garrison.Count == 0 || !Paths(p, b.garrison.Count)) return false;
                    crew.Clear();
                    crew.AddRange(b.garrison);
                    foreach (var m in crew) m.MoveTo(m.DoorStep);
                    return true;
                case Op.Train: return (s = StructById(o.a0)) != null && Kind(o.a1) && TrainAt(s, (UnitType)o.a1);
                case Op.TrainAny: return Kind(o.a0) && Train((UnitType)o.a0);
                case Op.Unqueue:
                    if ((s = StructById(o.a0)) == null || s.works == null) return false;
                    CancelQueue(s, o.a1);
                    return true;
                case Op.Repeat:
                    if ((s = StructById(o.a0)) == null || s.works == null) return false;
                    s.works.repeat = o.a1 != 0;
                    if (o.a1 != 0 && Kind(o.a2)) { s.works.last = (UnitType)o.a2; s.works.ordered = true; }
                    return true;
                case Op.Rally:
                {
                    Vector3 at = Spot(o.a1, o.a2);
                    if (o.a0 == 0)
                    {
                        rally = at;
                        hasRally = true;
                        hud.Toast(L.T("New troops will go here"));
                        sfx.Ui(sfx.click, 0.6f);
                        return true;
                    }
                    if ((s = StructById(o.a0)) == null || s.works == null) return false;
                    SetRally(s, at, o.a3 >= 0 ? BuildingById(o.a3) : null, o.a4 != 0 ? UnitById(o.a4) : null);
                    return true;
                }
                case Op.Arrive:
                    s = o.a0 == 0 ? hq : StructById(o.a0);
                    if (s == null || s.dead || s != hq && s.type != StructType.Fob) return false;
                    arrival = s == hq ? null : s;
                    hasRally = false;
                    hud.Toast(L.T("Reinforcements will arrive here"));
                    return true;
                // Only the buildings the deck offers: never a second post.
                case Op.Site: return o.a0 >= 0 && o.a0 <= (int)StructType.Helipad && SiteSpec.Placeable((StructType)o.a0) && o.a3 >= 0 && o.a3 < 4 && MapGrid.In(o.a1, o.a2) && PlaceSite((StructType)o.a0, o.a1, o.a2, o.a3) != null;
                case Op.Place: return Piece(o.a0) && TryPlace((StructType)o.a0, o.a1, o.a2, Fd(o.a3));
                case Op.Lay:
                {
                    var l = Seat(seatLay, p);
                    // A run's first part starts it afresh: parts of an earlier run that never got its last are dropped.
                    if ((o.a1 & 2) != 0) l.Clear();
                    for (int i = 2; i + 1 < o.n && l.Count < 1200; i += 2) { l.Add(o[i]); l.Add(o[i + 1]); }
                    if ((o.a1 & 1) != 0) return true;
                    layCells.Clear();
                    layYaws.Clear();
                    for (int i = 0; i + 1 < l.Count; i += 2)
                    {
                        if (l[i] < 0 || l[i] >= MapGrid.N * MapGrid.N) continue;
                        layCells.Add(new Vector2Int(l[i] % MapGrid.N, l[i] / MapGrid.N));
                        layYaws.Add(Fd(l[i + 1]));
                    }
                    l.Clear();
                    return Piece(o.a0) && layCells.Count > 0 && PlaceRun((StructType)o.a0, layCells, layYaws) > 0;
                }
                case Op.Undo: return Undo() > 0;
                case Op.Repair: return Pieces(p, false).Count > 0 && Repair(pieces);
                case Op.Improve: return Pieces(p, false).Count > 0 && Upgrade(pieces);
                case Op.Remove:
                    if (Pieces(p, true).Count == 0) return false;
                    Salvage(pieces);
                    return true;
                case Op.Restore: Restore(); return true;
                case Op.Sell:
                    if ((s = StructById(o.a0)) == null) return false;
                    SellSite(s);
                    return true;
                case Op.Cancel:
                    if ((s = StructById(o.a0)) == null) return false;
                    CancelSite(s);
                    return true;
                case Op.Addon: return (s = StructById(o.a0)) != null && s.works != null && o.a1 >= 1 && o.a1 <= (int)AddOn.Bay && BuildAddon(s, (AddOn)o.a1);
                case Op.Unaddon:
                    if ((s = StructById(o.a0)) == null || s.works == null) return false;
                    CancelAddon(s);
                    return true;
                case Op.Research: return (s = StructById(o.a0)) != null && o.a1 >= 0 && o.a1 <= (int)Tech.Spectre && StartResearch(s, (Tech)o.a1);
                case Op.Unresearch:
                    if ((s = StructById(o.a0)) == null) return false;
                    CancelResearch(s);
                    return true;
                // Forward bases and depots are the old rules' only, as the interface has them.
                case Op.Fob: return Classic && (b = BuildingById(o.a0)) != null && BuildFob(b);
                case Op.FobAt: return Classic && BuildFobAt(Spot(o.a0, o.a1));
                case Op.Secure: return Classic && (b = BuildingById(o.a0)) != null && Secure(b);
                case Op.Charge: return (b = BuildingById(o.a0)) != null && Demolish(b);
                case Op.Disarm:
                    if ((b = BuildingById(o.a0)) == null || !b.Charged) return false;
                    Disarm(b);
                    return true;
                // In co-op the cards seen are named too (offersDrawn when the press was made): of two players pressing
                // at once only the first counts, and nobody takes a card from a draw he never saw.
                case Op.Take:
                    if (o.a0 < 0 || o.a0 >= offers.Count || !MayPick(p) || o.n > 1 && o.a1 != offersDrawn) return false;
                    TakeOffer(o.a0);
                    return true;
                case Op.Reroll:
                    if (offers.Count == 0 || !MayPick(p) || o.n > 0 && o.a0 != offersDrawn) return false;
                    Reroll();
                    return true;
                case Op.Later:
                    // Only the screen of whoever said it closes.
                    if (mode != Mode.Coop || p == you) OpenDraft(false);
                    return true;
                case Op.Wave:
                    if (waveActive || waveTimer <= 1.5f) return false;
                    CallNextWave();
                    return true;
                case Op.Strike:
                {
                    // Only the line's way is taken from the order: its length is always one, so the bombs fall 6.2 m apart.
                    float ax = o.a2 / 1e6f, az = o.a3 / 1e6f, len = ax * ax + az * az;
                    if (len < 0.25f || len > 4f) return false;
                    return CallAirstrike(Spot(o.a0, o.a1), new Vector3(ax, 0, az).normalized);
                }
                case Op.Gunship: return CallGunship(Spot(o.a0, o.a1));
                case Op.Spectre: return CallSpectre(Spot(o.a0, o.a1), o.a2 == NoYaw ? CameraRig.NorthYaw : Fm(o.a2));
                case Op.Shot: return spectre != null && spectre.Fire(Spot(o.a0, o.a1), o.a2, Spot(o.a3, o.a4));
                case Op.Leave:
                    if (spectre == null) return false;
                    spectre.End();
                    return true;
                case Op.Buy:
                    if (!Kind(o.a0) || !Classic) return false;
                    Buy((UnitType)o.a0);
                    return true;
                case Op.Ping: Pinged(p, Spot(o.a0, o.a1)); return true;
                case Op.Quit:
                    gaveUp = true;
                    End(false);
                    return true;
            }
            return false;
        }

        // ---- a group's orders, worked out in the simulation -------------------------------------------
        // Who stands in front: short reach first, long reach behind, the medic at the back.
        static readonly int[] RankOf = { 2, 1, 0, 3, 5, 4, 0, 6, 7, 8 };
        static readonly System.Comparison<Unit> ByRank = (x, y) => { int c = RankOf[(int)x.type] - RankOf[(int)y.type]; return c != 0 ? c : x.id - y.id; };
        readonly List<Unit> rankFoot = new List<Unit>(), rankRest = new List<Unit>();

        void SortRanks(List<Unit> who)
        {
            rankFoot.Clear();
            rankRest.Clear();
            for (int i = 0; i < who.Count; i++) if (who[i] != null && !who[i].dead) (who[i].Infantry ? rankFoot : rankRest).Add(who[i]);
            rankFoot.Sort(ByRank);
            rankRest.Sort(ByRank);
        }

        // In formation at dest, facing the way they go: men in a square, vehicles in a row behind.
        void SendCrew(List<Unit> who, Vector3 dest, bool after)
        {
            if (who.Count == 0) return;
            Vector3 c = Vector3.zero;
            foreach (var m in who) c += m.transform.position;
            c /= who.Count;
            Vector3 fwd = dest - c;
            fwd.y = 0;
            fwd = fwd.sqrMagnitude < 0.01f ? Vector3.forward : fwd.normalized;
            Vector3 right = new Vector3(fwd.z, 0, -fwd.x);
            float back = 0;
            SortRanks(who);
            for (int f = 0; f < 2; f++)
            {
                bool foot = f == 0;
                var l = foot ? rankFoot : rankRest;
                int cols = foot ? Mathf.CeilToInt(Mathf.Sqrt(l.Count)) : Mathf.Max(1, Mathf.Min(4, l.Count));
                float gap = foot ? 1.7f : 5f;
                if (!foot && back > 0) back += 2.5f;
                for (int i = 0; i < l.Count; i++)
                {
                    int col = i % cols, row = i / cols, inRow = Mathf.Min(cols, l.Count - row * cols);
                    Vector3 slot = dest + right * ((col - (inRow - 1) * 0.5f) * gap) - fwd * (back + row * gap);
                    if (after) l[i].Follow(slot); else l[i].MoveTo(slot);
                }
                if (l.Count > 0) back += Mathf.CeilToInt(l.Count / (float)cols) * gap;
            }
        }

        bool FallBack(List<Unit> who)
        {
            if (who.Count == 0) return false;
            Vector3 c = Vector3.zero;
            foreach (var m in who) c += m.transform.position;
            c /= who.Count;
            Vector3 at = NearestBase(c);
            SendCrew(who, at + (c - at).normalized * 9f, false);
            return true;
        }

        bool Occupy(List<Unit> who)
        {
            var foot = new List<Unit>();
            foreach (var m in who) if (m.Infantry && !m.Sheltered && m.house == null) foot.Add(m);
            if (foot.Count == 0) return false;
            Vector3 c = Vector3.zero;
            foreach (var m in foot) c += m.transform.position;
            var b = NearestBuilding(c / foot.Count, Mathf.Min(foot.Count, Building.MaxGarrison)) ?? NearestBuilding(c / foot.Count, 1);
            if (b != null) return OrderGarrison(b, foot) > 0;
            sfx.Ui(sfx.deny, 0.5f);
            return false;
        }

        // A line from a to b, facing away from the base it stands in front of: each place (at) with its man (men), and
        // the way they face. Within a rank each place goes to the nearest man, so nobody crosses the line. The preview
        // of a line drawn on screen comes from here too.
        public float PlanLine(List<Unit> who, Vector3 a, Vector3 b, List<Vector3> at, List<Unit> men)
        {
            at.Clear();
            men.Clear();
            a.y = b.y = 0;
            Vector3 dir = b - a;
            float len = Mathf.Max(0.5f, dir.magnitude);
            dir /= len;
            Vector3 fwd = new Vector3(-dir.z, 0, dir.x);
            Vector3 mid = (a + b) * 0.5f;
            if (Vector3.Dot(fwd, mid - NearestBase(mid)) < 0) fwd = -fwd;
            float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg, back = 0;
            SortRanks(who);
            for (int f = 0; f < 2; f++)
            {
                bool foot = f == 0;
                var l = foot ? rankFoot : rankRest;
                if (l.Count == 0) continue;
                float tight = foot ? 1.15f : 5f;
                int perRow = Mathf.Max(1, Mathf.Min(l.Count, Mathf.FloorToInt(len / tight) + 1)), first = at.Count;
                if (!foot && back > 0) back += 2.5f;
                for (int i = 0; i < l.Count; i++)
                {
                    int row = i / perRow, col = i % perRow, inRow = Mathf.Min(perRow, l.Count - row * perRow);
                    float t = inRow == 1 ? 0.5f : col / (float)(inRow - 1);
                    at.Add(a + dir * (len * t) - fwd * (back + row * (tight + 0.4f)));
                    men.Add(l[i]);
                }
                for (int r = 0; r < l.Count; r += perRow)
                {
                    int end = Mathf.Min(l.Count, r + perRow);
                    var left = l.GetRange(r, end - r);
                    for (int i = r; i < end; i++)
                    {
                        Unit best = null;
                        float bd = float.MaxValue;
                        foreach (var m in left)
                        {
                            float d = (m.transform.position - at[first + i]).sqrMagnitude;
                            if (d < bd) { bd = d; best = m; }
                        }
                        left.Remove(best);
                        men[first + i] = best;
                    }
                }
                back += Mathf.CeilToInt(l.Count / (float)perRow) * (tight + 0.4f);
            }
            return yaw;
        }

        // ---- the orders a player (or the autopilot) gives ------------------------------------------------
        // Before an order for a group: who is in it, in parts of seven. The group is sent again with every order,
        // so whatever another hand did to it in between does not matter.
        public void SendGroup(List<Unit> who)
        {
            var o = new Order(Op.Sel, 0);
            for (int i = 0; i < who.Count; i++)
            {
                var m = who[i];
                if (m == null || m.dead) continue;
                if (o.n == Order.Max) { Do(o); o = new Order(Op.Sel, 1); }
                o.Add(m.id);
            }
            Do(o);
        }

        public void SendPick(List<Structure> run)
        {
            var o = new Order(Op.Pick, 0);
            for (int i = 0; i < run.Count; i++)
            {
                if (run[i] == null || run[i].dead) continue;
                if (o.n == Order.Max) { Do(o); o = new Order(Op.Pick, 1); }
                o.Add(run[i].id);
            }
            Do(o);
        }

        public bool OrderMove(List<Unit> who, Vector3 dest, bool after) { SendGroup(who); return Do(new Order(Op.Move, Mm(dest.x), Mm(dest.z), after ? 1 : 0)); }
        public bool OrderLine(List<Unit> who, Vector3 a, Vector3 b) { SendGroup(who); return Do(new Order(Op.Line, Mm(a.x), Mm(a.z), Mm(b.x), Mm(b.z))); }
        public bool OrderGroup(List<Unit> who, Op op) { SendGroup(who); return Do(op); }
        public bool SendIn(Building b, List<Unit> who) { SendGroup(who); return Do(Op.Enter, b.id); }
        public bool OrderMove(Unit u, Vector3 p, float yaw = float.NaN) { return Do(new Order(Op.Go, u.id, Mm(p.x), Mm(p.z), Md(yaw)).Add(0)); }
        public bool OrderEnter(Unit u, Building b) { return Do(Op.EnterOne, u.id, b.id); }
        public bool OrderTrain(Structure s, UnitType t) { return s != null && Do(Op.Train, s.id, (int)t); }
        public bool OrderTrainAny(UnitType t) { return Do(Op.TrainAny, (int)t); }
        public bool OrderRepeat(Structure s, bool on, int kind) { return Do(new Order(Op.Repeat, s.id, on ? 1 : 0, kind)); }
        public bool OrderRally(Structure s, Vector3 p, Building house, Unit unit) { return Do(new Order(Op.Rally, s != null ? s.id : 0, Mm(p.x), Mm(p.z), house != null ? house.id : -1).Add(unit != null ? unit.id : 0)); }
        public bool OrderSite(StructType t, int cx, int cy, int rot) { return Do(new Order(Op.Site, (int)t, cx, cy, rot)); }
        public bool OrderPlace(StructType t, int cx, int cy, float yaw = float.NaN) { return Do(new Order(Op.Place, (int)t, cx, cy, Md(yaw))); }
        public bool OrderPieces(Op op, List<Structure> run) { SendPick(run); return Do(op); }
        public bool OrderStrike(Vector3 at, Vector3 axis) { return Do(new Order(Op.Strike, Mm(at.x), Mm(at.z), Mathf.RoundToInt(axis.x * 1e6f), Mathf.RoundToInt(axis.z * 1e6f))); }
        public bool OrderAt(Op op, Vector3 at) { return Do(op, Mm(at.x), Mm(at.z)); }
        public bool OrderSpectre(Vector3 at, float yaw) { return Do(new Order(Op.Spectre, Mm(at.x), Mm(at.z), Md(yaw))); }

        // A run of walls: three cells to an order, the last says put them down.
        public void OrderLay(StructType t, List<Vector2Int> cells, List<float> yaws)
        {
            if (cells.Count == 0) return;
            var o = new Order(Op.Lay, (int)t, 3);
            for (int i = 0; i < cells.Count; i++)
            {
                if (o.n == Order.Max) { Do(o); o = new Order(Op.Lay, (int)t, 1); }
                o.Add(cells[i].y * MapGrid.N + cells[i].x);
                o.Add(Md(yaws[i]));
            }
            o.a1 &= 2;
            Do(o);
        }

        // Pause and resume: the player's own, but in co-op the relay's, for everyone.
        public void AskPause()
        {
            if (mode == Mode.Coop) { if (state == GameState.Playing || state == GameState.Paused) HordeCoopAsk(state == GameState.Paused ? "resume" : "pause"); return; }
            TogglePause();
        }

        // Leaving a run from the pause menu. A ranked run ends where it stands, by an order the replay sees too.
        public bool LeaveRun()
        {
            if (mode == Mode.Coop) { HordeCoopAsk("leave"); return false; }
            if (mode != Mode.Ranked || state != GameState.Paused) return false;
            Do(Op.Quit);
            TogglePause();
            return true;
        }

        bool gaveUp;
        // The run was left by RESTART RUN (Hud.BuildPause): the page is told, so a ranked one asks for a new ticket by
        // itself. Only on the end report; the run log and the hash know it as a quit.
        public bool again;

        // ---- the run's reports ----------------------------------------------------------------------
        // The score (Game.Score) is the one number ranked, the bench and a replay agree on. doneWave: the wave that
        // ended in this tick (the wave clock can end one and sound the next in the same tick).
        int doneWave;
        bool waveDone, told;
        readonly StringBuilder json = new StringBuilder();

        // At the end of the tick a wave ended in: its number, the tick, the state hash and the score so far.
        void WaveDone()
        {
            if (mode != Mode.Ranked && mode != Mode.Replay) return;
            string h = Hash().ToString("x16");
            if (mode == Mode.Replay) { replayWaves.Append(replayWaves.Length > 0 ? "," : "").Append("{\"wave\":").Append(doneWave).Append(",\"tick\":").Append(Tick).Append(",\"hash\":\"").Append(h).Append("\",\"score\":").Append(Score()).Append('}'); return; }
            json.Length = 0;
            json.Append("{\"wave\":").Append(doneWave).Append(",\"tick\":").Append(Tick).Append(",\"hash\":\"").Append(h).Append("\",\"score\":").Append(Score()).Append('}');
            HordeWave(json.ToString());
        }

        // Once, when the run is over: to the page (or, in a replay, the result).
        void RunDone()
        {
            if (told) return;
            told = true;
            string h = Hash().ToString("x16");
            if (mode == Mode.Replay) { ReplayResult(null); return; }
            bool ranked = mode == Mode.Ranked && !LogFull;
            json.Length = 0;
            json.Append("{\"mode\":\"").Append(ranked ? "ranked" : mode == Mode.Coop ? "coop" : "solo").Append("\",\"wave\":").Append(wave).Append(",\"tick\":").Append(Tick)
                .Append(",\"score\":").Append(Score()).Append(",\"hash\":\"").Append(h).Append('"');
            if (ranked)
            {
                json.Append(",\"log\":\"");
                for (int i = 0; i < orderLog.Length; i++) { char c = orderLog[i]; if (c == '\n') json.Append("\\n"); else json.Append(c); }
                json.Append('"');
            }
            if (again) json.Append(",\"again\":true");
            json.Append('}');
            HordeRunEnd(json.ToString());
        }

        // ---- ranked ------------------------------------------------------------------------------------
        [System.Serializable] class RankedSetup { public long seed; public string ticket; }
        // until: the tick the player claims the run ended at (0: none). The replay stops one tick past it.
        [System.Serializable] class ReplaySetup { public long seed; public int rules; public string log; public int until; }
        // The verifier sends the rules as {version, boardSize}; a plain number is taken too.
        [System.Serializable] class Rules { public int version; }
        [System.Serializable] class ReplaySetupFull { public long seed; public Rules rules; public string log; public int until; }
        [System.Serializable] public class Player { public int id; public string name; public bool here = true; }
        [System.Serializable] class CoopSetup { public long seed; public int you; public Player[] players; public int ticksPerTurn = 3, delay = 2; }
        [System.Serializable] class Roster { public Player[] players; }

        // The server's seed as the city's: the same rule here and in the replay. Zero would mean a fresh city.
        static int SeedOf(long s) { int v = unchecked((int)(uint)(s & 0xffffffffL)); return v != 0 ? v : 1; }

        // Real seconds the run has stood still (paused, the cards or the tech tree up): the server allows ten minutes.
        public float pausedFor;
        public const float PauseAllowed = 600f;

        // From the page: a ranked run on the server's seed. The city is built again from it.
        public void RankedStart(string text)
        {
            RankedSetup r = null;
            try { r = JsonUtility.FromJson<RankedSetup>(text); } catch (System.Exception) { }
            if (r == null || WebWarm.Busy) return;
            nextSeed = SeedOf(r.seed);
            nextMode = Mode.Ranked;
            Again = true;
            Restart();
        }

        // ---- replay ------------------------------------------------------------------------------------
        static string replayText;
        static int replayUntilNext;
        readonly List<Order> replay = new List<Order>();
        // replayUntil: the claimed last tick (0: none). A run still going past it cannot be the run claimed, so the
        // replay stops there with a verdict instead of playing on (up to half an hour of game) until the budget runs out.
        int replayAt, replayEnd, replayUntil;
        string replayBad;
        readonly StringBuilder replayWaves = new StringBuilder();

        // From the page (?replay): {seed, rules, log}. The answer comes back by HordeReplayResult.
        public void ReplayStart(string text)
        {
            ReplaySetup r = null;
            try
            {
                int k = text == null ? -1 : text.IndexOf("\"rules\"", System.StringComparison.Ordinal);
                if (k >= 0) { k = text.IndexOf(':', k) + 1; while (k > 0 && k < text.Length && char.IsWhiteSpace(text[k])) k++; }
                if (k > 0 && k < text.Length && text[k] == '{')
                {
                    var f = JsonUtility.FromJson<ReplaySetupFull>(text);
                    if (f != null) r = new ReplaySetup { seed = f.seed, rules = f.rules == null ? 0 : f.rules.version, log = f.log, until = f.until };
                }
                else r = JsonUtility.FromJson<ReplaySetup>(text);
            }
            catch (System.Exception) { }
            if (r == null) { HordeReplayResult(Failed("not a replay")); return; }
            if (r.rules != 1) { HordeReplayResult(Failed("unknown rules")); return; }
            nextSeed = SeedOf(r.seed);
            nextMode = Mode.Replay;
            replayText = r.log ?? "";
            replayUntilNext = Mathf.Max(0, r.until);
            Again = true;
            Restart();
        }

        // The bench's -replay, before StartRun: this run plays the log back.
        public void Replay(string text) { mode = Mode.Replay; replayText = text; LoadReplay(); }

        void LoadReplay()
        {
            replay.Clear();
            replayAt = replayEnd = 0;
            replayUntil = replayUntilNext;
            replayUntilNext = 0;
            replayBad = null;
            string s = replayText ?? "";
            replayText = null;
            int line = 0, last = 0, onTick = 0;
            for (int i = 0; i < s.Length;)
            {
                int e = s.IndexOf('\n', i);
                if (e < 0) e = s.Length;
                int to = e > i && s[e - 1] == '\r' ? e - 1 : e;
                line++;
                if (to > i)
                {
                    if (!Order.Parse(s, i, to, true, out Order o) || o.at < last || o.at < 1) { replayBad = "bad log line " + line; break; }
                    // No hand gives more than PerTick orders a tick, and no run more than LogCap: the game drops them unlogged.
                    onTick = o.at == last ? onTick + 1 : 1;
                    if (onTick > PerTick || replay.Count >= LogCap) { replayBad = onTick > PerTick ? "too many orders at tick " + o.at : "log too long"; break; }
                    last = o.at;
                    replay.Add(o);
                }
                i = e + 1;
            }
            replayEnd = last;
        }

        // A replay's frame: as many ticks as fit in about 12 ms, nothing drawn, and the answer once it is over.
        void ReplayFrame()
        {
            rig.inputEnabled = false;
            if (state != GameState.Playing || told) return;
            if (replayBad != null) { ReplayResult(replayBad); return; }
            float until = Time.realtimeSinceStartup + 0.012f;
            do
            {
                Step();
                if (state == GameState.Playing && replayUntil > 0 && Tick > replayUntil) { ReplayResult("the run went on past the claimed tick " + replayUntil); return; }
                // The log ran out and the post still stands half an hour later: it cannot be the run it claims.
                if (state == GameState.Playing && replayAt >= replay.Count && Tick > replayEnd + 54000) { ReplayResult("the log ended and the post still stood"); return; }
            }
            while (state == GameState.Playing && !Bench.Running && Time.realtimeSinceStartup < until);
        }

        // The server reads "error"; "reason" says the same.
        static string Failed(string why) { return "{\"ok\":false,\"error\":\"" + why + "\",\"reason\":\"" + why + "\"}"; }

        void ReplayResult(string fail)
        {
            told = true;
            if (fail != null) { HordeReplayResult(Failed(fail)); state = GameState.Ended; return; }
            json.Length = 0;
            json.Append("{\"ok\":true,\"wave\":").Append(wave).Append(",\"tick\":").Append(Tick).Append(",\"score\":").Append(Score())
                .Append(",\"hash\":\"").Append(Hash().ToString("x16")).Append("\",\"waves\":[").Append(replayWaves).Append("]}");
            HordeReplayResult(json.ToString());
        }

        // ---- co-op ---------------------------------------------------------------------------------------
        // Orders of the turns received and not yet run (the turn in .at), and how many turns have come, in order.
        static readonly List<Order> coopIn = new List<Order>();
        static int turnsIn, coopTpt = 3, coopAt;
        public static int you;
        public static Player[] players = new Player[0];
        readonly StringBuilder coopText = new StringBuilder();
        // What co-op would have sent, for the bench.
        public readonly List<string> coopOut = new List<string>();
        float coopWait;
        // Catching up: the frame runs ticks until this real time (0: not catching up), at most CatchUpBudget seconds.
        float catchUpUntil;
        const float CatchUpBudget = 0.02f;

        static void CoopReset(int me, Player[] who, int tpt)
        {
            coopIn.Clear();
            turnsIn = coopAt = 0;
            coopTpt = tpt > 0 && tpt <= 30 ? tpt : 3;
            you = me;
            players = who ?? new Player[0];
        }

        // From the page: a co-op match on this seed, these players (this one is 'you'), turns of ticksPerTurn ticks.
        public void CoopStart(string text)
        {
            CoopSetup c = null;
            try { c = JsonUtility.FromJson<CoopSetup>(text); } catch (System.Exception) { }
            if (c == null || c.players == null || c.players.Length == 0) return;
            CoopReset(c.you, c.players, c.ticksPerTurn);
            nextSeed = SeedOf(c.seed);
            nextMode = Mode.Coop;
            Again = true;
            Restart();
        }

        // The bench's -lockstep, before StartRun: one seat, turns fed by the bench.
        public void Lockstep()
        {
            CoopReset(0, new[] { new Player { id = 0, name = "BENCH" } }, 3);
            mode = Mode.Coop;
        }

        // From the page: turn n and its orders, "n;player:op,arg,arg;player:op". Turns come in order, each once.
        public void CoopTurn(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            int i = 0, n = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9' && n < 100000000) n = n * 10 + (s[i++] - '0');
            if (i == 0 || n != turnsIn) return;
            turnsIn++;
            while (i < s.Length && s[i] == ';')
            {
                int from = ++i, e = s.IndexOf(';', i);
                if (e < 0) e = s.Length;
                int colon = s.IndexOf(':', from);
                i = e;
                if (colon < 0 || colon >= e || colon == from || colon - from > 2) continue;
                int p = 0;
                for (int k = from; k < colon; k++) p = s[k] >= '0' && s[k] <= '9' ? p * 10 + (s[k] - '0') : -1000;
                if (p < 0 || p >= Seats || !Order.Parse(s, colon + 1, e, false, out Order o)) continue;
                o.player = p;
                o.at = n;
                coopIn.Add(o);
            }
        }

        // Ticks this frame may run: only those whose turn has come. A little behind, the clock's and one more a frame;
        // far behind (a long stall, a slow machine), as many as a frame may run.
        int CoopTicks(int clock)
        {
            int ready = turnsIn * coopTpt - Tick;
            if (ready <= 0)
            {
                coopWait += Time.unscaledDeltaTime;
                if (coopWait > 0.5f) hud.Waiting(true);
                return 0;
            }
            coopWait = 0;
            hud.Waiting(false);
            if (Bench.Running) return 1;
            // Far behind (a reload replays the match from turn 0): all of it, and Update stops once the frame's
            // catch-up time is spent, never before MaxTicks. Six ticks a frame made a reload ten minutes into a match
            // take most of a minute to come back.
            if (ready > 3 * coopTpt) { catchUpUntil = Time.realtimeSinceStartup + CatchUpBudget; return ready; }
            catchUpUntil = 0f;
            return Mathf.Min(ready, ready > coopTpt ? Mathf.Min(clock + 1, MaxTicks) : clock);
        }

        public void CoopPaused(string on)
        {
            if (mode != Mode.Coop) return;
            bool want = on == "1";
            if (want == (state == GameState.Paused) || state != GameState.Playing && state != GameState.Paused) return;
            TogglePause();
        }

        public void CoopPlayers(string text)
        {
            Roster r = null;
            try { r = JsonUtility.FromJson<Roster>("{\"players\":" + text + "}"); } catch (System.Exception) { }
            if (r == null || r.players == null) return;
            // The seats stay in the order the match began with (the draft goes round them); only who is here changes.
            foreach (var q in r.players) foreach (var p in players) if (p.id == q.id) { p.here = q.here; if (!string.IsNullOrEmpty(q.name)) p.name = q.name; }
            if (mode == Mode.Coop) hud.Roster(RosterText());
        }

        public string RosterText()
        {
            var sb = new StringBuilder();
            foreach (var p in players) sb.Append(p.id == you ? "> " : "").Append(Name(p.id)).Append(p.here ? "" : "   " + L.T("GONE")).Append('\n');
            return sb.ToString().TrimEnd();
        }

        public static string Name(int id)
        {
            foreach (var p in players) if (p.id == id) return string.IsNullOrEmpty(p.name) ? L.F("PLAYER {0}", id + 1) : L.Up(p.name);
            return L.F("PLAYER {0}", id + 1);
        }

        public void CoopDesync(string tick)
        {
            if (mode != Mode.Coop || state == GameState.Title || state == GameState.Ended) return;
            Stopped(L.F("Out of step with the other players at tick {0}. The match cannot go on.", tick));
        }

        public void CoopEnd(string unused)
        {
            if (mode != Mode.Coop || state == GameState.Title || state == GameState.Ended) return;
            Stopped(L.T("The match is over."));
        }

        // A co-op run stopped from outside the fight: the end screen with the reason.
        void Stopped(string why)
        {
            if (state == GameState.Paused) state = GameState.Playing;
            stopWhy = why;
            End(false);
            RunDone();
        }
        string stopWhy;

        // The draft in co-op goes round the players by wave; after 20 s (in ticks, so every machine agrees) anyone may.
        // By the wave the cards were earned in, not the one running now: cards left untaken when the next wave
        // sounded stay with the player whose turn they were.
        int offersTick;
        public int Picker
        {
            get
            {
                if (players.Length == 0) return you;
                int c = players.Length, w = owedKeys.Count > 0 ? owedKeys.Peek().x : wave, k = ((w - 1) % c + c) % c;
                return players[k].id;
            }
        }
        bool MayPick(int p) { return mode != Mode.Coop || p == Picker || Tick - offersTick >= 600; }
        public bool MayTake { get { return MayPick(you); } }
        public string DraftNote()
        {
            if (mode != Mode.Coop) return null;
            if (Picker == you) return L.T("Your pick.");
            return MayTake ? L.F("{0} has not chosen: anyone may pick.", Name(Picker)) : L.F("{0} picks this one. Anyone may in {1} s.", Name(Picker), Mathf.CeilToInt((600 - (Tick - offersTick)) * TickDt));
        }

        // A mark on the ground with a name, for three seconds.
        void Pinged(int p, Vector3 at)
        {
            if (Bench.Running) return;
            fx.Ping(at);
            string who = mode == Mode.Coop ? Name(p) : L.T("PING");
            Raise(at, who, null, true);
            foreach (var a in alarms) if (a.text == who && (a.pos - at).sqrMagnitude < 1f) a.life = 3f;
            sfx.Ui(sfx.click, 0.6f, 1.4f);
        }

        // Another player's order: where it goes is shown, so nobody wonders why the men walked off.
        void Marked(int p, Vector3 at) { if (mode == Mode.Coop && p != you && !Bench.Running) fx.Ping(at); }

        // From the page: its own screen is over the game ("1") or gone ("0").
        public void Overlay(string on)
        {
            Covered = on == "1";
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = !Covered;
#endif
        }
    }
}
