using System.Threading;
using Cysharp.Threading.Tasks;
using GameCore.Abstractions;
using GameCore.UI;
using UnityEngine;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Plug-and-play IUITransition bridge for GameCoreFramework's UIService / UIViewBase.
    /// Automatically plays a view's UIAnimator "Show" / "Hide" clips when present,
    /// and seamlessly falls back to CanvasGroupFadeTransition (or Instant) for views without a UIAnimator.
    /// </summary>
    public sealed class UIAnimationTransition : IUITransition
    {
        private readonly string _showClipName;
        private readonly string _hideClipName;
        private readonly bool _reverseShowWhenHideMissing;
        private readonly IUITransition _fallback;

        public UIAnimationTransition(
            string showClipName = UIAnimator.DefaultShowClip,
            string hideClipName = UIAnimator.DefaultHideClip,
            bool reverseShowWhenHideMissing = true,
            float fallbackFadeDuration = 0.16f)
        {
            _showClipName = string.IsNullOrEmpty(showClipName) ? UIAnimator.DefaultShowClip : showClipName;
            _hideClipName = string.IsNullOrEmpty(hideClipName) ? UIAnimator.DefaultHideClip : hideClipName;
            _reverseShowWhenHideMissing = reverseShowWhenHideMissing;
            _fallback = fallbackFadeDuration > 0.001f
                ? (IUITransition)new CanvasGroupFadeTransition(fallbackFadeDuration)
                : new InstantUITransition();
        }

        public UIAnimationTransition(
            IUITransition customFallback,
            string showClipName = UIAnimator.DefaultShowClip,
            string hideClipName = UIAnimator.DefaultHideClip,
            bool reverseShowWhenHideMissing = true)
        {
            _showClipName = string.IsNullOrEmpty(showClipName) ? UIAnimator.DefaultShowClip : showClipName;
            _hideClipName = string.IsNullOrEmpty(hideClipName) ? UIAnimator.DefaultHideClip : hideClipName;
            _reverseShowWhenHideMissing = reverseShowWhenHideMissing;
            _fallback = customFallback ?? new InstantUITransition();
        }

        public UniTask PlayShowAsync(GameObject viewObject, CancellationToken ct)
        {
            if (viewObject == null) return UniTask.CompletedTask;

            if (viewObject.TryGetComponent<UIAnimator>(out var animator) && animator.HasClip(_showClipName))
            {
                return animator.PlayAsync(_showClipName, ct, reverse: false);
            }

            return _fallback.PlayShowAsync(viewObject, ct);
        }

        public UniTask PlayHideAsync(GameObject viewObject, CancellationToken ct)
        {
            if (viewObject == null) return UniTask.CompletedTask;

            if (viewObject.TryGetComponent<UIAnimator>(out var animator))
            {
                if (animator.HasClip(_hideClipName))
                    return animator.PlayAsync(_hideClipName, ct, reverse: false);

                if (_reverseShowWhenHideMissing && animator.HasClip(_showClipName))
                    return animator.PlayAsync(_showClipName, ct, reverse: true);
            }

            return _fallback.PlayHideAsync(viewObject, ct);
        }
    }
}
