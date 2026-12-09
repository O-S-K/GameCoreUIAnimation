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
        public UILoopMode LoopMode = UILoopMode.None;

        [Tooltip("0 = play once, -1 = loop forever, N = play 1 + N times.")]
        public int LoopCount = 0;

        public bool UseUnscaledTime = true;

        [Tooltip("When enabled, automatically disables CanvasGroup raycasts/interaction while playing and sets InteractableAtEnd when finished.")]
        public bool ManageCanvasGroupInteraction = false;

        public bool InteractableAtEnd = true;

        public List<UIAnimationTrack> Tracks = new List<UIAnimationTrack>();

        public UnityEvent OnStarted = new UnityEvent();
        public UnityEvent OnCompleted = new UnityEvent();

        public float TotalDuration
        {
            get
            {
                float max = 0f;
                if (Tracks == null) return 0f;
                for (int i = 0; i < Tracks.Count; i++)
                {
                    var track = Tracks[i];
                    if (track == null || !track.Enabled) continue;
                    float end = track.EndTime;
                    if (end > max) max = end;
                }
                return max;
            }
        }

        public bool IsInfiniteLoop => LoopMode != UILoopMode.None && LoopCount < 0;

        public UIAnimationClip Clone(string newName = null)
        {
            var clone = new UIAnimationClip
            {
                Name = string.IsNullOrEmpty(newName) ? Name : newName,
                LoopMode = LoopMode,
                LoopCount = LoopCount,
                UseUnscaledTime = UseUnscaledTime,
                ManageCanvasGroupInteraction = ManageCanvasGroupInteraction,
                InteractableAtEnd = InteractableAtEnd,
                Tracks = new List<UIAnimationTrack>(Tracks != null ? Tracks.Count : 0),
                OnStarted = new UnityEvent(),
                OnCompleted = new UnityEvent()
            };

            if (Tracks != null)
            {
                for (int i = 0; i < Tracks.Count; i++)
                {
                    if (Tracks[i] != null)
                        clone.Tracks.Add(Tracks[i].Clone());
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
    }
}
