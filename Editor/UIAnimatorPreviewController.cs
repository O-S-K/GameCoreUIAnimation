using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameCore.UIAnimation.Editor
{
    /// <summary>
    /// Bulletproof EditMode live preview & scrub controller for UIAnimator.
    /// Captures exact baseline state before previewing and guarantees 100% auto-restore on:
    /// Reset, Deselect, Scene Save, Prefab Save/Close, Assembly Reload, or Entering Play Mode.
    /// </summary>
    [InitializeOnLoad]
    public static class UIAnimatorPreviewController
    {
        private static UIAnimator _activeAnimator;
        private static UIAnimationClip _activeClip;
        private static readonly UIAnimationSnapshot Snapshot = new UIAnimationSnapshot();
        private static bool _hasSnapshot;
        private static bool _isPlaying;
        private static bool _isReverse;
        private static float _currentTime;
        private static double _lastEditorTime;
        private static bool _pingPongBackward;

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

        public static void ReEvaluateIfActive(UIAnimator animator, UIAnimationClip clip)
        {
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

        private static void EnsureSession(UIAnimator animator, UIAnimationClip clip)
        {
            if (_hasSnapshot && _activeAnimator == animator && _activeClip == clip)
                return;

            // Restore previous preview cleanly before starting a new one
            if (_hasSnapshot)
            {
                Snapshot.RestoreAll();
                Snapshot.Clear();
                _hasSnapshot = false;
            }

            _activeAnimator = animator;
            _activeClip = clip;
            Snapshot.Capture(animator.gameObject, clip, allowAddCanvasGroup: false);
            _hasSnapshot = true;
            _currentTime = 0f;
        }

        private static void EvaluateAt(float time)
        {
            if (!_hasSnapshot || _activeAnimator == null || _activeClip == null) return;

            // Restore baseline first so switching/removing tracks or scrubbing backwards never leaves stale offsets
            Snapshot.RestoreAll();
            Snapshot.ResetCallbackFlags();
            UIAnimationEvaluator.EvaluateClip(_activeClip, Snapshot, time, fireCallbacks: false);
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
            float dt = Mathf.Clamp((float)(now - _lastEditorTime), 0f, 0.05f);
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

            if (!movingBackward && _currentTime >= total)
            {
                if (_activeClip.LoopMode == UILoopMode.Restart)
                {
                    _currentTime %= total;
                }
                else if (_activeClip.LoopMode == UILoopMode.PingPong)
                {
                    _currentTime = total;
                    _pingPongBackward = !_pingPongBackward;
                }
                else
                {
                    _currentTime = total;
                    _isPlaying = false;
                }
            }
            else if (movingBackward && _currentTime <= 0f)
            {
                if (_activeClip.LoopMode == UILoopMode.Restart)
                {
                    _currentTime = total;
                }
                else if (_activeClip.LoopMode == UILoopMode.PingPong)
                {
                    _currentTime = 0f;
                    _pingPongBackward = !_pingPongBackward;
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
            if (!_hasSnapshot || _activeAnimator == null) return;
            if (Selection.activeGameObject != _activeAnimator.gameObject)
                StopAndRestore();
        }
    }
}
