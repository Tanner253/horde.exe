using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Horde
{
    // A browser compiles each shader the first time it is drawn, and freezes while it does. So before the page
    // takes its loading screen away, one of everything is put in front of the camera and drawn behind it.
    public class WebWarm : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void HordeReady();
        [DllImport("__Internal")] static extern void HordeProgress(float p);
#else
        static void HordeReady() { }
        static void HordeProgress(float p) { }
#endif

        public static bool Busy { get; private set; }
        static bool done;

        public static void Begin(Game g)
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer || done) return;
            done = Busy = true;
            g.gameObject.AddComponent<WebWarm>().StartCoroutine(Run(g));
        }

        static IEnumerator Run(Game g)
        {
            int supply = g.supply;
            float master = Sfx.Master;
            Sfx.Master = 0;
            yield return null;
            yield return null;
            int steps = 0;
            foreach (var step in Steps(g))
            {
                HordeProgress(Mathf.Min(0.98f, ++steps / 16f));
                // Two frames: one to submit, one to be sure it was drawn.
                yield return null;
                yield return null;
            }
            g.horde.Reset();
            g.fx.Clear();
            Sfx.Master = master;
            g.supply = supply;
            Busy = false;
            yield return null;
            HordeReady();
        }

        static IEnumerable Steps(Game g)
        {
            // Something in the middle of the title camera's view.
            Vector3 p = g.rig.transform.position;
            yield return 0;
            var temp = new System.Collections.Generic.List<Unit>();
            for (int t = 0; t < UnitSpec.Count; t++) temp.Add(g.SpawnUnit((UnitType)t, p + new Vector3(-8f + t * 1.8f, 0, 4f)));
            yield return 0;
            for (int k = 0; k < 40; k++) g.horde.Spawn(p.x + Random.Range(-8f, 8f), p.z + Random.Range(-6f, 6f), 100, 2f);
            g.horde.Spawn(p.x, p.z, 100, 2f, 1.65f);
            yield return 0;
            // The same crowd right under the camera, so that the nearest bodies are drawn too.
            float was = g.rig.distance, near0 = g.horde.lod0Range, near1 = g.horde.lod1Range;
            g.horde.lod0Range = g.horde.lod1Range = 1e4f;
            yield return 0;
            g.horde.lod0Range = 0f;
            yield return 0;
            g.horde.lod0Range = near0;
            g.horde.lod1Range = near1;
            g.fx.Explosion(p, 4f);
            yield return 0;
            g.fx.Muzzle(p + Vector3.up, 1f, Vector3.forward);
            g.fx.Tracer(p, p + Vector3.forward * 8f);
            g.fx.Blood(p);
            g.fx.Filth(p);
            g.fx.Spark(p);
            yield return 0;
            g.fx.FlameJet(p + Vector3.up, Vector3.forward, 0.1f);
            g.fx.Heat(p, 4f, 0.5f);
            g.fx.ShockRing(p, 4f);
            g.fx.HealSpark(p + Vector3.up);
            yield return 0;
            g.horde.DamageRadius(p.x, p.z, 30f, 1e5f);
            yield return 0;
            Shader.SetGlobalFloat("_HordeThermal", 1f);
            yield return 0;
            Shader.SetGlobalFloat("_HordeThermal", 0f);
            foreach (var u in temp) u.Discharge();
            g.units.RemoveAll(u => u.dead);
            yield return 0;
        }
    }
}
