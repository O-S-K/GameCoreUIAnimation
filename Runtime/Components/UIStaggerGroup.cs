using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameCore.UIAnimation
{
    public enum UIStaggerDirection
    {
        Forward = 0,
        Reverse = 1,
        FromCenter = 2,
        ToCenter = 3
    }

    /// <summary>
    /// Runtime dynamic stagger animator for lists, grids, reward rows, and pooled Gacha/Shop items
    /// whose children are spawned dynamically at runtime.
    /// Reuses an internal UIAnimationClip and runs through UIAnimationRunner (0-GC on warm paths).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("GameCore/UI Animation/UI Stagger Group")]
    public sealed class UIStaggerGroup : MonoBehaviour
    {
        [Header("Presets")]
        [SerializeField] private UIBuiltInPresetKind _showPreset = UIBuiltInPresetKind.PopIn;
        [SerializeField] private UIBuiltInPresetKind _hidePreset = UIBuiltInPresetKind.PopOut;

        [Header("Timing & Direction")]
        [SerializeField] private UIStaggerDirection _direction = UIStaggerDirection.Forward;
        [SerializeField, Min(0f)] private float _baseDelay = 0f;
        [SerializeField, Min(0f)] private float _staggerStep = 0.045f;
        [Tooltip("Caps total stagger spread across large lists so item #40 never waits multiple seconds (0 = uncapped).")]
        [SerializeField, Min(0f)] private float _maxTotalSpread = 0.65f;
        [SerializeField] private bool _useUnscaledTime = true;

        [Header("Lifecycle")]
        [SerializeField] private bool _playOnEnable = false;
        [SerializeField] private bool _includeInactiveChildren = false;
        [SerializeField] private bool _stopOnDisable = true;

        private readonly UIAnimationClip _runtimeClip = new UIAnimationClip { Name = "__StaggerGroup__" };
        private readonly List<GameObject> _scratchChildren = new List<GameObject>(16);
        private UIAnimationHandle _handle;

        public UIBuiltInPresetKind ShowPreset { get => _showPreset; set => _showPreset = value; }
        public UIBuiltInPresetKind HidePreset { get => _hidePreset; set => _hidePreset = value; }
        public UIStaggerDirection Direction { get => _direction; set => _direction = value; }
        public float BaseDelay { get => _baseDelay; set => _baseDelay = Mathf.Max(0f, value); }
        public float StaggerStep { get => _staggerStep; set => _staggerStep = Mathf.Max(0f, value); }
        public float MaxTotalSpread { get => _maxTotalSpread; set => _maxTotalSpread = Mathf.Max(0f, value); }
        public bool PlayOnEnable { get => _playOnEnable; set => _playOnEnable = value; }
        public bool IsPlaying => _handle.IsAlive;

        private void OnEnable()
        {
            if (_playOnEnable && Application.isPlaying)
                PlayShow();
        }

        private void OnDisable()
        {
            if (_stopOnDisable && _handle.IsAlive)
            {
                _handle.Stop(restoreInitialState: false);
                _handle = UIAnimationHandle.Invalid;
            }
        }

        public UIAnimationHandle PlayShow() => PlayPreset(_showPreset);
        public UIAnimationHandle PlayHide() => PlayPreset(_hidePreset);

        public UniTask PlayShowAsync(CancellationToken ct = default)
        {
            var h = PlayShow();
            return h.IsAlive ? h.ToUniTask(ct) : UniTask.CompletedTask;
        }

        public UniTask PlayHideAsync(CancellationToken ct = default)
        {
            var h = PlayHide();
            return h.IsAlive ? h.ToUniTask(ct) : UniTask.CompletedTask;
        }

        public UIAnimationHandle PlayPreset(UIBuiltInPresetKind preset)
        {
            BuildRuntimeClip(preset);
            if (_runtimeClip.Tracks.Count == 0) return UIAnimationHandle.Invalid;

            _handle = UIAnimationRunner.PlayClip(
                gameObject,
                _runtimeClip,
                reverse: false,
                speed: 1f,
                stopExistingForOwner: true,
                stopWhenOwnerDisabled: _stopOnDisable);
            return _handle;
        }

        public void Stop(bool restoreInitialState = false)
        {
            if (_handle.IsAlive)
                _handle.Stop(restoreInitialState);
            _handle = UIAnimationHandle.Invalid;
        }

        /// <summary>
        /// Builds the staggered clip for the current direct children. Also used by UIStaggerGroupEditor for EditMode preview.
        /// </summary>
        public UIAnimationClip BuildRuntimeClip(UIBuiltInPresetKind preset)
        {
            _runtimeClip.Tracks.Clear();
            _runtimeClip.UseUnscaledTime = _useUnscaledTime;
            _runtimeClip.LoopMode = UILoopMode.None;
            _runtimeClip.LoopCount = 0;
            _runtimeClip.ManageCanvasGroupInteraction = false;

            _scratchChildren.Clear();
            int childCount = transform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform c = transform.GetChild(i);
                if (c == null) continue;
                if (!_includeInactiveChildren && !c.gameObject.activeSelf) continue;
                _scratchChildren.Add(c.gameObject);
            }

            int n = _scratchChildren.Count;
            if (n == 0) return _runtimeClip;

            float effectiveStep = _staggerStep;
            if (_maxTotalSpread > 0.001f && n > 1 && effectiveStep * (n - 1) > _maxTotalSpread)
                effectiveStep = _maxTotalSpread / (n - 1);

            float center = (n - 1) * 0.5f;
            float maxDist = Mathf.Max(0.001f, center);

            for (int i = 0; i < n; i++)
            {
                float order;
                switch (_direction)
                {
                    case UIStaggerDirection.Reverse:
                        order = (n - 1) - i;
                        break;
                    case UIStaggerDirection.FromCenter:
                        order = Mathf.Abs(i - center);
                        break;
                    case UIStaggerDirection.ToCenter:
                        order = maxDist - Mathf.Abs(i - center);
                        break;
                    default:
                        order = i;
                        break;
                }

                float delay = _baseDelay + order * effectiveStep;
                UIAnimationBuiltInPresets.AddPresetTracks(_runtimeClip, preset, _scratchChildren[i], delay);
            }

            return _runtimeClip;
        }
    }
}
