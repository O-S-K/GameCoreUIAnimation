using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameCore.UIAnimation.Editor
{
    /// <summary>
    /// Bulletproof EditMode live preview & scrub controller for UIAnimator v2.
    /// Supports Slow-Mo speed (0.25x..1.5x), Loop preview, Solo track isolation,
    /// nested SubAnimator live scrub, and guaranteed 100% auto-restore on:
    /// Reset, Deselect (unless Timeline Studio is locked), Scene Save, Prefab Save/Close,
    /// Assembly Reload, or Entering Play Mode.
    /// </summary>
    [InitializeOnLoad]
    public static class UIAnimatorPreviewController
    {
        private struct SubSession
        {
            public int ParentTrackIndex;
            public UIAnimator SubAnimator;
            public UIAnimationClip SubClip;
            public UIAnimationSnapshot Snapshot;
        }

        private static UIAnimator _activeAnimator;
        private static UIAnimationClip _activeClip;
        private static readonly UIAnimationSnapshot Snapshot = new UIAnimationSnapshot();
        private static readonly List<SubSession> SubSessions = new List<SubSession>(4);

        private static bool _hasSnapshot;
        private static bool _isPlaying;
        private static bool _isReverse;
        private static float _currentTime;
        private static double _lastEditorTime;
        private static bool _pingPongBackward;

        public static float PreviewSpeed { get; set; } = 1f;
        public static bool LoopPreview { get; set; } = false;
        public static int SoloTrackIndex { get; set; } = -1;
        public static bool KeepAliveAcrossSelection { get; set; } = false;

        static UIAnimatorPreviewController()
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;

            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorSceneManager.sceneSaving += OnSceneSaving;

            PrefabStage.prefabSaving -= OnPrefabSaving;
            PrefabStage.prefabSaving += OnPrefabSaving;

            PrefabStage.prefabStageClosing -= OnPrefabStageClosing;
            PrefabStage.prefabStageClosing += OnPrefabStageClosing;

            AssemblyReloadEvents.beforeAssemblyReload -= StopAndRestore;
            AssemblyReloadEvents.beforeAssemblyReload += StopAndRestore;

            Selection.selectionChanged -= OnSelectionChanged;
            Selection.selectionChanged += OnSelectionChanged;
        }

        public static bool IsPreviewingAny => _hasSnapshot && _activeAnimator != null;

        public static bool IsPreviewing(UIAnimator animator) =>
            _hasSnapshot && _activeAnimator != null && _activeAnimator == animator;

        public static bool IsPlaying(UIAnimator animator) =>
            IsPreviewing(animator) && _isPlaying;

        public static float GetCurrentTime(UIAnimator animator) =>
            IsPreviewing(animator) ? _currentTime : 0f;

        public static string GetActiveClipName(UIAnimator animator) =>
            IsPreviewing(animator) && _activeClip != null ? _activeClip.Name : string.Empty;

        public static void Play(UIAnimator animator, UIAnimationClip clip, bool reverse = false)
        {
            if (animator == null || clip == null || Application.isPlaying) return;

            EnsureSession(animator, clip);
            float total = clip.TotalDuration;

            _isReverse = reverse;
            _pingPongBackward = false;
            if (!reverse && _currentTime >= total - 0.0001f)
                _currentTime = 0f;
            else if (reverse && _currentTime <= 0.0001f)
                _currentTime = total;

            _isPlaying = true;
            _lastEditorTime = EditorApplication.timeSinceStartup;

            EvaluateAt(_currentTime);
        }

        public static void Pause()
        {
            _isPlaying = false;
            RepaintViews();
        }

        public static void Scrub(UIAnimator animator, UIAnimationClip clip, float time)
        {
            if (animator == null || clip == null || Application.isPlaying) return;

            EnsureSession(animator, clip);
            _isPlaying = false;
            float total = Mathf.Max(0f, clip.TotalDuration);
            _currentTime = Mathf.Clamp(time, 0f, total);
            EvaluateAt(_currentTime);
        }

        public static void ReEvaluateIfActive(UIAnimator animator, UIAnimationClip rawClip)
        {
            UIAnimationClip clip = rawClip != null ? rawClip.ResolveEffectiveClip() : null;
            if (!IsPreviewing(animator) || _activeClip != clip) return;
            float total = Mathf.Max(0f, clip.TotalDuration);
            _currentTime = Mathf.Clamp(_currentTime, 0f, total);
            EvaluateAt(_currentTime);
        }

        public static void StopAndRestore()
        {
            _isPlaying = false;
            _isReverse = false;
            _pingPongBackward = false;
            _currentTime = 0f;

            for (int i = SubSessions.Count - 1; i >= 0; i--)
            {
                SubSessions[i].Snapshot?.RestoreAll();
                SubSessions[i].Snapshot?.Clear();
            }
            SubSessions.Clear();

            if (_hasSnapshot)
            {
                Snapshot.RestoreAll();
                Snapshot.Clear();
                _hasSnapshot = false;
            }

            _activeAnimator = null;
            _activeClip = null;
            RepaintViews();
        }

        private static void EnsureSession(UIAnimator animator, UIAnimationClip rawClip)
        {
            UIAnimationClip clip = rawClip != null ? rawClip.ResolveEffectiveClip() : null;
            if (clip == null) return;

            if (_hasSnapshot && _activeAnimator == animator && _activeClip == clip)
                return;

            if (_hasSnapshot)
                StopAndRestore();

            _activeAnimator = animator;
            _activeClip = clip;
            Snapshot.Capture(animator.gameObject, clip, allowAddCanvasGroup: false);

            // Capture SubAnimator snapshots for seamless EditMode scrubbing
            SubSessions.Clear();
            if (clip.Tracks != null)
            {
                for (int i = 0; i < clip.Tracks.Count; i++)
                {
                    var tr = clip.Tracks[i];
                    if (tr == null || !tr.Enabled || tr.Kind != UITrackKind.SubAnimator) continue;
                    if (tr.SubAnimator == null || tr.SubAnimator == animator) continue;
                    var subClip = tr.SubAnimator.GetClip(tr.SubClipName);
                    if (subClip == null) continue;

                    var subSnap = new UIAnimationSnapshot();
                    subSnap.Capture(tr.SubAnimator.gameObject, subClip, allowAddCanvasGroup: false);
                    SubSessions.Add(new SubSession
                    {
                        ParentTrackIndex = i,
                        SubAnimator = tr.SubAnimator,
                        SubClip = subClip,
                        Snapshot = subSnap
                    });
                }
            }

            _hasSnapshot = true;
            _currentTime = 0f;
        }

        private static void EvaluateAt(float time)
        {
            if (!_hasSnapshot || _activeAnimator == null || _activeClip == null) return;

            for (int i = SubSessions.Count - 1; i >= 0; i--)
                SubSessions[i].Snapshot?.RestoreAll();

            Snapshot.RestoreAll();
            Snapshot.ResetCallbackFlags();

            int solo = SoloTrackIndex >= 0 && SoloTrackIndex < _activeClip.Tracks.Count ? SoloTrackIndex : -1;
            UIAnimationEvaluator.EvaluateClip(_activeClip, Snapshot, time, fireCallbacks: false, soloTrackIndex: solo);

            // Live-evaluate nested SubAnimator tracks
            for (int i = 0; i < SubSessions.Count; i++)
            {
                var sub = SubSessions[i];
                if (solo >= 0 && sub.ParentTrackIndex != solo) continue;
                if (sub.ParentTrackIndex < 0 || sub.ParentTrackIndex >= _activeClip.Tracks.Count) continue;
                var tr = _activeClip.Tracks[sub.ParentTrackIndex];
                if (tr == null || !tr.Enabled || sub.SubClip == null) continue;

                float localT = time - tr.Delay;
                float subDur = sub.SubClip.TotalDuration;
                if (localT < 0f)
                {
                    if (tr.ApplyStartStateOnInit)
                    {
                        float initT = tr.SubPlayReverse ? subDur : 0f;
                        UIAnimationEvaluator.EvaluateClip(sub.SubClip, sub.Snapshot, initT, fireCallbacks: false);
                    }
                    continue;
                }

                float clamped = Mathf.Clamp(localT, 0f, subDur);
                float evalT = tr.SubPlayReverse ? Mathf.Max(0f, subDur - clamped) : clamped;
                UIAnimationEvaluator.EvaluateClip(sub.SubClip, sub.Snapshot, evalT, fireCallbacks: false);
            }

            RepaintViews();
        }

        private static void OnEditorUpdate()
        {
            if (!_hasSnapshot) return;

            if (_activeAnimator == null || _activeClip == null || Application.isPlaying)
            {
                StopAndRestore();
                return;
            }

            if (!_isPlaying) return;

            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - _lastEditorTime), 0f, 0.05f)
                       * Mathf.Max(0.05f, PreviewSpeed)
                       * Mathf.Max(0.05f, _activeClip.PlaybackSpeed);
            _lastEditorTime = now;

            float total = _activeClip.TotalDuration;
            if (total <= 0.0001f)
            {
                _currentTime = 0f;
                EvaluateAt(0f);
                _isPlaying = false;
                return;
            }

            bool movingBackward = _isReverse ^ _pingPongBackward;
            _currentTime += movingBackward ? -dt : dt;

            bool effectiveLoop = LoopPreview || _activeClip.LoopMode != UILoopMode.None;
            bool pingPong = _activeClip.LoopMode == UILoopMode.PingPong;

            if (!movingBackward && _currentTime >= total)
            {
                if (pingPong)
                {
                    _currentTime = total;
                    _pingPongBackward = !_pingPongBackward;
                }
                else if (effectiveLoop)
                {
                    _currentTime %= total;
                }
                else
                {
                    _currentTime = total;
                    _isPlaying = false;
                }
            }
            else if (movingBackward && _currentTime <= 0f)
            {
                if (pingPong)
                {
                    _currentTime = 0f;
                    _pingPongBackward = !_pingPongBackward;
                }
                else if (effectiveLoop)
                {
                    _currentTime = total;
                }
                else
                {
                    _currentTime = 0f;
                    _isPlaying = false;
                }
            }

            EvaluateAt(_currentTime);
        }

        private static void RepaintViews()
        {
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
            InternalEditorUtility.RepaintAllViews();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredPlayMode)
                StopAndRestore();
        }

        private static void OnSceneSaving(UnityEngine.SceneManagement.Scene scene, string path) => StopAndRestore();
        private static void OnPrefabSaving(GameObject prefabRoot) => StopAndRestore();
        private static void OnPrefabStageClosing(PrefabStage stage) => StopAndRestore();

        private static void OnSelectionChanged()
        {
            if (KeepAliveAcrossSelection) return;
            if (!_hasSnapshot || _activeAnimator == null) return;
            if (Selection.activeGameObject != _activeAnimator.gameObject)
                StopAndRestore();
        }
    }
}
