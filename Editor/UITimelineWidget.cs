using System;
using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    /// <summary>
    /// Interactive Visual Mini-Timeline rendered directly inside the UIAnimator Inspector.
    /// Supports direct track selection, bar drag (Delay), right-edge drag (Duration),
    /// ruler scrubbing (EditMode Playhead), and inline Performance Guard indicators.
    /// </summary>
    public sealed class UITimelineWidget
    {
        private enum DragMode
        {
            None,
            ScrubRuler,
            MoveDelay,
            ResizeDuration
        }

        private const float GutterWidth = 148f;
        private const float RulerHeight = 20f;
        private const float RowHeight = 24f;
        private const float ResizeHandleWidth = 7f;
        private const float MinDisplayDuration = 0.5f;

        private DragMode _dragMode = DragMode.None;
        private int _dragTrackIndex = -1;
        private float _dragStartMouseX;
        private float _dragInitialDelay;
        private float _dragInitialDuration;
        private bool _recordedUndoForDrag;

        public void Draw(
            UIAnimator animator,
            UIAnimationClip clip,
            ref int selectedTrackIndex,
            Action<float> onScrubTime,
            Action onModified)
        {
            if (animator == null || clip == null) return;

            int trackCount = clip.Tracks != null ? clip.Tracks.Count : 0;
            float totalDuration = clip.TotalDuration;
            float viewDuration = Mathf.Max(MinDisplayDuration, totalDuration * 1.15f);
            // Snap viewDuration upward cleanly
            viewDuration = Mathf.Ceil(viewDuration * 4f) * 0.25f;

            float bodyHeight = Mathf.Max(RowHeight * 1.5f, trackCount * RowHeight + 6f);
            float totalHeight = RulerHeight + bodyHeight + 2f;

            Rect container = GUILayoutUtility.GetRect(0f, totalHeight, GUILayout.ExpandWidth(true));
            if (container.width < GutterWidth + 40f) return;

            Rect rulerLeft = new Rect(container.x, container.y, GutterWidth, RulerHeight);
            Rect rulerRight = new Rect(container.x + GutterWidth, container.y, container.width - GutterWidth, RulerHeight);
            Rect timelineArea = new Rect(container.x + GutterWidth, container.y + RulerHeight, container.width - GutterWidth, bodyHeight);

            Event e = Event.current;

            // Background
            if (e.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(container, new Color(0.11f, 0.12f, 0.14f, 1f));
                EditorGUI.DrawRect(new Rect(container.x, container.y, container.width, RulerHeight), new Color(0.15f, 0.16f, 0.19f, 1f));
                EditorGUI.DrawRect(new Rect(container.x + GutterWidth - 1f, container.y, 1f, container.height), new Color(1f, 1f, 1f, 0.10f));
                EditorGUI.DrawRect(new Rect(container.x, container.y + RulerHeight - 1f, container.width, 1f), new Color(1f, 1f, 1f, 0.10f));

                // Left header label
                var hdrStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    normal = { textColor = new Color(0.68f, 0.72f, 0.78f, 1f) },
                    alignment = TextAnchor.MiddleLeft
                };
                GUI.Label(new Rect(rulerLeft.x + 8f, rulerLeft.y, rulerLeft.width - 12f, rulerLeft.height),
                    $"TRACKS ({trackCount})", hdrStyle);

                DrawRulerTicks(rulerRight, timelineArea, viewDuration, totalDuration);
            }

            // Ruler scrubbing input
            HandleRulerInput(e, rulerRight, viewDuration, totalDuration, onScrubTime);

            // Track rows
            if (trackCount == 0)
            {
                if (e.type == EventType.Repaint)
                {
                    var emptyStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
                    {
                        alignment = TextAnchor.MiddleCenter
                    };
                    GUI.Label(new Rect(container.x, container.y + RulerHeight, container.width, bodyHeight),
                        "No tracks yet — click '+ Add Track' or '⚡ Apply Preset' below.", emptyStyle);
                }
            }
            else
            {
                for (int i = 0; i < trackCount; i++)
                {
                    UIAnimationTrack track = clip.Tracks[i];
                    if (track == null) continue;

                    Rect rowRect = new Rect(container.x, container.y + RulerHeight + 3f + i * RowHeight, container.width, RowHeight);
                    Rect gutterRect = new Rect(rowRect.x, rowRect.y, GutterWidth - 1f, rowRect.height);
                    Rect laneRect = new Rect(timelineArea.x, rowRect.y, timelineArea.width, rowRect.height);

                    bool isSelected = i == selectedTrackIndex;

                    if (e.type == EventType.Repaint)
                    {
                        Color rowBg = isSelected
                            ? new Color(0.20f, 0.30f, 0.44f, 0.55f)
                            : (i % 2 == 0 ? new Color(1f, 1f, 1f, 0.02f) : Color.clear);
                        if (rowBg.a > 0f) EditorGUI.DrawRect(rowRect, rowBg);
                    }

                    // Enable checkbox in gutter
                    Rect toggleRect = new Rect(gutterRect.x + 6f, gutterRect.y + 4f, 16f, 16f);
                    EditorGUI.BeginChangeCheck();
                    bool nextEnabled = EditorGUI.Toggle(toggleRect, track.Enabled);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Toggle UI Animation Track");
                        track.Enabled = nextEnabled;
                        onModified?.Invoke();
                    }

                    Color trackColor = GetTrackColor(track.Kind);
                    if (!track.Enabled) trackColor.a = 0.35f;

                    // Performance indicator
                    UIPerfRating perf = track.EvaluatePerformanceRisk(animator.gameObject, out string perfReason);

                    if (e.type == EventType.Repaint)
                    {
                        // Kind color pill
                        EditorGUI.DrawRect(new Rect(gutterRect.x + 25f, gutterRect.y + 6f, 4f, gutterRect.height - 12f), trackColor);

                        float warnReserve = perf == UIPerfRating.LayoutRebuildRisk ? 18f : 4f;
                        Rect lblRect = new Rect(gutterRect.x + 33f, gutterRect.y, gutterRect.width - 36f - warnReserve, gutterRect.height);
                        var lblStyle = new GUIStyle(EditorStyles.miniLabel)
                        {
                            alignment = TextAnchor.MiddleLeft,
                            clipping = TextClipping.Clip,
                            fontStyle = isSelected ? FontStyle.Bold : FontStyle.Normal,
                            normal =
                            {
                                textColor = track.Enabled
                                    ? (isSelected ? Color.white : new Color(0.84f, 0.87f, 0.91f, 1f))
                                    : new Color(0.50f, 0.53f, 0.58f, 1f)
                            }
                        };
                        GUI.Label(lblRect, track.GetDisplayLabel(animator.gameObject), lblStyle);

                        if (perf == UIPerfRating.LayoutRebuildRisk)
                        {
                            Rect warnRect = new Rect(gutterRect.xMax - 18f, gutterRect.y + 3f, 16f, 16f);
                            var warnStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                            {
                                alignment = TextAnchor.MiddleCenter,
                                normal = { textColor = new Color(1f, 0.72f, 0.25f, 1f) }
                            };
                            GUI.Label(warnRect, new GUIContent("⚠", perfReason), warnStyle);
                        }
                    }

                    // Click gutter to select track
                    if (e.type == EventType.MouseDown && e.button == 0 && gutterRect.Contains(e.mousePosition) && !toggleRect.Contains(e.mousePosition))
                    {
                        selectedTrackIndex = i;
                        GUI.FocusControl(null);
                        e.Use();
                    }

                    // Compute track bar rect
                    float xStart = TimeToX(track.Delay, laneRect, viewDuration);
                    float xEnd = track.Kind == UITrackKind.CallbackEvent
                        ? xStart + 10f
                        : Mathf.Max(xStart + 8f, TimeToX(track.Delay + track.Duration, laneRect, viewDuration));

                    Rect barRect = new Rect(xStart, laneRect.y + 3f, xEnd - xStart, laneRect.height - 6f);
                    Rect resizeRect = new Rect(barRect.xMax - ResizeHandleWidth, barRect.y, ResizeHandleWidth + 3f, barRect.height);

                    if (track.Kind != UITrackKind.CallbackEvent)
                    {
                        EditorGUIUtility.AddCursorRect(resizeRect, MouseCursor.ResizeHorizontal);
                        EditorGUIUtility.AddCursorRect(new Rect(barRect.x, barRect.y, Mathf.Max(0f, barRect.width - ResizeHandleWidth), barRect.height), MouseCursor.MoveArrow);
                    }
                    else
                    {
                        EditorGUIUtility.AddCursorRect(barRect, MouseCursor.MoveArrow);
                    }

                    if (e.type == EventType.Repaint)
                    {
                        DrawTrackBar(barRect, track, trackColor, isSelected);
                    }

                    // Mouse interaction on track bar
                    if (e.type == EventType.MouseDown && e.button == 0 && (barRect.Contains(e.mousePosition) || resizeRect.Contains(e.mousePosition)))
                    {
                        selectedTrackIndex = i;
                        _dragTrackIndex = i;
                        _dragStartMouseX = e.mousePosition.x;
                        _dragInitialDelay = track.Delay;
                        _dragInitialDuration = track.Duration;
                        _recordedUndoForDrag = false;
                        _dragMode = (track.Kind != UITrackKind.CallbackEvent && resizeRect.Contains(e.mousePosition))
                            ? DragMode.ResizeDuration
                            : DragMode.MoveDelay;
                        GUI.FocusControl(null);
                        e.Use();
                    }
                }
            }

            // Handle active drag across timeline
            HandleTrackDrag(e, animator, clip, timelineArea, viewDuration, onModified);

            // Playhead vertical line
            if (e.type == EventType.Repaint)
            {
                bool previewing = UIAnimatorPreviewController.IsPreviewing(animator);
                float playTime = previewing ? UIAnimatorPreviewController.GetCurrentTime(animator) : 0f;
                float px = TimeToX(playTime, timelineArea, viewDuration);

                Color playheadColor = previewing
                    ? new Color(1f, 0.34f, 0.34f, 1f)
                    : new Color(1f, 1f, 1f, 0.25f);

                EditorGUI.DrawRect(new Rect(px - 0.75f, container.y, 1.5f, container.height), playheadColor);
                if (previewing)
                {
                    EditorGUI.DrawRect(new Rect(px - 4f, container.y + 1f, 8f, 7f), playheadColor);
                }

                // Outer subtle border
                Color border = new Color(1f, 1f, 1f, 0.14f);
                EditorGUI.DrawRect(new Rect(container.x, container.y, container.width, 1f), border);
                EditorGUI.DrawRect(new Rect(container.x, container.yMax - 1f, container.width, 1f), border);
                EditorGUI.DrawRect(new Rect(container.x, container.y, 1f, container.height), border);
                EditorGUI.DrawRect(new Rect(container.xMax - 1f, container.y, 1f, container.height), border);
            }
        }

        private void HandleRulerInput(Event e, Rect rulerRect, float viewDuration, float totalDuration, Action<float> onScrubTime)
        {
            EditorGUIUtility.AddCursorRect(rulerRect, MouseCursor.SlideArrow);

            if (e.type == EventType.MouseDown && e.button == 0 && rulerRect.Contains(e.mousePosition))
            {
                _dragMode = DragMode.ScrubRuler;
                float t = XToTime(e.mousePosition.x, rulerRect, viewDuration);
                onScrubTime?.Invoke(Mathf.Clamp(t, 0f, Mathf.Max(0f, totalDuration)));
                e.Use();
            }
            else if (_dragMode == DragMode.ScrubRuler && e.type == EventType.MouseDrag)
            {
                float t = XToTime(e.mousePosition.x, rulerRect, viewDuration);
                onScrubTime?.Invoke(Mathf.Clamp(t, 0f, Mathf.Max(0f, totalDuration)));
                e.Use();
            }
            else if (_dragMode == DragMode.ScrubRuler && (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp))
            {
                _dragMode = DragMode.None;
                e.Use();
            }
        }

        private void HandleTrackDrag(
            Event e,
            UIAnimator animator,
            UIAnimationClip clip,
            Rect timelineArea,
            float viewDuration,
            Action onModified)
        {
            if (_dragMode != DragMode.MoveDelay && _dragMode != DragMode.ResizeDuration)
                return;

            if (_dragTrackIndex < 0 || _dragTrackIndex >= clip.Tracks.Count)
            {
                _dragMode = DragMode.None;
                return;
            }

            if (e.type == EventType.MouseDrag)
            {
                UIAnimationTrack track = clip.Tracks[_dragTrackIndex];
                float dx = e.mousePosition.x - _dragStartMouseX;
                float deltaTime = (dx / Mathf.Max(1f, timelineArea.width - 12f)) * viewDuration;

                if (!_recordedUndoForDrag)
                {
                    Undo.RecordObject(animator, _dragMode == DragMode.MoveDelay ? "Move Track Delay" : "Resize Track Duration");
                    _recordedUndoForDrag = true;
                }

                if (_dragMode == DragMode.MoveDelay)
                {
                    float next = Mathf.Max(0f, _dragInitialDelay + deltaTime);
                    track.Delay = Mathf.Round(next * 100f) * 0.01f;
                }
                else
                {
                    float next = Mathf.Max(0.02f, _dragInitialDuration + deltaTime);
                    track.Duration = Mathf.Round(next * 100f) * 0.01f;
                }

                onModified?.Invoke();
                e.Use();
            }
            else if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)
            {
                _dragMode = DragMode.None;
                _dragTrackIndex = -1;
                _recordedUndoForDrag = false;
                e.Use();
            }
        }

        private static void DrawRulerTicks(Rect rulerRect, Rect timelineArea, float viewDuration, float totalDuration)
        {
            float step = viewDuration <= 0.75f ? 0.1f : (viewDuration <= 2.0f ? 0.25f : 0.5f);
            var tickStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 9,
                normal = { textColor = new Color(0.60f, 0.64f, 0.70f, 1f) }
            };

            for (float t = 0f; t <= viewDuration + 0.0001f; t += step)
            {
                float x = TimeToX(t, rulerRect, viewDuration);
                if (x > rulerRect.xMax - 2f) break;

                EditorGUI.DrawRect(new Rect(x, rulerRect.yMax - 6f, 1f, 6f), new Color(1f, 1f, 1f, 0.22f));
                EditorGUI.DrawRect(new Rect(x, timelineArea.y, 1f, timelineArea.height), new Color(1f, 1f, 1f, 0.05f));
                GUI.Label(new Rect(x + 2f, rulerRect.y + 1f, 36f, 14f), $"{t:0.##}s", tickStyle);
            }

            // Total duration marker line
            if (totalDuration > 0.001f)
            {
                float endX = TimeToX(totalDuration, rulerRect, viewDuration);
                EditorGUI.DrawRect(new Rect(endX, timelineArea.y, 1f, timelineArea.height), new Color(0.35f, 0.78f, 1f, 0.35f));
            }
        }

        private static void DrawTrackBar(Rect barRect, UIAnimationTrack track, Color baseColor, bool selected)
        {
            if (track.Kind == UITrackKind.CallbackEvent)
            {
                // Draw marker pill
                Rect marker = new Rect(barRect.x, barRect.y + 2f, 10f, barRect.height - 4f);
                EditorGUI.DrawRect(marker, baseColor);
                if (selected)
                {
                    EditorGUI.DrawRect(new Rect(marker.x - 1f, marker.y - 1f, marker.width + 2f, 1f), Color.white);
                    EditorGUI.DrawRect(new Rect(marker.x - 1f, marker.yMax, marker.width + 2f, 1f), Color.white);
                }
                return;
            }

            Color fill = selected ? Color.Lerp(baseColor, Color.white, 0.16f) : baseColor;
            EditorGUI.DrawRect(barRect, fill);

            // Subtle top highlight & right resize handle
            EditorGUI.DrawRect(new Rect(barRect.x, barRect.y, barRect.width, 1.5f), new Color(1f, 1f, 1f, 0.25f));
            EditorGUI.DrawRect(new Rect(barRect.xMax - 3f, barRect.y + 2f, 2f, barRect.height - 4f), new Color(1f, 1f, 1f, 0.45f));

            if (selected)
            {
                Color sel = Color.white;
                EditorGUI.DrawRect(new Rect(barRect.x, barRect.y, barRect.width, 1f), sel);
                EditorGUI.DrawRect(new Rect(barRect.x, barRect.yMax - 1f, barRect.width, 1f), sel);
                EditorGUI.DrawRect(new Rect(barRect.x, barRect.y, 1f, barRect.height), sel);
                EditorGUI.DrawRect(new Rect(barRect.xMax - 1f, barRect.y, 1f, barRect.height), sel);
            }

            if (barRect.width >= 38f)
            {
                string text = barRect.width >= 92f
                    ? $"{track.Duration:0.##}s · {track.Ease}"
                    : $"{track.Duration:0.##}s";

                var barTextStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    fontSize = 9,
                    alignment = TextAnchor.MiddleLeft,
                    clipping = TextClipping.Clip,
                    normal = { textColor = new Color(0.08f, 0.10f, 0.13f, 0.92f) }
                };
                GUI.Label(new Rect(barRect.x + 5f, barRect.y, barRect.width - 10f, barRect.height), text, barTextStyle);
            }
        }

        private static float TimeToX(float time, Rect area, float viewDuration)
        {
            float usableW = Mathf.Max(1f, area.width - 12f);
            return area.x + 6f + (Mathf.Max(0f, time) / Mathf.Max(0.01f, viewDuration)) * usableW;
        }

        private static float XToTime(float x, Rect area, float viewDuration)
        {
            float usableW = Mathf.Max(1f, area.width - 12f);
            return Mathf.Max(0f, ((x - (area.x + 6f)) / usableW) * viewDuration);
        }

        public static Color GetTrackColor(UITrackKind kind)
        {
            switch (kind)
            {
                case UITrackKind.AnchoredPosition:
                case UITrackKind.LocalPosition:
                    return new Color(0.32f, 0.65f, 0.96f, 1f); // Blue
                case UITrackKind.LocalScale:
                case UITrackKind.PunchScale:
                    return new Color(0.95f, 0.60f, 0.28f, 1f); // Orange
                case UITrackKind.CanvasGroupAlpha:
                case UITrackKind.GraphicAlpha:
                    return new Color(0.73f, 0.45f, 0.89f, 1f); // Purple
                case UITrackKind.LocalRotationZ:
                case UITrackKind.LocalRotationEuler:
                    return new Color(0.95f, 0.79f, 0.30f, 1f); // Gold
                case UITrackKind.GraphicColor:
                case UITrackKind.ImageFillAmount:
                    return new Color(0.92f, 0.38f, 0.56f, 1f); // Pink
                case UITrackKind.SizeDelta:
                case UITrackKind.ShakePosition:
                    return new Color(0.92f, 0.36f, 0.36f, 1f); // Coral Red
                case UITrackKind.TextReveal:
                case UITrackKind.NumberCounter:
                    return new Color(0.24f, 0.78f, 0.52f, 1f); // Emerald
                case UITrackKind.CallbackEvent:
                    return new Color(0.34f, 0.84f, 0.95f, 1f); // Cyan
                default:
                    return new Color(0.65f, 0.70f, 0.78f, 1f);
            }
        }
    }
}
