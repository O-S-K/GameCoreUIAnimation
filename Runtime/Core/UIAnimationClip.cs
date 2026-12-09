using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// A named animation timeline (e.g. "Show", "Hide", "Idle", "Click") containing 1..N tracks.
    /// </summary>
    [Serializable]
    public sealed class UIAnimationClip
    {
        public string Name = "Show";

        [Tooltip("Optional shared preset asset. When assigned, this clip dynamically uses the asset's tracks so editing 1 preset updates every linked UIAnimator.")]
        public UIAnimationPresetSO LinkedPreset;

        public UILoopMode LoopMode = UILoopMode.None;

        [Tooltip("0 = play once, -1 = loop forever, N = play 1 + N times.")]
        public int LoopCount = 0;

        public bool UseUnscaledTime = true;

        [Min(0.05f)]
        [Tooltip("Clip-level playback speed multiplier.")]
        public float PlaybackSpeed = 1f;

        [Tooltip("When true (default for Show/Hide), stops other running clips on the same UIAnimator. Set false for Additive Punch/Shake/Idle layers.")]
        public bool StopOtherClips = true;

        [Tooltip("Optional named clip to automatically start when this clip completes (e.g. 'Show' -> 'Idle').")]
        public string NextClipOnComplete = string.Empty;

        [Tooltip("When enabled, automatically disables CanvasGroup raycasts/interaction while playing and sets InteractableAtEnd when finished.")]
        public bool ManageCanvasGroupInteraction = false;

        public bool InteractableAtEnd = true;

        public List<UIAnimationTrack> Tracks = new List<UIAnimationTrack>();

        public UnityEvent OnStarted = new UnityEvent();
        public UnityEvent OnCompleted = new UnityEvent();

        public bool HasLinkedPreset => LinkedPreset != null && LinkedPreset.Clip != null;

        /// <summary>
        /// Returns LinkedPreset.Clip when linked, otherwise returns this clip directly.
        /// </summary>
        public UIAnimationClip ResolveEffectiveClip() => HasLinkedPreset ? LinkedPreset.Clip : this;

        public float TotalDuration
        {
            get
            {
                var effective = ResolveEffectiveClip();
                float max = 0f;
                if (effective.Tracks == null) return 0f;
                for (int i = 0; i < effective.Tracks.Count; i++)
                {
                    var track = effective.Tracks[i];
                    if (track == null || !track.Enabled) continue;
                    float end = track.EndTime;
                    if (end > max) max = end;
                }
                return max;
            }
        }

        public bool IsInfiniteLoop
        {
            get
            {
                var effective = ResolveEffectiveClip();
                return effective.LoopMode != UILoopMode.None && effective.LoopCount < 0;
            }
        }

        /// <summary>
        /// Scales Delay and Duration of all tracks proportionally (e.g. 0.8 = 20% faster, 1.25 = 25% slower).
        /// </summary>
        public void Retime(float factor)
        {
            float scale = Mathf.Clamp(factor, 0.1f, 5f);
            if (Tracks == null) return;
            for (int i = 0; i < Tracks.Count; i++)
            {
                var track = Tracks[i];
                if (track == null) continue;
                track.Delay = Mathf.Round(Mathf.Max(0f, track.Delay * scale) * 100f) * 0.01f;
                if (!track.IsInstantCue && track.Kind != UITrackKind.SubAnimator)
                    track.Duration = Mathf.Max(0.02f, Mathf.Round(track.Duration * scale * 100f) * 0.01f);
            }
        }

        public UIAnimationClip Clone(string newName = null)
        {
            var effective = ResolveEffectiveClip();
            var clone = new UIAnimationClip
            {
                Name = string.IsNullOrEmpty(newName) ? Name : newName,
                LinkedPreset = null,
                LoopMode = effective.LoopMode,
                LoopCount = effective.LoopCount,
                UseUnscaledTime = effective.UseUnscaledTime,
                PlaybackSpeed = effective.PlaybackSpeed,
                StopOtherClips = effective.StopOtherClips,
                NextClipOnComplete = effective.NextClipOnComplete,
                ManageCanvasGroupInteraction = effective.ManageCanvasGroupInteraction,
                InteractableAtEnd = effective.InteractableAtEnd,
                Tracks = new List<UIAnimationTrack>(effective.Tracks != null ? effective.Tracks.Count : 0),
                OnStarted = new UnityEvent(),
                OnCompleted = new UnityEvent()
            };

            if (effective.Tracks != null)
            {
                for (int i = 0; i < effective.Tracks.Count; i++)
                {
                    if (effective.Tracks[i] != null)
                        clone.Tracks.Add(effective.Tracks[i].Clone());
                }
            }

            return clone;
        }

        public void CopyTracksFrom(UIAnimationClip source, bool clearTargets = false)
        {
            if (source == null) return;
            LoopMode = source.LoopMode;
            LoopCount = source.LoopCount;
            UseUnscaledTime = source.UseUnscaledTime;
            PlaybackSpeed = source.PlaybackSpeed;
            StopOtherClips = source.StopOtherClips;
            NextClipOnComplete = source.NextClipOnComplete;
            ManageCanvasGroupInteraction = source.ManageCanvasGroupInteraction;
            InteractableAtEnd = source.InteractableAtEnd;

            Tracks.Clear();
            if (source.Tracks == null) return;
            for (int i = 0; i < source.Tracks.Count; i++)
            {
                if (source.Tracks[i] == null) continue;
                var cloned = source.Tracks[i].Clone();
                if (clearTargets) cloned.Target = null;
                Tracks.Add(cloned);
            }
        }

        /// <summary>
        /// Auto-generates a symmetric exit/Hide clip from this clip:
        /// - Inverts track Delays (last-in becomes first-out cascading exit)
        /// - Swaps From <-> To values
        /// - Mirrors easing curves (OutBack -> InBack, OutCubic -> InCubic, Spring -> InBack)
        /// - Optionally speeds up exit timing (e.g. 0.72x feels snappier than entrance in AAA UI)
        /// </summary>
        public UIAnimationClip CreateMirroredClip(string newName = "Hide", float durationScale = 0.72f, bool interactableAtEnd = false)
        {
            float scale = Mathf.Clamp(durationScale, 0.25f, 2f);
            float total = TotalDuration;

            var mirrored = new UIAnimationClip
            {
                Name = string.IsNullOrEmpty(newName) ? "Hide" : newName,
                LoopMode = UILoopMode.None,
                LoopCount = 0,
                UseUnscaledTime = UseUnscaledTime,
                PlaybackSpeed = PlaybackSpeed,
                StopOtherClips = true,
                NextClipOnComplete = string.Empty,
                ManageCanvasGroupInteraction = true,
                InteractableAtEnd = interactableAtEnd,
                Tracks = new List<UIAnimationTrack>(Tracks != null ? Tracks.Count : 0),
                OnStarted = new UnityEvent(),
                OnCompleted = new UnityEvent()
            };

            if (Tracks == null) return mirrored;

            for (int i = 0; i < Tracks.Count; i++)
            {
                var src = Tracks[i];
                if (src == null || !src.Enabled) continue;

                // Skip one-shot entrance-only accents like Punch/Shake/Callback/SFX on exit
                if (src.Kind == UITrackKind.PunchScale
                    || src.Kind == UITrackKind.ShakePosition
                    || src.Kind == UITrackKind.CallbackEvent
                    || src.Kind == UITrackKind.AudioSfx)
                    continue;

                var dst = src.Clone();
                float invDelay = Mathf.Max(0f, total - src.EndTime) * scale;
                dst.Delay = Mathf.Round(invDelay * 100f) * 0.01f;
                dst.Duration = src.IsInstantCue ? 0f : Mathf.Max(0.05f, Mathf.Round(src.Duration * scale * 100f) * 0.01f);
                dst.Ease = UIEase.Mirror(src.Ease);

                // Swap From <-> To
                (dst.FromVector, dst.ToVector) = (dst.ToVector, dst.FromVector);
                (dst.FromFloat, dst.ToFloat) = (dst.ToFloat, dst.FromFloat);
                (dst.FromColor, dst.ToColor) = (dst.ToColor, dst.FromColor);

                if (dst.Kind == UITrackKind.SetActive)
                {
                    dst.SetActiveState = !src.SetActiveState;
                    dst.SetInitialInverseActive = false;
                }
                else if (dst.Kind == UITrackKind.SubAnimator)
                {
                    dst.SubPlayReverse = !src.SubPlayReverse;
                }

                mirrored.Tracks.Add(dst);
            }

            return mirrored;
        }
    }
}
