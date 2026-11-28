using UnityEditor;

namespace Horde.EditorTools
{
    // The game builds itself in Awake and does not survive a script reload, so scripts changed during Play mode
    // are compiled when it ends. This project only; no Editor preference is touched.
    [InitializeOnLoad]
    static class PlayGuard
    {
        static bool locked;

        static PlayGuard()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && !locked)
                {
                    locked = true;
                    EditorApplication.LockReloadAssemblies();
                }
                else if (s == PlayModeStateChange.EnteredEditMode && locked)
                {
                    locked = false;
                    EditorApplication.UnlockReloadAssemblies();
                }
            };
        }
    }
}
