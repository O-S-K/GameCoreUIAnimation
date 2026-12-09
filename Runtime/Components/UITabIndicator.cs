using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Zero-GC animated Tab Bar underline / pill highlight indicator.
    /// Smoothly glides across any tab buttons using Analytical Spring or standard easing via UIAnimationRunner.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("GameCore/UI Animation/UI Tab Indicator")]
    public sealed class UITabIndicator : MonoBehaviour
    {
        [Header("Tabs")]
        [SerializeField] private RectTransform[] _tabs = Array.Empty<RectTransform>();
        [SerializeField] private int _initialTabIndex = 0;
        [Tooltip("Automatically binds Button.onClick on each assigned Tab so zero glue code is needed.")]
        [SerializeField] private bool _autoBindButtonClicks = true;

        [Header("Motion")]
        [SerializeField] private bool _animateX = true;
        [SerializeField] private bool _animateY = false;
        [SerializeField] private Vector2 _positionOffset = Vector2.zero;
        [Tooltip("Optional: match target tab width using sizeDelta (only enable if indicator is not inside a LayoutGroup).")]
        [SerializeField] private bool _matchWidth = false;
        [SerializeField] private float _widthPadding = 0f;

        [Header("Easing")]
        [SerializeField, Min(0.02f)] private float _duration = 0.28f;
        [SerializeField] private EaseType _ease = EaseType.Spring;
        [SerializeField, Range(2f, 36f)] private float _springFrequency = 14f;
        [SerializeField, Range(0.08f, 1.5f)] private float _springDamping = 0.62f;
        [SerializeField] private bool _useUnscaledTime = true;

        [Header("Events")]
        [SerializeField] private UnityEvent<int> _onTabSelected = new UnityEvent<int>();

        private RectTransform _selfRect;
        private int _activeIndex = -1;
        private UIAnimationHandle _handle;
        private readonly UIAnimationClip _slideClip = new UIAnimationClip { Name = "__TabIndicator__" };
        private readonly UIAnimationTrack _moveTrack = new UIAnimationTrack { Kind = UITrackKind.AnchoredPosition, ValueMode = UIValueMode.FromCurrentToTarget };
        private readonly UIAnimationTrack _sizeTrack = new UIAnimationTrack { Kind = UITrackKind.SizeDelta, ValueMode = UIValueMode.FromCurrentToTarget };
        private bool _boundButtons;

        public int ActiveIndex => _activeIndex;
        public RectTransform[] Tabs { get => _tabs; set => _tabs = value ?? Array.Empty<RectTransform>(); }
        public UnityEvent<int> OnTabSelected => _onTabSelected;

        private void Awake()
        {
            _selfRect = (RectTransform)transform;
            BindTabButtonsIfNeeded();
        }

        private void Start()
        {
            if (_tabs != null && _tabs.Length > 0 && _activeIndex < 0)
            {
                SelectTab(Mathf.Clamp(_initialTabIndex, 0, _tabs.Length - 1), instant: true, invokeEvent: false);
            }
        }

        private void OnDisable()
        {
            if (_handle.IsAlive)
            {
                _handle.Stop(restoreInitialState: false);
                _handle = UIAnimationHandle.Invalid;
            }
        }

        public void SelectTab(int index, bool instant = false, bool invokeEvent = true)
        {
            if (_tabs == null || index < 0 || index >= _tabs.Length) return;
            _activeIndex = index;
            SelectTab(_tabs[index], instant);
            if (invokeEvent) _onTabSelected?.Invoke(index);
        }

        public void SelectTab(RectTransform targetTab, bool instant = false)
        {
            if (targetTab == null) return;
            if (_selfRect == null) _selfRect = (RectTransform)transform;

            Vector2 targetAnchored = ComputeTargetAnchoredPosition(targetTab);
            Vector2 targetSize = _selfRect.sizeDelta;
            if (_matchWidth)
                targetSize.x = Mathf.Max(8f, targetTab.rect.width + _widthPadding);

            if (instant || !Application.isPlaying)
            {
                _handle.Stop(restoreInitialState: false);
                _selfRect.anchoredPosition = targetAnchored;
                if (_matchWidth) _selfRect.sizeDelta = targetSize;
                return;
            }

            _slideClip.Tracks.Clear();
            _slideClip.UseUnscaledTime = _useUnscaledTime;
            _slideClip.LoopMode = UILoopMode.None;
            _slideClip.LoopCount = 0;

            _moveTrack.Enabled = true;
            _moveTrack.Duration = _duration;
            _moveTrack.Ease = _ease;
            _moveTrack.SpringFrequency = _springFrequency;
            _moveTrack.SpringDamping = _springDamping;
            _moveTrack.ToVector = new Vector3(targetAnchored.x, targetAnchored.y, 0f);
            _slideClip.Tracks.Add(_moveTrack);

            if (_matchWidth)
            {
                _sizeTrack.Enabled = true;
                _sizeTrack.Duration = _duration;
                _sizeTrack.Ease = _ease;
                _sizeTrack.SpringFrequency = _springFrequency;
                _sizeTrack.SpringDamping = _springDamping;
                _sizeTrack.ToVector = new Vector3(targetSize.x, targetSize.y, 0f);
                _slideClip.Tracks.Add(_sizeTrack);
            }

            _handle = UIAnimationRunner.PlayClip(gameObject, _slideClip, stopExistingForOwner: true, stopWhenOwnerDisabled: true);
        }

        public Vector2 ComputeTargetAnchoredPosition(RectTransform targetTab)
        {
            if (_selfRect == null) _selfRect = (RectTransform)transform;
            var parentRect = _selfRect.parent as RectTransform;

            Vector2 result = _selfRect.anchoredPosition;
            if (parentRect == null) return result;

            // Convert target tab's visual center into indicator's parent local space -> works even across nested LayoutGroups!
            Vector3 worldCenter = targetTab.TransformPoint(targetTab.rect.center);
            Vector3 localPoint = parentRect.InverseTransformPoint(worldCenter);

            // Offset by anchor center inside parentRect so anchoredPosition aligns regardless of indicator anchor preset
            Vector2 anchorCenter = (_selfRect.anchorMin + _selfRect.anchorMax) * 0.5f;
            Vector2 parentPivotOffset = new Vector2(
                (anchorCenter.x - parentRect.pivot.x) * parentRect.rect.width,
                (anchorCenter.y - parentRect.pivot.y) * parentRect.rect.height);

            Vector2 aligned = new Vector2(localPoint.x - parentPivotOffset.x, localPoint.y - parentPivotOffset.y) + _positionOffset;

            if (_animateX) result.x = aligned.x;
            if (_animateY) result.y = aligned.y;
            return result;
        }

        private void BindTabButtonsIfNeeded()
        {
            if (_boundButtons || !_autoBindButtonClicks || _tabs == null) return;
            _boundButtons = true;

            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i] == null) continue;
                var btn = _tabs[i].GetComponent<Button>();
                if (btn == null) continue;
                int capturedIdx = i;
                btn.onClick.AddListener(() => SelectTab(capturedIdx));
            }
        }
    }
}
