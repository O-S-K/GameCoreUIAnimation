using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Zero-GC central struct-based playback engine for all UI animations.
    /// - Single MonoBehaviour runner ticks a dense array of ActivePlayback structs.
    /// - 0% CPU when idle (ActiveCount == 0).
    /// - Pools UIAnimationSnapshot & AutoResetUniTaskCompletionSource for 0 B GC on warm paths.
    /// - Supports both clip timelines and single-track fluent UITween calls.
    /// </summary>
    public sealed class UIAnimationRunner : MonoBehaviour
    {
        private struct ActivePlayback
        {
            public bool Active;
            public uint Generation;
            public bool Paused;
            public bool Reverse;
            public bool UseUnscaledTime;
            public bool StopWhenOwnerDisabled;
            public GameObject Owner;
            public UIAnimationClip Clip;
            public UIAnimationSnapshot Snapshot;
            public float Elapsed;
            public float Duration;
            public float Speed;
            public UILoopMode LoopMode;
            public int RemainingLoops; // -1 = infinite
            public bool PingPongBackward;
            public bool IsPooledInlineClip;
            public AutoResetUniTaskCompletionSource Waiter;
        }

        private static UIAnimationRunner _instance;
        private static ActivePlayback[] _slots = new ActivePlayback[64];
        private static int _activeCount;
        private static int _highWaterSlot;
        private static uint _nextGeneration = 1;
        private static readonly Stack<UIAnimationSnapshot> SnapshotPool = new Stack<UIAnimationSnapshot>(32);
        private static readonly Stack<UIAnimationClip> InlineClipPool = new Stack<UIAnimationClip>(16);

        public static int ActiveCount => _activeCount;

        /// <summary>
        /// Global speed multiplier for all UI animations (e.g. 2.0 for Fast UI setting, 0.25 for QA slow-mo).
        /// </summary>
        public static float GlobalSpeedMultiplier { get; set; } = 1f;

        /// <summary>
        /// Accessibility Reduced Motion mode: mutes Shake/Punch and speeds up transitions smoothly.
        /// </summary>
        public static bool ReducedMotion { get; set; } = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _slots = new ActivePlayback[64];
            _activeCount = 0;
            _highWaterSlot = 0;
            _nextGeneration = 1;
            GlobalSpeedMultiplier = 1f;
            ReducedMotion = false;
            SnapshotPool.Clear();
            InlineClipPool.Clear();
        }

        private static void EnsureInstance()
        {
            if (_instance != null) return;
            if (!Application.isPlaying) return;

            var go = new GameObject("[GameCore] UIAnimationRunner");
            go.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<UIAnimationRunner>();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                StopAll();
                _instance = null;
            }
        }

        private void Update()
        {
            if (_activeCount == 0) return;
            Tick(Time.deltaTime, Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Deterministic manual tick entry point (also used by EditMode unit tests).
        /// </summary>
        public static void Tick(float scaledDeltaTime, float unscaledDeltaTime)
        {
            if (_activeCount == 0) return;

            int limit = Math.Min(_highWaterSlot + 1, _slots.Length);
            for (int i = 0; i < limit; i++)
            {
                if (!_slots[i].Active) continue;
                ref var slot = ref _slots[i];

                if (slot.Owner == null || (slot.StopWhenOwnerDisabled && !slot.Owner.activeInHierarchy))
                {
                    ReleaseSlot(i, restoreInitial: false, completeWaiter: true, invokeCompleted: false);
                    continue;
                }

                if (slot.Paused) continue;

                float globalSpeed = Mathf.Max(0.01f, GlobalSpeedMultiplier) * (ReducedMotion ? 2.5f : 1f);
                float dt = (slot.UseUnscaledTime ? unscaledDeltaTime : scaledDeltaTime) * slot.Speed * globalSpeed;
                if (dt < 0f) dt = 0f;

                slot.Elapsed += dt;

                float duration = slot.Duration;
                if (duration <= 0.00001f)
                {
                    float evalTime = slot.Reverse ? 0f : 0f;
                    UIAnimationEvaluator.EvaluateClip(slot.Clip, slot.Snapshot, evalTime, fireCallbacks: true);
                    FinishClipInteraction(ref slot);
                    ReleaseSlot(i, restoreInitial: false, completeWaiter: true, invokeCompleted: true);
                    continue;
                }

                if (slot.Elapsed < duration)
                {
                    float evalTime = ComputeEvaluationTime(ref slot);
                    UIAnimationEvaluator.EvaluateClip(slot.Clip, slot.Snapshot, evalTime, fireCallbacks: true);
                }
                else
                {
                    // Reached end of cycle
                    bool shouldLoop = slot.LoopMode != UILoopMode.None && (slot.RemainingLoops < 0 || slot.RemainingLoops > 0);
                    if (shouldLoop)
                    {
                        if (slot.RemainingLoops > 0) slot.RemainingLoops--;
                        slot.Elapsed %= duration;
                        if (slot.LoopMode == UILoopMode.PingPong)
                            slot.PingPongBackward = !slot.PingPongBackward;
                        slot.Snapshot.ResetCallbackFlags();

                        float evalTime = ComputeEvaluationTime(ref slot);
                        UIAnimationEvaluator.EvaluateClip(slot.Clip, slot.Snapshot, evalTime, fireCallbacks: true);
                    }
                    else
                    {
                        slot.Elapsed = duration;
                        float evalTime = ComputeEvaluationTime(ref slot);
                        UIAnimationEvaluator.EvaluateClip(slot.Clip, slot.Snapshot, evalTime, fireCallbacks: true);
                        FinishClipInteraction(ref slot);
                        ReleaseSlot(i, restoreInitial: false, completeWaiter: true, invokeCompleted: true);
                    }
                }
            }
        }

        public static UIAnimationHandle PlayClip(
            GameObject owner,
            UIAnimationClip clip,
            bool reverse = false,
            float speed = 1f,
            bool stopExistingForOwner = true,
            bool stopWhenOwnerDisabled = true,
            UIAnimationSnapshot baselineSource = null)
        {
            if (owner == null || clip == null) return UIAnimationHandle.Invalid;
            EnsureInstance();

            if (stopExistingForOwner)
                StopAllForOwner(owner, restoreInitial: false);
            else
                StopClipForOwner(owner, clip, restoreInitial: false);

            int slotIdx = AllocateSlot();
            uint gen = ++_nextGeneration;
            if (gen == 0) gen = ++_nextGeneration;

            UIAnimationSnapshot snapshot = RentSnapshot();
            snapshot.Capture(owner, clip, allowAddCanvasGroup: Application.isPlaying, baselineSource: baselineSource);

            ref var slot = ref _slots[slotIdx];
            slot.Active = true;
            slot.Generation = gen;
            slot.Paused = false;
            slot.Reverse = reverse;
            slot.UseUnscaledTime = clip.UseUnscaledTime;
            slot.StopWhenOwnerDisabled = stopWhenOwnerDisabled;
            slot.Owner = owner;
            slot.Clip = clip;
            slot.Snapshot = snapshot;
            slot.Elapsed = 0f;
            slot.Duration = clip.TotalDuration;
            slot.Speed = Mathf.Max(0.01f, speed * Mathf.Max(0.05f, clip.PlaybackSpeed));
            slot.LoopMode = clip.LoopMode;
            slot.RemainingLoops = clip.LoopMode == UILoopMode.None ? 0 : clip.LoopCount;
            slot.PingPongBackward = false;
            slot.IsPooledInlineClip = false;
            slot.Waiter = null;

            _activeCount++;

            BeginClipInteraction(ref slot);
            if (!reverse)
                UIAnimationEvaluator.ApplyInitialState(clip, snapshot);
            else
                UIAnimationEvaluator.EvaluateClip(clip, snapshot, slot.Duration, fireCallbacks: false);

            clip.OnStarted?.Invoke();

            if (slot.Duration <= 0.00001f)
            {
                UIAnimationEvaluator.EvaluateClip(clip, snapshot, 0f, fireCallbacks: true);
                FinishClipInteraction(ref slot);
                ReleaseSlot(slotIdx, restoreInitial: false, completeWaiter: true, invokeCompleted: true);
                return UIAnimationHandle.Invalid;
            }

            return new UIAnimationHandle(slotIdx, gen);
        }

        /// <summary>
        /// Internal fast path for single-track fluent UITween calls with zero clip allocation on warm paths.
        /// </summary>
        internal static UIAnimationHandle PlayInlineTrack(
            GameObject owner,
            UIAnimationTrack templateTrack,
            bool useUnscaledTime = true,
            bool stopExistingForOwner = false)
        {
            if (owner == null || templateTrack == null) return UIAnimationHandle.Invalid;
            EnsureInstance();

            if (stopExistingForOwner)
                StopAllForOwner(owner, restoreInitial: false);

            UIAnimationClip clip = RentInlineClip();
            clip.Name = "__inline__";
            clip.LoopMode = UILoopMode.None;
            clip.LoopCount = 0;
            clip.UseUnscaledTime = useUnscaledTime;
            clip.ManageCanvasGroupInteraction = false;

            if (clip.Tracks.Count == 0)
                clip.Tracks.Add(new UIAnimationTrack());

            CopyTrackValues(templateTrack, clip.Tracks[0]);

            int slotIdx = AllocateSlot();
            uint gen = ++_nextGeneration;
            if (gen == 0) gen = ++_nextGeneration;

            UIAnimationSnapshot snapshot = RentSnapshot();
            snapshot.CaptureSingleTarget(owner, allowAddCanvasGroup: Application.isPlaying, kind: templateTrack.Kind);

            ref var slot = ref _slots[slotIdx];
            slot.Active = true;
            slot.Generation = gen;
            slot.Paused = false;
            slot.Reverse = false;
            slot.UseUnscaledTime = useUnscaledTime;
            slot.StopWhenOwnerDisabled = true;
            slot.Owner = owner;
            slot.Clip = clip;
            slot.Snapshot = snapshot;
            slot.Elapsed = 0f;
            slot.Duration = clip.Tracks[0].EndTime;
            slot.Speed = 1f;
            slot.LoopMode = UILoopMode.None;
            slot.RemainingLoops = 0;
            slot.PingPongBackward = false;
            slot.IsPooledInlineClip = true;
            slot.Waiter = null;

            _activeCount++;

            UIAnimationEvaluator.ApplyInitialState(clip, snapshot);

            if (slot.Duration <= 0.00001f)
            {
                UIAnimationEvaluator.EvaluateClip(clip, snapshot, 0f, fireCallbacks: false);
                ReleaseSlot(slotIdx, restoreInitial: false, completeWaiter: true, invokeCompleted: false);
                return UIAnimationHandle.Invalid;
            }

            return new UIAnimationHandle(slotIdx, gen);
        }

        public static bool IsHandleAlive(UIAnimationHandle handle)
        {
            if (handle.SlotIndex < 0 || handle.SlotIndex >= _slots.Length) return false;
            ref var slot = ref _slots[handle.SlotIndex];
            return slot.Active && slot.Generation == handle.Generation;
        }

        public static void SetPaused(UIAnimationHandle handle, bool paused)
        {
            if (!IsHandleAlive(handle)) return;
            _slots[handle.SlotIndex].Paused = paused;
        }

        public static void StopHandle(UIAnimationHandle handle, bool restoreInitial = false)
        {
            if (!IsHandleAlive(handle)) return;
            ReleaseSlot(handle.SlotIndex, restoreInitial, completeWaiter: true, invokeCompleted: false);
        }

        public static void CompleteHandle(UIAnimationHandle handle)
        {
            if (!IsHandleAlive(handle)) return;
            ref var slot = ref _slots[handle.SlotIndex];
            slot.Elapsed = slot.Duration;
            slot.RemainingLoops = 0;
            float evalTime = ComputeEvaluationTime(ref slot);
            UIAnimationEvaluator.EvaluateClip(slot.Clip, slot.Snapshot, evalTime, fireCallbacks: true);
            FinishClipInteraction(ref slot);
            ReleaseSlot(handle.SlotIndex, restoreInitial: false, completeWaiter: true, invokeCompleted: true);
        }

        public static void StopAllForOwner(GameObject owner, bool restoreInitial = false)
        {
            if (owner == null || _activeCount == 0) return;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Active && _slots[i].Owner == owner)
                    ReleaseSlot(i, restoreInitial, completeWaiter: true, invokeCompleted: false);
            }
        }

        public static void StopClipForOwner(GameObject owner, UIAnimationClip clip, bool restoreInitial = false)
        {
            if (owner == null || clip == null || _activeCount == 0) return;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Active && _slots[i].Owner == owner && _slots[i].Clip == clip)
                    ReleaseSlot(i, restoreInitial, completeWaiter: true, invokeCompleted: false);
            }
        }

        public static void StopAll(bool restoreInitial = false)
        {
            if (_activeCount == 0) return;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Active)
                    ReleaseSlot(i, restoreInitial, completeWaiter: true, invokeCompleted: false);
            }
        }

        public static async UniTask WaitForHandleAsync(UIAnimationHandle handle, CancellationToken ct = default)
        {
            if (!IsHandleAlive(handle)) return;
            if (ct.IsCancellationRequested)
            {
                StopHandle(handle);
                ct.ThrowIfCancellationRequested();
            }

            if (_slots[handle.SlotIndex].Waiter == null)
                _slots[handle.SlotIndex].Waiter = AutoResetUniTaskCompletionSource.Create();

            var task = _slots[handle.SlotIndex].Waiter.Task;
            if (!ct.CanBeCanceled)
            {
                await task;
                return;
            }

            using (ct.Register(static state =>
            {
                var h = (UIAnimationHandle)state;
                if (IsHandleAlive(h))
                    StopHandle(h);
            }, handle))
            {
                await task;
                ct.ThrowIfCancellationRequested();
            }
        }

        private static float ComputeEvaluationTime(ref ActivePlayback slot)
        {
            bool backward = slot.Reverse ^ slot.PingPongBackward;
            return backward ? Mathf.Max(0f, slot.Duration - slot.Elapsed) : Mathf.Min(slot.Duration, slot.Elapsed);
        }

        private static void BeginClipInteraction(ref ActivePlayback slot)
        {
            if (slot.Clip == null || !slot.Clip.ManageCanvasGroupInteraction || slot.Snapshot == null || slot.Snapshot.TargetCount == 0)
                return;
            ref var ownerState = ref slot.Snapshot.GetTarget(0);
            if (ownerState.HasCanvasGroup && ownerState.CanvasGroup != null)
            {
                ownerState.CanvasGroup.interactable = false;
                ownerState.CanvasGroup.blocksRaycasts = false;
            }
        }

        private static void FinishClipInteraction(ref ActivePlayback slot)
        {
            if (slot.Clip == null || !slot.Clip.ManageCanvasGroupInteraction || slot.Snapshot == null || slot.Snapshot.TargetCount == 0)
                return;
            ref var ownerState = ref slot.Snapshot.GetTarget(0);
            if (ownerState.HasCanvasGroup && ownerState.CanvasGroup != null)
            {
                bool enable = slot.Reverse ? !slot.Clip.InteractableAtEnd : slot.Clip.InteractableAtEnd;
                ownerState.CanvasGroup.interactable = enable;
                ownerState.CanvasGroup.blocksRaycasts = enable;
            }
        }

        private static void ReleaseSlot(int index, bool restoreInitial, bool completeWaiter, bool invokeCompleted)
        {
            ref var slot = ref _slots[index];
            if (!slot.Active) return;

            var owner = slot.Owner;
            var clip = slot.Clip;
            var snapshot = slot.Snapshot;
            var waiter = slot.Waiter;
            bool wasInline = slot.IsPooledInlineClip;
            bool wasReverse = slot.Reverse;

            slot.Active = false;
            slot.Owner = null;
            slot.Clip = null;
            slot.Snapshot = null;
            slot.Waiter = null;
            slot.IsPooledInlineClip = false;
            _activeCount = Mathf.Max(0, _activeCount - 1);
            if (_activeCount == 0)
            {
                _highWaterSlot = 0;
            }
            else if (index == _highWaterSlot)
            {
                while (_highWaterSlot > 0 && !_slots[_highWaterSlot].Active)
                    _highWaterSlot--;
            }

            if (restoreInitial && snapshot != null)
                snapshot.RestoreAll();

            if (snapshot != null)
                ReturnSnapshot(snapshot);

            if (wasInline && clip != null)
                ReturnInlineClip(clip);

            if (invokeCompleted && !wasInline && clip != null)
            {
                clip.OnCompleted?.Invoke();

                // Automatic Clip Chaining (e.g. "Show" -> "Idle") when playing forward
                if (!wasReverse && !string.IsNullOrEmpty(clip.NextClipOnComplete) && owner != null && owner.activeInHierarchy)
                {
                    if (owner.TryGetComponent<UIAnimator>(out var anim) && anim.HasClip(clip.NextClipOnComplete))
                    {
                        anim.Play(clip.NextClipOnComplete);
                    }
                }
            }

            if (completeWaiter && waiter != null)
                waiter.TrySetResult();
        }

        private static int AllocateSlot()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].Active)
                {
                    if (i > _highWaterSlot) _highWaterSlot = i;
                    return i;
                }
            }

            int oldLen = _slots.Length;
            Array.Resize(ref _slots, oldLen * 2);
            if (oldLen > _highWaterSlot) _highWaterSlot = oldLen;
            return oldLen;
        }

        private static UIAnimationSnapshot RentSnapshot()
        {
            return SnapshotPool.Count > 0 ? SnapshotPool.Pop() : new UIAnimationSnapshot();
        }

        private static void ReturnSnapshot(UIAnimationSnapshot snapshot)
        {
            snapshot.Clear();
            if (SnapshotPool.Count < 64)
                SnapshotPool.Push(snapshot);
        }

        private static UIAnimationClip RentInlineClip()
        {
            return InlineClipPool.Count > 0 ? InlineClipPool.Pop() : new UIAnimationClip();
        }

        private static void ReturnInlineClip(UIAnimationClip clip)
        {
            if (InlineClipPool.Count < 32)
                InlineClipPool.Push(clip);
        }

        private static void CopyTrackValues(UIAnimationTrack src, UIAnimationTrack dst)
        {
            dst.Enabled = true;
            dst.Target = null;
            dst.Kind = src.Kind;
            dst.Delay = src.Delay;
            dst.Duration = src.Duration;
            dst.Ease = src.Ease;
            dst.CustomCurve = src.CustomCurve;
            dst.ValueMode = src.ValueMode;
            dst.ApplyStartStateOnInit = src.ApplyStartStateOnInit;
            dst.FromVector = src.FromVector;
            dst.ToVector = src.ToVector;
            dst.FromFloat = src.FromFloat;
            dst.ToFloat = src.ToFloat;
            dst.FromColor = src.FromColor;
            dst.ToColor = src.ToColor;
            dst.PunchStrength = src.PunchStrength;
            dst.Vibrato = src.Vibrato;
            dst.Elasticity = src.Elasticity;
            dst.ShakeStrength = src.ShakeStrength;
            dst.ShakeFrequency = src.ShakeFrequency;
            dst.ShakeAxes = src.ShakeAxes;
            dst.NumberFormat = src.NumberFormat;
            dst.NumberPrefix = src.NumberPrefix;
            dst.NumberSuffix = src.NumberSuffix;
            dst.WholeNumbers = src.WholeNumbers;
        }
    }
}
