using UnityEngine;

namespace Horde
{
    // Art bible
    // Style: grounded military diorama in flat overcast daylight. Muted concrete, asphalt and
    //        olive drab, realistic proportions, a light touch of film grain.
    // Mood:  a high, soft, slightly warm sun through haze; cool sky fill keeps shadows readable;
    //        pale haze swallows the distance. Gunfire and flame are the only saturated things.
    // Every colour in the project reads from here.
    public static class Palette
    {
        static Color H(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static readonly Color Asphalt = H("#3E4145");
        public static readonly Color RoadLine = H("#8A8672");
        public static readonly Color Sidewalk = H("#84857C");
        public static readonly Color Grass = H("#4C5F36");
        public static readonly Color Dirt = H("#6E5F47");
        public static readonly Color[] Facade = { H("#8C8177"), H("#6C7377"), H("#9A8C7A"), H("#7C6259") };
        public static readonly Color Roof = H("#565A60");
        public static readonly Color RoofProp = H("#70747A");
        public static readonly Color WindowDark = H("#11151A");
        public static readonly Color WindowLit = H("#FFC873");
        public static readonly Color Uniform = H("#6E6B48");
        public static readonly Color VehicleTan = H("#8E8462");
        public static readonly Color Gear = H("#262823");
        public static readonly Color Skin = H("#A9846A");
        public static readonly Color[] ZombieCloth = { H("#454A41"), H("#55443F"), H("#3A4350") };
        public static readonly Color ZombieSkin = H("#7C8770");
        public static readonly Color Corpse = H("#2B2724");
        public static readonly Color Blood = H("#3F0B0B");
        public static readonly Color Scorch = H("#0C0B0A");
        public static readonly Color Sandbag = H("#7D7357");
        public static readonly Color Metal = H("#3A3E42");
        public static readonly Color Tent = H("#B9B6A6");
        public static readonly Color CarDark = H("#1B1D21");
        public static readonly Color CarPale = H("#9C9E9C");
        public static readonly Color Tree = H("#2F4426");
        public static readonly Color Trunk = H("#3D3226");
        public static readonly Color Rubble = H("#6A655C");
        public static readonly Color Shadow = H("#0B0F15");
        public static readonly Color Sun = H("#FFF1DC");
        public static readonly Color Haze = H("#AEB8BF");
        public static readonly Color AmbientSky = H("#9DB0C6");
        public static readonly Color AmbientEquator = H("#868B8E");
        public static readonly Color AmbientGround = H("#5C5548");
        public static readonly Color Fire = H("#FF8A2A");
        public static readonly Color FireCore = H("#FFD98A");
        public static readonly Color Smoke = H("#2A2826");
        public static readonly Color Dust = H("#8E8474");
        public static readonly Color Tracer = H("#FFE2A0");
        public static readonly Color Accent = H("#E8B84A");
        public static readonly Color UiPanel = H("#0D1013");
        public static readonly Color UiPanelLight = H("#1C2126");
        public static readonly Color UiText = H("#D8D2BE");
        public static readonly Color UiDim = H("#8B8878");
        public static readonly Color Danger = H("#C8412E");
        public static readonly Color Good = H("#7FA65A");

        public static Color A(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
