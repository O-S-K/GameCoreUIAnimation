using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Multi-clip, multi-target UI animation sequencer component.
    /// Attach to a Popup/Panel/Widget root to drive Show, Hide, Idle, Click, or custom named timelines
    /// with 0-GC runtime execution and live EditMode scrub preview.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("GameCore/UI Animation/UI Animator")]
    public sealed class UIAnimator : MonoBehaviour
    {
        public const string DefaultShowClip = "Show";
        public const string DefaultHideClip = "Hide";

        [SerializeField] private List<UIAnimationClip> _clips = new List<UIAnimationClip>();
        [SerializeField] private bool _playOnEnable = false;
        [SerializeField] private string _playOnEnableClip = DefaultShowClip;
        [SerializeField] private bool _stopOnDisable = true;
        [SerializeField] private bool _restoreInitialOnDisable = false;

        private UIAnimationHandle _currentHandle;
        private UIAnimationSnapshot _authoredBaseline;
        private bool _hasBaseline;

        public List<UIAnimationClip> Clips => _clips;
        public bool PlayOnEnable { get => _playOnEnable; set => _playOnEnable = value; }
        public string PlayOnEnableClip { get => _playOnEnableClip; set => _playOnEnableClip = value; }
        public bool IsPlaying => _currentHandle.IsAlive;

        private void Awake()
        {
            EnsureBaselineCaptured();
        }

        /// <summary>
        /// Captures the pristine authored baseline of all tracked targets once so repeated
        /// HideAndCache Show -> Hide -> Show cycles never accumulate scale/position drift.
        /// Call ResetBaseline() manually only if you intentionally reposition targets at runtime.
        /// </summary>
        public void EnsureBaselineCaptured()
        {
            if (_hasBaseline) return;
            if (_authoredBaseline == null) _authoredBaseline = new UIAnimationSnapshot();
            _authoredBaseline.CaptureAllClipsBaseline(gameObject, _clips, allowAddCanvasGroup: Application.isPlaying);
            _hasBaseline = true;
        }

        public void ResetBaseline()
        {
            _hasBaseline = false;
            EnsureBaselineCaptured();
        }

        public void RestoreBaseline()
        {
            if (_hasBaseline && _authoredBaseline != null)
                _authoredBaseline.RestoreAll();
        }

        private void Reset()
        {
            _clips.Clear();
            _clips.Add(UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PopIn, DefaultShowClip));
            _clips.Add(UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PopOut, DefaultHideClip));
        }

        private void OnEnable()
        {
            if (_playOnEnable && Application.isPlaying)
            {
                string clipName = string.IsNullOrEmpty(_playOnEnableClip) ? DefaultShowClip : _playOnEnableClip;
                if (HasClip(clipName))
                    Play(clipName);
            }
        }

        private void OnDisable()
        {
            if (_stopOnDisable && _currentHandle.IsAlive)
            {
                _currentHandle.Stop(_restoreInitialOnDisable);
                _currentHandle = UIAnimationHandle.Invalid;
            }
        }

        public bool HasClip(string clipName) => GetClip(clipName) != null;

        public UIAnimationClip GetClip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName) || _clips == null) return null;
            for (int i = 0; i < _clips.Count; i++)
            {
                var c = _clips[i];
                if (c != null && string.Equals(c.Name, clipName, StringComparison.OrdinalIgnoreCase))
                    return c;
            }
            return null;
        }

        public UIAnimationClip GetOrCreateClip(string clipName)
        {
            var existing = GetClip(clipName);
            if (existing != null) return existing;

            var created = new UIAnimationClip { Name = string.IsNullOrEmpty(clipName) ? "Clip" : clipName };
            _clips.Add(created);
            return created;
        }

        public UIAnimationHandle Play(string clipName = DefaultShowClip, bool reverse = false, float speed = 1f)
        {
            var clip = GetClip(clipName);
            if (clip == null) return UIAnimationHandle.Invalid;
            return PlayClip(clip, reverse, speed, stopExistingOverride: null);
        }

        /// <summary>
        /// Plays a clip without stopping other active clips on this UIAnimator (ideal for Punch/Shake over Idle).
        /// </summary>
        public UIAnimationHandle PlayAdditive(string clipName, bool reverse = false, float speed = 1f)
        {
            var clip = GetClip(clipName);
            if (clip == null) return UIAnimationHandle.Invalid;
            return PlayClip(clip, reverse, speed, stopExistingOverride: false);
        }

        public UIAnimationHandle PlayClip(UIAnimationClip clip, bool reverse = false, float speed = 1f, bool? stopExistingOverride = null)
        {
            if (clip == null) return UIAnimationHandle.Invalid;
            UIAnimationClip effective = clip.ResolveEffectiveClip();
            EnsureBaselineCaptured();
            bool stopOthers = stopExistingOverride ?? effective.StopOtherClips;
            _currentHandle = UIAnimationRunner.PlayClip(
                gameObject,
                effective,
                reverse: reverse,
                speed: speed,
                stopExistingForOwner: stopOthers,
                stopWhenOwnerDisabled: _stopOnDisable,
                baselineSource: _authoredBaseline);
            return _currentHandle;
        }

        public UniTask PlayAsync(string clipName = DefaultShowClip, CancellationToken ct = default, bool reverse = false, float speed = 1f)
        {
            var handle = Play(clipName, reverse, speed);
            return handle.IsAlive ? handle.ToUniTask(ct) : UniTask.CompletedTask;
        }

        public UniTask ShowAsync(CancellationToken ct = default)
        {
            return PlayAsync(DefaultShowClip, ct, reverse: false);
        }

        public UniTask HideAsync(CancellationToken ct = default, bool reverseShowIfMissing = true)
        {
            if (HasClip(DefaultHideClip))
                return PlayAsync(DefaultHideClip, ct, reverse: false);
            if (reverseShowIfMissing && HasClip(DefaultShowClip))
                return PlayAsync(DefaultShowClip, ct, reverse: true);
            return UniTask.CompletedTask;
        }

        public void PlayPreset(UIAnimationPresetSO preset, bool reverse = false, float speed = 1f)
        {
            if (preset == null || preset.Clip == null) return;
            PlayClip(preset.Clip, reverse, speed);
        }

        public void Stop(bool restoreInitialState = false)
        {
            UIAnimationRunner.StopAllForOwner(gameObject, restoreInitialState);
            _currentHandle = UIAnimationHandle.Invalid;
        }

        public void Complete()
        {
            if (_currentHandle.IsAlive)
                _currentHandle.Complete();
            _currentHandle = UIAnimationHandle.Invalid;
        }

        public void Pause() => _currentHandle.Pause();
        public void Resume() => _currentHandle.Resume();
    }
}
