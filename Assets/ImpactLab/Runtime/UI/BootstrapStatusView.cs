using TMPro;
using UnityEngine;

namespace ImpactLab
{
    [AddComponentMenu("Impact Lab/Bootstrap Status View")]
    [DisallowMultipleComponent]
    public sealed class BootstrapStatusView : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("TextMeshPro label used for the one-line service health self-check.")]
        private TMP_Text statusLabel;

        public TMP_Text StatusLabel => statusLabel;

        private void Start()
        {
            Refresh();
        }

        public void Refresh()
        {
            if (statusLabel == null)
            {
                return;
            }

            BootstrapHealthReport report = ServiceBootstrap.GetHealthReport();
            if (report.IsHealthy)
            {
                statusLabel.SetText("SYSTEM // READY");
                statusLabel.color = new Color(0.35f, 0.95f, 0.65f, 1f);
                return;
            }

            statusLabel.SetText("SYSTEM // BOOTSTRAP MISSING");
            statusLabel.color = new Color(1f, 0.45f, 0.35f, 1f);
        }
    }
}
