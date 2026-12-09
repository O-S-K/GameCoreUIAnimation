using GameCore;
using GameCore.Abstractions;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Drop-in EnhancedButton-style juicy feedback component.
    /// Zero-GC animations via UIAnimationRunner for Hover, Press, Release/Punch, and optional Core.Audio SFX.
    /// Always captures & restores base scale/color cleanly on OnDisable (pool-safe!).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("GameCore/UI Animation/UI Button Juice")]
    public sealed class UIButtonJuice : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerClickHandler
    {
        [Header("Target")]
        [Tooltip("Optional child transform to animate (defaults to this GameObject).")]
        [SerializeField] private RectTransform _targetRect;
        [SerializeField] private Graphic _colorTarget;
        [SerializeField] private Selectable _selectable;

        [Header("Hover")]
        [SerializeField] private bool _enableHover = true;
        [SerializeField] private float _hoverScale = 1.04f;
        [SerializeField] private float _hoverDuration = 0.12f;
        [SerializeField] private EaseType _hoverEase = EaseType.OutQuad;

        [Header("Press")]
        [SerializeField] private bool _enablePress = true;
        [SerializeField] private float _pressScale = 0.92f;
        [SerializeField] private float _pressDuration = 0.07f;
        [SerializeField] private EaseType _pressEase = EaseType.OutQuad;
        [SerializeField] private bool _tintOnPress = false;
        [SerializeField] private Color _pressTint = new Color(0.85f, 0.85f, 0.85f, 1f);

        [Header("Release & Click Punch")]
        [SerializeField] private float _releaseDuration = 0.16f;
        [SerializeField] private EaseType _releaseEase = EaseType.OutBack;
        [SerializeField] private bool _punchOnClick = false;
        [SerializeField] private float _punchAmplitude = 0.12f;
        [SerializeField] private float _punchDuration = 0.24f;

        [Header("Audio & Events (Optional)")]
        [Tooltip("Optional GameCore AudioService SFX key played on click if Core.Audio is active.")]
        [SerializeField] private string _clickSfxKey = string.Empty;
        [SerializeField] private string _hoverSfxKey = string.Empty;
        [SerializeField] private UnityEvent _onJuiceClick = new UnityEvent();

        private Vector3 _baseScale = Vector3.one;
        private Color _baseColor = Color.white;
        private bool _capturedBase;
        private bool _isHovered;
        private bool _isPressed;
        private UIAnimationHandle _scaleHandle;
        private UIAnimationHandle _colorHandle;

        private RectTransform ResolvedRect => _targetRect != null ? _targetRect : (transform as RectTransform);
        private bool IsInteractable => _selectable == null || _selectable.IsInteractable();

        private void Awake()
        {
            if (_selectable == null) _selectable = GetComponent<Selectable>();
            if (_colorTarget == null && _selectable != null) _colorTarget = _selectable.targetGraphic;
            CaptureBaseState();
        }

        private void OnEnable()
        {
            if (!_capturedBase) CaptureBaseState();
            _isHovered = false;
            _isPressed = false;
        }

        private void OnDisable()
        {
            StopHandles();
            RestoreBaseState();
            _isHovered = false;
            _isPressed = false;
        }

        public void CaptureBaseState()
        {
            var t = ResolvedRect != null ? (Transform)ResolvedRect : transform;
            _baseScale = t.localScale;
            if (_colorTarget != null) _baseColor = _colorTarget.color;
            _capturedBase = true;
        }

        public void ApplyStylePreset(float hoverScale, float pressScale, EaseType releaseEase, bool punchOnClick)
        {
            _hoverScale = hoverScale;
            _pressScale = pressScale;
            _releaseEase = releaseEase;
            _punchOnClick = punchOnClick;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            if (!IsInteractable || !_enableHover || _isPressed) return;

            AnimateScale(_baseScale * _hoverScale, _hoverDuration, _hoverEase);
            TryPlaySfx(_hoverSfxKey);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            if (_isPressed) return;

            AnimateScale(_baseScale, _releaseDuration, EaseType.OutQuad);
            if (_tintOnPress) AnimateColor(_baseColor, _releaseDuration);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractable) return;
            _isPressed = true;

            if (_enablePress)
                AnimateScale(_baseScale * _pressScale, _pressDuration, _pressEase);
            if (_tintOnPress)
                AnimateColor(_baseColor * _pressTint, _pressDuration);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_isPressed) return;
            _isPressed = false;

            if (_tintOnPress)
                AnimateColor(_baseColor, _releaseDuration);

            if (!IsInteractable)
            {
                AnimateScale(_baseScale, _releaseDuration, EaseType.OutQuad);
                return;
            }

            Vector3 targetScale = (_isHovered && _enableHover) ? _baseScale * _hoverScale : _baseScale;
            AnimateScale(targetScale, _releaseDuration, _releaseEase);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsInteractable) return;

            if (_punchOnClick)
            {
                _scaleHandle.Stop();
                var t = ResolvedRect != null ? (Transform)ResolvedRect : transform;
                t.localScale = (_isHovered && _enableHover) ? _baseScale * _hoverScale : _baseScale;
                _scaleHandle = UITween.PunchScale(t, _punchAmplitude, _punchDuration, vibrato: 3, elasticity: 0.5f);
            }

            TryPlaySfx(_clickSfxKey);
            _onJuiceClick?.Invoke();
        }

        private void AnimateScale(Vector3 targetScale, float duration, EaseType ease)
        {
            _scaleHandle.Stop();
            var t = ResolvedRect != null ? (Transform)ResolvedRect : transform;
            _scaleHandle = UITween.Scale(t, targetScale, duration, ease, unscaledTime: true, stopExisting: false);
        }

        private void AnimateColor(Color targetColor, float duration)
        {
            if (_colorTarget == null) return;
            _colorHandle.Stop();
            _colorHandle = UITween.Color(_colorTarget, targetColor, duration, EaseType.OutQuad, unscaledTime: true, stopExisting: false);
        }

        private void StopHandles()
        {
            _scaleHandle.Stop();
            _colorHandle.Stop();
            _scaleHandle = UIAnimationHandle.Invalid;
            _colorHandle = UIAnimationHandle.Invalid;
        }

        private void RestoreBaseState()
        {
            if (!_capturedBase) return;
            var t = ResolvedRect != null ? (Transform)ResolvedRect : transform;
            if (t != null) t.localScale = _baseScale;
            if (_colorTarget != null) _colorTarget.color = _baseColor;
        }

        private static void TryPlaySfx(string sfxKey)
        {
            if (string.IsNullOrEmpty(sfxKey)) return;
            if (Core.TryGet<IAudioService>(out var audio))
            {
                audio.Play(sfxKey);
            }
        }
    }
}
