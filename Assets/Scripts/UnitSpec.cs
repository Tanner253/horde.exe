using UnityEngine;

namespace Horde
{
    public enum UnitType { Rifle, Assault, Breacher, Gunner, Sniper, Grenadier, Flamer, Medic, Humvee }

    // What each kind of unit is: one row of numbers per type, read by everything that needs them.
    public class UnitSpec
    {
        public string name, plural, text, weapon, stance, reload;
        public int squad, cost, magazine;
        public float hp, speed, range, damage, interval, reloadTime, spread, radius = 0.45f, muzzle, gunZ;
        public int pierce, pellets;
        public Color tint;

        public static readonly UnitSpec[] All =
        {
            new UnitSpec { name = "Rifle Squad", plural = "RIFLES", squad = 4, cost = 120, hp = 100, speed = 4.4f, range = 25f, weapon = "ar15", stance = "kneel", reload = "kneel_reload", damage = 15f, interval = 0.13f, magazine = 24, reloadTime = 1.8f, spread = 0.12f, muzzle = 0.62f, gunZ = 0.16f, tint = new Color(1.45f, 1.36f, 1.2f), text = "Four riflemen. They kneel to fire, and hit at a good distance. The backbone of any line." },
            new UnitSpec { name = "Assault Team", plural = "ASSAULT", squad = 3, cost = 110, hp = 85, speed = 6.2f, range = 15f, weapon = "w_mp7", stance = "aim", reload = "reload", damage = 11f, interval = 0.07f, magazine = 36, reloadTime = 1.3f, spread = 0.2f, muzzle = 0.45f, tint = new Color(0.95f, 1.0f, 1.1f), text = "Three runners with submachine guns. Fastest on foot and they fire on the move. Good for plugging gaps." },
            new UnitSpec { name = "Breachers", plural = "BREACHERS", squad = 2, cost = 100, hp = 170, speed = 4.6f, range = 10f, weapon = "w_m3", stance = "aim", reload = "reload", damage = 42f, interval = 0.62f, magazine = 7, reloadTime = 2.2f, pellets = 1, muzzle = 0.83f, tint = new Color(0.85f, 0.8f, 0.72f), text = "Two armoured men with shotguns. Every shell tears through everything close in front of them." },
            new UnitSpec { name = "Machine Gunner", plural = "GUNNERS", squad = 1, cost = 150, hp = 130, speed = 3.4f, range = 29f, weapon = "w_ak", stance = "prone", reload = "prone_reload", damage = 18f, interval = 0.075f, magazine = 80, reloadTime = 3.6f, spread = 0.16f, pierce = 2, muzzle = 0.5f, tint = new Color(1.2f, 1.15f, 0.95f), text = "Lies down and pours fire into the crowd. Rounds carry on through the body they hit. Long reload." },
            new UnitSpec { name = "Sniper Team", plural = "SNIPERS", squad = 2, cost = 180, hp = 80, speed = 4.0f, range = 48f, weapon = "w_barrett", stance = "prone", reload = "prone_reload", damage = 190f, interval = 1.15f, magazine = 6, reloadTime = 3.2f, pierce = 5, muzzle = 1.1f, tint = new Color(0.9f, 0.98f, 0.78f), text = "Two marksmen with heavy rifles. One round goes through six bodies. Put them in a building: right-click it." },
            new UnitSpec { name = "Grenadier", plural = "GRENADIERS", squad = 1, cost = 130, hp = 100, speed = 4.2f, range = 30f, weapon = "w_m32", stance = "kneel", reload = "kneel_reload", damage = 150f, interval = 0.8f, magazine = 6, reloadTime = 4.5f, muzzle = 0.45f, tint = new Color(1.1f, 0.98f, 0.8f), text = "Six-shot launcher: lobs shells into the thickest of the crowd, over the heads of your own men. Throws a hand grenade while reloading." },
            new UnitSpec { name = "Flamethrower", plural = "FLAMERS", squad = 1, cost = 140, hp = 140, speed = 3.9f, range = 10.5f, weapon = "", stance = "aim", reload = "reload", magazine = 999, interval = 0.1f, muzzle = 0.9f, tint = new Color(0.95f, 0.82f, 0.66f), text = "Short reach. Burns everything in a cone, and the fire spreads with whoever it touches." },
            new UnitSpec { name = "Medic", plural = "MEDICS", squad = 1, cost = 130, hp = 110, speed = 5.0f, range = 12f, weapon = "w_mp7", stance = "aim", reload = "reload", damage = 9f, interval = 0.1f, magazine = 30, reloadTime = 1.6f, spread = 0.25f, muzzle = 0.45f, tint = new Color(1.5f, 1.5f, 1.55f), text = "Heals every soldier within eight metres, worst hurt first. Keep one behind each line." },
            new UnitSpec { name = "Gun Truck", plural = "TRUCKS", squad = 1, cost = 300, hp = 750, speed = 8.5f, range = 31f, weapon = "", magazine = 100, reloadTime = 2.5f, damage = 22f, interval = 0.085f, spread = 0.14f, pierce = 1, radius = 2f, tint = Color.white, text = "Armoured, fast, with a roof gun. Runs down whatever is in front of it." }
        };

        public static UnitSpec Of(UnitType t) { return All[(int)t]; }
        public static int Count { get { return All.Length; } }
    }
}
