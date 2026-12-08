using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horde
{
    // One animation clip inside the shared matrix texture. Rows start at `start`; a looping clip has
    // `frames` frames per cycle (plus one extra row that repeats the first), a one-shot clip plays
    // rows 0..frames and holds the last.
    [Serializable]
    public class CrowdClip
    {
        public string name, kind;
        public int start, frames;
        public bool loop;
        public float pace;      // ground speed (m/s) at which this cycle's feet stay planted, for a 1x body
        public Vector3 end;     // where the hips finish relative to where they started (one-shot clips)
        public float rowRate = 1f;  // rows played per 1/fps second: a gait with fast limbs is baked with more rows
    }

    // One character model: meshes from detailed to cheap, a material for each, and its own matrix texture.
    [Serializable]
    public class CrowdBody
    {
        public string name, kind;
        public Mesh[] lods;
        public Material[] mats;
        public Texture2D anim, albedo;
        public float height;
        public Vector3[] hands;   // per animation row: right hand, left hand, then the right elbow (model space)
    }

    // Everything the crowd renderer needs, built by Horde > Import Crowd from the baked files.
    public class CrowdLibrary : ScriptableObject
    {
        public float fps = 30f;
        public int texWidth, texHeight;
        public CrowdClip[] clips;
        public CrowdBody[] bodies;

        public int Find(string clipName)
        {
            for (int i = 0; i < clips.Length; i++) if (clips[i].name == clipName) return i;
            return -1;
        }

        public int[] OfKind(string kind)
        {
            var list = new List<int>();
            for (int i = 0; i < clips.Length; i++) if (clips[i].kind == kind) list.Add(i);
            return list.ToArray();
        }

        public int[] BodiesOfKind(string kind)
        {
            var list = new List<int>();
            for (int i = 0; i < bodies.Length; i++) if (bodies[i].kind == kind) list.Add(i);
            return list.ToArray();
        }

        public int FindBody(string bodyName)
        {
            for (int i = 0; i < bodies.Length; i++) if (bodies[i].name == bodyName) return i;
            return -1;
        }
    }
}
