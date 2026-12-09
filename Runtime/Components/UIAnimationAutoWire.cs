using GameCore.UI;
using UnityEngine;

namespace GameCore.UIAnimation
{
    /// <summary>
    /// Automatically registers UIAnimationTransition with GameCoreRoot and UIInstallerBehaviour at BeforeSceneLoad
    /// so every scene in the project gets UIAnimator Show/Hide support with zero boilerplate while keeping
    /// GameCoreFramework completely decoupled from com.gamecore.uianimation.
    /// </summary>
    internal static class UIAnimationAutoWire
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterDefaultTransitionDecorator()
        {
            if (GameCoreRoot.RuntimeUITransitionDecorator == null)
                GameCoreRoot.RuntimeUITransitionDecorator = fallback => new UIAnimationTransition(fallback);

            if (UIInstallerBehaviour.RuntimeUITransitionDecorator == null)
                UIInstallerBehaviour.RuntimeUITransitionDecorator = fallback => new UIAnimationTransition(fallback);
        }
    }
}
