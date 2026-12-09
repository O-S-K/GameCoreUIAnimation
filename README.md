# GameCore UI Animation (`com.gamecore.uianimation`)

Standalone, zero-dependency, **0-GC struct-based UI animation & visual timeline package** for Unity 6 & `GameCoreFramework`.

## Key Features

- **Zero-GC Struct Engine (`UIAnimationRunner`)**:
  - Single central runner ticking a dense struct array with pooled `UIAnimationSnapshot` & `AutoResetUniTaskCompletionSource`.
  - **0% CPU when idle**; zero third-party plugin dependencies (no DOTween/PrimeTween required); 100% IL2CPP & Obfuz safe.
- **Visual Inspector Mini-Timeline (`UIAnimatorEditor`)**:
  - Color-coded horizontal track bars with **direct drag-to-shift `Delay`** and **right-edge drag-to-resize `Duration`**.
  - **Live EditMode Preview & Scrub** (`▶ Play`, `◀ Rev`, `⏸ Pause`, `⏹ Reset`, ruler scrub) with **100% safe auto-restore** on Reset, Deselect, Scene Save, Prefab Save/Close, Assembly Reload, or Play Mode entry.
- **Visual Easing Curve Picker**:
  - 31 Robert Penner easing functions rendered as live vector curves in a searchable 4-column picker + `CustomCurve`.
- **14 Built-in Presets & Stagger Children Wizard**:
  - `PopIn`, `PopOut`, `BounceIn`, `SlideFromLeft/Right/Top/Bottom`, `FadeIn`, `FadeOut`, `PunchScale`, `Shake`, `PulseLoop`, `TextReveal` (0-GC `TMP_Text.maxVisibleCharacters`), `NumberCounter`.
  - Reusable `UIAnimationPresetSO`, Copy/Paste Clip, and 1-click **Stagger Children** for grids/lists.
- **Inspector Performance Guard**:
  - Flags `SizeDelta` or `AnchoredPosition` conflicts inside active `LayoutGroup`s (`⚠ Layout Rebuild`) and recommends sub-`Canvas` isolation where appropriate.
- **Drop-in `GameCoreFramework` Integration**:
  - `UIAnimationTransition : IUITransition` plugs directly into `UIService` or `UIViewBase.CustomTransition`.
  - `UIButtonJuice` adds Hover / Press / Release / Punch + optional `Core.Audio` SFX to any `Button`.

## Quick Start

### 1. Plug into `GameCoreFramework` (`UIService`)
```csharp
var uiService = new UIService(
    scope,
    assets,
    catalog,
    rootConfig: UIRootConfig.PortraitOverlay,
    defaultTransition: new UIAnimationTransition());
```
Any `UIViewBase` prefab with a `UIAnimator` component will now automatically play its `"Show"` and `"Hide"` clips on `Core.UI.OpenAsync<T>()` / `Core.UI.CloseAsync<T>()`, while views without `UIAnimator` gracefully fall back to a smooth fade.

### 2. Trigger Named Clips in Code
```csharp
await _animator.PlayAsync("Show", ct);
_animator.Play("Shake");
```

### 3. Zero-GC Fluent One-Liners (`UITween`)
```csharp
UITween.PunchScale(scoreRect, amplitude: 0.2f, duration: 0.28f);
UITween.CountNumber(scoreTextObj, 0, 12500, duration: 0.8f, prefix: "+");
await UITween.Fade(canvasGroup, 1f, 0.25f).ToUniTask(ct);
```
