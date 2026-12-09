using UnityEngine;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Reusable ScriptableObject preset storing a UIAnimationClip (can be shared across many Popups/Buttons).
    /// </summary>
    [CreateAssetMenu(fileName = "UIAnimPreset", menuName = "GameCore/UI Animation/Animation Preset", order = 100)]
    public sealed class UIAnimationPresetSO : ScriptableObject
    {
        public string Description;
        public UIAnimationClip Clip = new UIAnimationClip();

        public UIAnimationClip CreateClipCopy(string clipNameOverride = null)
        {
            return Clip != null ? Clip.Clone(clipNameOverride) : new UIAnimationClip { Name = clipNameOverride ?? "Show" };
        }
    }
}
