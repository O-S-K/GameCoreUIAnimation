using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GameCore.UIAnimation.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;

namespace GameCore.UIAnimation.Tests
{
    public sealed class UIAnimationTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            UIAnimatorPreviewController.StopAndRestore();
            UIAnimatorPreviewController.SoloTrackIndex = -1;
            UIAnimatorPreviewController.PreviewSpeed = 1f;
            UIAnimatorPreviewController.LoopPreview = false;
            UIAnimatorPreviewController.KeepAliveAcrossSelection = false;
            UIAnimationRunner.GlobalSpeedMultiplier = 1f;
            UIAnimationRunner.ReducedMotion = false;
            UIAnimationRunner.StopAll(restoreInitial: false);

            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                    UnityEngine.Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
        }

        private GameObject CreateUIObject(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            _created.Add(go);
            return go;
        }

        [Test]
        public void AllEasingCurves_BoundaryValues_AreFiniteAndAccurate()
        {
            foreach (EaseType ease in Enum.GetValues(typeof(EaseType)))
            {
                if (ease == EaseType.CustomCurve) continue;

                float start = UIEase.Evaluate(ease, 0f);
                float mid = UIEase.Evaluate(ease, 0.5f);
                float end = UIEase.Evaluate(ease, 1f);

                Assert.IsFalse(float.IsNaN(start) || float.IsInfinity(start), $"{ease} start NaN/Inf");
                Assert.IsFalse(float.IsNaN(mid) || float.IsInfinity(mid), $"{ease} mid NaN/Inf");
                Assert.IsFalse(float.IsNaN(end) || float.IsInfinity(end), $"{ease} end NaN/Inf");
                Assert.AreEqual(0f, start, 0.0001f, $"{ease} at t=0");
                Assert.AreEqual(1f, end, 0.0001f, $"{ease} at t=1");
            }
        }

        [Test]
        public void SnapshotCaptureAndRestore_PreservesExactTransformAlphaColorAndText()
        {
            var go = CreateUIObject("PopupRoot");
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(42f, -18f);
            rt.sizeDelta = new Vector2(320f, 180f);
            rt.localScale = new Vector3(1.2f, 0.9f, 1f);
            rt.localEulerAngles = new Vector3(0f, 0f, 15f);

            var cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 0.85f;
            cg.interactable = true;
            cg.blocksRaycasts = true;

            var txt = go.AddComponent<Text>();
            txt.text = "Hello World";
            txt.color = new Color(0.2f, 0.4f, 0.8f, 0.9f);

            var clip = UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PopIn, "Show");
            clip.Tracks.Add(new UIAnimationTrack
            {
                Kind = UITrackKind.AnchoredPosition,
                ValueMode = UIValueMode.RelativeFromCurrent,
                FromVector = new Vector3(-100f, 0f, 0f),
                ToVector = Vector3.zero,
                Duration = 0.3f
            });
            clip.Tracks.Add(new UIAnimationTrack
            {
                Kind = UITrackKind.TextReveal,
                Duration = 0.3f,
                Ease = EaseType.Linear
            });

            var snap = new UIAnimationSnapshot();
            snap.Capture(go, clip, allowAddCanvasGroup: false);

            UIAnimationEvaluator.EvaluateClip(clip, snap, 0.05f, fireCallbacks: false);
            Assert.Greater(Mathf.Abs(0.85f - cg.alpha), 0.01f);
            Assert.AreNotEqual("Hello World", txt.text);

            snap.RestoreAll();

            Assert.AreEqual(new Vector2(42f, -18f), rt.anchoredPosition);
            Assert.AreEqual(new Vector2(320f, 180f), rt.sizeDelta);
            Assert.AreEqual(new Vector3(1.2f, 0.9f, 1f), rt.localScale);
            Assert.AreEqual(0.85f, cg.alpha, 0.0001f);
            Assert.AreEqual("Hello World", txt.text);
            Assert.AreEqual(new Color(0.2f, 0.4f, 0.8f, 0.9f), txt.color);
        }

        [Test]
        public void EditModePreviewController_ScrubAndStop_NeverLeavesDirtyValues()
        {
            var go = CreateUIObject("PreviewPanel");
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(10f, 20f);
            rt.localScale = Vector3.one;
            var cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 1f;

            var animator = go.AddComponent<UIAnimator>();
            animator.Clips.Clear();
            animator.Clips.Add(UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.SlideFromBottom, "Show"));

            UIAnimatorPreviewController.Scrub(animator, animator.Clips[0], 0.0f);
            Assert.IsTrue(UIAnimatorPreviewController.IsPreviewing(animator));
            Assert.AreEqual(-100f, rt.anchoredPosition.y, 0.01f);
            Assert.AreEqual(0f, cg.alpha, 0.01f);

            UIAnimatorPreviewController.Scrub(animator, animator.Clips[0], 0.32f);
            Assert.AreEqual(20f, rt.anchoredPosition.y, 0.01f);
            Assert.AreEqual(1f, cg.alpha, 0.01f);

            UIAnimatorPreviewController.Scrub(animator, animator.Clips[0], 0.1f);
            UIAnimatorPreviewController.StopAndRestore();

            Assert.IsFalse(UIAnimatorPreviewController.IsPreviewing(animator));
            Assert.AreEqual(new Vector2(10f, 20f), rt.anchoredPosition);
            Assert.AreEqual(Vector3.one, rt.localScale);
            Assert.AreEqual(1f, cg.alpha, 0.0001f);
        }

        [Test]
        public void ShakeAndPunch_AreDeterministicAtSameNormalizedTime()
        {
            var go = CreateUIObject("JuiceTarget");
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(50f, 50f);
            rt.localScale = Vector3.one;

            var clip = new UIAnimationClip { Name = "Juice" };
            UIAnimationBuiltInPresets.AddPresetTracks(clip, UIBuiltInPresetKind.PunchScale, null, 0f);
            UIAnimationBuiltInPresets.AddPresetTracks(clip, UIBuiltInPresetKind.Shake, null, 0f);

            var snap = new UIAnimationSnapshot();
            snap.Capture(go, clip, allowAddCanvasGroup: false);

            UIAnimationEvaluator.EvaluateClip(clip, snap, 0.12f, fireCallbacks: false);
            Vector2 posA = rt.anchoredPosition;
            Vector3 scaleA = rt.localScale;

            // Scrub elsewhere then return to exact same timestamp
            UIAnimationEvaluator.EvaluateClip(clip, snap, 0.25f, fireCallbacks: false);
            UIAnimationEvaluator.EvaluateClip(clip, snap, 0.12f, fireCallbacks: false);

            Assert.AreEqual(posA.x, rt.anchoredPosition.x, 0.0001f);
            Assert.AreEqual(posA.y, rt.anchoredPosition.y, 0.0001f);
            Assert.AreEqual(scaleA.x, rt.localScale.x, 0.0001f);

            // At end (t=1), both Punch and Shake cleanly settle to exact baseline
            UIAnimationEvaluator.EvaluateClip(clip, snap, clip.TotalDuration, fireCallbacks: false);
            Assert.AreEqual(new Vector2(50f, 50f), rt.anchoredPosition);
            Assert.AreEqual(Vector3.one, rt.localScale);
        }

        [Test]
        public void NumberCounter_FormatsPrefixSuffixAndValueAccurately()
        {
            var go = CreateUIObject("ScoreText");
            var txt = go.AddComponent<Text>();
            txt.text = "0";

            var clip = new UIAnimationClip { Name = "Count" };
            clip.Tracks.Add(new UIAnimationTrack
            {
                Kind = UITrackKind.NumberCounter,
                Duration = 1f,
                Ease = EaseType.Linear,
                FromFloat = 0f,
                ToFloat = 2500f,
                NumberFormat = "{0:N0}",
                NumberPrefix = "+",
                NumberSuffix = " pts",
                WholeNumbers = true
            });

            var snap = new UIAnimationSnapshot();
            snap.Capture(go, clip, allowAddCanvasGroup: false);

            UIAnimationEvaluator.EvaluateClip(clip, snap, 0.5f, fireCallbacks: false);
            Assert.AreEqual("+1,250 pts", txt.text);

            UIAnimationEvaluator.EvaluateClip(clip, snap, 1f, fireCallbacks: false);
            Assert.AreEqual("+2,500 pts", txt.text);
        }

        [Test]
        public void Runner_DeterministicTick_HandlesPlayPauseCompleteAndCallback()
        {
            var go = CreateUIObject("RunnerTarget");
            var rt = go.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;

            int callbackCount = 0;
            int completedCount = 0;

            var clip = new UIAnimationClip { Name = "TestClip", UseUnscaledTime = true };
            clip.Tracks.Add(new UIAnimationTrack
            {
                Kind = UITrackKind.LocalScale,
                Duration = 0.4f,
                Ease = EaseType.Linear,
                ValueMode = UIValueMode.Absolute,
                FromVector = Vector3.zero,
                ToVector = Vector3.one * 2f
            });
            var cbTrack = new UIAnimationTrack
            {
                Kind = UITrackKind.CallbackEvent,
                Delay = 0.2f
            };
            cbTrack.OnTrigger.AddListener(() => callbackCount++);
            clip.Tracks.Add(cbTrack);
            clip.OnCompleted.AddListener(() => completedCount++);

            var handle = UIAnimationRunner.PlayClip(go, clip);
            Assert.IsTrue(handle.IsAlive);
            Assert.AreEqual(Vector3.zero, rt.localScale);

            UIAnimationRunner.Tick(0.1f, 0.1f);
            Assert.AreEqual(0.5f, rt.localScale.x, 0.01f);
            Assert.AreEqual(0, callbackCount);

            // Pause should freeze progress
            handle.Pause();
            UIAnimationRunner.Tick(0.5f, 0.5f);
            Assert.AreEqual(0.5f, rt.localScale.x, 0.01f);

            handle.Resume();
            UIAnimationRunner.Tick(0.15f, 0.15f);
            Assert.AreEqual(1, callbackCount);

            // Finish
            UIAnimationRunner.Tick(0.2f, 0.2f);
            Assert.IsFalse(handle.IsAlive);
            Assert.AreEqual(2f, rt.localScale.x, 0.001f);
            Assert.AreEqual(1, completedCount);
            Assert.AreEqual(0, UIAnimationRunner.ActiveCount);
        }

        [Test]
        public void All14BuiltInPresets_AndStaggerChildren_BuildValidTimelines()
        {
            foreach (UIBuiltInPresetKind preset in Enum.GetValues(typeof(UIBuiltInPresetKind)))
            {
                var clip = UIAnimationBuiltInPresets.CreatePreset(preset);
                Assert.IsNotNull(clip);
                Assert.Greater(clip.Tracks.Count, 0, $"{preset} must generate tracks");
                Assert.Greater(clip.TotalDuration, 0f, $"{preset} must have positive duration");
            }

            var container = CreateUIObject("Grid");
            CreateUIObject("Item_0", container.transform);
            CreateUIObject("Item_1", container.transform);
            CreateUIObject("Item_2", container.transform);

            var staggerClip = new UIAnimationClip { Name = "Show" };
            int count = UIAnimationBuiltInPresets.ApplyStaggerToChildren(
                staggerClip,
                container.transform,
                UIBuiltInPresetKind.PopIn,
                staggerStep: 0.05f,
                baseDelay: 0.1f);

            Assert.AreEqual(3, count);
            Assert.AreEqual(6, staggerClip.Tracks.Count); // PopIn = 2 tracks per child
            Assert.AreEqual(0.10f, staggerClip.Tracks[0].Delay, 0.0001f);
            Assert.AreEqual(0.15f, staggerClip.Tracks[2].Delay, 0.0001f);
            Assert.AreEqual(0.20f, staggerClip.Tracks[4].Delay, 0.0001f);
        }

        [Test]
        public void PerformanceGuard_DetectsSizeDeltaAndLayoutGroupConflict()
        {
            var parent = CreateUIObject("VerticalStack");
            parent.AddComponent<VerticalLayoutGroup>();
            var child = CreateUIObject("RowItem", parent.transform);

            var scaleTrack = new UIAnimationTrack { Kind = UITrackKind.LocalScale, Target = child };
            Assert.AreEqual(UIPerfRating.Optimal, scaleTrack.EvaluatePerformanceRisk(parent, out _));

            var sizeTrack = new UIAnimationTrack { Kind = UITrackKind.SizeDelta, Target = child };
            Assert.AreEqual(UIPerfRating.LayoutRebuildRisk, sizeTrack.EvaluatePerformanceRisk(parent, out _));

            var moveInLayout = new UIAnimationTrack { Kind = UITrackKind.AnchoredPosition, Target = child };
            Assert.AreEqual(UIPerfRating.LayoutRebuildRisk, moveInLayout.EvaluatePerformanceRisk(parent, out _));

            // Adding LayoutElement.ignoreLayout clears the conflict
            var le = child.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            Assert.AreEqual(UIPerfRating.Optimal, moveInLayout.EvaluatePerformanceRisk(parent, out _));
        }

        [Test]
        public void UIAnimationTransition_IntegratesWithUIAnimatorAndFallsBackCleanly()
        {
            var go = CreateUIObject("AnimatedPopup");
            go.AddComponent<CanvasGroup>();
            var animator = go.AddComponent<UIAnimator>();
            animator.Clips.Clear();
            animator.Clips.Add(UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PopIn, "Show"));

            var transition = new UIAnimationTransition(reverseShowWhenHideMissing: true, fallbackFadeDuration: 0f);
            var showTask = transition.PlayShowAsync(go, default);
            Assert.AreEqual(1, UIAnimationRunner.ActiveCount);

            UIAnimationRunner.Tick(1f, 1f);
            Assert.AreEqual(0, UIAnimationRunner.ActiveCount);
            Assert.AreEqual(UniTaskStatus.Succeeded, showTask.Status);

            // Missing "Hide" clip reverses "Show" automatically
            var hideTask = transition.PlayHideAsync(go, default);
            Assert.AreEqual(1, UIAnimationRunner.ActiveCount);
            UIAnimationRunner.Tick(1f, 1f);
            Assert.AreEqual(UniTaskStatus.Succeeded, hideTask.Status);
        }

        [Test]
        public void Runner_WarmPath_AllocatesZeroManagedBytesDuringPlayback()
        {
            var go = CreateUIObject("ZeroGcPanel");
            go.AddComponent<CanvasGroup>();

            var clip = UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PopIn, "Show");

            // Warm up pools & JIT
            for (int w = 0; w < 3; w++)
            {
                UIAnimationRunner.PlayClip(go, clip);
                UIAnimationRunner.Tick(0.15f, 0.15f);
                UIAnimationRunner.Tick(0.25f, 0.25f);
            }

            // Unity's GC.Alloc recorder (main thread only): exact, unlike GC.GetTotalMemory deltas which pick up
            // other threads and Editor noise. Covers PlayClip (snapshot capture: the Editor's GetComponent "fake null"
            // used to allocate 4 objects per play here) and every Tick.
            Assert.That(() =>
            {
                for (int i = 0; i < 50; i++)
                {
                    UIAnimationRunner.PlayClip(go, clip);
                    UIAnimationRunner.Tick(0.10f, 0.10f);
                    UIAnimationRunner.Tick(0.10f, 0.10f);
                    UIAnimationRunner.Tick(0.20f, 0.20f);
                }
            }, UnityEngine.TestTools.Constraints.Is.Not.AllocatingGCMemory(), "Warm PlayClip + Tick must not allocate.");

            Assert.AreEqual(0, UIAnimationRunner.ActiveCount);
        }

        [Test]
        public void UIAnimator_RepeatedShowHideCycles_NeverDriftScaleOrPosition()
        {
            var go = CreateUIObject("CachedPopup");
            var panel = CreateUIObject("Panel", go.transform);
            var panelRt = panel.GetComponent<RectTransform>();
            panelRt.anchoredPosition = new Vector2(15f, 25f);
            panelRt.localScale = Vector3.one;
            go.AddComponent<CanvasGroup>();

            var anim = go.AddComponent<UIAnimator>();
            anim.Clips.Clear();

            var show = new UIAnimationClip { Name = "Show", ManageCanvasGroupInteraction = true, InteractableAtEnd = true };
            show.Tracks.Add(new UIAnimationTrack { Target = panel, Kind = UITrackKind.LocalScale, ValueMode = UIValueMode.RelativeFromCurrent, FromVector = new Vector3(0.75f, 0.75f, 1f), ToVector = Vector3.one, Duration = 0.2f });
            show.Tracks.Add(new UIAnimationTrack { Target = panel, Kind = UITrackKind.AnchoredPosition, ValueMode = UIValueMode.RelativeFromCurrent, FromVector = new Vector3(0f, -100f, 0f), ToVector = Vector3.zero, Duration = 0.2f });

            var hide = new UIAnimationClip { Name = "Hide", ManageCanvasGroupInteraction = true, InteractableAtEnd = false };
            hide.Tracks.Add(new UIAnimationTrack { Target = panel, Kind = UITrackKind.LocalScale, ValueMode = UIValueMode.RelativeFromCurrent, FromVector = Vector3.one, ToVector = new Vector3(0.8f, 0.8f, 1f), Duration = 0.2f });
            hide.Tracks.Add(new UIAnimationTrack { Target = panel, Kind = UITrackKind.AnchoredPosition, ValueMode = UIValueMode.RelativeFromCurrent, FromVector = Vector3.zero, ToVector = new Vector3(0f, -60f, 0f), Duration = 0.2f });

            anim.Clips.Add(show);
            anim.Clips.Add(hide);

            for (int cycle = 0; cycle < 10; cycle++)
            {
                anim.Play("Show");
                UIAnimationRunner.Tick(0.5f, 0.5f);
                Assert.AreEqual(1f, panelRt.localScale.x, 0.0001f, $"Cycle {cycle} Show scale drifted!");
                Assert.AreEqual(25f, panelRt.anchoredPosition.y, 0.01f, $"Cycle {cycle} Show pos drifted!");

                anim.Play("Hide");
                UIAnimationRunner.Tick(0.5f, 0.5f);
                Assert.AreEqual(0.8f, panelRt.localScale.x, 0.0001f, $"Cycle {cycle} Hide scale drifted!");
                Assert.AreEqual(-35f, panelRt.anchoredPosition.y, 0.01f, $"Cycle {cycle} Hide pos drifted!");
            }
        }

        [Test]
        public void SpringPhysics_UnderDampedOvershootsAndSettlesAtOne()
        {
            float start = UIEase.Evaluate(EaseType.Spring, 0f, springFrequency: 14f, springDamping: 0.4f);
            float end = UIEase.Evaluate(EaseType.Spring, 1f, springFrequency: 14f, springDamping: 0.4f);
            Assert.AreEqual(0f, start, 0.0001f);
            Assert.AreEqual(1f, end, 0.0001f);

            float maxPeak = 0f;
            for (int i = 1; i < 40; i++)
            {
                float t = i / 40f;
                float v = UIEase.Evaluate(EaseType.Spring, t, springFrequency: 14f, springDamping: 0.35f);
                Assert.IsFalse(float.IsNaN(v) || float.IsInfinity(v));
                if (v > maxPeak) maxPeak = v;
            }
            Assert.Greater(maxPeak, 1.05f, "Under-damped spring should organically overshoot 1.0.");
        }

        [Test]
        public void CreateMirroredClip_InvertsDelaysSwapsValuesAndMirrorsEases()
        {
            var show = new UIAnimationClip { Name = "Show" };
            show.Tracks.Add(new UIAnimationTrack
            {
                Kind = UITrackKind.CanvasGroupAlpha,
                Delay = 0f,
                Duration = 0.2f,
                Ease = EaseType.OutQuad,
                FromFloat = 0f,
                ToFloat = 1f
            });
            show.Tracks.Add(new UIAnimationTrack
            {
                Kind = UITrackKind.LocalScale,
                Delay = 0.2f,
                Duration = 0.3f,
                Ease = EaseType.OutBack,
                FromVector = new Vector3(0.7f, 0.7f, 1f),
                ToVector = Vector3.one
            });

            var hide = show.CreateMirroredClip("Hide", durationScale: 0.5f, interactableAtEnd: false);
            Assert.AreEqual("Hide", hide.Name);
            Assert.IsFalse(hide.InteractableAtEnd);
            Assert.AreEqual(2, hide.Tracks.Count);

            // Track 1 (ended at 0.5s in Show) should now start FIRST at 0.0s in Hide
            Assert.AreEqual(0f, hide.Tracks[1].Delay, 0.01f);
            Assert.AreEqual(EaseType.InBack, hide.Tracks[1].Ease);
            Assert.AreEqual(Vector3.one, hide.Tracks[1].FromVector);
            Assert.AreEqual(new Vector3(0.7f, 0.7f, 1f), hide.Tracks[1].ToVector);

            // Track 0 (ended at 0.2s in Show, 0.3s before end) should start at 0.3 * 0.5 = 0.15s
            Assert.AreEqual(0.15f, hide.Tracks[0].Delay, 0.01f);
            Assert.AreEqual(EaseType.InQuad, hide.Tracks[0].Ease);
            Assert.AreEqual(1f, hide.Tracks[0].FromFloat, 0.001f);
            Assert.AreEqual(0f, hide.Tracks[0].ToFloat, 0.001f);
        }

        [Test]
        public void AdditivePlayback_AndClipChaining_WorkSimultaneouslyWithoutKillingIdle()
        {
            var go = CreateUIObject("ChainedButton");
            go.AddComponent<CanvasGroup>();
            var anim = go.AddComponent<UIAnimator>();
            anim.Clips.Clear();

            var show = UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.FadeIn, "Show");
            show.NextClipOnComplete = "Idle";

            var idle = UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PulseLoop, "Idle");
            var punch = UIAnimationBuiltInPresets.CreatePreset(UIBuiltInPresetKind.PunchScale, "Punch");
            punch.StopOtherClips = false;

            anim.Clips.Add(show);
            anim.Clips.Add(idle);
            anim.Clips.Add(punch);

            anim.Play("Show");
            Assert.AreEqual(1, UIAnimationRunner.ActiveCount);

            // Finish Show -> automatically chains into infinite Idle!
            UIAnimationRunner.Tick(0.5f, 0.5f);
            Assert.AreEqual(1, UIAnimationRunner.ActiveCount, "Idle should have auto-chained on Show completion.");

            // Play additive Punch -> both Idle AND Punch run concurrently!
            anim.PlayAdditive("Punch");
            Assert.AreEqual(2, UIAnimationRunner.ActiveCount, "Additive Punch must not kill running Idle loop.");

            // Punch finishes while Idle stays alive
            UIAnimationRunner.Tick(0.4f, 0.4f);
            Assert.AreEqual(1, UIAnimationRunner.ActiveCount);
        }

        [Test]
        public void SetActiveTrack_AndSoloPreview_RestoreOriginalActiveStateCleanly()
        {
            var root = CreateUIObject("PopupWithSparkle");
            var sparkle = CreateUIObject("Sparkle", root.transform);
            sparkle.SetActive(false);

            var anim = root.AddComponent<UIAnimator>();
            anim.Clips.Clear();
            var show = new UIAnimationClip { Name = "Show" };
            show.Tracks.Add(new UIAnimationTrack { Kind = UITrackKind.LocalScale, Duration = 0.3f, FromVector = Vector3.zero, ToVector = Vector3.one, ValueMode = UIValueMode.Absolute });
            show.Tracks.Add(new UIAnimationTrack { Target = sparkle, Kind = UITrackKind.SetActive, Delay = 0.15f, SetActiveState = true, SetInitialInverseActive = true });
            anim.Clips.Add(show);

            // Scrub before delay -> sparkle remains inactive
            UIAnimatorPreviewController.Scrub(anim, show, 0.05f);
            Assert.IsFalse(sparkle.activeSelf);

            // Scrub past delay -> sparkle activates
            UIAnimatorPreviewController.Scrub(anim, show, 0.20f);
            Assert.IsTrue(sparkle.activeSelf);

            // Solo track 0 -> track 1 (SetActive) is isolated out so sparkle stays in baseline (false)
            UIAnimatorPreviewController.SoloTrackIndex = 0;
            UIAnimatorPreviewController.Scrub(anim, show, 0.20f);
            Assert.IsFalse(sparkle.activeSelf);

            // Stop & restore -> exact original state
            UIAnimatorPreviewController.StopAndRestore();
            Assert.IsFalse(sparkle.activeSelf);
            Assert.AreEqual(Vector3.one, root.transform.localScale);
        }

        [Test]
        public void SubAnimatorTrack_TriggersChildAndRestoresInEditModePreview()
        {
            var parent = CreateUIObject("ParentScreen");
            var child = CreateUIObject("ChildWidget", parent.transform);
            var childRt = child.GetComponent<RectTransform>();
            childRt.localScale = Vector3.one;

            var childAnim = child.AddComponent<UIAnimator>();
            childAnim.Clips.Clear();
            childAnim.Clips.Add(new UIAnimationClip
            {
                Name = "Show",
                Tracks =
                {
                    new UIAnimationTrack
                    {
                        Kind = UITrackKind.LocalScale,
                        ValueMode = UIValueMode.Absolute,
                        FromVector = Vector3.zero,
                        ToVector = Vector3.one * 2f,
                        Duration = 0.2f,
                        Ease = EaseType.Linear
                    }
                }
            });

            var parentAnim = parent.AddComponent<UIAnimator>();
            parentAnim.Clips.Clear();
            var parentShow = new UIAnimationClip { Name = "Show" };
            parentShow.Tracks.Add(new UIAnimationTrack
            {
                Kind = UITrackKind.SubAnimator,
                SubAnimator = childAnim,
                SubClipName = "Show",
                Delay = 0.1f,
                ApplyStartStateOnInit = true
            });
            parentAnim.Clips.Add(parentShow);

            Assert.AreEqual(0.3f, parentShow.TotalDuration, 0.001f);

            // EditMode scrub at 0.2s -> 0.1s into child's 0.2s clip -> scale = 1.0 (halfway from 0 to 2)
            UIAnimatorPreviewController.Scrub(parentAnim, parentShow, 0.2f);
            Assert.AreEqual(1f, childRt.localScale.x, 0.02f);

            // Stop & restore -> child returns to exact baseline scale 1.0
            UIAnimatorPreviewController.StopAndRestore();
            Assert.AreEqual(Vector3.one, childRt.localScale);
        }

        [Test]
        public void GlobalSpeedMultiplier_AcceleratesPlaybackDeterministically()
        {
            var go = CreateUIObject("SpeedTarget");
            var rt = go.GetComponent<RectTransform>();

            var clip = new UIAnimationClip { Name = "Scale" };
            clip.Tracks.Add(new UIAnimationTrack
            {
                Kind = UITrackKind.LocalScale,
                ValueMode = UIValueMode.Absolute,
                FromVector = Vector3.zero,
                ToVector = Vector3.one,
                Duration = 1f,
                Ease = EaseType.Linear
            });

            UIAnimationRunner.GlobalSpeedMultiplier = 2f;
            var handle = UIAnimationRunner.PlayClip(go, clip);
            UIAnimationRunner.Tick(0.25f, 0.25f);
            Assert.AreEqual(0.5f, rt.localScale.x, 0.01f);

            UIAnimationRunner.Tick(0.3f, 0.3f);
            Assert.IsFalse(handle.IsAlive);
            Assert.AreEqual(1f, rt.localScale.x, 0.001f);
        }

        [Test]
        public void LinkedPreset_UpdatesPropagateImmediatelyToAllLinkedAnimators()
        {
            var preset = ScriptableObject.CreateInstance<UIAnimationPresetSO>();
            preset.Clip = new UIAnimationClip { Name = "SharedShow" };
            preset.Clip.Tracks.Add(new UIAnimationTrack
            {
                Kind = UITrackKind.LocalScale,
                ValueMode = UIValueMode.Absolute,
                FromVector = Vector3.zero,
                ToVector = Vector3.one * 2f,
                Duration = 0.4f,
                Ease = EaseType.Linear
            });

            var goA = CreateUIObject("PopupA");
            var goB = CreateUIObject("PopupB");
            var animA = goA.AddComponent<UIAnimator>();
            var animB = goB.AddComponent<UIAnimator>();
            animA.Clips.Clear();
            animB.Clips.Clear();
            animA.Clips.Add(new UIAnimationClip { Name = "Show", LinkedPreset = preset });
            animB.Clips.Add(new UIAnimationClip { Name = "Show", LinkedPreset = preset });

            // Edit shared preset once -> both PopupA and PopupB reflect new duration & Retime!
            preset.Clip.Retime(0.5f);
            Assert.AreEqual(0.2f, animA.GetClip("Show").TotalDuration, 0.001f);
            Assert.AreEqual(0.2f, animB.GetClip("Show").TotalDuration, 0.001f);

            animA.Play("Show");
            animB.Play("Show");
            UIAnimationRunner.Tick(0.25f, 0.25f);
            Assert.AreEqual(2f, goA.transform.localScale.x, 0.001f);
            Assert.AreEqual(2f, goB.transform.localScale.x, 0.001f);

            UnityEngine.Object.DestroyImmediate(preset);
        }

        [Test]
        public void UIStaggerGroup_SupportsDirectionsAndCapsMaxTotalSpread()
        {
            var container = CreateUIObject("RewardList");
            for (int i = 0; i < 10; i++)
            {
                var item = CreateUIObject($"Item_{i}", container.transform);
                item.AddComponent<CanvasGroup>();
            }

            var group = container.AddComponent<UIStaggerGroup>();
            group.ShowPreset = UIBuiltInPresetKind.FadeIn;
            group.Direction = UIStaggerDirection.FromCenter;
            group.BaseDelay = 0.05f;
            group.StaggerStep = 0.2f; // 9 * 0.2 = 1.8s uncapped
            group.MaxTotalSpread = 0.45f; // capped to 0.05s per step!

            var clip = group.BuildRuntimeClip(UIBuiltInPresetKind.FadeIn);
            Assert.AreEqual(10, clip.Tracks.Count);

            // Center items (4 & 5) should start earliest, edge items (0 & 9) latest
            Assert.Less(clip.Tracks[4].Delay, clip.Tracks[0].Delay);
            Assert.AreEqual(clip.Tracks[0].Delay, clip.Tracks[9].Delay, 0.001f);

            // Max delay must stay within BaseDelay + MaxTotalSpread * 0.5 (since FromCenter max distance is half-width)
            float maxDelay = 0f;
            for (int i = 0; i < clip.Tracks.Count; i++)
                if (clip.Tracks[i].Delay > maxDelay) maxDelay = clip.Tracks[i].Delay;
            Assert.LessOrEqual(maxDelay, 0.05f + 0.45f + 0.001f);
        }

        [Test]
        public void UITabIndicator_AlignsAccuratelyToAssignedTabCenters()
        {
            var bar = CreateUIObject("TabBar");
            var barRt = bar.GetComponent<RectTransform>();
            barRt.sizeDelta = new Vector2(600f, 80f);

            var tab0 = CreateUIObject("Tab0", bar.transform).GetComponent<RectTransform>();
            tab0.anchoredPosition = new Vector2(-150f, 0f);
            tab0.sizeDelta = new Vector2(180f, 60f);

            var tab1 = CreateUIObject("Tab1", bar.transform).GetComponent<RectTransform>();
            tab1.anchoredPosition = new Vector2(150f, 0f);
            tab1.sizeDelta = new Vector2(180f, 60f);

            var indGo = CreateUIObject("Indicator", bar.transform);
            var indRt = indGo.GetComponent<RectTransform>();
            indRt.anchoredPosition = new Vector2(-150f, -34f);

            var indicator = indGo.AddComponent<UITabIndicator>();
            indicator.Tabs = new[] { tab0, tab1 };

            int selectedEventIdx = -1;
            indicator.OnTabSelected.AddListener(idx => selectedEventIdx = idx);

            indicator.SelectTab(1, instant: true);
            Assert.AreEqual(1, indicator.ActiveIndex);
            Assert.AreEqual(1, selectedEventIdx);
            Assert.AreEqual(150f, indRt.anchoredPosition.x, 0.1f);
            Assert.AreEqual(-34f, indRt.anchoredPosition.y, 0.1f); // Y preserved when AnimateY is false
        }

        [Test]
        public void ClipRetime_ScalesDelaysAndDurationsProportionally()
        {
            var clip = new UIAnimationClip { Name = "Test" };
            clip.Tracks.Add(new UIAnimationTrack { Kind = UITrackKind.LocalScale, Delay = 0.20f, Duration = 0.40f });
            clip.Tracks.Add(new UIAnimationTrack { Kind = UITrackKind.AudioSfx, Delay = 0.10f });

            clip.Retime(0.5f);
            Assert.AreEqual(0.10f, clip.Tracks[0].Delay, 0.001f);
            Assert.AreEqual(0.20f, clip.Tracks[0].Duration, 0.001f);
            Assert.AreEqual(0.05f, clip.Tracks[1].Delay, 0.001f);
        }
    }
}
