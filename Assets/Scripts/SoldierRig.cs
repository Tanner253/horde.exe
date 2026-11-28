using UnityEngine;

namespace Horde
{
    // Sits on an animated soldier model: keeps walk cycles in place (the clips carry forward
    // motion) and holds the weapon in front of the chest, pointing where the unit faces.
    public class SoldierRig : MonoBehaviour
    {
        public Transform hips, chest, weapon;
        public Animation anim;
        public bool lockRoot = true;
        public Vector3 weaponOffset = new Vector3(0.12f, 0.0f, 0.32f);
        Vector3 hipsRest;
        string current = "";

        void Awake()
        {
            if (hips != null) hipsRest = hips.localPosition;
            if (anim != null)
            {
                foreach (AnimationState s in anim) s.wrapMode = s.name == "death" ? WrapMode.ClampForever : WrapMode.Loop;
            }
        }

        public void Play(string clip, float fade = 0.15f, float speed = 1f)
        {
            if (anim == null || anim.GetClip(clip) == null) return;
            anim[clip].speed = speed;
            if (current == clip) return;
            current = clip;
            anim.CrossFade(clip, fade);
        }

        void LateUpdate()
        {
            if (hips != null && lockRoot)
            {
                Vector3 p = hips.localPosition;
                hips.localPosition = new Vector3(hipsRest.x, p.y, hipsRest.z);
            }
            if (weapon != null && chest != null)
            {
                Transform root = weapon.parent != null ? weapon.parent : transform;
                weapon.rotation = root.rotation;
                weapon.position = chest.position + root.rotation * weaponOffset;
            }
        }
    }
}
