using UnityEngine;

namespace ImpactLab.Weapons
{
    /// <summary>
    /// Pre-authored, passive scope presentation. WeaponController owns all timing and calls
    /// SetPresentation with the already calculated visibility and alpha.
    /// </summary>
    [AddComponentMenu("Impact Lab/Weapons/Weapon Scope Overlay")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class WeaponScopeOverlay : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Pre-authored CanvasGroup that controls the non-interactive scope graphics.")]
        private CanvasGroup canvasGroup;

        private bool visibilityRequested;
        private float appliedAlpha;
        private long presentationChangeCount;
        private long invariantRepairCount;

        public CanvasGroup TargetCanvasGroup => canvasGroup;

        public bool IsConfigured => canvasGroup != null;

        public bool VisibilityRequested => visibilityRequested;

        public bool IsVisible => visibilityRequested && appliedAlpha > 0f;

        public float AppliedAlpha => appliedAlpha;

        public bool BlocksRaycasts =>
            canvasGroup != null && canvasGroup.blocksRaycasts;

        public bool IsInteractable =>
            canvasGroup != null && canvasGroup.interactable;

        public long PresentationChangeCount => presentationChangeCount;

        public long InvariantRepairCount => invariantRepairCount;

        private void Awake()
        {
            if (!TryResolveCanvasGroup())
            {
                Debug.LogError(
                    "[ImpactLab] WeaponScopeOverlay requires a pre-authored CanvasGroup.",
                    this);
                enabled = false;
                return;
            }

            ApplyPresentation(visible: false, alpha: 0f);
        }

        private void OnDisable()
        {
            ApplyPresentation(visible: false, alpha: 0f);
        }

        /// <summary>
        /// Applies presentation state without owning transition time. Repeating the same request
        /// is idempotent; interaction and raycast invariants are still repaired if changed
        /// externally.
        /// </summary>
        public void SetPresentation(bool visible, float alpha)
        {
            if (!isActiveAndEnabled)
            {
                ApplyPresentation(visible: false, alpha: 0f);
                return;
            }

            ApplyPresentation(visible, alpha);
        }

        private void ApplyPresentation(bool visible, float alpha)
        {
            float targetAlpha = visible ? NormalizeAlpha(alpha) : 0f;
            CanvasGroup target = TryResolveCanvasGroup() ? canvasGroup : null;
            bool changed =
                visibilityRequested != visible ||
                !Mathf.Approximately(appliedAlpha, targetAlpha) ||
                (target != null && !Mathf.Approximately(target.alpha, targetAlpha));

            visibilityRequested = visible;
            appliedAlpha = targetAlpha;
            if (target != null)
            {
                if (!Mathf.Approximately(target.alpha, targetAlpha))
                {
                    target.alpha = targetAlpha;
                }

                bool repairedInvariant = false;
                if (target.interactable)
                {
                    target.interactable = false;
                    repairedInvariant = true;
                }

                if (target.blocksRaycasts)
                {
                    target.blocksRaycasts = false;
                    repairedInvariant = true;
                }

                if (repairedInvariant)
                {
                    invariantRepairCount++;
                }
            }

            if (changed)
            {
                presentationChangeCount++;
            }
        }

        private bool TryResolveCanvasGroup()
        {
            if (canvasGroup != null)
            {
                return true;
            }

            return TryGetComponent(out canvasGroup);
        }

        private static float NormalizeAlpha(float alpha)
        {
            return float.IsNaN(alpha) || float.IsInfinity(alpha)
                ? 0f
                : Mathf.Clamp01(alpha);
        }

        private void Reset()
        {
            TryResolveCanvasGroup();
            ApplyEditorInvariants();
        }

        private void OnValidate()
        {
            TryResolveCanvasGroup();
            ApplyEditorInvariants();
        }

        private void ApplyEditorInvariants()
        {
            if (canvasGroup == null)
            {
                return;
            }

            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            if (!Application.isPlaying)
            {
                canvasGroup.alpha = 0f;
            }
        }
    }
}
