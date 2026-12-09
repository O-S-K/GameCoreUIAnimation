using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    [CustomEditor(typeof(UIStaggerGroup))]
    public sealed class UIStaggerGroupEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var group = (UIStaggerGroup)target;

            Rect r = GUILayoutUtility.GetRect(0f, 28f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, new Color(0.14f, 0.16f, 0.20f, 1f));
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(0.24f, 0.78f, 0.52f, 0.75f));
            }
            GUI.Label(new Rect(r.x + 10f, r.y + 5f, r.width - 20f, 18f), $"UI Stagger Group · {group.transform.childCount} Child(ren)", EditorStyles.boldLabel);

            GUILayout.Space(4f);
            if (Application.isPlaying)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("▶ Play Show Live", GUILayout.Height(24f))) group.PlayShow();
                    if (GUILayout.Button("◀ Play Hide Live", GUILayout.Height(24f))) group.PlayHide();
                }
                GUILayout.Space(4f);
            }

            DrawDefaultInspector();
        }
    }
}
