using System;
using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    /// <summary>
    /// Full dockable UI Animation Timeline Studio window (Animora / Unity Timeline style).
    /// Features wide visual timeline with inline Ease curves, Slow-Mo (0.25x..1.5x), Loop preview,
    /// Target Lock, Live Performance Meter, and Split-Pane Track Inspector.
    /// </summary>
    public sealed class UIAnimationTimelineWindow : EditorWindow
    {
        private readonly UITimelineWidget _timeline = new UITimelineWidget { GutterWidth = 210f };

        private UIAnimator _animator;
        private SerializedObject _serializedAnimator;
        private bool _locked;
        private int _selectedClipIndex;
        private int _selectedTrackIndex;
        private Vector2 _timelineScroll;
        private Vector2 _inspectorScroll;
        private float _rightPaneWidth = 340f;

        [MenuItem("Window/GameCore/UI Animation Timeline Studio", false, 300)]
        [MenuItem("GameCore/UI Animation/Open Timeline Studio Window", false, 290)]
        public static void OpenWindow()
        {
            var win = GetWindow<UIAnimationTimelineWindow>("UI Timeline Studio");
            win.minSize = new Vector2(760f, 340f);
            win.SyncFromSelection();
            win.Show();
        }

        public static void OpenForAnimator(UIAnimator animator, int clipIndex = 0)
        {
            var win = GetWindow<UIAnimationTimelineWindow>("UI Timeline Studio");
            win.minSize = new Vector2(760f, 340f);
            win.SetTargetAnimator(animator);
            win._selectedClipIndex = clipIndex;
            win.Show();
        }

        private void OnEnable()
        {
            Selection.selectionChanged -= OnSelectionChanged;
            Selection.selectionChanged += OnSelectionChanged;
            SyncFromSelection();
        }

        private void OnDisable()
        {
            Selection.selectionChanged -= OnSelectionChanged;
            UIAnimatorPreviewController.KeepAliveAcrossSelection = false;
            if (_animator != null && UIAnimatorPreviewController.IsPreviewing(_animator))
                UIAnimatorPreviewController.StopAndRestore();
        }

        private void OnSelectionChanged()
        {
            if (!_locked)
                SyncFromSelection();
            Repaint();
        }

        private void SyncFromSelection()
        {
            var go = Selection.activeGameObject;
            var found = go != null ? go.GetComponent<UIAnimator>() : null;
            if (found != null)
                SetTargetAnimator(found);
        }

        private void SetTargetAnimator(UIAnimator anim)
        {
            if (_animator == anim) return;
            if (_animator != null && UIAnimatorPreviewController.IsPreviewing(_animator))
                UIAnimatorPreviewController.StopAndRestore();

            _animator = anim;
            _serializedAnimator = anim != null ? new SerializedObject(anim) : null;
            _selectedClipIndex = 0;
            _selectedTrackIndex = 0;
            UIAnimatorPreviewController.SoloTrackIndex = -1;
        }

        private void Update()
        {
            if (_animator != null && UIAnimatorPreviewController.IsPlaying(_animator))
                Repaint();
        }

        private void OnGUI()
        {
            EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), new Color(0.115f, 0.125f, 0.15f, 1f));

            DrawTopToolbar();

            if (_animator == null)
            {
                GUILayout.FlexibleSpace();
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(380f));
                GUILayout.Label("No UIAnimator Selected", EditorStyles.boldLabel);
                GUILayout.Label("Select any UI GameObject with a UIAnimator component in the Hierarchy or Prefab Stage to edit its timeline.", EditorStyles.wordWrappedMiniLabel);
                GUILayout.Space(6f);
                if (Selection.activeGameObject != null && Selection.activeGameObject.GetComponent<UIAnimator>() == null)
                {
                    if (GUILayout.Button($"+ Add UIAnimator to '{Selection.activeGameObject.name}'", GUILayout.Height(26f)))
                    {
                        var added = Undo.AddComponent<UIAnimator>(Selection.activeGameObject);
                        SetTargetAnimator(added);
                    }
                }
                EditorGUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
                GUILayout.FlexibleSpace();
                return;
            }

            if (_animator.Clips.Count == 0)
            {
                EditorGUILayout.HelpBox("This UIAnimator has no clips yet.", MessageType.Info);
                if (GUILayout.Button("Initialize Show & Hide Clips", GUILayout.Height(26f), GUILayout.Width(220f)))
                {
                    Undo.RecordObject(_animator, "Initialize Clips");
                    _animator.Clips.Add(UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PopIn, "Show"));
                    _animator.Clips.Add(UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PopOut, "Hide"));
                    EditorUtility.SetDirty(_animator);
                }
                return;
            }

            _selectedClipIndex = Mathf.Clamp(_selectedClipIndex, 0, _animator.Clips.Count - 1);
            UIAnimationClip rawClip = _animator.Clips[_selectedClipIndex];
            UIAnimationClip clip = rawClip.ResolveEffectiveClip();
            bool isLinked = rawClip.HasLinkedPreset;

            HandleHotkeys(rawClip, clip, isLinked);

            DrawTransportAndClipBar(rawClip, clip, isLinked);

            if (isLinked)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField($"🔗 Linked to shared preset '{rawClip.LinkedPreset.name}' — editing tracks modifies the shared asset for all linked UIAnimators.", EditorStyles.wordWrappedMiniLabel);
                    if (GUILayout.Button("Ping", EditorStyles.miniButtonLeft, GUILayout.Width(42f)))
                        EditorGUIUtility.PingObject(rawClip.LinkedPreset);
                    if (GUILayout.Button("Unlink (Bake Copy)", EditorStyles.miniButtonRight, GUILayout.Width(116f)))
                    {
                        Undo.RecordObject(_animator, "Unlink Shared Preset");
                        rawClip.CopyTracksFrom(clip, clearTargets: false);
                        rawClip.LinkedPreset = null;
                        EditorUtility.SetDirty(_animator);
                        return;
                    }
                }
            }

            // Split view: Left wide timeline | Right selected track inspector
            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                // Left Timeline Pane
                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
                {
                    _timelineScroll = EditorGUILayout.BeginScrollView(_timelineScroll);
                    _timeline.Draw(
                        _animator,
                        clip,
                        ref _selectedTrackIndex,
                        t =>
                        {
                            if (!Application.isPlaying)
                                UIAnimatorPreviewController.Scrub(_animator, rawClip, t);
                        },
                        () =>
                        {
                            EditorUtility.SetDirty(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : _animator);
                            UIAnimatorPreviewController.ReEvaluateIfActive(_animator, rawClip);
                        },
                        minHeight: position.height - 96f);
                    EditorGUILayout.EndScrollView();
                }

                // Vertical divider
                Rect div = GUILayoutUtility.GetRect(2f, 10f, GUILayout.Width(2f), GUILayout.ExpandHeight(true));
                if (Event.current.type == EventType.Repaint)
                    EditorGUI.DrawRect(div, new Color(1f, 1f, 1f, 0.12f));

                // Right Track Inspector Pane
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(_rightPaneWidth), GUILayout.ExpandHeight(true)))
                {
                    _inspectorScroll = EditorGUILayout.BeginScrollView(_inspectorScroll);
                    if (clip.Tracks.Count > 0)
                    {
                        UIAnimatorTrackInspectorDrawer.DrawTrackCard(
                            _animator,
                            isLinked ? null : _serializedAnimator,
                            _selectedClipIndex,
                            clip,
                            ref _selectedTrackIndex,
                            () =>
                            {
                                EditorUtility.SetDirty(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : _animator);
                                UIAnimatorPreviewController.ReEvaluateIfActive(_animator, rawClip);
                            },
                            Repaint);
                    }
                    else
                    {
                        EditorGUILayout.HelpBox("Add a track or apply a preset from the toolbar to inspect properties.", MessageType.Info);
                    }
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        private void HandleHotkeys(UIAnimationClip rawClip, UIAnimationClip clip, bool isLinked)
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField || Application.isPlaying)
                return;

            switch (e.keyCode)
            {
                case KeyCode.Space:
                    if (UIAnimatorPreviewController.IsPlaying(_animator))
                        UIAnimatorPreviewController.Pause();
                    else
                        UIAnimatorPreviewController.Play(_animator, rawClip, reverse: false);
                    e.Use();
                    Repaint();
                    break;

                case KeyCode.R:
                    UIAnimatorPreviewController.StopAndRestore();
                    e.Use();
                    Repaint();
                    break;

                case KeyCode.LeftArrow:
                case KeyCode.RightArrow:
                {
                    float step = e.shift ? 0.10f : 0.02f;
                    float cur = UIAnimatorPreviewController.IsPreviewing(_animator)
                        ? UIAnimatorPreviewController.GetCurrentTime(_animator)
                        : 0f;
                    float next = cur + (e.keyCode == KeyCode.RightArrow ? step : -step);
                    UIAnimatorPreviewController.Scrub(_animator, rawClip, next);
                    e.Use();
                    Repaint();
                    break;
                }

                case KeyCode.D when (e.control || e.command):
                    if (clip.Tracks != null && _selectedTrackIndex >= 0 && _selectedTrackIndex < clip.Tracks.Count)
                    {
                        Undo.RecordObject(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : _animator, "Duplicate UI Track");
                        clip.Tracks.Insert(_selectedTrackIndex + 1, clip.Tracks[_selectedTrackIndex].Clone());
                        _selectedTrackIndex++;
                        EditorUtility.SetDirty(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : _animator);
                        UIAnimatorPreviewController.ReEvaluateIfActive(_animator, rawClip);
                        e.Use();
                        Repaint();
                    }
                    break;

                case KeyCode.Delete:
                    if (clip.Tracks != null && _selectedTrackIndex >= 0 && _selectedTrackIndex < clip.Tracks.Count)
                    {
                        UIAnimatorPreviewController.StopAndRestore();
                        Undo.RecordObject(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : _animator, "Delete UI Track");
                        clip.Tracks.RemoveAt(_selectedTrackIndex);
                        _selectedTrackIndex = Mathf.Clamp(_selectedTrackIndex, 0, Mathf.Max(0, clip.Tracks.Count - 1));
                        EditorUtility.SetDirty(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : _animator);
                        e.Use();
                        Repaint();
                    }
                    break;
            }
        }

        private void DrawTopToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("⚡ UI Timeline Studio", EditorStyles.miniBoldLabel);

                if (_animator != null)
                {
                    GUILayout.Space(8f);
                    if (GUILayout.Button(_animator.name, EditorStyles.toolbarButton))
                        EditorGUIUtility.PingObject(_animator);

                    Color prev = GUI.backgroundColor;
                    GUI.backgroundColor = _locked ? new Color(1f, 0.72f, 0.25f, 1f) : Color.white;
                    bool nextLock = GUILayout.Toggle(_locked, _locked ? "🔒 Locked" : "🔓 Lock", EditorStyles.toolbarButton, GUILayout.Width(64f));
                    GUI.backgroundColor = prev;
                    if (nextLock != _locked)
                    {
                        _locked = nextLock;
                        UIAnimatorPreviewController.KeepAliveAcrossSelection = _locked;
                    }
                }

                GUILayout.FlexibleSpace();

                // Zoom control
                GUILayout.Label("Zoom", EditorStyles.miniLabel);
                _timeline.Zoom = GUILayout.HorizontalSlider(_timeline.Zoom, 0.5f, 4f, GUILayout.Width(72f));
                if (GUILayout.Button("1:1", EditorStyles.toolbarButton, GUILayout.Width(28f)))
                    _timeline.Zoom = 1f;

                GUILayout.Space(8f);

                // Live Runtime/Edit Performance Meter
                string perfMeter = Application.isPlaying
                    ? $"Live Tweens: {UIAnimationRunner.ActiveCount} | Global: {UIAnimationRunner.GlobalSpeedMultiplier:0.##}x"
                    : "0 B GC Struct Engine";
                GUILayout.Label(perfMeter, EditorStyles.miniLabel);
            }
        }

        private void DrawTransportAndClipBar(UIAnimationClip rawClip, UIAnimationClip clip, bool isLinked)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                // Clip selector popup
                string[] clipNames = new string[_animator.Clips.Count];
                for (int i = 0; i < _animator.Clips.Count; i++)
                    clipNames[i] = string.IsNullOrEmpty(_animator.Clips[i].Name) ? $"Clip {i}" : _animator.Clips[i].Name;

                int nextClip = EditorGUILayout.Popup(_selectedClipIndex, clipNames, EditorStyles.toolbarPopup, GUILayout.Width(104f));
                if (nextClip != _selectedClipIndex)
                {
                    UIAnimatorPreviewController.StopAndRestore();
                    UIAnimatorPreviewController.SoloTrackIndex = -1;
                    _selectedClipIndex = nextClip;
                    _selectedTrackIndex = 0;
                    rawClip = _animator.Clips[_selectedClipIndex];
                    clip = rawClip.ResolveEffectiveClip();
                    isLinked = rawClip.HasLinkedPreset;
                }

                GUILayout.Space(4f);

                // Transport buttons
                bool isPlaying = UIAnimatorPreviewController.IsPlaying(_animator);
                bool isPreviewing = UIAnimatorPreviewController.IsPreviewing(_animator);

                if (isPlaying)
                {
                    if (GUILayout.Button("⏸ Pause", EditorStyles.toolbarButton, GUILayout.Width(58f)))
                        UIAnimatorPreviewController.Pause();
                }
                else
                {
                    if (GUILayout.Button("▶ Play", EditorStyles.toolbarButton, GUILayout.Width(52f)))
                        UIAnimatorPreviewController.Play(_animator, rawClip, reverse: false);
                }

                if (GUILayout.Button("◀ Rev", EditorStyles.toolbarButton, GUILayout.Width(46f)))
                    UIAnimatorPreviewController.Play(_animator, rawClip, reverse: true);

                using (new EditorGUI.DisabledScope(!isPreviewing))
                {
                    if (GUILayout.Button("⏹ Reset", EditorStyles.toolbarButton, GUILayout.Width(54f)))
                        UIAnimatorPreviewController.StopAndRestore();
                }

                Color prev = GUI.backgroundColor;
                GUI.backgroundColor = UIAnimatorPreviewController.LoopPreview ? new Color(0.35f, 0.72f, 1f, 1f) : Color.white;
                UIAnimatorPreviewController.LoopPreview = GUILayout.Toggle(UIAnimatorPreviewController.LoopPreview, "🔁", EditorStyles.toolbarButton, GUILayout.Width(26f));
                GUI.backgroundColor = prev;

                DrawSpeedButton(0.25f);
                DrawSpeedButton(0.5f);
                DrawSpeedButton(1f);
                DrawSpeedButton(1.5f);

                GUILayout.Space(4f);
                if (GUILayout.Button(new GUIContent("×0.8", "Retime entire clip 20% faster"), EditorStyles.toolbarButton, GUILayout.Width(34f)))
                {
                    Undo.RecordObject(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : _animator, "Retime Clip 0.8x");
                    clip.Retime(0.8f);
                    EditorUtility.SetDirty(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : _animator);
                    UIAnimatorPreviewController.ReEvaluateIfActive(_animator, rawClip);
                }
                if (GUILayout.Button(new GUIContent("×1.25", "Retime entire clip 25% slower"), EditorStyles.toolbarButton, GUILayout.Width(40f)))
                {
                    Undo.RecordObject(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : _animator, "Retime Clip 1.25x");
                    clip.Retime(1.25f);
                    EditorUtility.SetDirty(isLinked ? (UnityEngine.Object)rawClip.LinkedPreset : _animator);
                    UIAnimatorPreviewController.ReEvaluateIfActive(_animator, rawClip);
                }

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("+ Track", EditorStyles.toolbarButton, GUILayout.Width(54f)))
                    UIAnimatorEditor.ShowAddTrackMenuShared(_animator, clip, idx => _selectedTrackIndex = idx);

                if (GUILayout.Button("🎨 Presets", EditorStyles.toolbarButton, GUILayout.Width(68f)))
                    UIAnimationPresetBrowserWindow.Open(_animator, clip, Repaint);

                if (GUILayout.Button("⇄ Mirror", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                {
                    UIAnimatorEditor.MirrorClipToHideShared(_animator, clip, idx =>
                    {
                        _selectedClipIndex = idx;
                        _selectedTrackIndex = 0;
                        Repaint();
                    });
                }

                Rect stagRect = GUILayoutUtility.GetRect(new GUIContent("Stagger"), EditorStyles.toolbarButton, GUILayout.Width(54f));
                if (GUI.Button(stagRect, "Stagger", EditorStyles.toolbarButton))
                {
                    PopupWindow.Show(stagRect, new UIStaggerWizardPopup(_animator, clip, Repaint));
                }
            }
        }

        private static void DrawSpeedButton(float speed)
        {
            bool active = Mathf.Approximately(UIAnimatorPreviewController.PreviewSpeed, speed);
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = active ? new Color(0.35f, 0.72f, 1f, 1f) : Color.white;
            if (GUILayout.Button($"{speed:0.##}x", EditorStyles.toolbarButton, GUILayout.Width(36f)))
                UIAnimatorPreviewController.PreviewSpeed = speed;
            GUI.backgroundColor = prev;
        }
    }
}
