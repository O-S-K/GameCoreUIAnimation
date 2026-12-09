using System;
using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    /// <summary>
    /// Interactive Visual Mini-Timeline v2 rendered in both UIAnimatorEditor and UIAnimationTimelineWindow.
    /// Features:
    /// - Inline Ease Curve overlay rendered directly inside every colored track bar
    /// - Direct drag-to-shift Delay (snaps to 0.02s, hold Shift for free drag) & right-edge drag-to-resize Duration
    /// - Solo ('S') track isolation, Enable toggle, ▲▼ Track Reorder, and Timeline Zoom
    /// - Distinct visual markers for Callback (◆), AudioSfx (♪), SubAnimator (◈), SetActive (⏻), MaterialFloat (✦)
    /// - Click/drag Ruler Playhead scrubbing + inline Performance Guard indicators
    /// </summary>
    public sealed class UITimelineWidget
    {
        private enum DragMode
        {
            None,
            ScrubRuler,
            MoveDelay,
            ResizeDuration,
            ReorderTrack
        }

        private const float RulerHeight = 22f;
        private const float RowHeight = 26f;
        private const float ResizeHandleWidth = 7f;
        private const float MinDisplayDuration = 0.5f;

        private static UIAnimationTrack _trackClipboard;

        private DragMode _dragMode = DragMode.None;
        private int _dragTrackIndex = -1;
        private int _reorderTargetIndex = -1;
        private float _dragStartMouseX;
        private float _dragStartMouseY;
        private float _dragInitialDelay;
        private float _dragInitialDuration;
        private bool _recordedUndoForDrag;

        public float Zoom { get; set; } = 1f;
        public float GutterWidth { get; set; } = 192f;

        public void Draw(
            UIAnimator animator,
            UIAnimationClip clip,
            ref int selectedTrackIndex,
            Action<float> onScrubTime,
            Action onModified,
            float minHeight = 0f)
        {
            if (animator == null || clip == null) return;

            int trackCount = clip.Tracks != null ? clip.Tracks.Count : 0;
            float totalDuration = clip.TotalDuration;
            float baseView = Mathf.Max(MinDisplayDuration, totalDuration * 1.15f);
            baseView = Mathf.Ceil(baseView * 4f) * 0.25f;
            float viewDuration = Mathf.Max(0.25f, baseView / Mathf.Clamp(Zoom, 0.5f, 4f));

            float bodyHeight = Mathf.Max(Mathf.Max(RowHeight * 1.6f, minHeight - RulerHeight), trackCount * RowHeight + 8f);
            float totalHeight = RulerHeight + bodyHeight + 2f;

            Rect container = GUILayoutUtility.GetRect(0f, totalHeight, GUILayout.ExpandWidth(true));
            float gutterW = Mathf.Min(GutterWidth, container.width * 0.48f);
            if (container.width < gutterW + 40f) return;

            Rect rulerLeft = new Rect(container.x, container.y, gutterW, RulerHeight);
            Rect rulerRight = new Rect(container.x + gutterW, container.y, container.width - gutterW, RulerHeight);
            Rect timelineArea = new Rect(container.x + gutterW, container.y + RulerHeight, container.width - gutterW, bodyHeight);

            Event e = Event.current;

            if (e.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(container, new Color(0.105f, 0.115f, 0.135f, 1f));
                EditorGUI.DrawRect(new Rect(container.x, container.y, container.width, RulerHeight), new Color(0.15f, 0.165f, 0.195f, 1f));
                EditorGUI.DrawRect(new Rect(container.x + gutterW - 1f, container.y, 1f, container.height), new Color(1f, 1f, 1f, 0.10f));
                EditorGUI.DrawRect(new Rect(container.x, container.y + RulerHeight - 1f, container.width, 1f), new Color(1f, 1f, 1f, 0.10f));

                var hdrStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    normal = { textColor = new Color(0.70f, 0.75f, 0.82f, 1f) },
                    alignment = TextAnchor.MiddleLeft
                };
                string soloTag = UIAnimatorPreviewController.SoloTrackIndex >= 0 ? "  [SOLO]" : "";
                GUI.Label(new Rect(rulerLeft.x + 8f, rulerLeft.y, rulerLeft.width - 12f, rulerLeft.height),
                    $"TRACKS ({trackCount}){soloTag}", hdrStyle);

                DrawRulerTicks(rulerRight, timelineArea, viewDuration, totalDuration);
            }

            HandleRulerInput(e, rulerRight, viewDuration, totalDuration, onScrubTime);

            if (trackCount == 0)
            {
                if (e.type == EventType.Repaint)
                {
                    var emptyStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleCenter };
                    GUI.Label(new Rect(container.x, container.y + RulerHeight, container.width, bodyHeight),
                        "No tracks yet — click '+ Add Track', '⚡ Preset', or 'Stagger Children'.", emptyStyle);
                }
            }
            else
            {
                int soloIdx = UIAnimatorPreviewController.SoloTrackIndex;
                float rowsTopY = container.y + RulerHeight + 4f;

                for (int i = 0; i < trackCount; i++)
                {
                    UIAnimationTrack track = clip.Tracks[i];
                    if (track == null) continue;

                    Rect rowRect = new Rect(container.x, rowsTopY + i * RowHeight, container.width, RowHeight);
                    Rect gutterRect = new Rect(rowRect.x, rowRect.y, gutterW - 1f, rowRect.height);
                    Rect laneRect = new Rect(timelineArea.x, rowRect.y, timelineArea.width, rowRect.height);

                    bool isSelected = i == selectedTrackIndex;
                    bool isSoloed = soloIdx == i;
                    bool isDimmedBySolo = soloIdx >= 0 && !isSoloed;
                    bool isBeingDragged = _dragMode == DragMode.ReorderTrack && _dragTrackIndex == i;

                    if (e.type == EventType.Repaint)
                    {
                        Color rowBg = isBeingDragged
                            ? new Color(0.28f, 0.45f, 0.68f, 0.72f)
                            : (isSelected
                                ? new Color(0.20f, 0.32f, 0.48f, 0.60f)
                                : (i % 2 == 0 ? new Color(1f, 1f, 1f, 0.025f) : Color.clear));
                        if (rowBg.a > 0f) EditorGUI.DrawRect(rowRect, rowBg);
                    }

                    // 1. Drag handle ('≡') on far left (ReorderableList style)
                    Rect handleRect = new Rect(gutterRect.x + 3f, gutterRect.y + 3f, 13f, gutterRect.height - 6f);
                    EditorGUIUtility.AddCursorRect(handleRect, MouseCursor.Pan);

                    // 2. Enable toggle
                    Rect toggleRect = new Rect(gutterRect.x + 17f, gutterRect.y + 5f, 15f, 15f);
                    EditorGUI.BeginChangeCheck();
                    bool nextEnabled = EditorGUI.Toggle(toggleRect, track.Enabled);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Toggle UI Animation Track");
                        track.Enabled = nextEnabled;
                        onModified?.Invoke();
                    }

                    // 3. Solo ('S') button
                    Rect soloRect = new Rect(gutterRect.x + 34f, gutterRect.y + 4f, 17f, 17f);
                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = isSoloed ? new Color(1f, 0.72f, 0.18f, 1f) : new Color(0.55f, 0.58f, 0.64f, 0.8f);
                    if (GUI.Button(soloRect, new GUIContent("S", "Solo this track during EditMode preview"), EditorStyles.miniButton))
                    {
                        UIAnimatorPreviewController.SoloTrackIndex = isSoloed ? -1 : i;
                        UIAnimatorPreviewController.ReEvaluateIfActive(animator, clip);
                    }
                    GUI.backgroundColor = prevBg;

                    Color trackColor = GetTrackColor(track.Kind);
                    if (!track.Enabled || isDimmedBySolo) trackColor.a = 0.28f;

                    UIPerfRating perf = track.EvaluatePerformanceRisk(animator.gameObject, out string perfReason);

                    Rect labelAreaRect = new Rect(gutterRect.x + 54f, gutterRect.y, Mathf.Max(20f, gutterRect.width - 58f), gutterRect.height);
                    EditorGUIUtility.AddCursorRect(labelAreaRect, MouseCursor.Pan);

                    if (e.type == EventType.Repaint)
                    {
                        // Draw 3 crisp horizontal grab bars for ReorderableList handle
                        Color gripCol = isBeingDragged ? Color.white : new Color(0.58f, 0.62f, 0.68f, 0.72f);
                        float gx = handleRect.x + 2f;
                        float gy = handleRect.y + 5f;
                        EditorGUI.DrawRect(new Rect(gx, gy, 8f, 1.5f), gripCol);
                        EditorGUI.DrawRect(new Rect(gx, gy + 3.5f, 8f, 1.5f), gripCol);
                        EditorGUI.DrawRect(new Rect(gx, gy + 7f, 8f, 1.5f), gripCol);

                        EditorGUI.DrawRect(new Rect(gutterRect.x + 54f, gutterRect.y + 6f, 4f, gutterRect.height - 12f), trackColor);

                        float warnReserve = perf == UIPerfRating.LayoutRebuildRisk ? 18f : 4f;
                        Rect lblRect = new Rect(gutterRect.x + 61f, gutterRect.y, Mathf.Max(20f, gutterRect.width - 63f - warnReserve), gutterRect.height);
                        var lblStyle = new GUIStyle(EditorStyles.miniLabel)
                        {
                            alignment = TextAnchor.MiddleLeft,
                            clipping = TextClipping.Clip,
                            fontStyle = isSelected ? FontStyle.Bold : FontStyle.Normal,
                            normal =
                            {
                                textColor = (track.Enabled && !isDimmedBySolo)
                                    ? (isSelected ? Color.white : new Color(0.85f, 0.88f, 0.92f, 1f))
                                    : new Color(0.46f, 0.49f, 0.54f, 1f)
                            }
                        };
                        GUI.Label(lblRect, GetTrackPrefixIcon(track.Kind) + track.GetDisplayLabel(animator.gameObject), lblStyle);

                        if (perf == UIPerfRating.LayoutRebuildRisk)
                        {
                            Rect warnRect = new Rect(gutterRect.xMax - 18f, gutterRect.y + 4f, 15f, 16f);
                            var warnStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                            {
                                alignment = TextAnchor.MiddleCenter,
                                normal = { textColor = new Color(1f, 0.72f, 0.25f, 1f) }
                            };
                            GUI.Label(warnRect, new GUIContent("⚠", perfReason), warnStyle);
                        }
                    }

                    // Click/drag gutter handle or label to select & vertically reorder track!
                    if (e.type == EventType.MouseDown && e.button == 0
                        && gutterRect.Contains(e.mousePosition)
                        && !toggleRect.Contains(e.mousePosition)
                        && !soloRect.Contains(e.mousePosition))
                    {
                        selectedTrackIndex = i;
                        _dragMode = DragMode.ReorderTrack;
                        _dragTrackIndex = i;
                        _reorderTargetIndex = i;
                        _dragStartMouseY = e.mousePosition.y;
                        GUI.FocusControl(null);
                        e.Use();
                    }

                    // Compute track bar rect
                    float xStart = TimeToX(track.Delay, laneRect, viewDuration);
                    float endT = track.EndTime;
                    float xEnd = track.IsInstantCue
                        ? xStart + 14f
                        : Mathf.Max(xStart + 10f, TimeToX(endT, laneRect, viewDuration));

                    Rect barRect = new Rect(xStart, laneRect.y + 3f, xEnd - xStart, laneRect.height - 6f);
                    bool resizable = !track.IsInstantCue && track.Kind != UITrackKind.SubAnimator;
                    Rect resizeRect = new Rect(barRect.xMax - ResizeHandleWidth, barRect.y, ResizeHandleWidth + 3f, barRect.height);

                    if (resizable)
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

                    if (e.type == EventType.MouseDown && e.button == 0 && (barRect.Contains(e.mousePosition) || (resizable && resizeRect.Contains(e.mousePosition))))
                    {
                        selectedTrackIndex = i;
                        _dragTrackIndex = i;
                        _dragStartMouseX = e.mousePosition.x;
                        _dragInitialDelay = track.Delay;
                        _dragInitialDuration = track.Duration;
                        _recordedUndoForDrag = false;
                        _dragMode = (resizable && resizeRect.Contains(e.mousePosition))
                            ? DragMode.ResizeDuration
                            : DragMode.MoveDelay;
                        GUI.FocusControl(null);
                        e.Use();
                    }

                    // Right-click context menu on track row or bar!
                    if (e.type == EventType.ContextClick && rowRect.Contains(e.mousePosition))
                    {
                        selectedTrackIndex = i;
                        ShowTrackContextMenu(animator, clip, i, onModified);
                        e.Use();
                    }
                }

                // Vertical drag-reorder handling + crisp insertion guide line
                if (_dragMode == DragMode.ReorderTrack)
                {
                    if (e.type == EventType.MouseDrag)
                    {
                        float relY = e.mousePosition.y - rowsTopY;
                        int insertSlot = Mathf.Clamp(Mathf.RoundToInt(relY / RowHeight), 0, trackCount);
                        _reorderTargetIndex = insertSlot;
                        e.Use();
                    }
                    else if (e.type == EventType.Repaint && _reorderTargetIndex >= 0 && Mathf.Abs(e.mousePosition.y - _dragStartMouseY) > 4f)
                    {
                        float lineY = rowsTopY + _reorderTargetIndex * RowHeight - 1f;
                        Color guideCol = new Color(0.32f, 0.74f, 1f, 1f);
                        EditorGUI.DrawRect(new Rect(container.x + 2f, lineY, container.width - 4f, 2f), guideCol);
                        EditorGUI.DrawRect(new Rect(container.x + 2f, lineY - 2f, 6f, 6f), guideCol);
                    }
                    else if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)
                    {
                        if (_dragTrackIndex >= 0 && _dragTrackIndex < trackCount && _reorderTargetIndex >= 0)
                        {
                            int dest = _reorderTargetIndex;
                            if (dest > _dragTrackIndex) dest--;
                            dest = Mathf.Clamp(dest, 0, trackCount - 1);

                            if (dest != _dragTrackIndex)
                            {
                                Undo.RecordObject(animator, "Reorder UI Animation Track");
                                var moved = clip.Tracks[_dragTrackIndex];
                                clip.Tracks.RemoveAt(_dragTrackIndex);
                                clip.Tracks.Insert(dest, moved);

                                selectedTrackIndex = dest;
                                if (UIAnimatorPreviewController.SoloTrackIndex == _dragTrackIndex)
                                    UIAnimatorPreviewController.SoloTrackIndex = dest;
                                else if (UIAnimatorPreviewController.SoloTrackIndex >= 0)
                                {
                                    // Keep solo index pointing to the same track after move
                                    int s = UIAnimatorPreviewController.SoloTrackIndex;
                                    if (_dragTrackIndex < s && dest >= s) UIAnimatorPreviewController.SoloTrackIndex = s - 1;
                                    else if (_dragTrackIndex > s && dest <= s) UIAnimatorPreviewController.SoloTrackIndex = s + 1;
                                }

                                onModified?.Invoke();
                            }
                        }

                        _dragMode = DragMode.None;
                        _dragTrackIndex = -1;
                        _reorderTargetIndex = -1;
                        e.Use();
                    }
                }
            }

            HandleTrackDrag(e, animator, clip, timelineArea, viewDuration, onModified);

            // Playhead vertical line
            if (e.type == EventType.Repaint)
            {
                bool previewing = UIAnimatorPreviewController.IsPreviewing(animator);
                float playTime = previewing ? UIAnimatorPreviewController.GetCurrentTime(animator) : 0f;
                float px = TimeToX(playTime, timelineArea, viewDuration);

                Color playheadColor = previewing ? new Color(1f, 0.32f, 0.32f, 1f) : new Color(1f, 1f, 1f, 0.22f);
                EditorGUI.DrawRect(new Rect(px - 0.75f, container.y, 1.5f, container.height), playheadColor);
                if (previewing)
                    EditorGUI.DrawRect(new Rect(px - 4.5f, container.y + 1f, 9f, 7f), playheadColor);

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

                // Snap to 0.02s by default; hold Shift for fine 0.005s precision
                float snap = e.shift ? 0.005f : 0.02f;

                if (_dragMode == DragMode.MoveDelay)
                {
                    float next = Mathf.Max(0f, _dragInitialDelay + deltaTime);
                    track.Delay = Mathf.Round(next / snap) * snap;
                }
                else
                {
                    float next = Mathf.Max(0.02f, _dragInitialDuration + deltaTime);
                    track.Duration = Mathf.Round(next / snap) * snap;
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
            float step = viewDuration <= 0.6f ? 0.1f : (viewDuration <= 1.8f ? 0.25f : 0.5f);
            var tickStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 9,
                normal = { textColor = new Color(0.62f, 0.67f, 0.74f, 1f) }
            };

            for (float t = 0f; t <= viewDuration + 0.0001f; t += step)
            {
                float x = TimeToX(t, rulerRect, viewDuration);
                if (x > rulerRect.xMax - 2f) break;

                EditorGUI.DrawRect(new Rect(x, rulerRect.yMax - 6f, 1f, 6f), new Color(1f, 1f, 1f, 0.24f));
                EditorGUI.DrawRect(new Rect(x, timelineArea.y, 1f, timelineArea.height), new Color(1f, 1f, 1f, 0.05f));
                GUI.Label(new Rect(x + 2f, rulerRect.y + 2f, 38f, 14f), $"{t:0.##}s", tickStyle);
            }

            if (totalDuration > 0.001f)
            {
                float endX = TimeToX(totalDuration, rulerRect, viewDuration);
                if (endX <= rulerRect.xMax)
                    EditorGUI.DrawRect(new Rect(endX, timelineArea.y, 1f, timelineArea.height), new Color(0.35f, 0.80f, 1f, 0.40f));
            }
        }

        private static void DrawTrackBar(Rect barRect, UIAnimationTrack track, Color baseColor, bool selected)
        {
            if (track.IsInstantCue)
            {
                Rect marker = new Rect(barRect.x, barRect.y + 1f, 16f, barRect.height - 2f);
                EditorGUI.DrawRect(marker, selected ? Color.Lerp(baseColor, Color.white, 0.2f) : baseColor);
                var iconStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 10,
                    normal = { textColor = new Color(0.06f, 0.08f, 0.12f, 1f) }
                };
                string glyph = track.Kind == UITrackKind.AudioSfx ? "♪" : (track.Kind == UITrackKind.SetActive ? "⏻" : "◆");
                GUI.Label(marker, glyph, iconStyle);
                if (selected) DrawSelectionOutline(marker);
                return;
            }

            Color fill = selected ? Color.Lerp(baseColor, Color.white, 0.14f) : baseColor;
            EditorGUI.DrawRect(barRect, fill);

            // Live Easing Curve Overlay drawn INSIDE the bar!
            UIEaseCurveDrawer.DrawInlineBarCurve(barRect, track);

            EditorGUI.DrawRect(new Rect(barRect.x, barRect.y, barRect.width, 1.5f), new Color(1f, 1f, 1f, 0.26f));
            if (track.Kind != UITrackKind.SubAnimator)
                EditorGUI.DrawRect(new Rect(barRect.xMax - 3f, barRect.y + 2f, 2f, barRect.height - 4f), new Color(1f, 1f, 1f, 0.48f));

            if (selected) DrawSelectionOutline(barRect);

            if (barRect.width >= 38f)
            {
                string text;
                if (track.Kind == UITrackKind.SubAnimator)
                {
                    string subName = track.SubAnimator != null ? $"{track.SubAnimator.name}.{track.SubClipName}" : "SubAnimator";
                    text = $"◈ {subName}";
                }
                else
                {
                    text = barRect.width >= 96f
                        ? $"{track.Duration:0.##}s · {track.Ease}"
                        : $"{track.Duration:0.##}s";
                }

                var barTextStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    fontSize = 9,
                    alignment = TextAnchor.MiddleLeft,
                    clipping = TextClipping.Clip,
                    normal = { textColor = new Color(0.06f, 0.08f, 0.12f, 0.94f) }
                };
                GUI.Label(new Rect(barRect.x + 5f, barRect.y, barRect.width - 10f, barRect.height), text, barTextStyle);
            }
        }

        private static void DrawSelectionOutline(Rect r)
        {
            Color sel = Color.white;
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), sel);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), sel);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 1f, r.height), sel);
            EditorGUI.DrawRect(new Rect(r.xMax - 1f, r.y, 1f, r.height), sel);
        }

        private static void ShowTrackContextMenu(UIAnimator animator, UIAnimationClip clip, int trackIndex, Action onModified)
        {
            if (clip?.Tracks == null || trackIndex < 0 || trackIndex >= clip.Tracks.Count) return;
            UIAnimationTrack track = clip.Tracks[trackIndex];
            float playhead = UIAnimatorPreviewController.IsPreviewing(animator)
                ? UIAnimatorPreviewController.GetCurrentTime(animator)
                : 0f;

            var menu = new GenericMenu();
            menu.AddItem(new GUIContent($"Align Start to Playhead ({playhead:0.##}s)"), false, () =>
            {
                Undo.RecordObject(animator, "Align Track Start to Playhead");
                track.Delay = Mathf.Round(Mathf.Max(0f, playhead) * 100f) * 0.01f;
                onModified?.Invoke();
            });

            if (!track.IsInstantCue && track.Kind != UITrackKind.SubAnimator && playhead > track.Delay + 0.02f)
            {
                menu.AddItem(new GUIContent($"Match End to Playhead ({playhead - track.Delay:0.##}s)"), false, () =>
                {
                    Undo.RecordObject(animator, "Match Track End to Playhead");
                    track.Duration = Mathf.Max(0.02f, Mathf.Round((playhead - track.Delay) * 100f) * 0.01f);
                    onModified?.Invoke();
                });
            }

            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Copy Track"), false, () => _trackClipboard = track.Clone());
            if (_trackClipboard != null)
            {
                menu.AddItem(new GUIContent("Paste Track After This"), false, () =>
                {
                    Undo.RecordObject(animator, "Paste UI Track");
                    clip.Tracks.Insert(trackIndex + 1, _trackClipboard.Clone());
                    onModified?.Invoke();
                });
            }
            else
            {
                menu.AddDisabledItem(new GUIContent("Paste Track (Empty)"));
            }

            menu.AddItem(new GUIContent("Duplicate Track"), false, () =>
            {
                Undo.RecordObject(animator, "Duplicate UI Track");
                clip.Tracks.Insert(trackIndex + 1, track.Clone());
                onModified?.Invoke();
            });

            menu.AddSeparator("");
            bool isSolo = UIAnimatorPreviewController.SoloTrackIndex == trackIndex;
            menu.AddItem(new GUIContent("Solo Track (S)"), isSolo, () =>
            {
                UIAnimatorPreviewController.SoloTrackIndex = isSolo ? -1 : trackIndex;
                UIAnimatorPreviewController.ReEvaluateIfActive(animator, clip);
            });
            menu.AddItem(new GUIContent("Enabled"), track.Enabled, () =>
            {
                Undo.RecordObject(animator, "Toggle Track Enabled");
                track.Enabled = !track.Enabled;
                onModified?.Invoke();
            });

            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Delete Track"), false, () =>
            {
                UIAnimatorPreviewController.StopAndRestore();
                Undo.RecordObject(animator, "Delete UI Track");
                clip.Tracks.RemoveAt(trackIndex);
                if (UIAnimatorPreviewController.SoloTrackIndex == trackIndex)
                    UIAnimatorPreviewController.SoloTrackIndex = -1;
                onModified?.Invoke();
            });

            menu.ShowAsContext();
        }

        private static string GetTrackPrefixIcon(UITrackKind kind)
        {
            switch (kind)
            {
                case UITrackKind.AudioSfx: return "♪ ";
                case UITrackKind.SubAnimator: return "◈ ";
                case UITrackKind.SetActive: return "⏻ ";
                case UITrackKind.MaterialFloat: return "✦ ";
                case UITrackKind.CallbackEvent: return "◆ ";
                default: return string.Empty;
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
                    return new Color(0.32f, 0.65f, 0.96f, 1f);
                case UITrackKind.LocalScale:
                case UITrackKind.PunchScale:
                    return new Color(0.95f, 0.60f, 0.28f, 1f);
                case UITrackKind.CanvasGroupAlpha:
                case UITrackKind.GraphicAlpha:
                    return new Color(0.73f, 0.45f, 0.89f, 1f);
                case UITrackKind.LocalRotationZ:
                case UITrackKind.LocalRotationEuler:
                    return new Color(0.95f, 0.79f, 0.30f, 1f);
                case UITrackKind.GraphicColor:
                case UITrackKind.ImageFillAmount:
                case UITrackKind.MaterialFloat:
                    return new Color(0.92f, 0.38f, 0.56f, 1f);
                case UITrackKind.SizeDelta:
                case UITrackKind.ShakePosition:
                    return new Color(0.92f, 0.36f, 0.36f, 1f);
                case UITrackKind.TextReveal:
                case UITrackKind.NumberCounter:
                    return new Color(0.24f, 0.78f, 0.52f, 1f);
                case UITrackKind.CallbackEvent:
                    return new Color(0.34f, 0.84f, 0.95f, 1f);
                case UITrackKind.AudioSfx:
                    return new Color(0.36f, 0.90f, 0.76f, 1f);
                case UITrackKind.SubAnimator:
                    return new Color(0.56f, 0.58f, 0.98f, 1f);
                case UITrackKind.SetActive:
                    return new Color(0.84f, 0.88f, 0.42f, 1f);
                default:
                    return new Color(0.65f, 0.70f, 0.78f, 1f);
            }
        }
    }
}
