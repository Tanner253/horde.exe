using UnityEngine;

namespace Horde
{
    // Animation baked into one mesh per frame, so thousands of animated zombies can still be drawn
    // with GPU instancing (no skinning at runtime, works in a browser).
    public class BakedAnimSet : ScriptableObject
    {
        public Mesh[] walk, run, attack, death;
        // Simplified copies of the same model for distant zombies.
        public Mesh[] walkLo, attackLo;
        public Mesh corpseLo;
        public Material[] materials;
        public float yawOffset;
    }
}
