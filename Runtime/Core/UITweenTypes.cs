using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameCore.UIAnimation
{
    public enum UITrackKind
    {
        AnchoredPosition = 0,
        LocalPosition = 1,
        LocalScale = 2,
        LocalRotationZ = 3,
        LocalRotationEuler = 4,
        CanvasGroupAlpha = 5,
        GraphicColor = 6,
        GraphicAlpha = 7,
        ImageFillAmount = 8,
        SizeDelta = 9,
        PunchScale = 10,
        ShakePosition = 11,
        TextReveal = 12,
        NumberCounter = 13,
        CallbackEvent = 14,
        AudioSfx = 15,
        SubAnimator = 16,
        SetActive = 17,
        MaterialFloat = 18
    }

    public enum UILoopMode
    {
        None = 0,
        Restart = 1,
        PingPong = 2
    }

    public enum UIValueMode
    {
        /// <summary>Uses explicit From and To values directly.</summary>
        Absolute = 0,
        /// <summary>Offsets From and To relative to the target's captured base state (ideal for reusable presets).</summary>
        RelativeFromCurrent = 1,
        /// <summary>Starts from the target's current captured value and animates to To.</summary>
        FromCurrentToTarget = 2
    }

    public enum UIPerfRating
    {
        /// <summary>Zero layout rebuild — GPU/Transform/CanvasGroup friendly.</summary>
        Optimal = 0,
        /// <summary>Triggers Graphic mesh/color update; fine if isolated on a sub-Canvas.</summary>
        SubCanvasRecommended = 1,
        /// <summary>Triggers uGUI Layout Rebuild every frame (e.g. SizeDelta or inside active LayoutGroup).</summary>
        LayoutRebuildRisk = 2
    }

    public enum UIBuiltInPresetKind
    {
        PopIn = 0,
        PopOut = 1,
        BounceIn = 2,
        SlideFromLeft = 3,
        SlideFromRight = 4,
        SlideFromTop = 5,
        SlideFromBottom = 6,
        FadeIn = 7,
        FadeOut = 8,
        PunchScale = 9,
        Shake = 10,
        PulseLoop = 11,
        TextReveal = 12,
        NumberCounter = 13
    }

    /// <summary>
    /// Zero-allocation handle referencing a live playback slot inside UIAnimationRunner.
    /// Generation counters prevent stale handles from stopping recycled slots.
    /// </summary>
    public readonly struct UIAnimationHandle : IEquatable<UIAnimationHandle>
    {
        internal readonly int SlotIndex;
        internal readonly uint Generation;

        public static readonly UIAnimationHandle Invalid = new UIAnimationHandle(-1, 0);

        internal UIAnimationHandle(int slotIndex, uint generation)
        {
            SlotIndex = slotIndex;
            Generation = generation;
        }

        public bool IsValid => SlotIndex >= 0 && Generation != 0;
        public bool IsAlive => IsValid && UIAnimationRunner.IsHandleAlive(this);

        public void Stop(bool restoreInitialState = false)
        {
            if (IsValid) UIAnimationRunner.StopHandle(this, restoreInitialState);
        }

        public void Complete()
        {
            if (IsValid) UIAnimationRunner.CompleteHandle(this);
        }

        public void Pause()
        {
            if (IsValid) UIAnimationRunner.SetPaused(this, true);
        }

        public void Resume()
        {
            if (IsValid) UIAnimationRunner.SetPaused(this, false);
        }

        public UniTask ToUniTask(CancellationToken ct = default)
        {
            if (!IsAlive) return UniTask.CompletedTask;
            return UIAnimationRunner.WaitForHandleAsync(this, ct);
        }

        public bool Equals(UIAnimationHandle other) => SlotIndex == other.SlotIndex && Generation == other.Generation;
        public override bool Equals(object obj) => obj is UIAnimationHandle other && Equals(other);
        public override int GetHashCode() => unchecked((SlotIndex * 397) ^ (int)Generation);
        public static bool operator ==(UIAnimationHandle a, UIAnimationHandle b) => a.Equals(b);
        public static bool operator !=(UIAnimationHandle a, UIAnimationHandle b) => !a.Equals(b);
    }
}
