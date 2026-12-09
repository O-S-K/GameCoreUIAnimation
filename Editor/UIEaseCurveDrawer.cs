using System;
using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    /// <summary>
    /// Draws anti-aliased vector easing curve thumbnails and provides a visual popup picker for all 31 curves.
    /// </summary>
    public static class UIEaseCurveDrawer
    {
        private static readonly Vector3[] CurvePoints = new Vector3[36];

        public static void DrawCurve(
            Rect rect,
            EaseType ease,
            AnimationCurve customCurve,
            Color lineColor,
            Color bgColor,
            bool drawGrid = true)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (rect.width < 8f || rect.height < 8f) return;

            EditorGUI.DrawRect(rect, bgColor);

            float padX = 4f;
            float padY = Mathf.Max(3f, rect.height * 0.22f);
            float innerW = rect.width - padX * 2f;
            float innerH = rect.height - padY * 2f;
            float baseY = rect.yMax - padY;
            float topY = rect.yMin + padY;

            if (drawGrid)
            {
                Color gridCol = new Color(1f, 1f, 1f, 0.08f);
                EditorGUI.DrawRect(new Rect(rect.x + padX, baseY, innerW, 1f), gridCol);
                EditorGUI.DrawRect(new Rect(rect.x + padX, topY, innerW, 1f), gridCol);
                EditorGUI.DrawRect(new Rect(rect.x + padX + innerW * 0.5f, rect.y + 2f, 1f, rect.height - 4f), new Color(1f, 1f, 1f, 0.05f));
            }

            // Compute samples with clamped visual overshoot so OutBack/OutElastic stay readable inside box
            int count = CurvePoints.Length;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                float v = UIEase.Evaluate(ease, t, customCurve);
                float clampedV = Mathf.Clamp(v, -0.35f, 1.35f);
                float px = rect.x + padX + t * innerW;
                float py = Mathf.LerpUnclamped(baseY, topY, clampedV);
                py = Mathf.Clamp(py, rect.yMin + 1.5f, rect.yMax - 1.5f);
                CurvePoints[i] = new Vector3(px, py, 0f);
            }

            Color prevHandles = Handles.color;
            Handles.BeginGUI();
            Handles.color = lineColor;
            Handles.DrawAAPolyLine(2.2f, CurvePoints);
            Handles.color = prevHandles;
            Handles.EndGUI();

            // Subtle border
            Color border = new Color(1f, 1f, 1f, 0.12f);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), border);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), border);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), border);
            EditorGUI.DrawRect(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), border);
        }

        public static bool DrawEaseButton(Rect rect, EaseType currentEase, AnimationCurve customCurve, Color accentColor)
        {
            bool clicked = GUI.Button(rect, GUIContent.none, EditorStyles.miniButton);

            if (Event.current.type == EventType.Repaint)
            {
                Rect thumbRect = new Rect(rect.x + 3f, rect.y + 2f, Mathf.Min(36f, rect.width * 0.34f), rect.height - 4f);
                DrawCurve(thumbRect, currentEase, customCurve, accentColor, new Color(0.11f, 0.12f, 0.15f, 1f), drawGrid: false);

                Rect labelRect = new Rect(thumbRect.xMax + 6f, rect.y, rect.width - thumbRect.width - 22f, rect.height);
                GUI.Label(labelRect, currentEase.ToString(), EditorStyles.miniLabel);

                Rect arrowRect = new Rect(rect.xMax - 16f, rect.y, 14f, rect.height);
                GUI.Label(arrowRect, "▾", EditorStyles.miniLabel);
            }

            return clicked;
        }
    }

    /// <summary>
    /// Visual 4-column Easing Curve Picker popup with search filter and live curve thumbnails.
    /// </summary>
    public sealed class UIEasePickerPopup : PopupWindowContent
    {
        private readonly EaseType _current;
        private readonly AnimationCurve _customCurve;
        private readonly Action<EaseType> _onSelect;
        private string _search = string.Empty;
        private Vector2 _scroll;

        private static readonly EaseType[] AllEases = (EaseType[])Enum.GetValues(typeof(EaseType));

        public UIEasePickerPopup(EaseType current, AnimationCurve customCurve, Action<EaseType> onSelect)
        {
            _current = current;
            _customCurve = customCurve;
            _onSelect = onSelect;
        }

        public override Vector2 GetWindowSize() => new Vector2(404f, 430f);

        public override void OnGUI(Rect rect)
        {
            EditorGUI.DrawRect(rect, new Color(0.14f, 0.15f, 0.18f, 1f));

            GUILayout.BeginArea(new Rect(rect.x + 6f, rect.y + 6f, rect.width - 12f, rect.height - 12f));

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Visual Easing Picker", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                GUI.SetNextControlName("EaseSearchField");
                _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField, GUILayout.Width(160f));
            }

            GUILayout.Space(4f);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            const int cols = 4;
            const float cellW = 90f;
            const float cellH = 62f;
            const float gap = 6f;

            int shown = 0;
            for (int i = 0; i < AllEases.Length; i++)
            {
                EaseType ease = AllEases[i];
                if (!string.IsNullOrEmpty(_search) &&
                    ease.ToString().IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                shown++;
            }

            int rows = Mathf.CeilToInt(shown / (float)cols);
            Rect gridRect = GUILayoutUtility.GetRect(cols * (cellW + gap), Mathf.Max(cellH, rows * (cellH + gap)));

            int idx = 0;
            for (int i = 0; i < AllEases.Length; i++)
            {
                EaseType ease = AllEases[i];
                if (!string.IsNullOrEmpty(_search) &&
                    ease.ToString().IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                int r = idx / cols;
                int c = idx % cols;
                Rect cell = new Rect(gridRect.x + c * (cellW + gap), gridRect.y + r * (cellH + gap), cellW, cellH);

                bool selected = ease == _current;
                bool hovered = cell.Contains(Event.current.mousePosition);

                Color cardBg = selected
                    ? new Color(0.20f, 0.38f, 0.62f, 1f)
                    : (hovered ? new Color(0.23f, 0.25f, 0.30f, 1f) : new Color(0.18f, 0.19f, 0.23f, 1f));

                if (Event.current.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(cell, cardBg);
                    Rect curveRect = new Rect(cell.x + 5f, cell.y + 5f, cell.width - 10f, cell.height - 24f);
                    Color lineCol = selected ? new Color(0.45f, 0.85f, 1f, 1f) : new Color(0.42f, 0.72f, 0.98f, 1f);
                    UIEaseCurveDrawer.DrawCurve(curveRect, ease, _customCurve, lineCol, new Color(0.11f, 0.12f, 0.15f, 1f));

                    Rect lblRect = new Rect(cell.x + 2f, cell.yMax - 17f, cell.width - 4f, 15f);
                    var style = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
                    {
                        normal = { textColor = selected ? Color.white : new Color(0.84f, 0.86f, 0.90f, 1f) },
                        fontStyle = selected ? FontStyle.Bold : FontStyle.Normal
                    };
                    GUI.Label(lblRect, ease.ToString(), style);
                }

                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && hovered)
                {
                    _onSelect?.Invoke(ease);
                    editorWindow.Close();
                    Event.current.Use();
                }

                idx++;
            }

            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();

            if (Event.current.type == EventType.MouseMove)
                editorWindow.Repaint();
        }
    }
}
