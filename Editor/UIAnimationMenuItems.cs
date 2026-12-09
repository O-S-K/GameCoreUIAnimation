using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    public static class UIAnimationMenuItems
    {
        [MenuItem("GameCore/UI Animation/Open Preset Library Browser", false, 291)]
        public static void OpenPresetBrowser()
        {
            var go = Selection.activeGameObject;
            var anim = go != null ? go.GetComponent<UIAnimator>() : null;
            var clip = anim != null && anim.Clips.Count > 0 ? anim.Clips[0] : null;
            UIAnimationPresetBrowserWindow.Open(anim, clip);
        }

        [MenuItem("GameCore/UI Animation/Add UIAnimator to Selected", false, 300)]
        public static void AddUIAnimatorToSelected()
        {
            var go = Selection.activeGameObject;
            if (go == null)
            {
                EditorUtility.DisplayDialog("GameCore UI Animation", "Select a UI GameObject in the Hierarchy first.", "OK");
                return;
            }

            if (go.GetComponent<UIAnimator>() == null)
                Undo.AddComponent<UIAnimator>(go);
        }

        [MenuItem("GameCore/UI Animation/Add UIButtonJuice to Selected", false, 301)]
        public static void AddUIButtonJuiceToSelected()
        {
            var go = Selection.activeGameObject;
            if (go == null)
            {
                EditorUtility.DisplayDialog("GameCore UI Animation", "Select a Button GameObject in the Hierarchy first.", "OK");
                return;
            }

            if (go.GetComponent<UIButtonJuice>() == null)
                Undo.AddComponent<UIButtonJuice>(go);
        }

        [MenuItem("GameCore/UI Animation/Add UIStaggerGroup to Selected", false, 302)]
        public static void AddUIStaggerGroupToSelected()
        {
            var go = Selection.activeGameObject;
            if (go == null)
            {
                EditorUtility.DisplayDialog("GameCore UI Animation", "Select a list/grid container GameObject first.", "OK");
                return;
            }

            if (go.GetComponent<UIStaggerGroup>() == null)
                Undo.AddComponent<UIStaggerGroup>(go);
        }

        [MenuItem("GameCore/UI Animation/Add UITabIndicator to Selected", false, 303)]
        public static void AddUITabIndicatorToSelected()
        {
            var go = Selection.activeGameObject;
            if (go == null)
            {
                EditorUtility.DisplayDialog("GameCore UI Animation", "Select a Tab Indicator RectTransform GameObject first.", "OK");
                return;
            }

            if (go.GetComponent<UITabIndicator>() == null)
                Undo.AddComponent<UITabIndicator>(go);
        }

        [MenuItem("GameCore/UI Animation/Audit Scene UI Animation Performance", false, 320)]
        public static void AuditScenePerformance()
        {
            var animators = Object.FindObjectsByType<UIAnimator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int totalTracks = 0;
            int warnings = 0;
            int subCanvasTips = 0;

            foreach (var anim in animators)
            {
                foreach (var clip in anim.Clips)
                {
                    if (clip?.Tracks == null) continue;
                    foreach (var track in clip.Tracks)
                    {
                        if (track == null || !track.Enabled) continue;
                        totalTracks++;
                        var rating = track.EvaluatePerformanceRisk(anim.gameObject, out string reason);
                        if (rating == UIPerfRating.LayoutRebuildRisk)
                        {
                            warnings++;
                            Debug.LogWarning($"[UIAnimation Audit] '{anim.name}' ({clip.Name} / {track.GetDisplayLabel(anim.gameObject)}): {reason}", anim);
                        }
                        else if (rating == UIPerfRating.SubCanvasRecommended)
                        {
                            subCanvasTips++;
                        }
                    }
                }
            }

            Debug.Log($"[UIAnimation Audit] Checked {animators.Length} UIAnimator(s), {totalTracks} track(s): {warnings} Layout-Rebuild warning(s), {subCanvasTips} Sub-Canvas tip(s).");
        }
    }
}
