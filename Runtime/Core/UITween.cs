using UnityEngine;
using UnityEngine.UI;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Zero-GC fluent C# one-liner API backed by UIAnimationRunner.
    /// Useful for quick procedural UI feedback without adding a UIAnimator component.
    /// </summary>
    public static class UITween
    {
        private static readonly UIAnimationTrack Scratch = new UIAnimationTrack();

        public static UIAnimationHandle Scale(
            Transform target,
            Vector3 to,
            float duration = 0.25f,
            EaseType ease = EaseType.OutBack,
            float delay = 0f,
            bool unscaledTime = true,
            bool stopExisting = false)
        {
            if (target == null) return UIAnimationHandle.Invalid;
            ResetScratch(UITrackKind.LocalScale, duration, ease, delay, UIValueMode.FromCurrentToTarget);
            Scratch.ToVector = to;
            return UIAnimationRunner.PlayInlineTrack(target.gameObject, Scratch, unscaledTime, stopExisting);
        }

        public static UIAnimationHandle ScaleFromTo(
            Transform target,
            Vector3 from,
            Vector3 to,
            float duration = 0.25f,
            EaseType ease = EaseType.OutBack,
            float delay = 0f,
            bool unscaledTime = true,
            bool stopExisting = false)
        {
            if (target == null) return UIAnimationHandle.Invalid;
            ResetScratch(UITrackKind.LocalScale, duration, ease, delay, UIValueMode.Absolute);
            Scratch.FromVector = from;
            Scratch.ToVector = to;
            return UIAnimationRunner.PlayInlineTrack(target.gameObject, Scratch, unscaledTime, stopExisting);
        }

        public static UIAnimationHandle MoveAnchored(
            RectTransform target,
            Vector2 to,
            float duration = 0.3f,
            EaseType ease = EaseType.OutCubic,
            float delay = 0f,
            bool unscaledTime = true,
            bool stopExisting = false)
        {
            if (target == null) return UIAnimationHandle.Invalid;
            ResetScratch(UITrackKind.AnchoredPosition, duration, ease, delay, UIValueMode.FromCurrentToTarget);
            Scratch.ToVector = new Vector3(to.x, to.y, 0f);
            return UIAnimationRunner.PlayInlineTrack(target.gameObject, Scratch, unscaledTime, stopExisting);
        }

        public static UIAnimationHandle Fade(
            CanvasGroup target,
            float toAlpha,
            float duration = 0.22f,
            EaseType ease = EaseType.OutQuad,
            float delay = 0f,
            bool unscaledTime = true,
            bool stopExisting = false)
        {
            if (target == null) return UIAnimationHandle.Invalid;
            ResetScratch(UITrackKind.CanvasGroupAlpha, duration, ease, delay, UIValueMode.FromCurrentToTarget);
            Scratch.ToFloat = toAlpha;
            return UIAnimationRunner.PlayInlineTrack(target.gameObject, Scratch, unscaledTime, stopExisting);
        }

        public static UIAnimationHandle Color(
            Graphic target,
            Color toColor,
            float duration = 0.2f,
            EaseType ease = EaseType.OutQuad,
            float delay = 0f,
            bool unscaledTime = true,
            bool stopExisting = false)
        {
            if (target == null) return UIAnimationHandle.Invalid;
            ResetScratch(UITrackKind.GraphicColor, duration, ease, delay, UIValueMode.FromCurrentToTarget);
            Scratch.ToColor = toColor;
            return UIAnimationRunner.PlayInlineTrack(target.gameObject, Scratch, unscaledTime, stopExisting);
        }

        public static UIAnimationHandle FillAmount(
            Image target,
            float toFill,
            float duration = 0.3f,
            EaseType ease = EaseType.OutCubic,
            float delay = 0f,
            bool unscaledTime = true,
            bool stopExisting = false)
        {
            if (target == null) return UIAnimationHandle.Invalid;
            ResetScratch(UITrackKind.ImageFillAmount, duration, ease, delay, UIValueMode.FromCurrentToTarget);
            Scratch.ToFloat = Mathf.Clamp01(toFill);
            return UIAnimationRunner.PlayInlineTrack(target.gameObject, Scratch, unscaledTime, stopExisting);
        }

        public static UIAnimationHandle PunchScale(
            Transform target,
            float amplitude = 0.18f,
            float duration = 0.32f,
            int vibrato = 3,
            float elasticity = 0.5f,
            bool unscaledTime = true,
            bool stopExisting = false)
        {
            if (target == null) return UIAnimationHandle.Invalid;
            ResetScratch(UITrackKind.PunchScale, duration, EaseType.Linear, 0f, UIValueMode.RelativeFromCurrent);
            Scratch.PunchStrength = new Vector3(amplitude, amplitude, 0f);
            Scratch.Vibrato = Mathf.Clamp(vibrato, 1, 12);
            Scratch.Elasticity = Mathf.Clamp01(elasticity);
            return UIAnimationRunner.PlayInlineTrack(target.gameObject, Scratch, unscaledTime, stopExisting);
        }

        public static UIAnimationHandle Shake(
            RectTransform target,
            float strength = 14f,
            float duration = 0.35f,
            float frequency = 28f,
            bool unscaledTime = true,
            bool stopExisting = false)
        {
            if (target == null) return UIAnimationHandle.Invalid;
            ResetScratch(UITrackKind.ShakePosition, duration, EaseType.Linear, 0f, UIValueMode.RelativeFromCurrent);
            Scratch.ShakeStrength = strength;
            Scratch.ShakeFrequency = frequency;
            Scratch.ShakeAxes = Vector2.one;
            return UIAnimationRunner.PlayInlineTrack(target.gameObject, Scratch, unscaledTime, stopExisting);
        }

        public static UIAnimationHandle CountNumber(
            GameObject textObject,
            float from,
            float to,
            float duration = 0.65f,
            string format = "{0:N0}",
            string prefix = "",
            string suffix = "",
            EaseType ease = EaseType.OutCubic,
            bool wholeNumbers = true,
            bool unscaledTime = true,
            bool stopExisting = true)
        {
            if (textObject == null) return UIAnimationHandle.Invalid;
            ResetScratch(UITrackKind.NumberCounter, duration, ease, 0f, UIValueMode.Absolute);
            Scratch.FromFloat = from;
            Scratch.ToFloat = to;
            Scratch.NumberFormat = format;
            Scratch.NumberPrefix = prefix;
            Scratch.NumberSuffix = suffix;
            Scratch.WholeNumbers = wholeNumbers;
            return UIAnimationRunner.PlayInlineTrack(textObject, Scratch, unscaledTime, stopExisting);
        }

        private static void ResetScratch(UITrackKind kind, float duration, EaseType ease, float delay, UIValueMode mode)
        {
            Scratch.Enabled = true;
            Scratch.Target = null;
            Scratch.Kind = kind;
            Scratch.Duration = Mathf.Max(0f, duration);
            Scratch.Ease = ease;
            Scratch.Delay = Mathf.Max(0f, delay);
            Scratch.ValueMode = mode;
            Scratch.ApplyStartStateOnInit = true;
            Scratch.FromVector = Vector3.zero;
            Scratch.ToVector = Vector3.one;
            Scratch.FromFloat = 0f;
            Scratch.ToFloat = 1f;
            Scratch.FromColor = UnityEngine.Color.white;
            Scratch.ToColor = UnityEngine.Color.white;
        }
    }
}
