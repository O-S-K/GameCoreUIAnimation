using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    /// <summary>
    /// Visual Preset Library Browser showing all 14 built-in presets plus all custom UIAnimationPresetSO assets
    /// with live vector curve thumbnails and 1-click Replace / Append actions.
    /// </summary>
    public sealed class UIAnimationPresetBrowserWindow : EditorWindow
    {
        private UIAnimator _targetAnimator;
        private UIAnimationClip _targetClip;
        private Action _onApplied;
        private string _search = string.Empty;
        private Vector2 _scroll;
        private readonly List<UIAnimationPresetSO> _projectPresets = new List<UIAnimationPresetSO>();

        private static readonly UIBuiltInPresetKind[] BuiltIns = (UIBuiltInPresetKind[])Enum.GetValues(typeof(UIBuiltInPresetKind));

        public static void Open(UIAnimator animator, UIAnimationClip clip, Action onApplied = null)
        {
            var win = GetWindow<UIAnimationPresetBrowserWindow>(utility: true, title: "UI Animation Preset Library", focus: true);
            win.minSize = new Vector2(540f, 440f);
            win._targetAnimator = animator;
            win._targetClip = clip;
            win._onApplied = onApplied;
            win.RefreshProjectPresets();
            win.Show();
        }

        private void OnEnable()
        {
            RefreshProjectPresets();
        }

        private void RefreshProjectPresets()
        {
            _projectPresets.Clear();
            string[] guids = AssetDatabase.FindAssets("t:UIAnimationPresetSO");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var so = AssetDatabase.LoadAssetAtPath<UIAnimationPresetSO>(path);
                if (so != null) _projectPresets.Add(so);
            }
        }

        private void OnGUI()
        {
            EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), new Color(0.12f, 0.13f, 0.16f, 1f));

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                string targetLabel = _targetAnimator != null && _targetClip != null
                    ? $"Target: {_targetAnimator.name} → [{_targetClip.Name}]"
                    : "Select a UIAnimator to apply presets";
                GUILayout.Label(targetLabel, EditorStyles.miniBoldLabel);
                GUILayout.FlexibleSpace();
                _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField, GUILayout.Width(170f));
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(58f)))
                    RefreshProjectPresets();
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            GUILayout.Space(8f);

            GUILayout.Label("Built-In Production Presets (14)", EditorStyles.boldLabel);
            DrawBuiltInGrid();

            GUILayout.Space(12f);
            GUILayout.Label($"Project Preset Assets (UIAnimationPresetSO: {_projectPresets.Count})", EditorStyles.boldLabel);
            if (_projectPresets.Count == 0)
            {
                EditorGUILayout.HelpBox("No custom UIAnimationPresetSO assets found yet. Save any clip from Clip ▾ → Save Clip As Preset Asset to build your studio's shared UI library.", MessageType.Info);
            }
            else
            {
                DrawProjectPresetsGrid();
            }

            GUILayout.Space(10f);
            EditorGUILayout.EndScrollView();
        }

        private void DrawBuiltInGrid()
        {
            int cols = Mathf.Max(2, Mathf.FloorToInt((position.width - 28f) / 168f));
            int col = 0;

            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < BuiltIns.Length; i++)
            {
                var preset = BuiltIns[i];
                if (!string.IsNullOrEmpty(_search) && preset.ToString().IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                if (col > 0 && col % cols == 0)
                {
                    EditorGUILayout.EndHorizontal();
                    GUILayout.Space(4f);
                    EditorGUILayout.BeginHorizontal();
                }

                DrawBuiltInCard(preset);
                col++;
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawBuiltInCard(UIBuiltInPresetKind preset)
        {
            GetPresetVisualInfo(preset, out EaseType sampleEase, out Color accent, out string subtitle);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(160f));
            Rect curveRect = GUILayoutUtility.GetRect(146f, 44f);
            UIEaseCurveDrawer.DrawCurve(curveRect, sampleEase, null, accent, new Color(0.09f, 0.10f, 0.13f, 1f));

            GUILayout.Label(preset.ToString(), EditorStyles.boldLabel);
            GUILayout.Label(subtitle, EditorStyles.miniLabel);

            using (new EditorGUI.DisabledScope(_targetAnimator == null || _targetClip == null))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Replace", EditorStyles.miniButtonLeft))
                {
                    UIAnimatorPreviewController.StopAndRestore();
                    Undo.RecordObject(_targetAnimator, $"Apply {preset} Preset");
                    UIAnimationBuiltInPresets.ApplyPresetToClip(_targetClip, preset, append: false);
                    EditorUtility.SetDirty(_targetAnimator);
                    _onApplied?.Invoke();
                }
                if (GUILayout.Button("+ Append", EditorStyles.miniButtonRight))
                {
                    UIAnimatorPreviewController.StopAndRestore();
                    Undo.RecordObject(_targetAnimator, $"Append {preset} Preset");
                    UIAnimationBuiltInPresets.ApplyPresetToClip(_targetClip, preset, append: true);
                    EditorUtility.SetDirty(_targetAnimator);
                    _onApplied?.Invoke();
                }
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawProjectPresetsGrid()
        {
            for (int i = 0; i < _projectPresets.Count; i++)
            {
                var so = _projectPresets[i];
                if (so == null || so.Clip == null) continue;
                if (!string.IsNullOrEmpty(_search) && so.name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label($"{so.name}  ({so.Clip.Tracks.Count} tracks · {so.Clip.TotalDuration:0.##}s)", EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Ping", EditorStyles.miniButtonLeft, GUILayout.Width(42f)))
                        EditorGUIUtility.PingObject(so);

                    using (new EditorGUI.DisabledScope(_targetAnimator == null || _targetClip == null))
                    {
                        if (GUILayout.Button("Apply", EditorStyles.miniButtonRight, GUILayout.Width(54f)))
                        {
                            UIAnimatorPreviewController.StopAndRestore();
                            Undo.RecordObject(_targetAnimator, $"Apply Preset {so.name}");
                            _targetClip.CopyTracksFrom(so.Clip, clearTargets: true);
                            EditorUtility.SetDirty(_targetAnimator);
                            _onApplied?.Invoke();
                        }
                    }
                }
            }
        }

        private static void GetPresetVisualInfo(UIBuiltInPresetKind preset, out EaseType ease, out Color color, out string subtitle)
        {
            switch (preset)
            {
                case UIBuiltInPresetKind.PopIn: ease = EaseType.OutBack; color = new Color(0.95f, 0.60f, 0.28f); subtitle = "Fade + Scale OutBack"; break;
                case UIBuiltInPresetKind.PopOut: ease = EaseType.InBack; color = new Color(0.92f, 0.36f, 0.36f); subtitle = "Scale InBack + Fade"; break;
                case UIBuiltInPresetKind.BounceIn: ease = EaseType.OutBounce; color = new Color(0.95f, 0.78f, 0.28f); subtitle = "Playful OutBounce"; break;
                case UIBuiltInPresetKind.SlideFromLeft: ease = EaseType.OutCubic; color = new Color(0.32f, 0.65f, 0.96f); subtitle = "Slide -140px + Fade"; break;
                case UIBuiltInPresetKind.SlideFromRight: ease = EaseType.OutCubic; color = new Color(0.32f, 0.65f, 0.96f); subtitle = "Slide +140px + Fade"; break;
                case UIBuiltInPresetKind.SlideFromTop: ease = EaseType.OutCubic; color = new Color(0.32f, 0.65f, 0.96f); subtitle = "Slide +120px + Fade"; break;
                case UIBuiltInPresetKind.SlideFromBottom: ease = EaseType.OutCubic; color = new Color(0.32f, 0.65f, 0.96f); subtitle = "Slide -120px + Fade"; break;
                case UIBuiltInPresetKind.FadeIn: ease = EaseType.OutQuad; color = new Color(0.73f, 0.45f, 0.89f); subtitle = "CanvasGroup 0 → 1"; break;
                case UIBuiltInPresetKind.FadeOut: ease = EaseType.InQuad; color = new Color(0.73f, 0.45f, 0.89f); subtitle = "CanvasGroup 1 → 0"; break;
                case UIBuiltInPresetKind.PunchScale: ease = EaseType.OutElastic; color = new Color(0.95f, 0.60f, 0.28f); subtitle = "Additive Spring Punch"; break;
                case UIBuiltInPresetKind.Shake: ease = EaseType.InOutElastic; color = new Color(0.92f, 0.36f, 0.36f); subtitle = "Additive Trauma Shake"; break;
                case UIBuiltInPresetKind.PulseLoop: ease = EaseType.InOutSine; color = new Color(0.32f, 0.92f, 0.65f); subtitle = "Infinite PingPong Idle"; break;
                case UIBuiltInPresetKind.TextReveal: ease = EaseType.Linear; color = new Color(0.24f, 0.78f, 0.52f); subtitle = "0-GC TMP Typewriter"; break;
                case UIBuiltInPresetKind.NumberCounter: ease = EaseType.OutCubic; color = new Color(0.24f, 0.78f, 0.52f); subtitle = "Smooth Numeric Roll"; break;
                default: ease = EaseType.OutCubic; color = Color.cyan; subtitle = ""; break;
            }
        }
    }
}
