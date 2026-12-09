# GameCore UI Animation Studio (`com.gamecore.uianimation` v2.0)

Standalone, zero-dependency, **0-GC struct-based UI animation & dockable Visual Timeline Studio** for Unity 6 & `GameCoreFramework`.

## What's Inside v2.0 MAX PRO

- **Zero-GC Struct Engine (`UIAnimationRunner`)**:
  - Dense struct playback array + pooled `UIAnimationSnapshot` & `AutoResetUniTaskCompletionSource` (0 B GC warm path, 0% CPU when idle, 100% IL2CPP & Obfuz safe).
  - **Pristine Authored Baseline**: repeated `HideAndCache` Show → Hide → Show cycles never accumulate scale or position drift.
  - **Multi-Layer Additive Playback & Clip Chaining**: `PlayAdditive(...)`, per-clip `StopOtherClips`, `NextClipOnComplete` (`Show → Idle` loop!), `PlaybackSpeed`, `UIAnimationRunner.GlobalSpeedMultiplier`, and `UIAnimationRunner.ReducedMotion`.
- **Analytical Spring Physics + 32 Curves (`EaseType.Spring`)**:
  - True closed-form damped harmonic spring (`SpringFrequency` Hz + `SpringDamping` ζ) — iOS/AAA organic feel, 0 B GC, 100% scrub-deterministic, plus all 31 Robert Penner curves & `CustomCurve`.
- **19 Production Track Kinds**:
  - Transform: `AnchoredPosition`, `LocalPosition`, `LocalScale`, `LocalRotationZ`, `LocalRotationEuler`, `SizeDelta`
  - Visual: `CanvasGroupAlpha`, `GraphicColor`, `GraphicAlpha`, `ImageFillAmount`, `MaterialFloat` (safe instanced shader property animation)
  - Juice & Text: `PunchScale`, `ShakePosition`, `TextReveal` (0-GC `TMP_Text.maxVisibleCharacters`), `NumberCounter`
  - Pro Cues: `AudioSfx` (triggers `Core.Audio.Play(key)` at exact frame!), `SubAnimator` (nested child `UIAnimator` trigger + live EditMode scrub!), `SetActive` (with snapshot auto-restore), `CallbackEvent`.
- **Dockable UI Timeline Studio & Upgraded Mini-Timeline**:
  - Open full-width dockable **`Window → GameCore → UI Animation Timeline Studio`** (or click **`⛶ Studio`** in Inspector) with **Lock Target (`🔒`)**, **Zoom**, Split-Pane Track Inspector, and Live Runtime Tween Meter.
  - **Inline Ease Curve Overlays** drawn directly inside every colored track bar!
  - **Slow-Mo (`0.25x | 0.5x | 1x | 1.5x`)**, **`🔁 Loop` Preview**, **Solo (`S`)**, **`▲▼` Track Reorder**, Snap-to-Grid (`0.02s`, hold `Shift` for free drag).
  - **1-Click `⇄ Mirror → Hide`**: auto-generates cascading exit clips (inverted delays, swapped From/To, mirrored eases, 0.72x snappy timing).
  - **Visual Preset Library Browser** (`🎨 Presets`) showing all 14 built-in presets + custom `UIAnimationPresetSO` project assets with live curve thumbnails.
- **Drop-In `GameCoreFramework` Auto-Wire**:
  - `UIAnimationAutoWire` registers `UIAnimationTransition` automatically with `GameCoreRoot` & `UIInstallerBehaviour` at `BeforeSceneLoad`.
  - `UIButtonJuice` adds Hover / Press / Release / Punch + optional `Core.Audio` SFX to any `Button`.
