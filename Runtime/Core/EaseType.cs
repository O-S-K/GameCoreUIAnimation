using System;
using UnityEngine;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// 31 standard Robert Penner easing curves + Analytical Spring Physics + CustomCurve.
    /// Pure closed-form value math — zero GC allocations & 100% deterministic for EditMode scrub.
    /// </summary>
    public enum EaseType
    {
        Linear = 0,

        InSine = 1,
        OutSine = 2,
        InOutSine = 3,

        InQuad = 4,
        OutQuad = 5,
        InOutQuad = 6,

        InCubic = 7,
        OutCubic = 8,
        InOutCubic = 9,

        InQuart = 10,
        OutQuart = 11,
        InOutQuart = 12,

        InQuint = 13,
        OutQuint = 14,
        InOutQuint = 15,

        InExpo = 16,
        OutExpo = 17,
        InOutExpo = 18,

        InCirc = 19,
        OutCirc = 20,
        InOutCirc = 21,

        InBack = 22,
        OutBack = 23,
        InOutBack = 24,

        InElastic = 25,
        OutElastic = 26,
        InOutElastic = 27,

        InBounce = 28,
        OutBounce = 29,
        InOutBounce = 30,

        CustomCurve = 31,

        /// <summary>
        /// Closed-form analytical damped harmonic spring (iOS/AAA organic feel, 0 B GC, scrub-deterministic).
        /// </summary>
        Spring = 32
    }

    public static class UIEase
    {
        private const float Pi = 3.14159265358979323846f;
        private const float HalfPi = Pi * 0.5f;
        private const float BackC1 = 1.70158f;
        private const float BackC2 = BackC1 * 1.525f;
        private const float BackC3 = BackC1 + 1f;
        private const float ElasticC4 = (2f * Pi) / 3f;
        private const float ElasticC5 = (2f * Pi) / 4.5f;

        public static float Evaluate(
            EaseType ease,
            float t,
            AnimationCurve customCurve = null,
            float springFrequency = 12f,
            float springDamping = 0.55f)
        {
            if (t <= 0f)
            {
                if (ease == EaseType.CustomCurve && customCurve != null && customCurve.length > 0)
                    return customCurve.Evaluate(0f);
                return 0f;
            }
            if (t >= 1f)
            {
                if (ease == EaseType.CustomCurve && customCurve != null && customCurve.length > 0)
                    return customCurve.Evaluate(1f);
                return 1f;
            }

            switch (ease)
            {
                case EaseType.Linear:
                    return t;

                case EaseType.InSine:
                    return 1f - Mathf.Cos(t * HalfPi);
                case EaseType.OutSine:
                    return Mathf.Sin(t * HalfPi);
                case EaseType.InOutSine:
                    return -(Mathf.Cos(Pi * t) - 1f) * 0.5f;

                case EaseType.InQuad:
                    return t * t;
                case EaseType.OutQuad:
                    return 1f - (1f - t) * (1f - t);
                case EaseType.InOutQuad:
                    return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;

                case EaseType.InCubic:
                    return t * t * t;
                case EaseType.OutCubic:
                {
                    float inv = 1f - t;
                    return 1f - inv * inv * inv;
                }
                case EaseType.InOutCubic:
                    return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;

                case EaseType.InQuart:
                {
                    float t2 = t * t;
                    return t2 * t2;
                }
                case EaseType.OutQuart:
                {
                    float inv = 1f - t;
                    float inv2 = inv * inv;
                    return 1f - inv2 * inv2;
                }
                case EaseType.InOutQuart:
                    return t < 0.5f ? 8f * t * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 4f) * 0.5f;

                case EaseType.InQuint:
                {
                    float t2 = t * t;
                    return t2 * t2 * t;
                }
                case EaseType.OutQuint:
                {
                    float inv = 1f - t;
                    float inv2 = inv * inv;
                    return 1f - inv2 * inv2 * inv;
                }
                case EaseType.InOutQuint:
                    return t < 0.5f ? 16f * t * t * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 5f) * 0.5f;

                case EaseType.InExpo:
                    return Mathf.Pow(2f, 10f * t - 10f);
                case EaseType.OutExpo:
                    return 1f - Mathf.Pow(2f, -10f * t);
                case EaseType.InOutExpo:
                    return t < 0.5f
                        ? Mathf.Pow(2f, 20f * t - 10f) * 0.5f
                        : (2f - Mathf.Pow(2f, -20f * t + 10f)) * 0.5f;

                case EaseType.InCirc:
                    return 1f - Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
                case EaseType.OutCirc:
                {
                    float u = t - 1f;
                    return Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                }
                case EaseType.InOutCirc:
                    return t < 0.5f
                        ? (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - 4f * t * t))) * 0.5f
                        : (Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(-2f * t + 2f, 2f))) + 1f) * 0.5f;

                case EaseType.InBack:
                    return BackC3 * t * t * t - BackC1 * t * t;
                case EaseType.OutBack:
                {
                    float u = t - 1f;
                    return 1f + BackC3 * u * u * u + BackC1 * u * u;
                }
                case EaseType.InOutBack:
                    return t < 0.5f
                        ? (Mathf.Pow(2f * t, 2f) * ((BackC2 + 1f) * 2f * t - BackC2)) * 0.5f
                        : (Mathf.Pow(2f * t - 2f, 2f) * ((BackC2 + 1f) * (t * 2f - 2f) + BackC2) + 2f) * 0.5f;

                case EaseType.InElastic:
                    return -Mathf.Pow(2f, 10f * t - 10f) * Mathf.Sin((t * 10f - 10.75f) * ElasticC4);
                case EaseType.OutElastic:
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * ElasticC4) + 1f;
                case EaseType.InOutElastic:
                    return t < 0.5f
                        ? -(Mathf.Pow(2f, 20f * t - 10f) * Mathf.Sin((20f * t - 11.125f) * ElasticC5)) * 0.5f
                        : (Mathf.Pow(2f, -20f * t + 10f) * Mathf.Sin((20f * t - 11.125f) * ElasticC5)) * 0.5f + 1f;

                case EaseType.InBounce:
                    return 1f - OutBounceInternal(1f - t);
                case EaseType.OutBounce:
                    return OutBounceInternal(t);
                case EaseType.InOutBounce:
                    return t < 0.5f
                        ? (1f - OutBounceInternal(1f - 2f * t)) * 0.5f
                        : (1f + OutBounceInternal(2f * t - 1f)) * 0.5f;

                case EaseType.CustomCurve:
                    return customCurve != null && customCurve.length > 0 ? customCurve.Evaluate(t) : t;

                case EaseType.Spring:
                    return EvaluateSpringInternal(t, springFrequency, springDamping);

                default:
                    return t;
            }
        }

        /// <summary>
        /// Returns the symmetric mirror ease for auto-generating Hide clips from Show clips
        /// (e.g. OutBack -> InBack, OutCubic -> InCubic, Spring -> InBack).
        /// </summary>
        public static EaseType Mirror(EaseType ease)
        {
            switch (ease)
            {
                case EaseType.InSine: return EaseType.OutSine;
                case EaseType.OutSine: return EaseType.InSine;
                case EaseType.InQuad: return EaseType.OutQuad;
                case EaseType.OutQuad: return EaseType.InQuad;
                case EaseType.InCubic: return EaseType.OutCubic;
                case EaseType.OutCubic: return EaseType.InCubic;
                case EaseType.InQuart: return EaseType.OutQuart;
                case EaseType.OutQuart: return EaseType.InQuart;
                case EaseType.InQuint: return EaseType.OutQuint;
                case EaseType.OutQuint: return EaseType.InQuint;
                case EaseType.InExpo: return EaseType.OutExpo;
                case EaseType.OutExpo: return EaseType.InExpo;
                case EaseType.InCirc: return EaseType.OutCirc;
                case EaseType.OutCirc: return EaseType.InCirc;
                case EaseType.InBack: return EaseType.OutBack;
                case EaseType.OutBack: return EaseType.InBack;
                case EaseType.InElastic: return EaseType.OutElastic;
                case EaseType.OutElastic: return EaseType.InElastic;
                case EaseType.InBounce: return EaseType.OutBounce;
                case EaseType.OutBounce: return EaseType.InBounce;
                case EaseType.Spring: return EaseType.InBack;
                default: return ease;
            }
        }

        private static float EvaluateSpringInternal(float t, float frequency, float dampingRatio)
        {
            float omega = Mathf.Clamp(frequency, 2f, 36f);
            float zeta = Mathf.Clamp(dampingRatio, 0.08f, 1.5f);

            float raw;
            if (zeta < 0.999f)
            {
                // Under-damped spring: crisp organic overshoot
                float wd = omega * Mathf.Sqrt(1f - zeta * zeta);
                float env = Mathf.Exp(-zeta * omega * t);
                raw = 1f - env * (Mathf.Cos(wd * t) + (zeta * omega / wd) * Mathf.Sin(wd * t));
            }
            else if (zeta <= 1.001f)
            {
                // Critically damped spring: fastest settle with 0 overshoot
                float env = Mathf.Exp(-omega * t);
                raw = 1f - env * (1f + omega * t);
            }
            else
            {
                // Over-damped spring
                float s = Mathf.Sqrt(zeta * zeta - 1f);
                float r1 = -omega * (zeta - s);
                float r2 = -omega * (zeta + s);
                float c1 = r2 / (r2 - r1);
                float c2 = -r1 / (r2 - r1);
                raw = 1f - (c1 * Mathf.Exp(r1 * t) + c2 * Mathf.Exp(r2 * t));
            }

            // Smooth end-window blend over last 8% so spring always lands cleanly at exact 1.0 at t=1
            if (t > 0.92f)
            {
                float blend = (t - 0.92f) / 0.08f;
                blend = blend * blend * (3f - 2f * blend);
                raw = Mathf.LerpUnclamped(raw, 1f, blend);
            }
            return raw;
        }

        private static float OutBounceInternal(float x)
        {
            const float n1 = 7.5625f;
            const float d1 = 2.75f;

            if (x < 1f / d1)
                return n1 * x * x;
            if (x < 2f / d1)
            {
                x -= 1.5f / d1;
                return n1 * x * x + 0.75f;
            }
            if (x < 2.5f / d1)
            {
                x -= 2.25f / d1;
                return n1 * x * x + 0.9375f;
            }

            x -= 2.625f / d1;
            return n1 * x * x + 0.984375f;
        }
    }
}
