using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace GameCore.UIAnimation.Editor
{
    [CustomEditor(typeof(UIAnimator))]
    public sealed class UIAnimatorEditor : UnityEditor.Editor
    {
        private static UIAnimationClip _clipboardClip;

        private readonly UITimelineWidget _timeline = new UITimelineWidget();

        private int _selectedClipIndex;
        private int _selectedTrackIndex;
        private bool _showClipSettings;
        private bool _showComponentSettings;

        private SerializedProperty _clipsProp;
        private SerializedProperty _playOnEnableProp;
        private SerializedProperty _playOnEnableClipProp;
        private SerializedProperty _stopOnDisableProp;
        private SerializedProperty _restoreInitialOnDisableProp;

        private void OnEnable()
        {
            _clipsProp = serializedObject.FindProperty("_clips");
            _playOnEnableProp = serializedObject.FindProperty("_playOnEnable");
            _playOnEnableClipProp = serializedObject.FindProperty("_playOnEnableClip");
            _stopOnDisableProp = serializedObject.FindProperty("_stopOnDisable");
            _restoreInitialOnDisableProp = serializedObject.FindProperty("_restoreInitialOnDisable");
        }

        private void OnDisable()
        {
            var animator = target as UIAnimator;
            if (animator != null && UIAnimatorPreviewController.IsPreviewing(animator))
            {
                UIAnimatorPreviewController.StopAndRestore();
            }
        }

        public override bool RequiresConstantRepaint()
        {
            var animator = target as UIAnimator;
            return animator != null && UIAnimatorPreviewController.IsPlaying(animator);
        }

        public override void OnInspectorGUI()
        {
            var animator = (UIAnimator)target;
            serializedObject.Update();

            DrawHeaderBanner(animator);
            GUILayout.Space(4f);

            // Ensure valid clip selection
            if (animator.Clips.Count == 0)
            {
                DrawEmptyClipsBanner(animator);
                DrawComponentSettingsFoldout(animator);
                serializedObject.ApplyModifiedProperties();
                return;
            }

            _selectedClipIndex = Mathf.Clamp(_selectedClipIndex, 0, animator.Clips.Count - 1);
            UIAnimationClip clip = animator.Clips[_selectedClipIndex];

            DrawClipTabs(animator, clip);
            GUILayout.Space(4f);

            DrawPreviewTransportBar(animator, clip);
            GUILayout.Space(4f);

            // Interactive Visual Mini-Timeline
            _timeline.Draw(
                animator,
                clip,
                ref _selectedTrackIndex,
                scrubTime =>
                {
                    if (!Application.isPlaying)
                        UIAnimatorPreviewController.Scrub(animator, clip, scrubTime);
                },
                () =>
                {
                    EditorUtility.SetDirty(animator);
                    UIAnimatorPreviewController.ReEvaluateIfActive(animator, clip);
                });

            GUILayout.Space(4f);
            DrawQuickActionToolbar(animator, clip);
            GUILayout.Space(6f);

            // Selected Track Detail Card
            if (clip.Tracks != null && clip.Tracks.Count > 0)
            {
                _selectedTrackIndex = Mathf.Clamp(_selectedTrackIndex, 0, clip.Tracks.Count - 1);
                DrawSelectedTrackCard(animator, clip, _selectedTrackIndex);
            }

            GUILayout.Space(4f);
            DrawClipSettingsFoldout(animator, clip, _selectedClipIndex);
            DrawComponentSettingsFoldout(animator);

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawHeaderBanner(UIAnimator animator)
        {
            Rect r = GUILayoutUtility.GetRect(0f, 34f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, new Color(0.14f, 0.16f, 0.20f, 1f));
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(0.28f, 0.56f, 0.90f, 0.65f));
            }

            int warningCount = CountLayoutWarnings(animator);
            bool previewing = UIAnimatorPreviewController.IsPreviewing(animator);

            Rect titleRect = new Rect(r.x + 10f, r.y + 4f, r.width - 170f, 16f);
            GUI.Label(titleRect, "UI Animator · Zero-GC Timeline", EditorStyles.boldLabel);

            Rect subRect = new Rect(r.x + 10f, r.y + 18f, r.width - 170f, 14f);
            GUI.Label(subRect, $"{animator.Clips.Count} clip(s) · 0 B GC struct engine", EditorStyles.miniLabel);

            // Right status badge
            Rect badgeRect = new Rect(r.xMax - 154f, r.y + 7f, 146f, 20f);
            Color badgeBg;
            string badgeText;
            if (previewing)
            {
                badgeBg = new Color(0.75f, 0.45f, 0.12f, 1f);
                badgeText = "● EDIT PREVIEW ACTIVE";
            }
            else if (warningCount > 0)
            {
                badgeBg = new Color(0.62f, 0.36f, 0.10f, 1f);
                badgeText = $"⚠ {warningCount} Layout Rebuild";
            }
            else
            {
                badgeBg = new Color(0.14f, 0.42f, 0.28f, 1f);
                badgeText = "⚡ 0-Layout-Rebuild Fast";
            }

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(badgeRect, badgeBg);
                var badgeStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Color.white }
                };
                GUI.Label(badgeRect, badgeText, badgeStyle);
            }
        }

        private void DrawEmptyClipsBanner(UIAnimator animator)
        {
            EditorGUILayout.HelpBox("No animation clips configured yet. Click below to initialize standard Show / Hide clips.", MessageType.Info);
            if (GUILayout.Button("Initialize Default Show & Hide Clips (PopIn / PopOut)", GUILayout.Height(26f)))
            {
                Undo.RecordObject(animator, "Initialize Default UI Clips");
                animator.Clips.Add(UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PopIn, UIAnimator.DefaultShowClip));
                animator.Clips.Add(UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PopOut, UIAnimator.DefaultHideClip));
                EditorUtility.SetDirty(animator);
            }
        }

        private void DrawClipTabs(UIAnimator animator, UIAnimationClip activeClip)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = 0; i < animator.Clips.Count; i++)
                {
                    var c = animator.Clips[i];
                    string tabName = string.IsNullOrEmpty(c.Name) ? $"Clip {i}" : c.Name;
                    bool selected = i == _selectedClipIndex;

                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = selected ? new Color(0.32f, 0.62f, 0.96f, 1f) : new Color(0.75f, 0.78f, 0.82f, 1f);

                    if (GUILayout.Button(tabName, EditorStyles.miniButton, GUILayout.Height(22f)))
                    {
                        if (_selectedClipIndex != i)
                        {
                            if (UIAnimatorPreviewController.IsPreviewing(animator))
                                UIAnimatorPreviewController.StopAndRestore();
                            _selectedClipIndex = i;
                            _selectedTrackIndex = 0;
                            GUI.FocusControl(null);
                        }
                    }

                    GUI.backgroundColor = prevBg;
                }

                // + Add Clip menu
                if (GUILayout.Button("+", EditorStyles.miniButton, GUILayout.Width(24f), GUILayout.Height(22f)))
                {
                    ShowAddClipMenu(animator);
                }

                GUILayout.FlexibleSpace();

                // Clip utility menu (Copy / Paste / Preset SO / Delete)
                if (GUILayout.Button("Clip ▾", EditorStyles.miniButton, GUILayout.Width(54f), GUILayout.Height(22f)))
                {
                    ShowClipContextMenu(animator, activeClip);
                }
            }
        }

        private void DrawPreviewTransportBar(UIAnimator animator, UIAnimationClip clip)
        {
            float total = clip.TotalDuration;
            bool isPlayMode = Application.isPlaying;
            bool isPreviewing = !isPlayMode && UIAnimatorPreviewController.IsPreviewing(animator);
            bool isPlaying = !isPlayMode && UIAnimatorPreviewController.IsPlaying(animator);
            float currentTime = isPreviewing ? UIAnimatorPreviewController.GetCurrentTime(animator) : 0f;

            Rect box = EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (isPlayMode)
                {
                    if (GUILayout.Button("▶ Play Live", GUILayout.Width(84f), GUILayout.Height(22f)))
                        animator.PlayClip(clip, reverse: false);
                    if (GUILayout.Button("◀ Rev", GUILayout.Width(54f), GUILayout.Height(22f)))
                        animator.PlayClip(clip, reverse: true);
                    if (GUILayout.Button("⏹ Stop", GUILayout.Width(58f), GUILayout.Height(22f)))
                        animator.Stop(restoreInitialState: false);

                    GUILayout.FlexibleSpace();
                    GUILayout.Label($"Total: {total:0.00}s", EditorStyles.miniLabel);
                }
                else
                {
                    if (isPlaying)
                    {
                        if (GUILayout.Button("⏸ Pause", GUILayout.Width(66f), GUILayout.Height(22f)))
                            UIAnimatorPreviewController.Pause();
                    }
                    else
                    {
                        if (GUILayout.Button("▶ Play", GUILayout.Width(58f), GUILayout.Height(22f)))
                            UIAnimatorPreviewController.Play(animator, clip, reverse: false);
                    }

                    if (GUILayout.Button("◀ Rev", GUILayout.Width(52f), GUILayout.Height(22f)))
                        UIAnimatorPreviewController.Play(animator, clip, reverse: true);

                    Color prevBg = GUI.backgroundColor;
                    if (isPreviewing) GUI.backgroundColor = new Color(1f, 0.55f, 0.35f, 1f);
                    using (new EditorGUI.DisabledScope(!isPreviewing))
                    {
                        if (GUILayout.Button("⏹ Reset", GUILayout.Width(62f), GUILayout.Height(22f)))
                            UIAnimatorPreviewController.StopAndRestore();
                    }
                    GUI.backgroundColor = prevBg;

                    // Scrub slider
                    EditorGUI.BeginChangeCheck();
                    float maxSlider = Mathf.Max(0.01f, total);
                    float nextTime = GUILayout.HorizontalSlider(currentTime, 0f, maxSlider);
                    if (EditorGUI.EndChangeCheck())
                    {
                        UIAnimatorPreviewController.Scrub(animator, clip, nextTime);
                    }

                    GUILayout.Label($"{currentTime:0.00} / {total:0.00}s", EditorStyles.miniLabel, GUILayout.Width(76f));
                }
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawQuickActionToolbar(UIAnimator animator, UIAnimationClip clip)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Add Track ▾", GUILayout.Height(23f)))
                {
                    ShowAddTrackMenu(animator, clip);
                }

                if (GUILayout.Button("⚡ Apply Preset ▾", GUILayout.Height(23f)))
                {
                    ShowApplyPresetMenu(animator, clip);
                }

                Rect staggerRect = GUILayoutUtility.GetRect(new GUIContent("Stagger Children"), GUI.skin.button, GUILayout.Height(23f));
                if (GUI.Button(staggerRect, "Stagger Children"))
                {
                    PopupWindow.Show(staggerRect, new UIStaggerWizardPopup(animator, clip, () =>
                    {
                        _selectedTrackIndex = Mathf.Max(0, clip.Tracks.Count - 1);
                        Repaint();
                    }));
                }
            }
        }

        private void DrawSelectedTrackCard(UIAnimator animator, UIAnimationClip clip, int trackIndex)
        {
            UIAnimationTrack track = clip.Tracks[trackIndex];
            if (track == null) return;

            Color accent = UITimelineWidget.GetTrackColor(track.Kind);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Track header row
            using (new EditorGUILayout.HorizontalScope())
            {
                Rect dot = GUILayoutUtility.GetRect(8f, 18f, GUILayout.Width(8f));
                if (Event.current.type == EventType.Repaint)
                    EditorGUI.DrawRect(new Rect(dot.x, dot.y + 3f, 5f, 12f), accent);

                GUILayout.Label($"Track #{trackIndex + 1} · {UIAnimationTrack.GetShortKindName(track.Kind)}", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();

                // Join / Append timing helpers
                if (trackIndex > 0)
                {
                    if (GUILayout.Button(new GUIContent("Join Prev", "Align Delay with previous track"), EditorStyles.miniButtonLeft, GUILayout.Width(64f)))
                    {
                        Undo.RecordObject(animator, "Join Track with Previous");
                        track.Delay = clip.Tracks[trackIndex - 1].Delay;
                        OnTrackEdited(animator, clip);
                    }
                    if (GUILayout.Button(new GUIContent("Append Prev", "Start immediately after previous track ends"), EditorStyles.miniButtonRight, GUILayout.Width(76f)))
                    {
                        Undo.RecordObject(animator, "Append Track after Previous");
                        track.Delay = clip.Tracks[trackIndex - 1].EndTime;
                        OnTrackEdited(animator, clip);
                    }
                }

                if (GUILayout.Button("Dup", EditorStyles.miniButtonLeft, GUILayout.Width(34f)))
                {
                    Undo.RecordObject(animator, "Duplicate UI Track");
                    clip.Tracks.Insert(trackIndex + 1, track.Clone());
                    _selectedTrackIndex = trackIndex + 1;
                    OnTrackEdited(animator, clip);
                    EditorGUILayout.EndVertical();
                    return;
                }

                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.95f, 0.42f, 0.42f, 1f);
                if (GUILayout.Button("×", EditorStyles.miniButtonRight, GUILayout.Width(22f)))
                {
                    UIAnimatorPreviewController.StopAndRestore();
                    Undo.RecordObject(animator, "Remove UI Track");
                    clip.Tracks.RemoveAt(trackIndex);
                    _selectedTrackIndex = Mathf.Clamp(_selectedTrackIndex, 0, Mathf.Max(0, clip.Tracks.Count - 1));
                    EditorUtility.SetDirty(animator);
                    GUI.backgroundColor = prevBg;
                    EditorGUILayout.EndVertical();
                    return;
                }
                GUI.backgroundColor = prevBg;
            }

            GUILayout.Space(4f);

            EditorGUI.BeginChangeCheck();

            // Kind & Label
            using (new EditorGUILayout.HorizontalScope())
            {
                UITrackKind nextKind = (UITrackKind)EditorGUILayout.EnumPopup("Property", track.Kind);
                if (nextKind != track.Kind)
                {
                    Undo.RecordObject(animator, "Change Track Property");
                    track.Kind = nextKind;
                    ApplySmartDefaultsForKind(track);
                    OnTrackEdited(animator, clip);
                }
            }

            // Target selector
            using (new EditorGUILayout.HorizontalScope())
            {
                GameObject nextTarget = (GameObject)EditorGUILayout.ObjectField(
                    new GUIContent("Target", "Leave empty to target this UIAnimator's GameObject."),
                    track.Target,
                    typeof(GameObject),
                    true);
                if (nextTarget != track.Target)
                {
                    Undo.RecordObject(animator, "Change Track Target");
                    track.Target = nextTarget == animator.gameObject ? null : nextTarget;
                    OnTrackEdited(animator, clip);
                }

                if (track.Target != null && GUILayout.Button("Self", EditorStyles.miniButton, GUILayout.Width(38f)))
                {
                    Undo.RecordObject(animator, "Reset Target to Self");
                    track.Target = null;
                    OnTrackEdited(animator, clip);
                }
            }

            string nextLabel = EditorGUILayout.TextField("Label (Optional)", track.Label);
            if (nextLabel != track.Label)
            {
                Undo.RecordObject(animator, "Edit Track Label");
                track.Label = nextLabel;
                EditorUtility.SetDirty(animator);
            }

            // Timing row
            using (new EditorGUILayout.HorizontalScope())
            {
                float nextDelay = Mathf.Max(0f, EditorGUILayout.FloatField("Delay (s)", track.Delay));
                if (!Mathf.Approximately(nextDelay, track.Delay))
                {
                    Undo.RecordObject(animator, "Edit Track Delay");
                    track.Delay = nextDelay;
                    OnTrackEdited(animator, clip);
                }

                if (track.Kind != UITrackKind.CallbackEvent)
                {
                    float nextDur = Mathf.Max(0f, EditorGUILayout.FloatField("Duration (s)", track.Duration));
                    if (!Mathf.Approximately(nextDur, track.Duration))
                    {
                        Undo.RecordObject(animator, "Edit Track Duration");
                        track.Duration = nextDur;
                        OnTrackEdited(animator, clip);
                    }
                }
            }

            // Visual Easing Curve Button (skip for Callback / Punch / Shake which have their own harmonic curve)
            if (track.Kind != UITrackKind.CallbackEvent && track.Kind != UITrackKind.PunchScale && track.Kind != UITrackKind.ShakePosition)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PrefixLabel("Ease Curve");
                    Rect easeBtnRect = GUILayoutUtility.GetRect(120f, 24f, GUILayout.ExpandWidth(true));
                    if (UIEaseCurveDrawer.DrawEaseButton(easeBtnRect, track.Ease, track.CustomCurve, accent))
                    {
                        PopupWindow.Show(easeBtnRect, new UIEasePickerPopup(track.Ease, track.CustomCurve, chosen =>
                        {
                            Undo.RecordObject(animator, "Select Ease Curve");
                            track.Ease = chosen;
                            OnTrackEdited(animator, clip);
                            Repaint();
                        }));
                    }
                }

                if (track.Ease == EaseType.CustomCurve)
                {
                    AnimationCurve nextCurve = EditorGUILayout.CurveField("Custom Curve", track.CustomCurve);
                    if (nextCurve != null)
                    {
                        track.CustomCurve = nextCurve;
                    }
                }
            }

            // Value Mode & Apply Start State
            if (SupportsValueMode(track.Kind))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    UIValueMode nextMode = (UIValueMode)EditorGUILayout.EnumPopup("Value Mode", track.ValueMode);
                    if (nextMode != track.ValueMode)
                    {
                        Undo.RecordObject(animator, "Change Value Mode");
                        track.ValueMode = nextMode;
                        OnTrackEdited(animator, clip);
                    }
                }
            }

            if (track.Kind != UITrackKind.CallbackEvent)
            {
                bool nextApplyInit = EditorGUILayout.Toggle(
                    new GUIContent("Apply Start State on Init", "Applies From state at t=0 even if Delay > 0."),
                    track.ApplyStartStateOnInit);
                if (nextApplyInit != track.ApplyStartStateOnInit)
                {
                    Undo.RecordObject(animator, "Toggle Apply Start State");
                    track.ApplyStartStateOnInit = nextApplyInit;
                    OnTrackEdited(animator, clip);
                }
            }

            GUILayout.Space(4f);
            DrawTrackPayloadFields(animator, clip, track, trackIndex);

            // Missing CanvasGroup inline helper
            GameObject resolvedTarget = track.ResolveTarget(animator.gameObject);
            if (track.Kind == UITrackKind.CanvasGroupAlpha && resolvedTarget != null && resolvedTarget.GetComponent<CanvasGroup>() == null)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField("Target has no CanvasGroup (needed for EditMode Fade preview).", EditorStyles.wordWrappedMiniLabel);
                    if (GUILayout.Button("+ Add CanvasGroup", GUILayout.Width(122f), GUILayout.Height(22f)))
                    {
                        UIAnimatorPreviewController.StopAndRestore();
                        Undo.AddComponent<CanvasGroup>(resolvedTarget);
                    }
                }
            }

            // Inline Performance Guard
            DrawPerformanceGuard(track, animator.gameObject);

            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(animator);
                UIAnimatorPreviewController.ReEvaluateIfActive(animator, clip);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawTrackPayloadFields(UIAnimator animator, UIAnimationClip clip, UIAnimationTrack track, int trackIndex)
        {
            switch (track.Kind)
            {
                case UITrackKind.AnchoredPosition:
                case UITrackKind.SizeDelta:
                {
                    Vector2 curFrom = new Vector2(track.FromVector.x, track.FromVector.y);
                    Vector2 curTo = new Vector2(track.ToVector.x, track.ToVector.y);
                    EditorGUI.BeginChangeCheck();
                    Vector2 f = track.ValueMode != UIValueMode.FromCurrentToTarget
                        ? EditorGUILayout.Vector2Field(track.ValueMode == UIValueMode.RelativeFromCurrent ? "From Offset" : "From", curFrom)
                        : curFrom;
                    Vector2 t = EditorGUILayout.Vector2Field(track.ValueMode == UIValueMode.RelativeFromCurrent ? "To Offset" : "To", curTo);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit Track Vector");
                        track.FromVector = new Vector3(f.x, f.y, 0f);
                        track.ToVector = new Vector3(t.x, t.y, 0f);
                        OnTrackEdited(animator, clip);
                    }
                    DrawCaptureButtons(animator, clip, track);
                    break;
                }

                case UITrackKind.LocalPosition:
                case UITrackKind.LocalScale:
                case UITrackKind.LocalRotationEuler:
                {
                    EditorGUI.BeginChangeCheck();
                    Vector3 f = track.FromVector;
                    if (track.ValueMode != UIValueMode.FromCurrentToTarget)
                    {
                        string lbl = track.ValueMode == UIValueMode.RelativeFromCurrent
                            ? (track.Kind == UITrackKind.LocalScale ? "From Scale Multiplier" : "From Offset")
                            : "From";
                        f = EditorGUILayout.Vector3Field(lbl, track.FromVector);
                    }
                    string toLbl = track.ValueMode == UIValueMode.RelativeFromCurrent
                        ? (track.Kind == UITrackKind.LocalScale ? "To Scale Multiplier" : "To Offset")
                        : "To";
                    Vector3 t = EditorGUILayout.Vector3Field(toLbl, track.ToVector);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit Track Vector3");
                        track.FromVector = f;
                        track.ToVector = t;
                        OnTrackEdited(animator, clip);
                    }
                    DrawCaptureButtons(animator, clip, track);
                    break;
                }

                case UITrackKind.CanvasGroupAlpha:
                case UITrackKind.GraphicAlpha:
                case UITrackKind.ImageFillAmount:
                {
                    EditorGUI.BeginChangeCheck();
                    float f = track.ValueMode != UIValueMode.FromCurrentToTarget
                        ? EditorGUILayout.Slider("From", track.FromFloat, 0f, 1f)
                        : track.FromFloat;
                    float t = EditorGUILayout.Slider("To", track.ToFloat, 0f, 1f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit Track Alpha/Fill");
                        track.FromFloat = f;
                        track.ToFloat = t;
                        OnTrackEdited(animator, clip);
                    }
                    DrawCaptureButtons(animator, clip, track);
                    break;
                }

                case UITrackKind.LocalRotationZ:
                {
                    EditorGUI.BeginChangeCheck();
                    float f = track.ValueMode != UIValueMode.FromCurrentToTarget
                        ? EditorGUILayout.FloatField("From Angle (Z)", track.FromFloat)
                        : track.FromFloat;
                    float t = EditorGUILayout.FloatField("To Angle (Z)", track.ToFloat);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit Track Rotation Z");
                        track.FromFloat = f;
                        track.ToFloat = t;
                        OnTrackEdited(animator, clip);
                    }
                    DrawCaptureButtons(animator, clip, track);
                    break;
                }

                case UITrackKind.GraphicColor:
                {
                    EditorGUI.BeginChangeCheck();
                    Color f = track.ValueMode != UIValueMode.FromCurrentToTarget
                        ? EditorGUILayout.ColorField("From Color", track.FromColor)
                        : track.FromColor;
                    Color t = EditorGUILayout.ColorField("To Color", track.ToColor);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit Track Color");
                        track.FromColor = f;
                        track.ToColor = t;
                        OnTrackEdited(animator, clip);
                    }
                    DrawCaptureButtons(animator, clip, track);
                    break;
                }

                case UITrackKind.PunchScale:
                {
                    EditorGUI.BeginChangeCheck();
                    Vector3 strength = EditorGUILayout.Vector3Field("Punch Strength", track.PunchStrength);
                    int vibrato = EditorGUILayout.IntSlider("Vibrato", track.Vibrato, 1, 12);
                    float elasticity = EditorGUILayout.Slider("Elasticity", track.Elasticity, 0f, 1f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit Punch Settings");
                        track.PunchStrength = strength;
                        track.Vibrato = vibrato;
                        track.Elasticity = elasticity;
                        OnTrackEdited(animator, clip);
                    }
                    break;
                }

                case UITrackKind.ShakePosition:
                {
                    EditorGUI.BeginChangeCheck();
                    float strength = EditorGUILayout.FloatField("Strength (px)", track.ShakeStrength);
                    float freq = EditorGUILayout.Slider("Frequency", track.ShakeFrequency, 4f, 60f);
                    Vector2 axes = EditorGUILayout.Vector2Field("Axes Weight", track.ShakeAxes);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit Shake Settings");
                        track.ShakeStrength = strength;
                        track.ShakeFrequency = freq;
                        track.ShakeAxes = axes;
                        OnTrackEdited(animator, clip);
                    }
                    break;
                }

                case UITrackKind.TextReveal:
                {
                    EditorGUILayout.HelpBox("Typewriter reveal. Uses zero-GC TMP maxVisibleCharacters automatically if TMP_Text is present, otherwise UnityEngine.UI.Text.", MessageType.None);
                    break;
                }

                case UITrackKind.NumberCounter:
                {
                    EditorGUI.BeginChangeCheck();
                    float fromVal = EditorGUILayout.FloatField("From Value", track.FromFloat);
                    float toVal = EditorGUILayout.FloatField("To Value", track.ToFloat);
                    bool whole = EditorGUILayout.Toggle("Whole Numbers", track.WholeNumbers);
                    string fmt = EditorGUILayout.TextField("Format (e.g. {0:N0})", track.NumberFormat);
                    string pre, suf;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        pre = EditorGUILayout.TextField("Prefix", track.NumberPrefix);
                        suf = EditorGUILayout.TextField("Suffix", track.NumberSuffix);
                    }
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit Number Counter");
                        track.FromFloat = fromVal;
                        track.ToFloat = toVal;
                        track.WholeNumbers = whole;
                        track.NumberFormat = fmt;
                        track.NumberPrefix = pre;
                        track.NumberSuffix = suf;
                        OnTrackEdited(animator, clip);
                    }
                    break;
                }

                case UITrackKind.CallbackEvent:
                {
                    SerializedProperty clipProp = _clipsProp.GetArrayElementAtIndex(_selectedClipIndex);
                    SerializedProperty tracksProp = clipProp.FindPropertyRelative("Tracks");
                    if (trackIndex < tracksProp.arraySize)
                    {
                        SerializedProperty triggerProp = tracksProp.GetArrayElementAtIndex(trackIndex).FindPropertyRelative("OnTrigger");
                        EditorGUILayout.PropertyField(triggerProp, new GUIContent($"On Trigger @ {track.Delay:0.##}s"));
                    }
                    break;
                }
            }
        }

        private void DrawCaptureButtons(UIAnimator animator, UIAnimationClip clip, UIAnimationTrack track)
        {
            if (track.ValueMode == UIValueMode.RelativeFromCurrent) return;

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (track.ValueMode != UIValueMode.FromCurrentToTarget && GUILayout.Button("Set From = Current", EditorStyles.miniButtonLeft, GUILayout.Width(116f)))
                {
                    Undo.RecordObject(animator, "Capture Current as From");
                    CaptureCurrentValue(track, animator.gameObject, asFrom: true);
                    OnTrackEdited(animator, clip);
                }
                if (GUILayout.Button("Set To = Current", EditorStyles.miniButtonMid, GUILayout.Width(106f)))
                {
                    Undo.RecordObject(animator, "Capture Current as To");
                    CaptureCurrentValue(track, animator.gameObject, asFrom: false);
                    OnTrackEdited(animator, clip);
                }
                if (track.ValueMode != UIValueMode.FromCurrentToTarget && GUILayout.Button("⇄ Swap", EditorStyles.miniButtonRight, GUILayout.Width(56f)))
                {
                    Undo.RecordObject(animator, "Swap From and To");
                    (track.FromVector, track.ToVector) = (track.ToVector, track.FromVector);
                    (track.FromFloat, track.ToFloat) = (track.ToFloat, track.FromFloat);
                    (track.FromColor, track.ToColor) = (track.ToColor, track.FromColor);
                    OnTrackEdited(animator, clip);
                }
            }
        }

        private static void DrawPerformanceGuard(UIAnimationTrack track, GameObject owner)
        {
            UIPerfRating rating = track.EvaluatePerformanceRisk(owner, out string reason);
            if (rating == UIPerfRating.Optimal) return;

            GUILayout.Space(4f);
            GameObject targetGo = track.ResolveTarget(owner);

            if (rating == UIPerfRating.LayoutRebuildRisk)
            {
                EditorGUILayout.HelpBox($"⚠ Performance Guard: {reason}", MessageType.Warning);
            }
            else if (rating == UIPerfRating.SubCanvasRecommended && targetGo != null && targetGo.GetComponent<Canvas>() == null)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField($"💡 Tip: {reason}", EditorStyles.wordWrappedMiniLabel);
                    if (GUILayout.Button("+ Sub-Canvas", GUILayout.Width(94f), GUILayout.Height(22f)))
                    {
                        UIAnimatorPreviewController.StopAndRestore();
                        Undo.AddComponent<Canvas>(targetGo);
                    }
                }
            }
        }

        private void DrawClipSettingsFoldout(UIAnimator animator, UIAnimationClip clip, int clipIndex)
        {
            _showClipSettings = EditorGUILayout.Foldout(_showClipSettings, $"Clip Settings & Events ({clip.Name})", true);
            if (!_showClipSettings) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUI.BeginChangeCheck();

            clip.Name = EditorGUILayout.TextField("Clip Name", clip.Name);
            clip.LoopMode = (UILoopMode)EditorGUILayout.EnumPopup("Loop Mode", clip.LoopMode);
            if (clip.LoopMode != UILoopMode.None)
                clip.LoopCount = EditorGUILayout.IntField(new GUIContent("Loop Count (-1 = Infinite)", "0 = once, -1 = forever, N = N extra loops"), clip.LoopCount);
            clip.UseUnscaledTime = EditorGUILayout.Toggle("Use Unscaled Time", clip.UseUnscaledTime);
            clip.ManageCanvasGroupInteraction = EditorGUILayout.Toggle("Auto-Block Raycasts", clip.ManageCanvasGroupInteraction);
            if (clip.ManageCanvasGroupInteraction)
                clip.InteractableAtEnd = EditorGUILayout.Toggle("Interactable At End", clip.InteractableAtEnd);

            if (EditorGUI.EndChangeCheck())
                EditorUtility.SetDirty(animator);

            SerializedProperty clipProp = _clipsProp.GetArrayElementAtIndex(clipIndex);
            EditorGUILayout.PropertyField(clipProp.FindPropertyRelative("OnStarted"));
            EditorGUILayout.PropertyField(clipProp.FindPropertyRelative("OnCompleted"));
            EditorGUILayout.EndVertical();
        }

        private void DrawComponentSettingsFoldout(UIAnimator animator)
        {
            _showComponentSettings = EditorGUILayout.Foldout(_showComponentSettings, "Component Lifecycle Settings", true);
            if (!_showComponentSettings) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.PropertyField(_playOnEnableProp);
            if (_playOnEnableProp.boolValue)
                EditorGUILayout.PropertyField(_playOnEnableClipProp);
            EditorGUILayout.PropertyField(_stopOnDisableProp);
            EditorGUILayout.PropertyField(_restoreInitialOnDisableProp);
            EditorGUILayout.EndVertical();
        }

        private void ShowAddClipMenu(UIAnimator animator)
        {
            var menu = new GenericMenu();
            AddClipMenuItem(menu, animator, "Show (PopIn)", UIBuiltInPresetKind.PopIn, "Show");
            AddClipMenuItem(menu, animator, "Hide (PopOut)", UIBuiltInPresetKind.PopOut, "Hide");
            AddClipMenuItem(menu, animator, "Idle (Pulse Loop)", UIBuiltInPresetKind.PulseLoop, "Idle");
            AddClipMenuItem(menu, animator, "Punch Feedback", UIBuiltInPresetKind.PunchScale, "Punch");
            AddClipMenuItem(menu, animator, "Shake Error", UIBuiltInPresetKind.Shake, "Shake");
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Empty Custom Clip"), false, () =>
            {
                UIAnimatorPreviewController.StopAndRestore();
                Undo.RecordObject(animator, "Add Empty UI Clip");
                string name = MakeUniqueClipName(animator, "Custom");
                animator.Clips.Add(new UIAnimationClip { Name = name });
                _selectedClipIndex = animator.Clips.Count - 1;
                _selectedTrackIndex = 0;
                EditorUtility.SetDirty(animator);
            });
            menu.ShowAsContext();
        }

        private void AddClipMenuItem(GenericMenu menu, UIAnimator animator, string label, UIBuiltInPresetKind preset, string baseName)
        {
            menu.AddItem(new GUIContent(label), false, () =>
            {
                UIAnimatorPreviewController.StopAndRestore();
                Undo.RecordObject(animator, $"Add {baseName} Clip");
                string uniqueName = MakeUniqueClipName(animator, baseName);
                animator.Clips.Add(UIAnimationBuiltInPresets.CreatePreset(preset, uniqueName));
                _selectedClipIndex = animator.Clips.Count - 1;
                _selectedTrackIndex = 0;
                EditorUtility.SetDirty(animator);
            });
        }

        private void ShowClipContextMenu(UIAnimator animator, UIAnimationClip clip)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Copy Clip"), false, () => _clipboardClip = clip.Clone());

            if (_clipboardClip != null)
            {
                menu.AddItem(new GUIContent($"Paste Into '{clip.Name}'"), false, () =>
                {
                    UIAnimatorPreviewController.StopAndRestore();
                    Undo.RecordObject(animator, "Paste UI Animation Clip");
                    clip.CopyTracksFrom(_clipboardClip, clearTargets: false);
                    EditorUtility.SetDirty(animator);
                });
            }
            else
            {
                menu.AddDisabledItem(new GUIContent("Paste Clip (Clipboard Empty)"));
            }

            menu.AddItem(new GUIContent("Duplicate Clip"), false, () =>
            {
                UIAnimatorPreviewController.StopAndRestore();
                Undo.RecordObject(animator, "Duplicate UI Clip");
                animator.Clips.Add(clip.Clone(MakeUniqueClipName(animator, clip.Name)));
                _selectedClipIndex = animator.Clips.Count - 1;
                EditorUtility.SetDirty(animator);
            });

            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Save Clip As Preset Asset (.asset)..."), false, () => SaveClipAsPresetAsset(clip));
            menu.AddItem(new GUIContent("Load From Preset Asset..."), false, () => LoadClipFromPresetAsset(animator, clip));

            menu.AddSeparator("");
            menu.AddItem(new GUIContent($"Delete Clip '{clip.Name}'"), false, () =>
            {
                UIAnimatorPreviewController.StopAndRestore();
                Undo.RecordObject(animator, "Delete UI Clip");
                animator.Clips.RemoveAt(_selectedClipIndex);
                _selectedClipIndex = Mathf.Clamp(_selectedClipIndex, 0, Mathf.Max(0, animator.Clips.Count - 1));
                _selectedTrackIndex = 0;
                EditorUtility.SetDirty(animator);
            });

            menu.ShowAsContext();
        }

        private void ShowAddTrackMenu(UIAnimator animator, UIAnimationClip clip)
        {
            var menu = new GenericMenu();
            AddTrackItem(menu, animator, clip, "Transform/Move (AnchoredPosition)", UITrackKind.AnchoredPosition);
            AddTrackItem(menu, animator, clip, "Transform/Scale (LocalScale)", UITrackKind.LocalScale);
            AddTrackItem(menu, animator, clip, "Transform/Rotate Z (2D)", UITrackKind.LocalRotationZ);
            AddTrackItem(menu, animator, clip, "Transform/Rotate 3D (Euler)", UITrackKind.LocalRotationEuler);
            AddTrackItem(menu, animator, clip, "Transform/Local Position (3D)", UITrackKind.LocalPosition);
            AddTrackItem(menu, animator, clip, "Transform/SizeDelta (⚠ Layout Rebuild)", UITrackKind.SizeDelta);

            AddTrackItem(menu, animator, clip, "Visual/Fade (CanvasGroup Alpha)", UITrackKind.CanvasGroupAlpha);
            AddTrackItem(menu, animator, clip, "Visual/Graphic Color", UITrackKind.GraphicColor);
            AddTrackItem(menu, animator, clip, "Visual/Graphic Alpha", UITrackKind.GraphicAlpha);
            AddTrackItem(menu, animator, clip, "Visual/Image Fill Amount", UITrackKind.ImageFillAmount);

            AddTrackItem(menu, animator, clip, "Juice/Punch Scale", UITrackKind.PunchScale);
            AddTrackItem(menu, animator, clip, "Juice/Shake Position", UITrackKind.ShakePosition);

            AddTrackItem(menu, animator, clip, "Text/Typewriter Text Reveal", UITrackKind.TextReveal);
            AddTrackItem(menu, animator, clip, "Text/Number Counter", UITrackKind.NumberCounter);

            AddTrackItem(menu, animator, clip, "Events/Timeline Callback", UITrackKind.CallbackEvent);
            menu.ShowAsContext();
        }

        private void AddTrackItem(GenericMenu menu, UIAnimator animator, UIAnimationClip clip, string path, UITrackKind kind)
        {
            menu.AddItem(new GUIContent(path), false, () =>
            {
                UIAnimatorPreviewController.StopAndRestore();
                Undo.RecordObject(animator, $"Add {kind} Track");
                var track = new UIAnimationTrack { Kind = kind };
                ApplySmartDefaultsForKind(track);
                clip.Tracks.Add(track);
                _selectedTrackIndex = clip.Tracks.Count - 1;
                EditorUtility.SetDirty(animator);
            });
        }

        private void ShowApplyPresetMenu(UIAnimator animator, UIAnimationClip clip)
        {
            var menu = new GenericMenu();
            foreach (UIBuiltInPresetKind preset in Enum.GetValues(typeof(UIBuiltInPresetKind)))
            {
                var captured = preset;
                menu.AddItem(new GUIContent($"Replace With/{captured}"), false, () =>
                {
                    UIAnimatorPreviewController.StopAndRestore();
                    Undo.RecordObject(animator, $"Apply {captured} Preset");
                    UIAnimationBuiltInPresets.ApplyPresetToClip(clip, captured, append: false);
                    _selectedTrackIndex = 0;
                    EditorUtility.SetDirty(animator);
                });
                menu.AddItem(new GUIContent($"Append After End/{captured}"), false, () =>
                {
                    UIAnimatorPreviewController.StopAndRestore();
                    Undo.RecordObject(animator, $"Append {captured} Preset");
                    UIAnimationBuiltInPresets.ApplyPresetToClip(clip, captured, append: true);
                    _selectedTrackIndex = Mathf.Max(0, clip.Tracks.Count - 1);
                    EditorUtility.SetDirty(animator);
                });
            }
            menu.ShowAsContext();
        }

        private static void SaveClipAsPresetAsset(UIAnimationClip clip)
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Save UI Animation Preset",
                $"UIAnim_{clip.Name}",
                "asset",
                "Choose where to save this reusable UIAnimationPresetSO.");
            if (string.IsNullOrEmpty(path)) return;

            var asset = ScriptableObject.CreateInstance<UIAnimationPresetSO>();
            asset.Clip = clip.Clone();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(asset);
        }

        private static void LoadClipFromPresetAsset(UIAnimator animator, UIAnimationClip clip)
        {
            string path = EditorUtility.OpenFilePanel("Load UI Animation Preset", Application.dataPath, "asset");
            if (string.IsNullOrEmpty(path)) return;
            if (!path.StartsWith(Application.dataPath, StringComparison.OrdinalIgnoreCase)) return;

            string rel = "Assets" + path.Substring(Application.dataPath.Length);
            var preset = AssetDatabase.LoadAssetAtPath<UIAnimationPresetSO>(rel);
            if (preset == null || preset.Clip == null) return;

            UIAnimatorPreviewController.StopAndRestore();
            Undo.RecordObject(animator, "Load Preset Into Clip");
            clip.CopyTracksFrom(preset.Clip, clearTargets: true);
            EditorUtility.SetDirty(animator);
        }

        private static void OnTrackEdited(UIAnimator animator, UIAnimationClip clip)
        {
            EditorUtility.SetDirty(animator);
            UIAnimatorPreviewController.ReEvaluateIfActive(animator, clip);
        }

        private static int CountLayoutWarnings(UIAnimator animator)
        {
            int count = 0;
            for (int c = 0; c < animator.Clips.Count; c++)
            {
                var clip = animator.Clips[c];
                if (clip?.Tracks == null) continue;
                for (int t = 0; t < clip.Tracks.Count; t++)
                {
                    var track = clip.Tracks[t];
                    if (track != null && track.Enabled && track.EvaluatePerformanceRisk(animator.gameObject, out _) == UIPerfRating.LayoutRebuildRisk)
                        count++;
                }
            }
            return count;
        }

        private static bool SupportsValueMode(UITrackKind kind)
        {
            return kind != UITrackKind.PunchScale
                   && kind != UITrackKind.ShakePosition
                   && kind != UITrackKind.TextReveal
                   && kind != UITrackKind.NumberCounter
                   && kind != UITrackKind.CallbackEvent;
        }

        private static void ApplySmartDefaultsForKind(UIAnimationTrack track)
        {
            track.Duration = 0.28f;
            switch (track.Kind)
            {
                case UITrackKind.AnchoredPosition:
                case UITrackKind.LocalPosition:
                    track.ValueMode = UIValueMode.RelativeFromCurrent;
                    track.FromVector = new Vector3(0f, -80f, 0f);
                    track.ToVector = Vector3.zero;
                    track.Ease = EaseType.OutCubic;
                    break;
                case UITrackKind.LocalScale:
                    track.ValueMode = UIValueMode.RelativeFromCurrent;
                    track.FromVector = new Vector3(0.75f, 0.75f, 1f);
                    track.ToVector = Vector3.one;
                    track.Ease = EaseType.OutBack;
                    break;
                case UITrackKind.LocalRotationZ:
                    track.ValueMode = UIValueMode.RelativeFromCurrent;
                    track.FromFloat = -15f;
                    track.ToFloat = 0f;
                    track.Ease = EaseType.OutBack;
                    break;
                case UITrackKind.LocalRotationEuler:
                    track.ValueMode = UIValueMode.RelativeFromCurrent;
                    track.FromVector = new Vector3(0f, 45f, 0f);
                    track.ToVector = Vector3.zero;
                    track.Ease = EaseType.OutCubic;
                    break;
                case UITrackKind.CanvasGroupAlpha:
                case UITrackKind.GraphicAlpha:
                case UITrackKind.ImageFillAmount:
                    track.ValueMode = UIValueMode.Absolute;
                    track.FromFloat = 0f;
                    track.ToFloat = 1f;
                    track.Ease = EaseType.OutQuad;
                    break;
                case UITrackKind.GraphicColor:
                    track.ValueMode = UIValueMode.Absolute;
                    track.FromColor = new Color(1f, 1f, 1f, 0f);
                    track.ToColor = Color.white;
                    track.Ease = EaseType.OutQuad;
                    break;
                case UITrackKind.SizeDelta:
                    track.ValueMode = UIValueMode.RelativeFromCurrent;
                    track.FromVector = new Vector3(-40f, 0f, 0f);
                    track.ToVector = Vector3.zero;
                    track.Ease = EaseType.OutCubic;
                    break;
                case UITrackKind.PunchScale:
                    track.Duration = 0.32f;
                    track.PunchStrength = new Vector3(0.18f, 0.18f, 0f);
                    track.Vibrato = 3;
                    track.Elasticity = 0.5f;
                    break;
                case UITrackKind.ShakePosition:
                    track.Duration = 0.35f;
                    track.ShakeStrength = 14f;
                    track.ShakeFrequency = 28f;
                    track.ShakeAxes = new Vector2(1f, 0.35f);
                    break;
                case UITrackKind.TextReveal:
                    track.Duration = 0.65f;
                    track.Ease = EaseType.Linear;
                    break;
                case UITrackKind.NumberCounter:
                    track.Duration = 0.75f;
                    track.FromFloat = 0f;
                    track.ToFloat = 1000f;
                    track.Ease = EaseType.OutCubic;
                    track.NumberFormat = "{0:N0}";
                    track.WholeNumbers = true;
                    break;
                case UITrackKind.CallbackEvent:
                    track.Duration = 0f;
                    break;
            }
        }

        private static void CaptureCurrentValue(UIAnimationTrack track, GameObject owner, bool asFrom)
        {
            GameObject go = track.ResolveTarget(owner);
            if (go == null) return;

            var rt = go.transform as RectTransform;
            switch (track.Kind)
            {
                case UITrackKind.AnchoredPosition:
                    if (rt != null)
                    {
                        Vector3 v = new Vector3(rt.anchoredPosition.x, rt.anchoredPosition.y, 0f);
                        if (asFrom) track.FromVector = v; else track.ToVector = v;
                    }
                    break;
                case UITrackKind.SizeDelta:
                    if (rt != null)
                    {
                        Vector3 v = new Vector3(rt.sizeDelta.x, rt.sizeDelta.y, 0f);
                        if (asFrom) track.FromVector = v; else track.ToVector = v;
                    }
                    break;
                case UITrackKind.LocalPosition:
                    if (asFrom) track.FromVector = go.transform.localPosition;
                    else track.ToVector = go.transform.localPosition;
                    break;
                case UITrackKind.LocalScale:
                    if (asFrom) track.FromVector = go.transform.localScale;
                    else track.ToVector = go.transform.localScale;
                    break;
                case UITrackKind.LocalRotationEuler:
                    if (asFrom) track.FromVector = go.transform.localEulerAngles;
                    else track.ToVector = go.transform.localEulerAngles;
                    break;
                case UITrackKind.LocalRotationZ:
                    if (asFrom) track.FromFloat = go.transform.localEulerAngles.z;
                    else track.ToFloat = go.transform.localEulerAngles.z;
                    break;
                case UITrackKind.CanvasGroupAlpha:
                    var cg = go.GetComponent<CanvasGroup>();
                    if (cg != null)
                    {
                        if (asFrom) track.FromFloat = cg.alpha; else track.ToFloat = cg.alpha;
                    }
                    break;
                case UITrackKind.GraphicColor:
                    var g = go.GetComponent<Graphic>();
                    if (g != null)
                    {
                        if (asFrom) track.FromColor = g.color; else track.ToColor = g.color;
                    }
                    break;
                case UITrackKind.GraphicAlpha:
                    var ga = go.GetComponent<Graphic>();
                    if (ga != null)
                    {
                        if (asFrom) track.FromFloat = ga.color.a; else track.ToFloat = ga.color.a;
                    }
                    break;
                case UITrackKind.ImageFillAmount:
                    var img = go.GetComponent<Image>();
                    if (img != null)
                    {
                        if (asFrom) track.FromFloat = img.fillAmount; else track.ToFloat = img.fillAmount;
                    }
                    break;
            }
        }

        private static string MakeUniqueClipName(UIAnimator animator, string baseName)
        {
            if (!animator.HasClip(baseName)) return baseName;
            for (int i = 2; i < 100; i++)
            {
                string candidate = $"{baseName}_{i}";
                if (!animator.HasClip(candidate)) return candidate;
            }
            return baseName + "_" + Guid.NewGuid().ToString("N").Substring(0, 4);
        }
    }
}
