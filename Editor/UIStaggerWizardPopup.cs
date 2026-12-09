using System;
using UnityEditor;
using UnityEngine;

namespace GameCore.UIAnimation.Editor
{
    /// <summary>
    /// 1-click Stagger Children popup wizard for generating cascading list/grid animations.
    /// </summary>
    public sealed class UIStaggerWizardPopup : PopupWindowContent
    {
        private readonly UIAnimator _animator;
        private readonly UIAnimationClip _clip;
        private readonly Action _onApplied;

        private Transform _parent;
        private UIBuiltInPresetKind _preset = UIBuiltInPresetKind.PopIn;
        private float _staggerStep = 0.045f;
        private float _baseDelay = 0.05f;
        private bool _clearExisting = false;
        private bool _includeInactive = false;

        public UIStaggerWizardPopup(UIAnimator animator, UIAnimationClip clip, Action onApplied)
        {
            _animator = animator;
            _clip = clip;
            _onApplied = onApplied;
            _parent = animator != null ? animator.transform : null;
        }

        public override Vector2 GetWindowSize() => new Vector2(310f, 224f);

        public override void OnGUI(Rect rect)
        {
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.16f, 0.19f, 1f));
            GUILayout.BeginArea(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, rect.height - 16f));

            GUILayout.Label("Stagger Children Generator", EditorStyles.boldLabel);
            GUILayout.Space(4f);

            _parent = (Transform)EditorGUILayout.ObjectField("Parent Container", _parent, typeof(Transform), true);
            _preset = (UIBuiltInPresetKind)EditorGUILayout.EnumPopup("Child Preset", _preset);
            _baseDelay = Mathf.Max(0f, EditorGUILayout.FloatField("Start Delay (s)", _baseDelay));
            _staggerStep = Mathf.Max(0f, EditorGUILayout.FloatField("Stagger Step (s)", _staggerStep));
            _clearExisting = EditorGUILayout.Toggle("Replace Existing Tracks", _clearExisting);
            _includeInactive = EditorGUILayout.Toggle("Include Inactive Children", _includeInactive);

            int eligible = CountEligibleChildren();
            GUILayout.Space(4f);
            EditorGUILayout.LabelField(
                eligible > 0
                    ? $"Will stagger {eligible} child object(s) ({_baseDelay:0.##}s .. {_baseDelay + Mathf.Max(0, eligible - 1) * _staggerStep:0.##}s)."
                    : "Selected parent has no eligible direct children.",
                EditorStyles.miniLabel);

            GUILayout.FlexibleSpace();

            using (new EditorGUI.DisabledScope(_parent == null || eligible == 0))
            {
                if (GUILayout.Button($"Generate Stagger Tracks ({eligible})", GUILayout.Height(26f)))
                {
                    UIAnimatorPreviewController.StopAndRestore();
                    Undo.RecordObject(_animator, "Generate Stagger Children Tracks");
                    UIAnimationBuiltInPresets.ApplyStaggerToChildren(
                        _clip,
                        _parent,
                        _preset,
                        _staggerStep,
                        _baseDelay,
                        _clearExisting,
                        _includeInactive);
                    EditorUtility.SetDirty(_animator);
                    _onApplied?.Invoke();
                    editorWindow.Close();
                }
            }

            GUILayout.EndArea();
        }

        private int CountEligibleChildren()
        {
            if (_parent == null) return 0;
            int count = 0;
            for (int i = 0; i < _parent.childCount; i++)
            {
                var c = _parent.GetChild(i);
                if (c != null && (_includeInactive || c.gameObject.activeSelf))
                    count++;
            }
            return count;
        }
    }
}
