using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Single animation track inside a UIAnimationClip.
    /// Can target the UIAnimator's own GameObject (Target == null) or any child/external GameObject.
    /// </summary>
    [Serializable]
    public sealed class UIAnimationTrack
    {
        public bool Enabled = true;
        public string Label = string.Empty;

        [Tooltip("Optional target GameObject. Leave empty to animate the UIAnimator's own GameObject.")]
        public GameObject Target;

        public UITrackKind Kind = UITrackKind.LocalScale;

        [Min(0f)]
        public float Delay = 0f;

        [Min(0f)]
        public float Duration = 0.28f;

        public EaseType Ease = EaseType.OutBack;
        public AnimationCurve CustomCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        // Analytical Spring physics parameters (used when Ease == EaseType.Spring)
        [Range(2f, 36f)]
        public float SpringFrequency = 12f;
        [Range(0.08f, 1.5f)]
        public float SpringDamping = 0.55f;

        public UIValueMode ValueMode = UIValueMode.Absolute;

        [Tooltip("Apply this track's start value immediately when the clip starts (t=0), even if Delay > 0.")]
        public bool ApplyStartStateOnInit = true;

        // Vector3 payload (AnchoredPosition, LocalPosition, LocalScale, LocalRotationEuler, SizeDelta)
        public Vector3 FromVector = Vector3.zero;
        public Vector3 ToVector = Vector3.one;

        // Float payload (CanvasGroupAlpha, GraphicAlpha, LocalRotationZ, ImageFillAmount, NumberCounter)
        public float FromFloat = 0f;
        public float ToFloat = 1f;

        // Color payload (GraphicColor)
        public Color FromColor = new Color(1f, 1f, 1f, 0f);
        public Color ToColor = Color.white;

        // PunchScale payload
        public Vector3 PunchStrength = new Vector3(0.2f, 0.2f, 0f);
        [Range(1, 12)]
        public int Vibrato = 3;
        [Range(0f, 1f)]
        public float Elasticity = 0.5f;

        // ShakePosition payload (deterministic harmonic oscillation for smooth EditMode scrub)
        public float ShakeStrength = 14f;
        public float ShakeFrequency = 28f;
        public Vector2 ShakeAxes = Vector2.one;

        // NumberCounter / TextReveal payload
        public string NumberFormat = "{0:N0}";
        public string NumberPrefix = string.Empty;
        public string NumberSuffix = string.Empty;
        public bool WholeNumbers = true;

        // CallbackEvent payload
        public UnityEvent OnTrigger = new UnityEvent();

        // AudioSfx payload (triggers Core.Audio.Play at Delay)
        public string SfxKey = string.Empty;

        // SubAnimator payload (triggers a child UIAnimator clip at Delay)
        public UIAnimator SubAnimator;
        public string SubClipName = "Show";
        public bool SubPlayReverse = false;

        // SetActive payload (toggles Target active state at Delay)
        public bool SetActiveState = true;
        public bool SetInitialInverseActive = true;

        // MaterialFloat payload (animates shader float on Graphic.materialForRendering / Graphic.material)
        public string MaterialPropertyName = "_Progress";
        public bool InstantiateMaterial = true;

        public bool IsInstantCue =>
            Kind == UITrackKind.CallbackEvent
            || Kind == UITrackKind.AudioSfx
            || Kind == UITrackKind.SetActive;

        public float EndTime
        {
            get
            {
                float d = Mathf.Max(0f, Delay);
                if (IsInstantCue) return d;
                if (Kind == UITrackKind.SubAnimator && SubAnimator != null)
                {
                    var subClip = SubAnimator.GetClip(SubClipName);
                    if (subClip != null) return d + Mathf.Max(0.05f, subClip.TotalDuration);
                }
                return d + Mathf.Max(0f, Duration);
            }
        }

        public GameObject ResolveTarget(GameObject owner) => Target != null ? Target : owner;

        public string GetDisplayLabel(GameObject owner)
        {
            if (!string.IsNullOrWhiteSpace(Label))
                return Label;

            string kindName = GetShortKindName(Kind);
            if (Target != null && Target != owner)
                return $"{Target.name} · {kindName}";
            return kindName;
        }

        public static string GetShortKindName(UITrackKind kind)
        {
            switch (kind)
            {
                case UITrackKind.AnchoredPosition: return "Move";
                case UITrackKind.LocalPosition: return "LocalPos";
                case UITrackKind.LocalScale: return "Scale";
                case UITrackKind.LocalRotationZ: return "Rotate Z";
                case UITrackKind.LocalRotationEuler: return "Rotate 3D";
                case UITrackKind.CanvasGroupAlpha: return "Fade";
                case UITrackKind.GraphicColor: return "Color";
                case UITrackKind.GraphicAlpha: return "Graphic Alpha";
                case UITrackKind.ImageFillAmount: return "Fill";
                case UITrackKind.SizeDelta: return "SizeDelta";
                case UITrackKind.PunchScale: return "Punch";
                case UITrackKind.ShakePosition: return "Shake";
                case UITrackKind.TextReveal: return "Text Reveal";
                case UITrackKind.NumberCounter: return "Counter";
                case UITrackKind.CallbackEvent: return "Callback";
                case UITrackKind.AudioSfx: return "SFX";
                case UITrackKind.SubAnimator: return "SubAnim";
                case UITrackKind.SetActive: return "SetActive";
                case UITrackKind.MaterialFloat: return "MatFloat";
                default: return kind.ToString();
            }
        }

        /// <summary>
        /// Evaluates uGUI performance impact of this track on mobile devices.
        /// Used by the Inspector Performance Guard.
        /// </summary>
        public UIPerfRating EvaluatePerformanceRisk(GameObject owner, out string reason)
        {
            GameObject targetGo = ResolveTarget(owner);

            if (Kind == UITrackKind.SizeDelta)
            {
                reason = "Animating SizeDelta forces uGUI Layout & Graphic rebuild every frame. Prefer LocalScale when possible.";
                return UIPerfRating.LayoutRebuildRisk;
            }

            if (targetGo != null && (Kind == UITrackKind.AnchoredPosition || Kind == UITrackKind.ShakePosition))
            {
                Transform parent = targetGo.transform.parent;
                if (parent != null)
                {
                    var layoutGroup = UIComponentLookup.Find<LayoutGroup>(parent.gameObject);
                    if (layoutGroup != null && layoutGroup.enabled)
                    {
                        var layoutElement = UIComponentLookup.Find<LayoutElement>(targetGo);
                        bool ignored = layoutElement != null && layoutElement.enabled && layoutElement.ignoreLayout;
                        if (!ignored)
                        {
                            reason = $"Parent '{parent.name}' has an active {layoutGroup.GetType().Name}, which fights AnchoredPosition or forces layout rebuilds. Animate a child container or enable LayoutElement.ignoreLayout.";
                            return UIPerfRating.LayoutRebuildRisk;
                        }
                    }
                }
            }

            if (Kind == UITrackKind.GraphicColor || Kind == UITrackKind.GraphicAlpha || Kind == UITrackKind.ImageFillAmount || Kind == UITrackKind.TextReveal || Kind == UITrackKind.NumberCounter)
            {
                bool hasOwnCanvas = targetGo != null && UIComponentLookup.Find<Canvas>(targetGo) != null;
                if (!hasOwnCanvas && (Kind == UITrackKind.NumberCounter || Kind == UITrackKind.TextReveal))
                {
                    reason = "Text mesh updates rebuild the owning Canvas batch. Isolate frequent counters on a sub-Canvas for best mobile FPS.";
                    return UIPerfRating.SubCanvasRecommended;
                }
                reason = "Graphic vertex update. Isolate on a sub-Canvas if many static siblings share this Canvas.";
                return UIPerfRating.SubCanvasRecommended;
            }

            reason = "Zero Layout Rebuild (GPU/Transform/CanvasGroup fast path).";
            return UIPerfRating.Optimal;
        }

        public UIAnimationTrack Clone()
        {
            var copy = new UIAnimationTrack
            {
                Enabled = Enabled,
                Label = Label,
                Target = Target,
                Kind = Kind,
                Delay = Delay,
                Duration = Duration,
                Ease = Ease,
                CustomCurve = CustomCurve != null ? new AnimationCurve(CustomCurve.keys) : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f),
                SpringFrequency = SpringFrequency,
                SpringDamping = SpringDamping,
                ValueMode = ValueMode,
                ApplyStartStateOnInit = ApplyStartStateOnInit,
                FromVector = FromVector,
                ToVector = ToVector,
                FromFloat = FromFloat,
                ToFloat = ToFloat,
                FromColor = FromColor,
                ToColor = ToColor,
                PunchStrength = PunchStrength,
                Vibrato = Vibrato,
                Elasticity = Elasticity,
                ShakeStrength = ShakeStrength,
                ShakeFrequency = ShakeFrequency,
                ShakeAxes = ShakeAxes,
                NumberFormat = NumberFormat,
                NumberPrefix = NumberPrefix,
                NumberSuffix = NumberSuffix,
                WholeNumbers = WholeNumbers,
                OnTrigger = new UnityEvent(),
                SfxKey = SfxKey,
                SubAnimator = SubAnimator,
                SubClipName = SubClipName,
                SubPlayReverse = SubPlayReverse,
                SetActiveState = SetActiveState,
                SetInitialInverseActive = SetInitialInverseActive,
                MaterialPropertyName = MaterialPropertyName,
                InstantiateMaterial = InstantiateMaterial
            };
            return copy;
        }
    }
}
