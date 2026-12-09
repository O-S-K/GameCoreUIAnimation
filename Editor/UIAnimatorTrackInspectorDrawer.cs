using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace GameCore.UIAnimation.Editor
{
    /// <summary>
    /// Shared PRO Track Inspector Card renderer used by both UIAnimatorEditor and UIAnimationTimelineWindow.
    /// Supports all 19 UITrackKinds including Analytical Spring, AudioSfx, SubAnimator, SetActive, MaterialFloat.
    /// </summary>
    public static class UIAnimatorTrackInspectorDrawer
    {
        public static void DrawTrackCard(
            UIAnimator animator,
            SerializedObject serializedAnimator,
            int clipIndex,
            UIAnimationClip clip,
            ref int selectedTrackIndex,
            Action onModified,
            Action onRepaint)
        {
            if (animator == null || clip?.Tracks == null || clip.Tracks.Count == 0) return;
            selectedTrackIndex = Mathf.Clamp(selectedTrackIndex, 0, clip.Tracks.Count - 1);
            int trackIndex = selectedTrackIndex;
            UIAnimationTrack track = clip.Tracks[trackIndex];
            if (track == null) return;

            Color accent = UITimelineWidget.GetTrackColor(track.Kind);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Header bar
            using (new EditorGUILayout.HorizontalScope())
            {
                Rect dot = GUILayoutUtility.GetRect(8f, 18f, GUILayout.Width(8f));
                if (Event.current.type == EventType.Repaint)
                    EditorGUI.DrawRect(new Rect(dot.x, dot.y + 3f, 5f, 12f), accent);

                GUILayout.Label($"Track #{trackIndex + 1} · {UIAnimationTrack.GetShortKindName(track.Kind)}", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();

                if (trackIndex > 0)
                {
                    if (GUILayout.Button(new GUIContent("Join Prev", "Align Delay with previous track"), EditorStyles.miniButtonLeft, GUILayout.Width(62f)))
                    {
                        Undo.RecordObject(animator, "Join Track with Previous");
                        track.Delay = clip.Tracks[trackIndex - 1].Delay;
                        onModified?.Invoke();
                    }
                    if (GUILayout.Button(new GUIContent("Append Prev", "Start immediately after previous track ends"), EditorStyles.miniButtonRight, GUILayout.Width(74f)))
                    {
                        Undo.RecordObject(animator, "Append Track after Previous");
                        track.Delay = clip.Tracks[trackIndex - 1].EndTime;
                        onModified?.Invoke();
                    }
                }

                if (GUILayout.Button("Dup", EditorStyles.miniButtonLeft, GUILayout.Width(34f)))
                {
                    Undo.RecordObject(animator, "Duplicate UI Track");
                    clip.Tracks.Insert(trackIndex + 1, track.Clone());
                    selectedTrackIndex = trackIndex + 1;
                    onModified?.Invoke();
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
                    selectedTrackIndex = Mathf.Clamp(selectedTrackIndex, 0, Mathf.Max(0, clip.Tracks.Count - 1));
                    if (UIAnimatorPreviewController.SoloTrackIndex == trackIndex)
                        UIAnimatorPreviewController.SoloTrackIndex = -1;
                    EditorUtility.SetDirty(animator);
                    GUI.backgroundColor = prevBg;
                    EditorGUILayout.EndVertical();
                    return;
                }
                GUI.backgroundColor = prevBg;
            }

            GUILayout.Space(4f);

            // Property Kind
            UITrackKind nextKind = (UITrackKind)EditorGUILayout.EnumPopup("Property", track.Kind);
            if (nextKind != track.Kind)
            {
                Undo.RecordObject(animator, "Change Track Property");
                track.Kind = nextKind;
                ApplySmartDefaultsForKind(track);
                onModified?.Invoke();
            }

            // Target selector (for kinds that use a target GameObject)
            if (track.Kind != UITrackKind.CallbackEvent && track.Kind != UITrackKind.AudioSfx && track.Kind != UITrackKind.SubAnimator)
            {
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
                        onModified?.Invoke();
                    }

                    if (track.Target != null && GUILayout.Button("Self", EditorStyles.miniButton, GUILayout.Width(38f)))
                    {
                        Undo.RecordObject(animator, "Reset Target to Self");
                        track.Target = null;
                        onModified?.Invoke();
                    }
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
                    onModified?.Invoke();
                }

                if (!track.IsInstantCue && track.Kind != UITrackKind.SubAnimator)
                {
                    float nextDur = Mathf.Max(0f, EditorGUILayout.FloatField("Duration (s)", track.Duration));
                    if (!Mathf.Approximately(nextDur, track.Duration))
                    {
                        Undo.RecordObject(animator, "Edit Track Duration");
                        track.Duration = nextDur;
                        onModified?.Invoke();
                    }
                }
            }

            // Visual Easing Curve Button (including Spring physics controls!)
            if (SupportsEaseCurve(track.Kind))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PrefixLabel("Ease Curve");
                    Rect easeBtnRect = GUILayoutUtility.GetRect(120f, 24f, GUILayout.ExpandWidth(true));
                    if (UIEaseCurveDrawer.DrawEaseButton(easeBtnRect, track.Ease, track.CustomCurve, accent, track.SpringFrequency, track.SpringDamping))
                    {
                        PopupWindow.Show(easeBtnRect, new UIEasePickerPopup(track.Ease, track.CustomCurve, chosen =>
                        {
                            Undo.RecordObject(animator, "Select Ease Curve");
                            track.Ease = chosen;
                            onModified?.Invoke();
                            onRepaint?.Invoke();
                        }, track.SpringFrequency, track.SpringDamping));
                    }
                }

                if (track.Ease == EaseType.CustomCurve)
                {
                    EditorGUI.BeginChangeCheck();
                    AnimationCurve nextCurve = EditorGUILayout.CurveField("Custom Curve", track.CustomCurve);
                    if (EditorGUI.EndChangeCheck() && nextCurve != null)
                    {
                        Undo.RecordObject(animator, "Edit Custom Curve");
                        track.CustomCurve = nextCurve;
                        onModified?.Invoke();
                    }
                }
                else if (track.Ease == EaseType.Spring)
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    EditorGUI.BeginChangeCheck();
                    float nextFreq = EditorGUILayout.Slider("Spring Frequency (Hz)", track.SpringFrequency, 2f, 36f);
                    float nextDamp = EditorGUILayout.Slider("Spring Damping (ζ)", track.SpringDamping, 0.08f, 1.5f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit Spring Physics");
                        track.SpringFrequency = nextFreq;
                        track.SpringDamping = nextDamp;
                        onModified?.Invoke();
                    }

                    // Live large spring curve visualizer
                    Rect springGraph = GUILayoutUtility.GetRect(0f, 44f, GUILayout.ExpandWidth(true));
                    UIEaseCurveDrawer.DrawCurve(springGraph, EaseType.Spring, null, new Color(0.32f, 0.92f, 0.65f, 1f), new Color(0.10f, 0.11f, 0.14f, 1f), true, track.SpringFrequency, track.SpringDamping);
                    EditorGUILayout.EndVertical();
                }
            }

            // Value mode
            if (SupportsValueMode(track.Kind))
            {
                UIValueMode nextMode = (UIValueMode)EditorGUILayout.EnumPopup("Value Mode", track.ValueMode);
                if (nextMode != track.ValueMode)
                {
                    Undo.RecordObject(animator, "Change Value Mode");
                    track.ValueMode = nextMode;
                    onModified?.Invoke();
                }
            }

            if (!track.IsInstantCue)
            {
                bool nextApplyInit = EditorGUILayout.Toggle(
                    new GUIContent("Apply Start State on Init", "Applies From state at t=0 even if Delay > 0."),
                    track.ApplyStartStateOnInit);
                if (nextApplyInit != track.ApplyStartStateOnInit)
                {
                    Undo.RecordObject(animator, "Toggle Apply Start State");
                    track.ApplyStartStateOnInit = nextApplyInit;
                    onModified?.Invoke();
                }
            }

            GUILayout.Space(4f);
            DrawPayload(animator, serializedAnimator, clipIndex, track, trackIndex, onModified);

            // Missing CanvasGroup inline fix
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

            // Performance Guard
            DrawPerformanceGuard(track, animator.gameObject);

            EditorGUILayout.EndVertical();
        }

        private static void DrawPayload(
            UIAnimator animator,
            SerializedObject serializedAnimator,
            int clipIndex,
            UIAnimationTrack track,
            int trackIndex,
            Action onModified)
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
                        onModified?.Invoke();
                    }
                    DrawCaptureButtons(animator, track, onModified);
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
                        onModified?.Invoke();
                    }
                    DrawCaptureButtons(animator, track, onModified);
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
                        onModified?.Invoke();
                    }
                    DrawCaptureButtons(animator, track, onModified);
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
                        onModified?.Invoke();
                    }
                    DrawCaptureButtons(animator, track, onModified);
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
                        onModified?.Invoke();
                    }
                    DrawCaptureButtons(animator, track, onModified);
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
                        onModified?.Invoke();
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
                        onModified?.Invoke();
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
                        onModified?.Invoke();
                    }
                    break;
                }

                case UITrackKind.AudioSfx:
                {
                    EditorGUI.BeginChangeCheck();
                    string key = EditorGUILayout.TextField(new GUIContent("Core.Audio SFX Key", "Key passed to Core.Audio.Play(key) at Delay."), track.SfxKey);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit AudioSfx Key");
                        track.SfxKey = key;
                        onModified?.Invoke();
                    }
                    break;
                }

                case UITrackKind.SubAnimator:
                {
                    EditorGUI.BeginChangeCheck();
                    UIAnimator sub = (UIAnimator)EditorGUILayout.ObjectField("Child UIAnimator", track.SubAnimator, typeof(UIAnimator), true);
                    string subClip = EditorGUILayout.TextField("Child Clip Name", track.SubClipName);
                    bool rev = EditorGUILayout.Toggle("Play Reversed", track.SubPlayReverse);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit SubAnimator Track");
                        track.SubAnimator = sub == animator ? null : sub;
                        track.SubClipName = subClip;
                        track.SubPlayReverse = rev;
                        onModified?.Invoke();
                    }
                    if (track.SubAnimator != null && !track.SubAnimator.HasClip(track.SubClipName))
                        EditorGUILayout.HelpBox($"Child UIAnimator '{track.SubAnimator.name}' does not have a clip named '{track.SubClipName}'.", MessageType.Warning);
                    break;
                }

                case UITrackKind.SetActive:
                {
                    EditorGUI.BeginChangeCheck();
                    bool state = EditorGUILayout.Toggle("Set Active State", track.SetActiveState);
                    bool inv = EditorGUILayout.Toggle(new GUIContent("Set Opposite on Init", "If Delay > 0, sets opposite active state at t=0."), track.SetInitialInverseActive);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit SetActive Track");
                        track.SetActiveState = state;
                        track.SetInitialInverseActive = inv;
                        onModified?.Invoke();
                    }
                    break;
                }

                case UITrackKind.MaterialFloat:
                {
                    EditorGUI.BeginChangeCheck();
                    string prop = EditorGUILayout.TextField("Shader Float Property", track.MaterialPropertyName);
                    float f = track.ValueMode != UIValueMode.FromCurrentToTarget ? EditorGUILayout.FloatField("From", track.FromFloat) : track.FromFloat;
                    float t = EditorGUILayout.FloatField("To", track.ToFloat);
                    bool inst = EditorGUILayout.Toggle(new GUIContent("Instance Material Safely", "Clones material per target so shared UI materials are never dirtied."), track.InstantiateMaterial);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(animator, "Edit MaterialFloat Track");
                        track.MaterialPropertyName = prop;
                        track.FromFloat = f;
                        track.ToFloat = t;
                        track.InstantiateMaterial = inst;
                        onModified?.Invoke();
                    }
                    break;
                }

                case UITrackKind.CallbackEvent:
                {
                    if (serializedAnimator != null)
                    {
                        serializedAnimator.Update();
                        SerializedProperty clipsProp = serializedAnimator.FindProperty("_clips");
                        if (clipsProp != null && clipIndex < clipsProp.arraySize)
                        {
                            SerializedProperty tracksProp = clipsProp.GetArrayElementAtIndex(clipIndex).FindPropertyRelative("Tracks");
                            if (tracksProp != null && trackIndex < tracksProp.arraySize)
                            {
                                SerializedProperty triggerProp = tracksProp.GetArrayElementAtIndex(trackIndex).FindPropertyRelative("OnTrigger");
                                EditorGUILayout.PropertyField(triggerProp, new GUIContent($"On Trigger @ {track.Delay:0.##}s"));
                                serializedAnimator.ApplyModifiedProperties();
                            }
                        }
                    }
                    break;
                }
            }
        }

        private static void DrawCaptureButtons(UIAnimator animator, UIAnimationTrack track, Action onModified)
        {
            if (track.ValueMode == UIValueMode.RelativeFromCurrent) return;

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (track.ValueMode != UIValueMode.FromCurrentToTarget && GUILayout.Button("Set From = Current", EditorStyles.miniButtonLeft, GUILayout.Width(114f)))
                {
                    Undo.RecordObject(animator, "Capture Current as From");
                    CaptureCurrentValue(track, animator.gameObject, asFrom: true);
                    onModified?.Invoke();
                }
                if (GUILayout.Button("Set To = Current", EditorStyles.miniButtonMid, GUILayout.Width(104f)))
                {
                    Undo.RecordObject(animator, "Capture Current as To");
                    CaptureCurrentValue(track, animator.gameObject, asFrom: false);
                    onModified?.Invoke();
                }
                if (track.ValueMode != UIValueMode.FromCurrentToTarget && GUILayout.Button("⇄ Swap", EditorStyles.miniButtonRight, GUILayout.Width(54f)))
                {
                    Undo.RecordObject(animator, "Swap From and To");
                    (track.FromVector, track.ToVector) = (track.ToVector, track.FromVector);
                    (track.FromFloat, track.ToFloat) = (track.ToFloat, track.FromFloat);
                    (track.FromColor, track.ToColor) = (track.ToColor, track.FromColor);
                    onModified?.Invoke();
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

        public static bool SupportsEaseCurve(UITrackKind kind)
        {
            return !IsInstantKind(kind)
                   && kind != UITrackKind.PunchScale
                   && kind != UITrackKind.ShakePosition
                   && kind != UITrackKind.SubAnimator;
        }

        public static bool SupportsValueMode(UITrackKind kind)
        {
            return !IsInstantKind(kind)
                   && kind != UITrackKind.PunchScale
                   && kind != UITrackKind.ShakePosition
                   && kind != UITrackKind.TextReveal
                   && kind != UITrackKind.NumberCounter
                   && kind != UITrackKind.SubAnimator;
        }

        private static bool IsInstantKind(UITrackKind kind)
        {
            return kind == UITrackKind.CallbackEvent || kind == UITrackKind.AudioSfx || kind == UITrackKind.SetActive;
        }

        public static void ApplySmartDefaultsForKind(UIAnimationTrack track)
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
                    track.Ease = EaseType.Spring;
                    track.SpringFrequency = 13f;
                    track.SpringDamping = 0.55f;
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
                case UITrackKind.MaterialFloat:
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
                case UITrackKind.AudioSfx:
                case UITrackKind.SetActive:
                    track.Duration = 0f;
                    break;
                case UITrackKind.SubAnimator:
                    track.SubClipName = "Show";
                    track.SubPlayReverse = false;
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
    }
}
