using System;
using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    [CustomEditor(typeof(UIAnimator))]
    public sealed class UIAnimatorEditor : UnityEditor.Editor
    {
        private static UIAnimationClip _clipboardClip;

        private readonly UITimelineWidget _timeline = new UITimelineWidget { GutterWidth = 172f };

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
            if (animator != null && !UIAnimatorPreviewController.KeepAliveAcrossSelection && UIAnimatorPreviewController.IsPreviewing(animator))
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

            if (animator.Clips.Count == 0)
            {
                DrawEmptyClipsBanner(animator);
                DrawComponentSettingsFoldout();
                serializedObject.ApplyModifiedProperties();
                return;
            }

            _selectedClipIndex = Mathf.Clamp(_selectedClipIndex, 0, animator.Clips.Count - 1);
            UIAnimationClip rawClip = animator.Clips[_selectedClipIndex];
            UIAnimationClip clip = rawClip.ResolveEffectiveClip();
            bool isLinked = rawClip.HasLinkedPreset;

            DrawClipTabs(animator, rawClip);
            GUILayout.Space(4f);

            // Linked Shared Preset bar (edit 1 asset -> updates 30 popups!)
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                var nextLinked = (UIAnimationPresetSO)EditorGUILayout.ObjectField(
                    new GUIContent("🔗 Linked Preset", "Optional shared UIAnimationPresetSO. Edits apply to all linked UIAnimators."),
                    rawClip.LinkedPreset,
                    typeof(UIAnimationPresetSO),
                    false);
                if (EditorGUI.EndChangeCheck())
                {
                    UIAnimatorPreviewController.StopAndRestore();
                    Undo.RecordObject(animator, "Change Linked Preset");
                    rawClip.LinkedPreset = nextLinked;
                    EditorUtility.SetDirty(animator);
                    clip = rawClip.ResolveEffectiveClip();
                    isLinked = rawClip.HasLinkedPreset;
                }

                if (isLinked && GUILayout.Button(new GUIContent("Unlink", "Bake a local copy into this UIAnimator"), EditorStyles.miniButton, GUILayout.Width(50f)))
                {
                    UIAnimatorPreviewController.StopAndRestore();
                    Undo.RecordObject(animator, "Unlink Shared Preset");
                    rawClip.CopyTracksFrom(clip, clearTargets: false);
                    rawClip.LinkedPreset = null;
                    EditorUtility.SetDirty(animator);
                    clip = rawClip;
                    isLinked = false;
                }
            }

            GUILayout.Space(2f);
            DrawPreviewTransportBar(animator, rawClip);
            GUILayout.Space(4f);

            // Interactive Visual Mini-Timeline v2
            _timeline.Draw(
                animator,
                clip,
                ref _selectedTrackIndex,
                scrubTime =>
                {
                    if (!Application.isPlaying)
                        UIAnimatorPreviewController.Scrub(animator, rawClip, scrubTime);
                },
                () =>
                {
                    EditorUtility.SetDirty(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : animator);
                    UIAnimatorPreviewController.ReEvaluateIfActive(animator, rawClip);
                });

            GUILayout.Space(4f);
            DrawQuickActionToolbar(animator, clip);
            GUILayout.Space(6f);

            // Selected Track Detail Card (shared with Timeline Studio Window)
            if (clip.Tracks != null && clip.Tracks.Count > 0)
            {
                UIAnimatorTrackInspectorDrawer.DrawTrackCard(
                    animator,
                    isLinked ? null : serializedObject,
                    _selectedClipIndex,
                    clip,
                    ref _selectedTrackIndex,
                    () =>
                    {
                        EditorUtility.SetDirty(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : animator);
                        UIAnimatorPreviewController.ReEvaluateIfActive(animator, rawClip);
                    },
                    Repaint);
            }

            GUILayout.Space(4f);
            DrawClipSettingsFoldout(animator, rawClip, _selectedClipIndex);
            DrawComponentSettingsFoldout();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawHeaderBanner(UIAnimator animator)
        {
            Rect r = GUILayoutUtility.GetRect(0f, 36f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, new Color(0.135f, 0.155f, 0.195f, 1f));
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(0.28f, 0.60f, 0.96f, 0.70f));
            }

            int warningCount = CountLayoutWarnings(animator);
            bool previewing = UIAnimatorPreviewController.IsPreviewing(animator);

            Rect titleRect = new Rect(r.x + 10f, r.y + 4f, r.width - 236f, 16f);
            GUI.Label(titleRect, "UI Animator PRO · Zero-GC Studio", EditorStyles.boldLabel);

            Rect subRect = new Rect(r.x + 10f, r.y + 19f, r.width - 236f, 14f);
            GUI.Label(subRect, $"{animator.Clips.Count} clip(s) · Spring + 32 Curves · 0 B GC", EditorStyles.miniLabel);

            // Popout Timeline Studio button
            Rect studioBtn = new Rect(r.xMax - 224f, r.y + 8f, 76f, 20f);
            if (GUI.Button(studioBtn, new GUIContent("⛶ Studio", "Open full-width dockable UI Timeline Studio window"), EditorStyles.miniButton))
            {
                UIAnimationTimelineWindow.OpenForAnimator(animator, _selectedClipIndex);
            }

            // Status badge
            Rect badgeRect = new Rect(r.xMax - 144f, r.y + 8f, 136f, 20f);
            Color badgeBg;
            string badgeText;
            if (previewing)
            {
                badgeBg = new Color(0.75f, 0.45f, 0.12f, 1f);
                badgeText = "● PREVIEW ACTIVE";
            }
            else if (warningCount > 0)
            {
                badgeBg = new Color(0.62f, 0.36f, 0.10f, 1f);
                badgeText = $"⚠ {warningCount} Layout Risk";
            }
            else
            {
                badgeBg = new Color(0.14f, 0.42f, 0.28f, 1f);
                badgeText = "⚡ 0-Layout-Rebuild";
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
                    if (!string.IsNullOrEmpty(c.NextClipOnComplete)) tabName += " →";
                    bool selected = i == _selectedClipIndex;

                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = selected ? new Color(0.32f, 0.62f, 0.96f, 1f) : new Color(0.75f, 0.78f, 0.82f, 1f);

                    if (GUILayout.Button(tabName, EditorStyles.miniButton, GUILayout.Height(22f)))
                    {
                        if (_selectedClipIndex != i)
                        {
                            if (UIAnimatorPreviewController.IsPreviewing(animator))
                                UIAnimatorPreviewController.StopAndRestore();
                            UIAnimatorPreviewController.SoloTrackIndex = -1;
                            _selectedClipIndex = i;
                            _selectedTrackIndex = 0;
                            GUI.FocusControl(null);
                        }
                    }

                    GUI.backgroundColor = prevBg;
                }

                if (GUILayout.Button("+", EditorStyles.miniButton, GUILayout.Width(24f), GUILayout.Height(22f)))
                    ShowAddClipMenu(animator);

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Clip ▾", EditorStyles.miniButton, GUILayout.Width(54f), GUILayout.Height(22f)))
                    ShowClipContextMenu(animator, activeClip);
            }
        }

        private void DrawPreviewTransportBar(UIAnimator animator, UIAnimationClip clip)
        {
            float total = clip.TotalDuration;
            bool isPlayMode = Application.isPlaying;
            bool isPreviewing = !isPlayMode && UIAnimatorPreviewController.IsPreviewing(animator);
            bool isPlaying = !isPlayMode && UIAnimatorPreviewController.IsPlaying(animator);
            float currentTime = isPreviewing ? UIAnimatorPreviewController.GetCurrentTime(animator) : 0f;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Row 1: Play / Rev / Reset + Scrub Slider
            using (new EditorGUILayout.HorizontalScope())
            {
                if (isPlayMode)
                {
                    if (GUILayout.Button("▶ Play Live", GUILayout.Width(82f), GUILayout.Height(22f)))
                        animator.PlayClip(clip, reverse: false);
                    if (GUILayout.Button("◀ Rev", GUILayout.Width(52f), GUILayout.Height(22f)))
                        animator.PlayClip(clip, reverse: true);
                    if (GUILayout.Button("⏹ Stop", GUILayout.Width(56f), GUILayout.Height(22f)))
                        animator.Stop(restoreInitialState: false);

                    GUILayout.FlexibleSpace();
                    GUILayout.Label($"Total: {total:0.00}s · Active: {UIAnimationRunner.ActiveCount}", EditorStyles.miniLabel);
                }
                else
                {
                    if (isPlaying)
                    {
                        if (GUILayout.Button("⏸ Pause", GUILayout.Width(64f), GUILayout.Height(22f)))
                            UIAnimatorPreviewController.Pause();
                    }
                    else
                    {
                        if (GUILayout.Button("▶ Play", GUILayout.Width(56f), GUILayout.Height(22f)))
                            UIAnimatorPreviewController.Play(animator, clip, reverse: false);
                    }

                    if (GUILayout.Button("◀ Rev", GUILayout.Width(50f), GUILayout.Height(22f)))
                        UIAnimatorPreviewController.Play(animator, clip, reverse: true);

                    Color prevBg = GUI.backgroundColor;
                    if (isPreviewing) GUI.backgroundColor = new Color(1f, 0.55f, 0.35f, 1f);
                    using (new EditorGUI.DisabledScope(!isPreviewing))
                    {
                        if (GUILayout.Button("⏹ Reset", GUILayout.Width(60f), GUILayout.Height(22f)))
                            UIAnimatorPreviewController.StopAndRestore();
                    }
                    GUI.backgroundColor = prevBg;

                    EditorGUI.BeginChangeCheck();
                    float maxSlider = Mathf.Max(0.01f, total);
                    float nextTime = GUILayout.HorizontalSlider(currentTime, 0f, maxSlider);
                    if (EditorGUI.EndChangeCheck())
                        UIAnimatorPreviewController.Scrub(animator, clip, nextTime);

                    GUILayout.Label($"{currentTime:0.00}/{total:0.00}s", EditorStyles.miniLabel, GUILayout.Width(68f));
                }
            }

            // Row 2: Slow-Mo Speed + Loop Preview + Zoom
            if (!isPlayMode)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    Color prev = GUI.backgroundColor;
                    GUI.backgroundColor = UIAnimatorPreviewController.LoopPreview ? new Color(0.35f, 0.72f, 1f, 1f) : Color.white;
                    UIAnimatorPreviewController.LoopPreview = GUILayout.Toggle(UIAnimatorPreviewController.LoopPreview, "🔁 Loop", EditorStyles.miniButton, GUILayout.Width(60f));
                    GUI.backgroundColor = prev;

                    GUILayout.Space(4f);
                    GUILayout.Label("Speed:", EditorStyles.miniLabel, GUILayout.Width(40f));
                    DrawSpeedChip(0.25f);
                    DrawSpeedChip(0.5f);
                    DrawSpeedChip(1f);
                    DrawSpeedChip(1.5f);

                    GUILayout.FlexibleSpace();

                    if (UIAnimatorPreviewController.SoloTrackIndex >= 0)
                    {
                        GUI.backgroundColor = new Color(1f, 0.72f, 0.18f, 1f);
                        if (GUILayout.Button("Clear Solo", EditorStyles.miniButton, GUILayout.Width(66f)))
                        {
                            UIAnimatorPreviewController.SoloTrackIndex = -1;
                            UIAnimatorPreviewController.ReEvaluateIfActive(animator, clip);
                        }
                        GUI.backgroundColor = prev;
                    }
                }
            }

            EditorGUILayout.EndVertical();
        }

        private static void DrawSpeedChip(float speed)
        {
            bool active = Mathf.Approximately(UIAnimatorPreviewController.PreviewSpeed, speed);
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = active ? new Color(0.35f, 0.72f, 1f, 1f) : Color.white;
            if (GUILayout.Button($"{speed:0.##}x", EditorStyles.miniButton, GUILayout.Width(36f)))
                UIAnimatorPreviewController.PreviewSpeed = speed;
            GUI.backgroundColor = prev;
        }

        private void DrawQuickActionToolbar(UIAnimator animator, UIAnimationClip clip)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Track ▾", GUILayout.Height(23f)))
                    ShowAddTrackMenuShared(animator, clip, idx => _selectedTrackIndex = idx);

                if (GUILayout.Button("🎨 Presets", GUILayout.Height(23f)))
                    UIAnimationPresetBrowserWindow.Open(animator, clip, Repaint);

                if (GUILayout.Button(new GUIContent("⇄ Mirror → Hide", "Auto-generate a snappy mirrored Hide clip (inverted delays, swapped From/To, mirrored eases) from this clip"), GUILayout.Height(23f)))
                {
                    MirrorClipToHideShared(animator, clip, idx =>
                    {
                        _selectedClipIndex = idx;
                        _selectedTrackIndex = 0;
                        Repaint();
                    });
                }

                Rect staggerRect = GUILayoutUtility.GetRect(new GUIContent("Stagger"), GUI.skin.button, GUILayout.Height(23f));
                if (GUI.Button(staggerRect, "Stagger"))
                {
                    PopupWindow.Show(staggerRect, new UIStaggerWizardPopup(animator, clip, () =>
                    {
                        _selectedTrackIndex = Mathf.Max(0, clip.Tracks.Count - 1);
                        Repaint();
                    }));
                }
            }
        }

        private void DrawClipSettingsFoldout(UIAnimator animator, UIAnimationClip clip, int clipIndex)
        {
            _showClipSettings = EditorGUILayout.Foldout(_showClipSettings, $"Clip Settings, Chaining & Events ({clip.Name})", true);
            if (!_showClipSettings) return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUI.BeginChangeCheck();

            string nextName = EditorGUILayout.TextField("Clip Name", clip.Name);
            float nextSpeed = Mathf.Max(0.05f, EditorGUILayout.FloatField("Clip Playback Speed", clip.PlaybackSpeed));
            UILoopMode nextLoop = (UILoopMode)EditorGUILayout.EnumPopup("Loop Mode", clip.LoopMode);
            int nextLoopCount = nextLoop != UILoopMode.None
                ? EditorGUILayout.IntField(new GUIContent("Loop Count (-1 = Infinite)", "0 = once, -1 = forever, N = N extra loops"), clip.LoopCount)
                : clip.LoopCount;
            bool nextUnscaled = EditorGUILayout.Toggle("Use Unscaled Time", clip.UseUnscaledTime);
            bool nextStopOthers = EditorGUILayout.Toggle(new GUIContent("Stop Other Clips", "Disable for Additive layers (e.g. Punch/Shake playing over Idle)."), clip.StopOtherClips);
            string nextChain = EditorGUILayout.TextField(new GUIContent("Chain Next Clip", "Automatically play another named clip when this clip finishes (e.g. 'Idle')."), clip.NextClipOnComplete);
            bool nextManageCg = EditorGUILayout.Toggle("Auto-Block Raycasts", clip.ManageCanvasGroupInteraction);
            bool nextInteractEnd = nextManageCg ? EditorGUILayout.Toggle("Interactable At End", clip.InteractableAtEnd) : clip.InteractableAtEnd;

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(animator, "Edit Clip Settings");
                clip.Name = nextName;
                clip.PlaybackSpeed = nextSpeed;
                clip.LoopMode = nextLoop;
                clip.LoopCount = nextLoopCount;
                clip.UseUnscaledTime = nextUnscaled;
                clip.StopOtherClips = nextStopOthers;
                clip.NextClipOnComplete = nextChain;
                clip.ManageCanvasGroupInteraction = nextManageCg;
                clip.InteractableAtEnd = nextInteractEnd;
                EditorUtility.SetDirty(animator);
            }

            SerializedProperty clipProp = _clipsProp.GetArrayElementAtIndex(clipIndex);
            EditorGUILayout.PropertyField(clipProp.FindPropertyRelative("OnStarted"));
            EditorGUILayout.PropertyField(clipProp.FindPropertyRelative("OnCompleted"));
            EditorGUILayout.EndVertical();
        }

        private void DrawComponentSettingsFoldout()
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

        public static void ShowAddTrackMenuShared(UIAnimator animator, UIAnimationClip clip, Action<int> onAdded)
        {
            var menu = new GenericMenu();
            AddTrackItem(menu, animator, clip, "Transform/Move (AnchoredPosition)", UITrackKind.AnchoredPosition, onAdded);
            AddTrackItem(menu, animator, clip, "Transform/Scale (LocalScale · Spring)", UITrackKind.LocalScale, onAdded);
            AddTrackItem(menu, animator, clip, "Transform/Rotate Z (2D)", UITrackKind.LocalRotationZ, onAdded);
            AddTrackItem(menu, animator, clip, "Transform/Rotate 3D (Euler)", UITrackKind.LocalRotationEuler, onAdded);
            AddTrackItem(menu, animator, clip, "Transform/Local Position (3D)", UITrackKind.LocalPosition, onAdded);
            AddTrackItem(menu, animator, clip, "Transform/SizeDelta (⚠ Layout Rebuild)", UITrackKind.SizeDelta, onAdded);

            AddTrackItem(menu, animator, clip, "Visual/Fade (CanvasGroup Alpha)", UITrackKind.CanvasGroupAlpha, onAdded);
            AddTrackItem(menu, animator, clip, "Visual/Graphic Color", UITrackKind.GraphicColor, onAdded);
            AddTrackItem(menu, animator, clip, "Visual/Graphic Alpha", UITrackKind.GraphicAlpha, onAdded);
            AddTrackItem(menu, animator, clip, "Visual/Image Fill Amount", UITrackKind.ImageFillAmount, onAdded);
            AddTrackItem(menu, animator, clip, "Visual/Shader Material Float", UITrackKind.MaterialFloat, onAdded);

            AddTrackItem(menu, animator, clip, "Juice/Punch Scale", UITrackKind.PunchScale, onAdded);
            AddTrackItem(menu, animator, clip, "Juice/Shake Position", UITrackKind.ShakePosition, onAdded);

            AddTrackItem(menu, animator, clip, "Text/Typewriter Text Reveal", UITrackKind.TextReveal, onAdded);
            AddTrackItem(menu, animator, clip, "Text/Number Counter", UITrackKind.NumberCounter, onAdded);

            AddTrackItem(menu, animator, clip, "Pro Cues/♪ Audio SFX (Core.Audio)", UITrackKind.AudioSfx, onAdded);
            AddTrackItem(menu, animator, clip, "Pro Cues/◈ Sub-Animator Trigger", UITrackKind.SubAnimator, onAdded);
            AddTrackItem(menu, animator, clip, "Pro Cues/⏻ SetActive Toggle", UITrackKind.SetActive, onAdded);
            AddTrackItem(menu, animator, clip, "Pro Cues/◆ UnityEvent Callback", UITrackKind.CallbackEvent, onAdded);
            menu.ShowAsContext();
        }

        private static void AddTrackItem(GenericMenu menu, UIAnimator animator, UIAnimationClip clip, string path, UITrackKind kind, Action<int> onAdded)
        {
            menu.AddItem(new GUIContent(path), false, () =>
            {
                UIAnimatorPreviewController.StopAndRestore();
                Undo.RecordObject(animator, $"Add {kind} Track");
                var track = new UIAnimationTrack { Kind = kind };
                UIAnimatorTrackInspectorDrawer.ApplySmartDefaultsForKind(track);
                clip.Tracks.Add(track);
                EditorUtility.SetDirty(animator);
                onAdded?.Invoke(clip.Tracks.Count - 1);
            });
        }

        public static void MirrorClipToHideShared(UIAnimator animator, UIAnimationClip sourceClip, Action<int> onMirroredClipReady)
        {
            if (animator == null || sourceClip == null) return;
            UIAnimatorPreviewController.StopAndRestore();
            Undo.RecordObject(animator, "Mirror Clip to Hide");

            string targetName = string.Equals(sourceClip.Name, UIAnimator.DefaultHideClip, StringComparison.OrdinalIgnoreCase)
                ? UIAnimator.DefaultShowClip
                : UIAnimator.DefaultHideClip;
            bool interactableAtEnd = string.Equals(targetName, UIAnimator.DefaultShowClip, StringComparison.OrdinalIgnoreCase);

            UIAnimationClip mirrored = sourceClip.CreateMirroredClip(targetName, durationScale: 0.72f, interactableAtEnd: interactableAtEnd);

            int existingIdx = -1;
            for (int i = 0; i < animator.Clips.Count; i++)
            {
                if (string.Equals(animator.Clips[i].Name, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    existingIdx = i;
                    break;
                }
            }

            if (existingIdx >= 0)
            {
                animator.Clips[existingIdx] = mirrored;
            }
            else
            {
                animator.Clips.Add(mirrored);
                existingIdx = animator.Clips.Count - 1;
            }

            EditorUtility.SetDirty(animator);
            onMirroredClipReady?.Invoke(existingIdx);
        }

        private void ShowAddClipMenu(UIAnimator animator)
        {
            var menu = new GenericMenu();
            AddClipMenuItem(menu, animator, "Show (PopIn)", UIBuiltInPresetKind.PopIn, "Show");
            AddClipMenuItem(menu, animator, "Hide (PopOut)", UIBuiltInPresetKind.PopOut, "Hide");
            AddClipMenuItem(menu, animator, "Idle (Pulse Loop)", UIBuiltInPresetKind.PulseLoop, "Idle");
            AddClipMenuItem(menu, animator, "Punch Feedback (Additive)", UIBuiltInPresetKind.PunchScale, "Punch");
            AddClipMenuItem(menu, animator, "Shake Error (Additive)", UIBuiltInPresetKind.Shake, "Shake");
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
            menu.AddItem(new GUIContent("Retime Clip/Faster (×0.8)"), false, () =>
            {
                Undo.RecordObject(clip.HasLinkedPreset ? (UnityEngine.Object)clip.LinkedPreset : animator, "Retime Clip 0.8x");
                clip.ResolveEffectiveClip().Retime(0.8f);
                EditorUtility.SetDirty(clip.HasLinkedPreset ? (UnityEngine.Object)clip.LinkedPreset : animator);
                UIAnimatorPreviewController.ReEvaluateIfActive(animator, clip);
            });
            menu.AddItem(new GUIContent("Retime Clip/Slower (×1.25)"), false, () =>
            {
                Undo.RecordObject(clip.HasLinkedPreset ? (UnityEngine.Object)clip.LinkedPreset : animator, "Retime Clip 1.25x");
                clip.ResolveEffectiveClip().Retime(1.25f);
                EditorUtility.SetDirty(clip.HasLinkedPreset ? (UnityEngine.Object)clip.LinkedPreset : animator);
                UIAnimatorPreviewController.ReEvaluateIfActive(animator, clip);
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
