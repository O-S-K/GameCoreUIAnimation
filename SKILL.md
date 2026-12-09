---
name: gamecore-uianimation
description: Use when animating Unity uGUI panels, popups, HUD counters, or buttons with com.gamecore.uianimation (UIAnimator, UITween, UIButtonJuice, UIAnimationTransition).
---

# GameCore UI Animation Skill

## Performance Rules (Mobile uGUI)
1. **Never use Unity `Animator` on uGUI** — always use `UIAnimator` or `UITween`.
2. Prefer **0-Layout-Rebuild tracks**: `CanvasGroupAlpha`, `LocalScale`, `LocalRotationZ`, `PunchScale`, and `AnchoredPosition` (outside active `LayoutGroup`s).
3. Avoid animating `SizeDelta` or `AnchoredPosition` on direct children of an active `Vertical/Horizontal/GridLayoutGroup` — wrap the visual inside a child `RectTransform` or set `LayoutElement.ignoreLayout = true`.
4. Isolate frequently updating `NumberCounter` or `TextReveal` widgets on a nested sub-`Canvas` so text mesh updates do not dirty the whole HUD canvas.
5. For `TextReveal`, prefer `TMP_Text` (`maxVisibleCharacters` = 0 B GC) over legacy `UnityEngine.UI.Text`.

## Core.UI Integration
Pass `new UIAnimationTransition()` as `defaultTransition` to `UIService` (or override `UIViewBase.CustomTransition`).
- Views with `UIAnimator` play `"Show"` on open and `"Hide"` on close (auto-reversing `"Show"` if `"Hide"` is absent).
- Views without `UIAnimator` automatically fall back to `CanvasGroupFadeTransition`.

## Authoring Workflow
1. Add `UIAnimator` (`GameCore/UI Animation/Add UIAnimator to Selected`) to a Popup/Widget root.
2. Pick a clip (`Show` / `Hide` / `Idle`) and apply one of the 14 built-in presets or drag track bars on the Inspector Mini-Timeline.
3. Use `▶ Play` / `Scrub` directly in EditMode to tune timing & easing — the preview controller automatically restores original transform/alpha/color values on Reset, Deselect, Save, or Play Mode entry.
4. For button feedback, attach `UIButtonJuice` and pick `Subtle`, `Bouncy`, or `Arcade Punch`.
