using System.Collections.Generic;
using UnityEngine;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Factory for 14 production-ready UI animation presets plus Stagger Children generator.
    /// All presets prefer RelativeFromCurrent / CanvasGroup / LocalScale for 0-Layout-Rebuild mobile performance.
    /// </summary>
    public static class UIAnimationBuiltInPresets
    {
        public static UIAnimationClip CreatePreset(UIBuiltInPresetKind preset, string clipName = null)
        {
            var clip = new UIAnimationClip
            {
                Name = string.IsNullOrEmpty(clipName) ? GetDefaultClipName(preset) : clipName,
                UseUnscaledTime = true
            };

            AddPresetTracks(clip, preset, target: null, baseDelay: 0f);
            ConfigureClipDefaults(clip, preset);
            return clip;
        }

        public static void ApplyPresetToClip(UIAnimationClip clip, UIBuiltInPresetKind preset, bool append = false)
        {
            if (clip == null) return;
            float baseDelay = 0f;
            if (!append)
            {
                clip.Tracks.Clear();
                ConfigureClipDefaults(clip, preset);
            }
            else
            {
                baseDelay = clip.TotalDuration;
            }

            AddPresetTracks(clip, preset, target: null, baseDelay: baseDelay);
        }

        /// <summary>
        /// Generates staggered entrance/exit tracks for all active direct children of <paramref name="parent"/>.
        /// Ideal for Shop grids, Reward lists, and Menu button stacks.
        /// </summary>
        public static int ApplyStaggerToChildren(
            UIAnimationClip clip,
            Transform parent,
            UIBuiltInPresetKind preset,
            float staggerStep = 0.045f,
            float baseDelay = 0f,
            bool clearExisting = false,
            bool includeInactive = false)
        {
            if (clip == null || parent == null) return 0;
            if (clearExisting) clip.Tracks.Clear();

            int createdChildren = 0;
            float step = Mathf.Max(0f, staggerStep);
            float delay = Mathf.Max(0f, baseDelay);

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child == null) continue;
                if (!includeInactive && !child.gameObject.activeSelf) continue;

                AddPresetTracks(clip, preset, child.gameObject, delay + createdChildren * step);
                createdChildren++;
            }

            return createdChildren;
        }

        public static string GetDefaultClipName(UIBuiltInPresetKind preset)
        {
            switch (preset)
            {
                case UIBuiltInPresetKind.PopIn:
                case UIBuiltInPresetKind.BounceIn:
                case UIBuiltInPresetKind.SlideFromLeft:
                case UIBuiltInPresetKind.SlideFromRight:
                case UIBuiltInPresetKind.SlideFromTop:
                case UIBuiltInPresetKind.SlideFromBottom:
                case UIBuiltInPresetKind.FadeIn:
                    return "Show";

                case UIBuiltInPresetKind.PopOut:
                case UIBuiltInPresetKind.FadeOut:
                    return "Hide";

                case UIBuiltInPresetKind.PulseLoop:
                    return "Idle";

                case UIBuiltInPresetKind.PunchScale:
                    return "Punch";

                case UIBuiltInPresetKind.Shake:
                    return "Shake";

                case UIBuiltInPresetKind.TextReveal:
                    return "Reveal";

                case UIBuiltInPresetKind.NumberCounter:
                    return "Count";

                default:
                    return preset.ToString();
            }
        }

        private static void ConfigureClipDefaults(UIAnimationClip clip, UIBuiltInPresetKind preset)
        {
            clip.LoopMode = preset == UIBuiltInPresetKind.PulseLoop ? UILoopMode.PingPong : UILoopMode.None;
            clip.LoopCount = preset == UIBuiltInPresetKind.PulseLoop ? -1 : 0;

            bool isShow = preset == UIBuiltInPresetKind.PopIn
                          || preset == UIBuiltInPresetKind.BounceIn
                          || preset == UIBuiltInPresetKind.SlideFromLeft
                          || preset == UIBuiltInPresetKind.SlideFromRight
                          || preset == UIBuiltInPresetKind.SlideFromTop
                          || preset == UIBuiltInPresetKind.SlideFromBottom
                          || preset == UIBuiltInPresetKind.FadeIn;

            bool isHide = preset == UIBuiltInPresetKind.PopOut || preset == UIBuiltInPresetKind.FadeOut;

            clip.ManageCanvasGroupInteraction = isShow || isHide;
            clip.InteractableAtEnd = !isHide;
            clip.StopOtherClips = preset != UIBuiltInPresetKind.PunchScale && preset != UIBuiltInPresetKind.Shake;
        }

        public static void AddPresetTracks(UIAnimationClip clip, UIBuiltInPresetKind preset, GameObject target, float baseDelay)
        {
            if (clip == null) return;

            switch (preset)
            {
                case UIBuiltInPresetKind.PopIn:
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.CanvasGroupAlpha,
                        Delay = baseDelay,
                        Duration = 0.20f,
                        Ease = EaseType.OutQuad,
                        ValueMode = UIValueMode.Absolute,
                        FromFloat = 0f,
                        ToFloat = 1f
                    });
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.LocalScale,
                        Delay = baseDelay,
                        Duration = 0.28f,
                        Ease = EaseType.OutBack,
                        ValueMode = UIValueMode.RelativeFromCurrent,
                        FromVector = new Vector3(0.76f, 0.76f, 1f),
                        ToVector = Vector3.one
                    });
                    break;

                case UIBuiltInPresetKind.PopOut:
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.CanvasGroupAlpha,
                        Delay = baseDelay + 0.04f,
                        Duration = 0.16f,
                        Ease = EaseType.InQuad,
                        ValueMode = UIValueMode.Absolute,
                        FromFloat = 1f,
                        ToFloat = 0f
                    });
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.LocalScale,
                        Delay = baseDelay,
                        Duration = 0.20f,
                        Ease = EaseType.InBack,
                        ValueMode = UIValueMode.RelativeFromCurrent,
                        FromVector = Vector3.one,
                        ToVector = new Vector3(0.80f, 0.80f, 1f)
                    });
                    break;

                case UIBuiltInPresetKind.BounceIn:
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.CanvasGroupAlpha,
                        Delay = baseDelay,
                        Duration = 0.18f,
                        Ease = EaseType.OutQuad,
                        ValueMode = UIValueMode.Absolute,
                        FromFloat = 0f,
                        ToFloat = 1f
                    });
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.LocalScale,
                        Delay = baseDelay,
                        Duration = 0.48f,
                        Ease = EaseType.OutBounce,
                        ValueMode = UIValueMode.RelativeFromCurrent,
                        FromVector = new Vector3(0.45f, 0.45f, 1f),
                        ToVector = Vector3.one
                    });
                    break;

                case UIBuiltInPresetKind.SlideFromLeft:
                    AddSlideTracks(clip, target, baseDelay, new Vector3(-140f, 0f, 0f));
                    break;

                case UIBuiltInPresetKind.SlideFromRight:
                    AddSlideTracks(clip, target, baseDelay, new Vector3(140f, 0f, 0f));
                    break;

                case UIBuiltInPresetKind.SlideFromTop:
                    AddSlideTracks(clip, target, baseDelay, new Vector3(0f, 120f, 0f));
                    break;

                case UIBuiltInPresetKind.SlideFromBottom:
                    AddSlideTracks(clip, target, baseDelay, new Vector3(0f, -120f, 0f));
                    break;

                case UIBuiltInPresetKind.FadeIn:
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.CanvasGroupAlpha,
                        Delay = baseDelay,
                        Duration = 0.24f,
                        Ease = EaseType.OutQuad,
                        ValueMode = UIValueMode.Absolute,
                        FromFloat = 0f,
                        ToFloat = 1f
                    });
                    break;

                case UIBuiltInPresetKind.FadeOut:
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.CanvasGroupAlpha,
                        Delay = baseDelay,
                        Duration = 0.20f,
                        Ease = EaseType.InQuad,
                        ValueMode = UIValueMode.Absolute,
                        FromFloat = 1f,
                        ToFloat = 0f
                    });
                    break;

                case UIBuiltInPresetKind.PunchScale:
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.PunchScale,
                        Delay = baseDelay,
                        Duration = 0.32f,
                        Ease = EaseType.Linear,
                        ValueMode = UIValueMode.RelativeFromCurrent,
                        PunchStrength = new Vector3(0.18f, 0.18f, 0f),
                        Vibrato = 3,
                        Elasticity = 0.5f
                    });
                    break;

                case UIBuiltInPresetKind.Shake:
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.ShakePosition,
                        Delay = baseDelay,
                        Duration = 0.36f,
                        Ease = EaseType.Linear,
                        ValueMode = UIValueMode.RelativeFromCurrent,
                        ShakeStrength = 14f,
                        ShakeFrequency = 28f,
                        ShakeAxes = new Vector2(1f, 0.35f)
                    });
                    break;

                case UIBuiltInPresetKind.PulseLoop:
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.LocalScale,
                        Delay = baseDelay,
                        Duration = 0.65f,
                        Ease = EaseType.InOutSine,
                        ValueMode = UIValueMode.RelativeFromCurrent,
                        FromVector = Vector3.one,
                        ToVector = new Vector3(1.06f, 1.06f, 1f)
                    });
                    break;

                case UIBuiltInPresetKind.TextReveal:
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.TextReveal,
                        Delay = baseDelay,
                        Duration = 0.65f,
                        Ease = EaseType.Linear,
                        ValueMode = UIValueMode.Absolute,
                        FromFloat = 0f,
                        ToFloat = 1f
                    });
                    break;

                case UIBuiltInPresetKind.NumberCounter:
                    clip.Tracks.Add(new UIAnimationTrack
                    {
                        Target = target,
                        Kind = UITrackKind.NumberCounter,
                        Delay = baseDelay,
                        Duration = 0.80f,
                        Ease = EaseType.OutCubic,
                        ValueMode = UIValueMode.Absolute,
                        FromFloat = 0f,
                        ToFloat = 1000f,
                        NumberFormat = "{0:N0}",
                        WholeNumbers = true
                    });
                    break;
            }
        }

        private static void AddSlideTracks(UIAnimationClip clip, GameObject target, float baseDelay, Vector3 offset)
        {
            clip.Tracks.Add(new UIAnimationTrack
            {
                Target = target,
                Kind = UITrackKind.CanvasGroupAlpha,
                Delay = baseDelay,
                Duration = 0.22f,
                Ease = EaseType.OutQuad,
                ValueMode = UIValueMode.Absolute,
                FromFloat = 0f,
                ToFloat = 1f
            });
            clip.Tracks.Add(new UIAnimationTrack
            {
                Target = target,
                Kind = UITrackKind.AnchoredPosition,
                Delay = baseDelay,
                Duration = 0.32f,
                Ease = EaseType.OutCubic,
                ValueMode = UIValueMode.RelativeFromCurrent,
                FromVector = offset,
                ToVector = Vector3.zero
            });
        }
    }
}
