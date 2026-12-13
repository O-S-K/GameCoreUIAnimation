using System;
using System.Globalization;
using System.Text;
using GameCore;
using GameCore.Abstractions;
using UnityEngine;
using UnityEngine.UI;
#if GAMECORE_TMP_ENABLED
using TMPro;
#endif

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Cached component references and captured baseline transform/visual state for a single target GameObject.
    /// Shared identically by Runtime (UIAnimationRunner) and Editor (UIAnimatorPreviewController) for 100% WYSIWYG parity.
    /// </summary>
    /// <summary>
    /// GetComponent without the Editor allocation. In the Editor a missing component makes GetComponent return a
    /// "fake null" object: it is allocated on every call (garbage on every PlayClip) and it is not null for C#'s
    /// ?? and ?. operators. TryGetComponent never allocates and returns a real null.
    /// </summary>
    internal static class UIComponentLookup
    {
        public static T Find<T>(GameObject go) where T : Component => go != null && go.TryGetComponent(out T c) ? c : null;
    }

    public struct TargetBaseState
    {
        public GameObject Target;
        public RectTransform RectTransform;
        public Transform Transform;
        public CanvasGroup CanvasGroup;
        public Graphic Graphic;
        public Image Image;
        public Text LegacyText;
#if GAMECORE_TMP_ENABLED
        public TMP_Text TmpText;
#endif

        public bool HasRectTransform;
        public bool ActiveSelf;
        public Vector2 AnchoredPosition;
        public Vector2 SizeDelta;
        public Vector3 LocalPosition;
        public Vector3 LocalScale;
        public Vector3 LocalEulerAngles;

        public bool HasCanvasGroup;
        public float CanvasGroupAlpha;
        public bool CanvasGroupInteractable;
        public bool CanvasGroupBlocksRaycasts;

        public bool HasGraphic;
        public Color GraphicColor;
        public Material OriginalMaterial;
        public Material InstancedMaterial;
        public int MaterialFloatPropId;
        public float OriginalMaterialFloat;
        public bool HasCapturedMaterialFloat;

        public bool HasImage;
        public float ImageFillAmount;

        public bool HasLegacyText;
        public string LegacyTextValue;

#if GAMECORE_TMP_ENABLED
        public bool HasTmpText;
        public string TmpTextValue;
        public int TmpMaxVisibleCharacters;
#endif

        /// <summary>
        /// Zero-GetComponent fast capture tailored specifically to a single UITrackKind (used by UITween &amp; UIButtonJuice).
        /// Avoids 5x C++ GetComponent calls when animating pure Transform / RectTransform properties.
        /// </summary>
        public void CaptureForKind(GameObject go, UITrackKind kind, bool allowAddCanvasGroup)
        {
            this = default;
            Target = go;
            if (go == null) return;

            ActiveSelf = go.activeSelf;
            Transform = go.transform;
            RectTransform = go.transform as RectTransform;
            HasRectTransform = RectTransform != null;

            switch (kind)
            {
                case UITrackKind.AnchoredPosition:
                case UITrackKind.ShakePosition:
                    if (HasRectTransform) AnchoredPosition = RectTransform.anchoredPosition;
                    return;

                case UITrackKind.SizeDelta:
                    if (HasRectTransform) SizeDelta = RectTransform.sizeDelta;
                    return;

                case UITrackKind.LocalScale:
                case UITrackKind.PunchScale:
                    LocalScale = Transform.localScale;
                    return;

                case UITrackKind.LocalPosition:
                    LocalPosition = Transform.localPosition;
                    return;

                case UITrackKind.LocalRotationZ:
                case UITrackKind.LocalRotationEuler:
                    LocalEulerAngles = Transform.localEulerAngles;
                    return;

                case UITrackKind.CanvasGroupAlpha:
                    CanvasGroup = UIComponentLookup.Find<CanvasGroup>(go);
                    if (CanvasGroup == null && allowAddCanvasGroup) CanvasGroup = go.AddComponent<CanvasGroup>();
                    HasCanvasGroup = CanvasGroup != null;
                    if (HasCanvasGroup)
                    {
                        CanvasGroupAlpha = CanvasGroup.alpha;
                        CanvasGroupInteractable = CanvasGroup.interactable;
                        CanvasGroupBlocksRaycasts = CanvasGroup.blocksRaycasts;
                    }
                    return;

                case UITrackKind.GraphicColor:
                case UITrackKind.GraphicAlpha:
                case UITrackKind.MaterialFloat:
                    Graphic = UIComponentLookup.Find<Graphic>(go);
                    HasGraphic = Graphic != null;
                    if (HasGraphic)
                    {
                        GraphicColor = Graphic.color;
                        OriginalMaterial = Graphic.material;
                    }
                    return;

                case UITrackKind.ImageFillAmount:
                    Image = UIComponentLookup.Find<Image>(go);
                    HasImage = Image != null;
                    if (HasImage) ImageFillAmount = Image.fillAmount;
                    return;

                default:
                    Capture(go, allowAddCanvasGroup, needsCanvasGroup: false);
                    return;
            }
        }

        public void Capture(GameObject go, bool allowAddCanvasGroup, bool needsCanvasGroup)
        {
            Target = go;
            if (go == null) return;

            ActiveSelf = go.activeSelf;
            Transform = go.transform;
            RectTransform = go.transform as RectTransform;
            HasRectTransform = RectTransform != null;

            LocalPosition = Transform.localPosition;
            LocalScale = Transform.localScale;
            LocalEulerAngles = Transform.localEulerAngles;

            if (HasRectTransform)
            {
                AnchoredPosition = RectTransform.anchoredPosition;
                SizeDelta = RectTransform.sizeDelta;
            }

            CanvasGroup = UIComponentLookup.Find<CanvasGroup>(go);
            if (CanvasGroup == null && allowAddCanvasGroup && needsCanvasGroup)
            {
                CanvasGroup = go.AddComponent<CanvasGroup>();
            }
            HasCanvasGroup = CanvasGroup != null;
            if (HasCanvasGroup)
            {
                CanvasGroupAlpha = CanvasGroup.alpha;
                CanvasGroupInteractable = CanvasGroup.interactable;
                CanvasGroupBlocksRaycasts = CanvasGroup.blocksRaycasts;
            }

            Graphic = UIComponentLookup.Find<Graphic>(go);
            HasGraphic = Graphic != null;
            if (HasGraphic)
            {
                GraphicColor = Graphic.color;
                OriginalMaterial = Graphic.material;
            }
            InstancedMaterial = null;
            MaterialFloatPropId = 0;
            OriginalMaterialFloat = 0f;
            HasCapturedMaterialFloat = false;

            Image = Graphic as Image ?? UIComponentLookup.Find<Image>(go);
            HasImage = Image != null;
            if (HasImage)
            {
                ImageFillAmount = Image.fillAmount;
            }

            LegacyText = Graphic as Text ?? UIComponentLookup.Find<Text>(go);
            HasLegacyText = LegacyText != null;
            if (HasLegacyText)
            {
                LegacyTextValue = LegacyText.text ?? string.Empty;
            }

#if GAMECORE_TMP_ENABLED
            TmpText = Graphic as TMP_Text ?? UIComponentLookup.Find<TMP_Text>(go);
            HasTmpText = TmpText != null;
            if (HasTmpText)
            {
                TmpTextValue = TmpText.text ?? string.Empty;
                TmpMaxVisibleCharacters = TmpText.maxVisibleCharacters;
            }
#endif
        }

        public void Restore()
        {
            if (Target == null) return;

            if (Target.activeSelf != ActiveSelf)
                Target.SetActive(ActiveSelf);

            if (HasRectTransform && RectTransform != null)
            {
                RectTransform.anchoredPosition = AnchoredPosition;
                RectTransform.sizeDelta = SizeDelta;
            }
            if (Transform != null)
            {
                Transform.localPosition = LocalPosition;
                Transform.localScale = LocalScale;
                Transform.localEulerAngles = LocalEulerAngles;
            }

            if (HasCanvasGroup && CanvasGroup != null)
            {
                CanvasGroup.alpha = CanvasGroupAlpha;
                CanvasGroup.interactable = CanvasGroupInteractable;
                CanvasGroup.blocksRaycasts = CanvasGroupBlocksRaycasts;
            }

            if (HasGraphic && Graphic != null)
            {
                Graphic.color = GraphicColor;
                if (HasCapturedMaterialFloat)
                {
                    if (InstancedMaterial != null)
                    {
                        Graphic.material = OriginalMaterial;
                        if (Application.isPlaying) UnityEngine.Object.Destroy(InstancedMaterial);
                        else UnityEngine.Object.DestroyImmediate(InstancedMaterial);
                        InstancedMaterial = null;
                    }
                    else if (OriginalMaterial != null && OriginalMaterial.HasProperty(MaterialFloatPropId))
                    {
                        OriginalMaterial.SetFloat(MaterialFloatPropId, OriginalMaterialFloat);
                    }
                    HasCapturedMaterialFloat = false;
                }
            }

            if (HasImage && Image != null)
            {
                Image.fillAmount = ImageFillAmount;
            }

            if (HasLegacyText && LegacyText != null)
            {
                LegacyText.text = LegacyTextValue;
            }

#if GAMECORE_TMP_ENABLED
            if (HasTmpText && TmpText != null)
            {
                TmpText.text = TmpTextValue;
                TmpText.maxVisibleCharacters = TmpMaxVisibleCharacters;
            }
#endif
        }
    }

    /// <summary>
    /// Pooled snapshot container holding unique TargetBaseState entries and track-to-target index map.
    /// Zero GC when reused via UIAnimationRunner's internal pool.
    /// </summary>
    public sealed class UIAnimationSnapshot
    {
        private TargetBaseState[] _targets = new TargetBaseState[4];
        private int _targetCount;

        private int[] _trackTargetIndices = new int[8];
        private int[] _trackLastCachedValue = new int[8];
        private bool[] _trackCallbackFired = new bool[8];
        private int _trackCount;

        public int TargetCount => _targetCount;

        public ref TargetBaseState GetTarget(int index) => ref _targets[index];

        public int GetTargetIndexForTrack(int trackIndex)
        {
            return trackIndex >= 0 && trackIndex < _trackCount ? _trackTargetIndices[trackIndex] : -1;
        }

        public bool TryGetCachedInt(int trackIndex, out int cached)
        {
            if (trackIndex >= 0 && trackIndex < _trackCount)
            {
                cached = _trackLastCachedValue[trackIndex];
                return true;
            }
            cached = int.MinValue;
            return false;
        }

        public void SetCachedInt(int trackIndex, int value)
        {
            if (trackIndex >= 0 && trackIndex < _trackCount)
                _trackLastCachedValue[trackIndex] = value;
        }

        public bool HasCallbackFired(int trackIndex)
        {
            return trackIndex >= 0 && trackIndex < _trackCount && _trackCallbackFired[trackIndex];
        }

        public void SetCallbackFired(int trackIndex, bool fired)
        {
            if (trackIndex >= 0 && trackIndex < _trackCount)
                _trackCallbackFired[trackIndex] = fired;
        }

        public void ResetCallbackFlags()
        {
            for (int i = 0; i < _trackCount; i++)
            {
                _trackCallbackFired[i] = false;
                _trackLastCachedValue[i] = int.MinValue;
            }
        }

        public void Capture(GameObject owner, UIAnimationClip clip, bool allowAddCanvasGroup, UIAnimationSnapshot baselineSource = null)
        {
            Clear();
            if (owner == null || clip == null || clip.Tracks == null) return;

            int count = clip.Tracks.Count;
            EnsureTrackCapacity(count);
            _trackCount = count;

            // Always capture owner at slot 0 if clip manages CanvasGroup interaction
            if (clip.ManageCanvasGroupInteraction)
            {
                FindOrAddTarget(owner, allowAddCanvasGroup, needsCanvasGroup: true, baselineSource);
            }

            for (int i = 0; i < count; i++)
            {
                _trackLastCachedValue[i] = int.MinValue;
                _trackCallbackFired[i] = false;

                var track = clip.Tracks[i];
                if (track == null || !track.Enabled)
                {
                    _trackTargetIndices[i] = -1;
                    continue;
                }

                GameObject resolved = track.ResolveTarget(owner);
                bool needsCg = track.Kind == UITrackKind.CanvasGroupAlpha;
                _trackTargetIndices[i] = FindOrAddTarget(resolved, allowAddCanvasGroup, needsCg, baselineSource);
            }
        }

        /// <summary>
        /// Captures pristine baseline transform/alpha/color state across ALL clips of a UIAnimator
        /// so repeated Show -> Hide -> Show cycles with HideAndCache never drift scale or position.
        /// </summary>
        public void CaptureAllClipsBaseline(GameObject owner, System.Collections.Generic.List<UIAnimationClip> clips, bool allowAddCanvasGroup)
        {
            Clear();
            if (owner == null) return;

            FindOrAddTarget(owner, allowAddCanvasGroup, needsCanvasGroup: false, baselineSource: null);
            if (clips == null) return;

            for (int c = 0; c < clips.Count; c++)
            {
                var rawClip = clips[c];
                if (rawClip == null) continue;
                var clip = rawClip.ResolveEffectiveClip();
                if (clip.ManageCanvasGroupInteraction)
                    FindOrAddTarget(owner, allowAddCanvasGroup, needsCanvasGroup: true, baselineSource: null);

                if (clip.Tracks == null) continue;
                for (int t = 0; t < clip.Tracks.Count; t++)
                {
                    var track = clip.Tracks[t];
                    if (track == null) continue;
                    GameObject resolved = track.ResolveTarget(owner);
                    bool needsCg = track.Kind == UITrackKind.CanvasGroupAlpha;
                    FindOrAddTarget(resolved, allowAddCanvasGroup, needsCg, baselineSource: null);
                }
            }
        }

        public bool TryCopyTargetState(GameObject go, out TargetBaseState state)
        {
            for (int i = 0; i < _targetCount; i++)
            {
                if (_targets[i].Target == go)
                {
                    state = _targets[i];
                    return true;
                }
            }
            state = default;
            return false;
        }

        public void CaptureSingleTarget(GameObject target, bool allowAddCanvasGroup, UITrackKind kind)
        {
            Clear();
            EnsureTrackCapacity(1);
            _trackCount = 1;
            _trackLastCachedValue[0] = int.MinValue;
            _trackCallbackFired[0] = false;
            if (target == null)
            {
                _trackTargetIndices[0] = -1;
                return;
            }

            if (_targets.Length == 0) _targets = new TargetBaseState[4];
            _targetCount = 1;
            _targets[0].CaptureForKind(target, kind, allowAddCanvasGroup);
            _trackTargetIndices[0] = 0;
        }

        public void RestoreAll()
        {
            for (int i = 0; i < _targetCount; i++)
            {
                _targets[i].Restore();
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _targetCount; i++)
                _targets[i] = default;
            _targetCount = 0;
            _trackCount = 0;
        }

        private int FindOrAddTarget(GameObject go, bool allowAddCanvasGroup, bool needsCanvasGroup, UIAnimationSnapshot baselineSource)
        {
            if (go == null) return -1;

            for (int i = 0; i < _targetCount; i++)
            {
                if (_targets[i].Target == go)
                {
                    if (allowAddCanvasGroup && needsCanvasGroup && !_targets[i].HasCanvasGroup)
                    {
                        var cg = UIComponentLookup.Find<CanvasGroup>(go) ?? go.AddComponent<CanvasGroup>();
                        _targets[i].CanvasGroup = cg;
                        _targets[i].HasCanvasGroup = cg != null;
                        if (cg != null)
                        {
                            _targets[i].CanvasGroupAlpha = cg.alpha;
                            _targets[i].CanvasGroupInteractable = cg.interactable;
                            _targets[i].CanvasGroupBlocksRaycasts = cg.blocksRaycasts;
                        }
                    }
                    return i;
                }
            }

            if (_targetCount >= _targets.Length)
            {
                int newLen = Math.Max(4, _targets.Length * 2);
                Array.Resize(ref _targets, newLen);
            }

            int idx = _targetCount++;
            if (baselineSource != null && baselineSource.TryCopyTargetState(go, out TargetBaseState baseState))
            {
                _targets[idx] = baseState;
                if (allowAddCanvasGroup && needsCanvasGroup && !_targets[idx].HasCanvasGroup)
                {
                    var cg = UIComponentLookup.Find<CanvasGroup>(go) ?? go.AddComponent<CanvasGroup>();
                    _targets[idx].CanvasGroup = cg;
                    _targets[idx].HasCanvasGroup = cg != null;
                    if (cg != null)
                    {
                        _targets[idx].CanvasGroupAlpha = cg.alpha;
                        _targets[idx].CanvasGroupInteractable = cg.interactable;
                        _targets[idx].CanvasGroupBlocksRaycasts = cg.blocksRaycasts;
                    }
                }
            }
            else
            {
                _targets[idx].Capture(go, allowAddCanvasGroup, needsCanvasGroup);
            }
            return idx;
        }

        private void EnsureTrackCapacity(int count)
        {
            if (count <= _trackTargetIndices.Length) return;
            int newLen = Math.Max(8, _trackTargetIndices.Length);
            while (newLen < count) newLen *= 2;
            Array.Resize(ref _trackTargetIndices, newLen);
            Array.Resize(ref _trackLastCachedValue, newLen);
            Array.Resize(ref _trackCallbackFired, newLen);
        }
    }

    /// <summary>
    /// Pure deterministic evaluator for UIAnimationClip & UIAnimationTrack.
    /// Used identically at Runtime and during EditMode Scrub Preview.
    /// </summary>
    public static class UIAnimationEvaluator
    {
        private static readonly StringBuilder SharedSb = new StringBuilder(64);

        public static void ApplyInitialState(UIAnimationClip clip, UIAnimationSnapshot snapshot, int soloTrackIndex = -1)
        {
            if (clip == null || snapshot == null || clip.Tracks == null) return;

            for (int i = 0; i < clip.Tracks.Count; i++)
            {
                if (soloTrackIndex >= 0 && i != soloTrackIndex) continue;
                var track = clip.Tracks[i];
                if (track == null || !track.Enabled) continue;

                if (track.Kind == UITrackKind.CallbackEvent || track.Kind == UITrackKind.AudioSfx || track.Kind == UITrackKind.SubAnimator)
                    continue;

                int targetIdx = snapshot.GetTargetIndexForTrack(i);
                if (targetIdx < 0) continue;

                if (track.Kind == UITrackKind.SetActive)
                {
                    if (track.SetInitialInverseActive && track.Delay > 0.0001f)
                    {
                        var go = snapshot.GetTarget(targetIdx).Target;
                        if (go != null && go.activeSelf != !track.SetActiveState)
                            go.SetActive(!track.SetActiveState);
                    }
                    continue;
                }

                if (!track.ApplyStartStateOnInit) continue;
                EvaluateTrack(track, i, ref snapshot.GetTarget(targetIdx), snapshot, normalizedTime: 0f, fireCallbacks: false);
            }
        }

        public static void EvaluateClip(
            UIAnimationClip clip,
            UIAnimationSnapshot snapshot,
            float clipTime,
            bool fireCallbacks,
            int soloTrackIndex = -1)
        {
            if (clip == null || snapshot == null || clip.Tracks == null) return;

            for (int i = 0; i < clip.Tracks.Count; i++)
            {
                if (soloTrackIndex >= 0 && i != soloTrackIndex) continue;
                var track = clip.Tracks[i];
                if (track == null || !track.Enabled) continue;

                if (track.Kind == UITrackKind.CallbackEvent)
                {
                    if (fireCallbacks && clipTime >= track.Delay && !snapshot.HasCallbackFired(i))
                    {
                        snapshot.SetCallbackFired(i, true);
                        track.OnTrigger?.Invoke();
                    }
                    continue;
                }

                if (track.Kind == UITrackKind.AudioSfx)
                {
                    if (fireCallbacks && clipTime >= track.Delay && !snapshot.HasCallbackFired(i))
                    {
                        snapshot.SetCallbackFired(i, true);
                        if (!string.IsNullOrEmpty(track.SfxKey) && Core.TryGet<IAudioService>(out var audio))
                            audio.Play(track.SfxKey);
                    }
                    continue;
                }

                if (track.Kind == UITrackKind.SubAnimator)
                {
                    if (fireCallbacks && clipTime >= track.Delay && !snapshot.HasCallbackFired(i))
                    {
                        snapshot.SetCallbackFired(i, true);
                        if (track.SubAnimator != null && track.SubAnimator.HasClip(track.SubClipName))
                            track.SubAnimator.Play(track.SubClipName, reverse: track.SubPlayReverse);
                    }
                    continue;
                }

                int targetIdx = snapshot.GetTargetIndexForTrack(i);
                if (targetIdx < 0) continue;

                if (track.Kind == UITrackKind.SetActive)
                {
                    var go = snapshot.GetTarget(targetIdx).Target;
                    if (go != null)
                    {
                        if (clipTime >= track.Delay)
                        {
                            if (go.activeSelf != track.SetActiveState)
                                go.SetActive(track.SetActiveState);
                        }
                        else if (track.SetInitialInverseActive)
                        {
                            if (go.activeSelf != !track.SetActiveState)
                                go.SetActive(!track.SetActiveState);
                        }
                    }
                    continue;
                }

                float localTime = clipTime - track.Delay;
                if (localTime < 0f)
                {
                    if (track.ApplyStartStateOnInit)
                    {
                        EvaluateTrack(track, i, ref snapshot.GetTarget(targetIdx), snapshot, 0f, fireCallbacks: false);
                    }
                    continue;
                }

                float t = track.Duration <= 0.00001f ? 1f : Mathf.Clamp01(localTime / track.Duration);
                EvaluateTrack(track, i, ref snapshot.GetTarget(targetIdx), snapshot, t, fireCallbacks);
            }
        }

        public static void EvaluateTrack(
            UIAnimationTrack track,
            int trackIndex,
            ref TargetBaseState state,
            UIAnimationSnapshot snapshot,
            float normalizedTime,
            bool fireCallbacks)
        {
            if (state.Target == null) return;

            float t = Mathf.Clamp01(normalizedTime);
            float eased = UIEase.Evaluate(track.Ease, t, track.CustomCurve, track.SpringFrequency, track.SpringDamping);

            switch (track.Kind)
            {
                case UITrackKind.AnchoredPosition:
                {
                    if (!state.HasRectTransform || state.RectTransform == null) return;
                    Vector2 from, to;
                    ResolveVector2(track, state.AnchoredPosition, out from, out to);
                    state.RectTransform.anchoredPosition = Vector2.LerpUnclamped(from, to, eased);
                    break;
                }

                case UITrackKind.LocalPosition:
                {
                    if (state.Transform == null) return;
                    Vector3 from, to;
                    ResolveVector3(track, state.LocalPosition, out from, out to);
                    state.Transform.localPosition = Vector3.LerpUnclamped(from, to, eased);
                    break;
                }

                case UITrackKind.LocalScale:
                {
                    if (state.Transform == null) return;
                    Vector3 from, to;
                    ResolveScaleVector3(track, state.LocalScale, out from, out to);
                    state.Transform.localScale = Vector3.LerpUnclamped(from, to, eased);
                    break;
                }

                case UITrackKind.LocalRotationZ:
                {
                    if (state.Transform == null) return;
                    float from, to;
                    ResolveFloat(track, state.LocalEulerAngles.z, out from, out to);
                    Vector3 euler = state.LocalEulerAngles;
                    euler.z = Mathf.LerpUnclamped(from, to, eased);
                    state.Transform.localEulerAngles = euler;
                    break;
                }

                case UITrackKind.LocalRotationEuler:
                {
                    if (state.Transform == null) return;
                    Vector3 from, to;
                    ResolveVector3(track, state.LocalEulerAngles, out from, out to);
                    state.Transform.localEulerAngles = Vector3.LerpUnclamped(from, to, eased);
                    break;
                }

                case UITrackKind.CanvasGroupAlpha:
                {
                    if (!state.HasCanvasGroup || state.CanvasGroup == null) return;
                    float from, to;
                    ResolveFloat(track, state.CanvasGroupAlpha, out from, out to);
                    state.CanvasGroup.alpha = Mathf.Clamp01(Mathf.LerpUnclamped(from, to, eased));
                    break;
                }

                case UITrackKind.GraphicColor:
                {
                    if (!state.HasGraphic || state.Graphic == null) return;
                    Color from = track.ValueMode == UIValueMode.FromCurrentToTarget ? state.GraphicColor : track.FromColor;
                    state.Graphic.color = Color.LerpUnclamped(from, track.ToColor, eased);
                    break;
                }

                case UITrackKind.GraphicAlpha:
                {
                    if (!state.HasGraphic || state.Graphic == null) return;
                    float from, to;
                    ResolveFloat(track, state.GraphicColor.a, out from, out to);
                    Color c = state.Graphic.color;
                    c.a = Mathf.Clamp01(Mathf.LerpUnclamped(from, to, eased));
                    state.Graphic.color = c;
                    break;
                }

                case UITrackKind.ImageFillAmount:
                {
                    if (!state.HasImage || state.Image == null) return;
                    float from, to;
                    ResolveFloat(track, state.ImageFillAmount, out from, out to);
                    state.Image.fillAmount = Mathf.Clamp01(Mathf.LerpUnclamped(from, to, eased));
                    break;
                }

                case UITrackKind.SizeDelta:
                {
                    if (!state.HasRectTransform || state.RectTransform == null) return;
                    Vector2 from, to;
                    ResolveVector2(track, state.SizeDelta, out from, out to);
                    state.RectTransform.sizeDelta = Vector2.LerpUnclamped(from, to, eased);
                    break;
                }

                case UITrackKind.PunchScale:
                {
                    if (state.Transform == null) return;
                    // Damped harmonic spring — deterministic at every t in [0, 1]
                    if (t <= 0f || t >= 1f || (Application.isPlaying && UIAnimationRunner.ReducedMotion))
                    {
                        state.Transform.localScale = state.LocalScale;
                        return;
                    }
                    float decay = Mathf.Pow(1f - t, 1.5f + (1f - track.Elasticity) * 1.5f);
                    float wave = Mathf.Sin(t * Mathf.PI * 2f * Mathf.Max(1, track.Vibrato));
                    float factor = wave * decay;
                    state.Transform.localScale = state.LocalScale + track.PunchStrength * factor;
                    break;
                }

                case UITrackKind.ShakePosition:
                {
                    if (!state.HasRectTransform || state.RectTransform == null) return;
                    if (t <= 0f || t >= 1f || (Application.isPlaying && UIAnimationRunner.ReducedMotion))
                    {
                        state.RectTransform.anchoredPosition = state.AnchoredPosition;
                        return;
                    }
                    // Deterministic multi-harmonic trauma wave (100% reproducible in EditMode scrub!)
                    float decay = (1f - t) * (1f - t);
                    float phase = t * Mathf.Max(1f, track.ShakeFrequency);
                    float ox = (Mathf.Sin(phase * 1.0f) + 0.5f * Mathf.Sin(phase * 2.37f + 1.1f)) * 0.66f;
                    float oy = (Mathf.Cos(phase * 1.31f + 0.7f) + 0.5f * Mathf.Sin(phase * 2.89f)) * 0.66f;
                    Vector2 offset = new Vector2(ox * track.ShakeAxes.x, oy * track.ShakeAxes.y) * (track.ShakeStrength * decay);
                    state.RectTransform.anchoredPosition = state.AnchoredPosition + offset;
                    break;
                }

                case UITrackKind.TextReveal:
                {
                    EvaluateTextReveal(trackIndex, ref state, snapshot, eased);
                    break;
                }

                case UITrackKind.NumberCounter:
                {
                    EvaluateNumberCounter(track, trackIndex, ref state, snapshot, eased);
                    break;
                }

                case UITrackKind.MaterialFloat:
                {
                    EvaluateMaterialFloat(track, ref state, eased);
                    break;
                }
            }
        }

        private static void EvaluateMaterialFloat(UIAnimationTrack track, ref TargetBaseState state, float eased)
        {
            if (!state.HasGraphic || state.Graphic == null || string.IsNullOrEmpty(track.MaterialPropertyName))
                return;

            Material mat;
            int propId;
            if (!state.HasCapturedMaterialFloat)
            {
                propId = Shader.PropertyToID(track.MaterialPropertyName);
                mat = state.OriginalMaterial;
                if (mat == null || !mat.HasProperty(propId)) return;

                state.MaterialFloatPropId = propId;
                state.OriginalMaterialFloat = mat.GetFloat(propId);
                if (track.InstantiateMaterial)
                {
                    state.InstancedMaterial = new Material(mat);
                    state.Graphic.material = state.InstancedMaterial;
                    mat = state.InstancedMaterial;
                }
                state.HasCapturedMaterialFloat = true;
            }
            else
            {
                propId = state.MaterialFloatPropId;
                mat = state.InstancedMaterial != null ? state.InstancedMaterial : state.OriginalMaterial;
                if (mat == null) return;
            }

            float from, to;
            ResolveFloat(track, state.OriginalMaterialFloat, out from, out to);
            mat.SetFloat(propId, Mathf.LerpUnclamped(from, to, eased));
        }

        private static void EvaluateTextReveal(int trackIndex, ref TargetBaseState state, UIAnimationSnapshot snapshot, float eased)
        {
            float clamped = Mathf.Clamp01(eased);
#if GAMECORE_TMP_ENABLED
            if (state.HasTmpText && state.TmpText != null)
            {
                int total = string.IsNullOrEmpty(state.TmpTextValue) ? 0 : state.TmpTextValue.Length;
                int visible = Mathf.RoundToInt(total * clamped);
                if (!snapshot.TryGetCachedInt(trackIndex, out int prev) || prev != visible)
                {
                    snapshot.SetCachedInt(trackIndex, visible);
                    // TMP maxVisibleCharacters is 0-GC (no string allocation!)
                    state.TmpText.maxVisibleCharacters = visible;
                }
                return;
            }
#endif
            if (state.HasLegacyText && state.LegacyText != null)
            {
                string full = state.LegacyTextValue ?? string.Empty;
                int visible = Mathf.Clamp(Mathf.RoundToInt(full.Length * clamped), 0, full.Length);
                if (!snapshot.TryGetCachedInt(trackIndex, out int prev) || prev != visible)
                {
                    snapshot.SetCachedInt(trackIndex, visible);
                    state.LegacyText.text = visible == full.Length ? full : full.Substring(0, visible);
                }
            }
        }

        private static void EvaluateNumberCounter(
            UIAnimationTrack track,
            int trackIndex,
            ref TargetBaseState state,
            UIAnimationSnapshot snapshot,
            float eased)
        {
            float value = Mathf.LerpUnclamped(track.FromFloat, track.ToFloat, eased);
            int cacheKey = track.WholeNumbers ? Mathf.RoundToInt(value) : Mathf.RoundToInt(value * 100f);

            if (snapshot.TryGetCachedInt(trackIndex, out int prev) && prev == cacheKey)
                return;

            snapshot.SetCachedInt(trackIndex, cacheKey);

            string formatted;
            if (string.IsNullOrEmpty(track.NumberFormat) || track.NumberFormat == "{0}")
            {
                SharedSb.Clear();
                if (!string.IsNullOrEmpty(track.NumberPrefix)) SharedSb.Append(track.NumberPrefix);
                if (track.WholeNumbers) SharedSb.Append(Mathf.RoundToInt(value));
                else SharedSb.Append(value.ToString("0.00", CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(track.NumberSuffix)) SharedSb.Append(track.NumberSuffix);
                formatted = SharedSb.ToString();
            }
            else
            {
                try
                {
                    string core = track.WholeNumbers
                        ? string.Format(CultureInfo.InvariantCulture, track.NumberFormat, Mathf.RoundToInt(value))
                        : string.Format(CultureInfo.InvariantCulture, track.NumberFormat, value);
                    if (string.IsNullOrEmpty(track.NumberPrefix) && string.IsNullOrEmpty(track.NumberSuffix))
                        formatted = core;
                    else
                    {
                        SharedSb.Clear();
                        SharedSb.Append(track.NumberPrefix).Append(core).Append(track.NumberSuffix);
                        formatted = SharedSb.ToString();
                    }
                }
                catch
                {
                    formatted = Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
                }
            }

#if GAMECORE_TMP_ENABLED
            if (state.HasTmpText && state.TmpText != null)
            {
                state.TmpText.text = formatted;
                return;
            }
#endif
            if (state.HasLegacyText && state.LegacyText != null)
            {
                state.LegacyText.text = formatted;
            }
        }

        private static void ResolveVector2(UIAnimationTrack track, Vector2 baseVal, out Vector2 from, out Vector2 to)
        {
            Vector2 f = new Vector2(track.FromVector.x, track.FromVector.y);
            Vector2 t = new Vector2(track.ToVector.x, track.ToVector.y);
            switch (track.ValueMode)
            {
                case UIValueMode.RelativeFromCurrent:
                    from = baseVal + f;
                    to = baseVal + t;
                    break;
                case UIValueMode.FromCurrentToTarget:
                    from = baseVal;
                    to = t;
                    break;
                default:
                    from = f;
                    to = t;
                    break;
            }
        }

        private static void ResolveVector3(UIAnimationTrack track, Vector3 baseVal, out Vector3 from, out Vector3 to)
        {
            switch (track.ValueMode)
            {
                case UIValueMode.RelativeFromCurrent:
                    from = baseVal + track.FromVector;
                    to = baseVal + track.ToVector;
                    break;
                case UIValueMode.FromCurrentToTarget:
                    from = baseVal;
                    to = track.ToVector;
                    break;
                default:
                    from = track.FromVector;
                    to = track.ToVector;
                    break;
            }
        }

        private static void ResolveScaleVector3(UIAnimationTrack track, Vector3 baseVal, out Vector3 from, out Vector3 to)
        {
            switch (track.ValueMode)
            {
                case UIValueMode.RelativeFromCurrent:
                    from = Vector3.Scale(baseVal, track.FromVector);
                    to = Vector3.Scale(baseVal, track.ToVector);
                    break;
                case UIValueMode.FromCurrentToTarget:
                    from = baseVal;
                    to = track.ToVector;
                    break;
                default:
                    from = track.FromVector;
                    to = track.ToVector;
                    break;
            }
        }

        private static void ResolveFloat(UIAnimationTrack track, float baseVal, out float from, out float to)
        {
            switch (track.ValueMode)
            {
                case UIValueMode.RelativeFromCurrent:
                    from = baseVal + track.FromFloat;
                    to = baseVal + track.ToFloat;
                    break;
                case UIValueMode.FromCurrentToTarget:
                    from = baseVal;
                    to = track.ToFloat;
                    break;
                default:
                    from = track.FromFloat;
                    to = track.ToFloat;
                    break;
            }
        }
    }
}
