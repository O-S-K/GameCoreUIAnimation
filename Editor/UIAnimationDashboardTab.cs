#if UNITY_EDITOR
using GameCore.Editor.Dashboard;
using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    /// <summary>
    /// Auto-registered UI Animation Studio tab inside the unified GameCore Studio Hub.
    /// </summary>
    public sealed class UIAnimationDashboardTab : IGameCoreDashboardTab
    {
        public string Id => "ui.animation";
        public string Title => "UI Animation Studio";
        public GameCoreDashboardCategory Category => GameCoreDashboardCategory.UI;
        public int Order => 0;
        public string BadgeText => Application.isPlaying && UIAnimationRunner.ActiveCount > 0
            ? $"{UIAnimationRunner.ActiveCount} LIVE"
            : "MAX PRO";

        public void OnEnable() { }
        public void OnDisable() { }
        public void OnInspectorUpdate() { }

        public void OnGUI()
        {
            GameCoreDashboardStyles.BeginCard(
                "Studio Tools",
                "Visual Timeline Studio, Preset Library Browser, and Scene Layout-Rebuild Performance Auditor.");

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Open Timeline Studio", GUILayout.Height(28f)))
                UIAnimationTimelineWindow.OpenWindow();
            if (GUILayout.Button("Open Preset Browser", GUILayout.Height(28f)))
                UIAnimationMenuItems.OpenPresetBrowser();
            if (GUILayout.Button("Audit Scene Performance", GUILayout.Height(28f)))
                UIAnimationMenuItems.AuditScenePerformance();
            EditorGUILayout.EndHorizontal();

            GameCoreDashboardStyles.EndCard();

            GameCoreDashboardStyles.BeginCard(
                "Global Runtime Runner Controls",
                "Zero-GC struct-based UIAnimationRunner controls (affects all active UIAnimator / UITween / UIButtonJuice instances).");

            UIAnimationRunner.GlobalSpeedMultiplier = EditorGUILayout.Slider(
                "Global Speed Multiplier",
                UIAnimationRunner.GlobalSpeedMultiplier,
                0.1f,
                3f);

            UIAnimationRunner.ReducedMotion = EditorGUILayout.Toggle(
                "Reduced Motion Accessibility",
                UIAnimationRunner.ReducedMotion);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Active Runtime Tweens", UIAnimationRunner.ActiveCount.ToString());

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Reset Speed (1.0x)", GUILayout.Width(140f)))
            {
                UIAnimationRunner.GlobalSpeedMultiplier = 1f;
                UIAnimationRunner.ReducedMotion = false;
            }
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Stop All Active Tweens", GUILayout.Width(160f)))
                    UIAnimationRunner.StopAll();
            }
            EditorGUILayout.EndHorizontal();

            GameCoreDashboardStyles.EndCard();
        }
    }
}
#endif
