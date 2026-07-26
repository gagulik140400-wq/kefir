using System.Globalization;
using ImpactLab.Deformation;
using ImpactLab.Simulation;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Impacts
{
    /// <summary>Development-only, explicitly launched collision fixture for PerformanceLab.</summary>
    [AddComponentMenu("Impact Lab/Development/Collision Ram Demo Controller")]
    [DisallowMultipleComponent]
    public sealed class CollisionRamDemoController : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Owned dynamic ram body. The controller never modifies target or foreign Rigidbody components.")]
        private Rigidbody ramBody;

        [SerializeField]
        [Tooltip("Collision producer on the owned ram body.")]
        private CollisionImpactEmitter impactEmitter;

        [SerializeField]
        [Tooltip("Static target relay forwarding to the prepared deformable shell.")]
        private DeformationCollisionReceiver targetReceiver;

        [SerializeField]
        [Tooltip("Prepared deformable shell reset by the demo controls.")]
        private DeformableMesh deformableTarget;

        [SerializeField]
        [Tooltip("Authored start transform for repeatable ram placement and launch direction.")]
        private Transform ramStart;

        [SerializeField]
        [Range(1f, 500f)]
        [Tooltip("Mass of the owned ram in kilograms (kg).")]
        private float ramMassKilograms = 80f;

        [SerializeField]
        [Range(0.1f, 30f)]
        [Tooltip("Initial ram speed in meters per second (m/s), along the start transform forward axis.")]
        private float launchSpeedMetersPerSecond = 7f;

        [SerializeField]
        [Tooltip("If enabled, launches once after Start. Disabled by default so PerformanceLab remains controlled and idle.")]
        private bool autoLaunch;

        [SerializeField]
        [Tooltip("Upper-left position of the development telemetry panel in screen pixels.")]
        private Vector2 screenPosition = new Vector2(16f, 104f);

        [SerializeField]
        [Range(360f, 800f)]
        [Tooltip("Width of the development telemetry panel in screen pixels.")]
        private float displayWidth = 560f;

        private long launchCount;
        private string status = "COLLISION RAM // IDLE";

        public Rigidbody RamBody => ramBody;
        public CollisionImpactEmitter ImpactEmitter => impactEmitter;
        public DeformationCollisionReceiver TargetReceiver => targetReceiver;
        public DeformableMesh DeformableTarget => deformableTarget;
        public Transform RamStart => ramStart;
        public float RamMassKilograms => ramMassKilograms;
        public float LaunchSpeedMetersPerSecond => launchSpeedMetersPerSecond;
        public double NominalKineticEnergyJoules =>
            0.5d * ramMassKilograms * launchSpeedMetersPerSecond * launchSpeedMetersPerSecond;
        public bool AutoLaunch => autoLaunch;
        public long LaunchCount => launchCount;
        public string Status => status;

        private void Start()
        {
            if (autoLaunch)
            {
                TryLaunch();
            }
        }

        private void OnValidate()
        {
            ramMassKilograms = SanitizeRange(ramMassKilograms, 80f, 1f, 500f);
            launchSpeedMetersPerSecond =
                SanitizeRange(launchSpeedMetersPerSecond, 7f, 0.1f, 30f);
            displayWidth = SanitizeRange(displayWidth, 560f, 360f, 800f);
        }

        public bool TryLaunch()
        {
            ISimulationClock clock = ServiceBootstrap.Instance != null
                ? ServiceBootstrap.Instance.SimulationClock
                : null;
            if (clock == null || clock.IsDisposed || clock.Mode != SimulationMode.LiveRecording)
            {
                status = "COLLISION RAM // BOOTSTRAP LIVE CLOCK REQUIRED";
                return false;
            }

            if (!HasValidFixture())
            {
                status = "COLLISION RAM // INVALID FIXTURE";
                return false;
            }

            ResetOwnedRamPose();
            ramBody.mass = ramMassKilograms;
            ramBody.isKinematic = false;
            ramBody.linearVelocity = ramStart.forward.normalized * launchSpeedMetersPerSecond;
            ramBody.WakeUp();
            launchCount++;
            status = "COLLISION RAM // LAUNCHED";
            return true;
        }

        public bool ResetRam()
        {
            if (ramBody == null || ramStart == null)
            {
                status = "COLLISION RAM // RESET FAILED";
                return false;
            }

            ResetOwnedRamPose();
            status = "COLLISION RAM // RAM RESET";
            return true;
        }

        public bool ResetTarget()
        {
            bool reset = false;
            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            if (deformableTarget != null &&
                bootstrap != null &&
                bootstrap.TargetService != null)
            {
                RestoreCommandResult result = bootstrap.TargetService.RestoreTarget(
                    deformableTarget.StableTargetId);
                reset = result.Accepted;
            }
            else if (deformableTarget != null)
            {
                // Direct PerformanceLab launch has no Bootstrap-owned service. Keep the legacy
                // exact-reset alias useful for this negative diagnostic path without creating a
                // local clock/service.
                reset = deformableTarget.ResetDeformation();
            }

            status = reset
                ? "COLLISION RAM // TARGET RESET"
                : "COLLISION RAM // TARGET RESET PENDING/FAILED";
            return reset;
        }

        public bool ResetAllAndLaunch()
        {
            ResetTarget();
            return TryLaunch();
        }

        private bool HasValidFixture()
        {
            return ramBody != null && impactEmitter != null && targetReceiver != null &&
                   deformableTarget != null && ramStart != null &&
                   ramBody.GetComponent<CollisionImpactEmitter>() == impactEmitter &&
                   targetReceiver.ReceiverBehaviour == deformableTarget &&
                   IsFinitePositive(ramMassKilograms) &&
                   IsFinitePositive(launchSpeedMetersPerSecond) &&
                   ramStart.forward.sqrMagnitude > 0.999f;
        }

        private void ResetOwnedRamPose()
        {
            if (!ramBody.isKinematic)
            {
                // Unity 6 rejects velocity writes after a body becomes kinematic. Clear the
                // dynamic state first, then freeze the owned fixture at its authored pose.
                ramBody.linearVelocity = Vector3.zero;
                ramBody.angularVelocity = Vector3.zero;
                ramBody.isKinematic = true;
            }

            ramBody.position = ramStart.position;
            ramBody.rotation = ramStart.rotation;
            ramBody.Sleep();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnGUI()
        {
            CollisionImpactTelemetry latestAttempt = impactEmitter != null
                ? impactEmitter.LastTelemetry
                : default;
            CollisionImpactTelemetry telemetry = impactEmitter != null
                ? impactEmitter.HasLastImpact
                    ? impactEmitter.LastDispatchedTelemetry
                    : impactEmitter.LastTelemetry
                : default;
            string text = string.Format(
                CultureInfo.InvariantCulture,
                "{0}\nCONFIG mass {1:F1} kg  speed {2:F2} m/s  nominal {3:F1} J\n" +
                "MEASURED impulse {4:F2} N*s  closing {5:F2} m/s  source KE {6:F1} J  equivalent {7:F1} J\n" +
                "DISPATCH {8}  THRESHOLD {9}  COOLDOWN {10}  LAST {11}",
                status,
                ramMassKilograms,
                launchSpeedMetersPerSecond,
                NominalKineticEnergyJoules,
                telemetry.ImpulseNewtonSeconds,
                telemetry.ClosingSpeedMetersPerSecond,
                telemetry.SourceKineticEnergyJoules,
                telemetry.EquivalentDeformationEnergyJoules,
                impactEmitter != null ? impactEmitter.DispatchedImpactCount : 0L,
                impactEmitter != null ? impactEmitter.ThresholdRejectedCount : 0L,
                impactEmitter != null ? impactEmitter.CooldownRejectedCount : 0L,
                latestAttempt.Rejection);

            Rect panel = new Rect(screenPosition.x, screenPosition.y, displayWidth, 134f);
            GUI.Box(panel, text);
            float buttonY = panel.yMax - 27f;
            if (GUI.Button(new Rect(panel.x + 8f, buttonY, 112f, 22f), "Launch"))
            {
                TryLaunch();
            }

            if (GUI.Button(new Rect(panel.x + 126f, buttonY, 112f, 22f), "Reset Ram"))
            {
                ResetRam();
            }

            if (GUI.Button(new Rect(panel.x + 244f, buttonY, 112f, 22f), "Reset Target"))
            {
                ResetTarget();
            }

            if (GUI.Button(new Rect(panel.x + 362f, buttonY, 170f, 22f), "Reset + Launch"))
            {
                ResetAllAndLaunch();
            }
        }
#endif

        private static float SanitizeRange(float value, float fallback, float minimum, float maximum)
        {
            return IsFinite(value) ? Mathf.Clamp(value, minimum, maximum) : fallback;
        }

        private static bool IsFinitePositive(float value)
        {
            return IsFinite(value) && value > 0f;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
