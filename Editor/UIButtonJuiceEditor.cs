using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    [CustomEditor(typeof(UIButtonJuice))]
    public sealed class UIButtonJuiceEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var juice = (UIButtonJuice)target;

            // Header bar with 1-click feel presets
            Rect r = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, new Color(0.14f, 0.16f, 0.20f, 1f));
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(0.95f, 0.60f, 0.28f, 0.7f));
            }
            GUI.Label(new Rect(r.x + 10f, r.y + 5f, r.width - 20f, 18f), "UI Button Juice · Zero-GC Feel Presets", EditorStyles.boldLabel);

            GUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Subtle (Clean UI)", EditorStyles.miniButtonLeft, GUILayout.Height(22f)))
                {
                    Undo.RecordObject(juice, "Apply Subtle Button Juice");
                    juice.ApplyStylePreset(1.03f, 0.96f, EaseType.OutQuad, punchOnClick: false);
                    EditorUtility.SetDirty(juice);
                }
                if (GUILayout.Button("Bouncy (Mobile Pop)", EditorStyles.miniButtonMid, GUILayout.Height(22f)))
                {
                    Undo.RecordObject(juice, "Apply Bouncy Button Juice");
                    juice.ApplyStylePreset(1.05f, 0.91f, EaseType.OutBack, punchOnClick: false);
                    EditorUtility.SetDirty(juice);
                }
                if (GUILayout.Button("Arcade Punch", EditorStyles.miniButtonRight, GUILayout.Height(22f)))
                {
                    Undo.RecordObject(juice, "Apply Arcade Punch Button Juice");
                    juice.ApplyStylePreset(1.06f, 0.88f, EaseType.OutElastic, punchOnClick: true);
                    EditorUtility.SetDirty(juice);
                }
            }

            GUILayout.Space(6f);
            DrawDefaultInspector();
        }
    }
}
