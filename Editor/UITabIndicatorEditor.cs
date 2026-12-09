using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    [CustomEditor(typeof(UITabIndicator))]
    public sealed class UITabIndicatorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var indicator = (UITabIndicator)target;

            Rect r = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, new Color(0.14f, 0.16f, 0.20f, 1f));
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(0.32f, 0.74f, 1f, 0.75f));
            }
            GUI.Label(new Rect(r.x + 10f, r.y + 5f, r.width - 20f, 18f), "UI Tab Indicator · Zero-GC Spring Glide", EditorStyles.boldLabel);

            if (indicator.Tabs != null && indicator.Tabs.Length > 0)
            {
                GUILayout.Space(4f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Quick Test:", EditorStyles.miniLabel, GUILayout.Width(66f));
                    for (int i = 0; i < indicator.Tabs.Length; i++)
                    {
                        string lbl = indicator.Tabs[i] != null ? indicator.Tabs[i].name : $"Tab {i}";
                        if (GUILayout.Button(lbl, EditorStyles.miniButton))
                        {
                            if (!Application.isPlaying) Undo.RecordObject(indicator.transform, "Snap Tab Indicator");
                            indicator.SelectTab(i, instant: !Application.isPlaying, invokeEvent: false);
                        }
                    }
                }
            }

            GUILayout.Space(6f);
            DrawDefaultInspector();
        }
    }
}
