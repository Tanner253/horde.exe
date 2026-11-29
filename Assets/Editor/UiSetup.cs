using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Horde.EditorTools
{
    // Makes the two assets the interface is drawn from: the theme that pulls in Hud.uss, and the panel that uses it.
    public static class UiSetup
    {
        const string Tss = "Assets/Resources/UI/HudTheme.tss", Panel = "Assets/Resources/UI/HudPanel.asset";

        [MenuItem("Horde/Make Interface Assets")]
        public static void Make()
        {
            File.WriteAllText(Tss, "@import url(\"unity-theme://default\");\n@import url(\"/Assets/Resources/UI/Hud.uss\");\n");
            AssetDatabase.ImportAsset(Tss);
            var p = AssetDatabase.LoadAssetAtPath<PanelSettings>(Panel);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(p, Panel);
            }
            p.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Tss);
            p.scaleMode = PanelScaleMode.ConstantPixelSize;
            p.sortingOrder = 100;
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            Debug.Log("[Horde] interface assets made, theme " + (p.themeStyleSheet != null));
        }

        // The Game view at an exact size, for looking at other screens.
        public static void GameView(int w, int h)
        {
            var asm = typeof(Editor).Assembly;
            var sizes = asm.GetType("UnityEditor.GameViewSizes");
            var inst = typeof(ScriptableSingleton<>).MakeGenericType(sizes).GetProperty("instance").GetValue(null);
            var groupType = sizes.GetProperty("currentGroupType").GetValue(inst);
            var group = sizes.GetMethod("GetGroup").Invoke(inst, new object[] { (int)groupType });
            var gst = asm.GetType("UnityEditor.GameViewSizeType");
            var gvs = asm.GetType("UnityEditor.GameViewSize");
            int total = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null), index = -1;
            for (int i = 0; i < total; i++)
            {
                var s = group.GetType().GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                if ((int)gvs.GetProperty("width").GetValue(s) == w && (int)gvs.GetProperty("height").GetValue(s) == h && gvs.GetProperty("sizeType").GetValue(s).ToString() == "FixedResolution") index = i;
            }
            if (index < 0)
            {
                var n = System.Activator.CreateInstance(gvs, System.Enum.Parse(gst, "FixedResolution"), w, h, w + "x" + h);
                group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { n });
                index = total;
            }
            var gv = asm.GetType("UnityEditor.GameView");
            var win = EditorWindow.GetWindow(gv);
            gv.GetProperty("selectedSizeIndex", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).SetValue(win, index);
            win.Repaint();
        }
    }
}
