using System.Globalization;
using System.Diagnostics;
using ImpactLab.Deformation;
using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab
{
    /// <summary>
    /// Small diagnostic overlay for PerformanceLab. Drawing and polling are compiled only for
    /// the Editor/development builds; this is deliberately not production HUD infrastructure.
    /// </summary>
    [AddComponentMenu("Impact Lab/Development/Simulation Clock Status View")]
    [DisallowMultipleComponent]
    public sealed class SimulationClockStatusView : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Seconds of unscaled UI time between text refreshes. Development display only.")]
        [Range(0.1f, 1f)]
        private float refreshIntervalSeconds = 0.25f;

        [SerializeField]
        [Tooltip("Upper-left screen position of the development-only clock status box, in pixels.")]
        private Vector2 screenPosition = new Vector2(16f, 16f);

        [SerializeField]
        [Tooltip("Width of the development-only clock status box, in pixels.")]
        [Range(320f, 960f)]
        private float displayWidth = 720f;

        private ISimulationClock boundClock;
        private string statusText = "CLOCK // BOOTSTRAP REQUIRED";
        private double nextRefreshUiTime;

        public bool ClockAvailable => boundClock != null && !boundClock.IsDisposed;

        public bool MeshBatcherAvailable =>
            ServiceBootstrap.Instance != null &&
            ServiceBootstrap.Instance.MeshUpdateBatcher != null &&
            ServiceBootstrap.Instance.MeshUpdateBatcher.IsInitialized;

        public string StatusText => statusText;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnEnable()
        {
            TryBindClock();
            RefreshStatus();
        }

        private void Update()
        {
            if (boundClock == null || boundClock.IsDisposed)
            {
                TryBindClock();
            }

            double uiTime = ClockAvailable
                ? boundClock.UnscaledUiTimeSeconds
                : Time.unscaledTimeAsDouble;
            if (uiTime >= nextRefreshUiTime)
            {
                RefreshStatus();
                nextRefreshUiTime = uiTime + refreshIntervalSeconds;
            }
        }

        private void OnDisable()
        {
            UnbindClock();
        }

        private void OnDestroy()
        {
            UnbindClock();
        }

        private void OnGUI()
        {
            GUI.Box(
                new Rect(screenPosition.x, screenPosition.y, displayWidth, 76f),
                statusText);
        }

        private void TryBindClock()
        {
            ISimulationClock candidate = ServiceBootstrap.Instance != null
                ? ServiceBootstrap.Instance.SimulationClock
                : null;
            if (ReferenceEquals(candidate, boundClock))
            {
                return;
            }

            UnbindClock();
            nextRefreshUiTime = 0d;
            if (candidate == null || candidate.IsDisposed)
            {
                RefreshStatus();
                return;
            }

            boundClock = candidate;
            boundClock.ModeChanged += OnClockModeChanged;
            RefreshStatus();
        }

        private void UnbindClock()
        {
            if (boundClock != null)
            {
                boundClock.ModeChanged -= OnClockModeChanged;
                boundClock = null;
            }
        }

        private void OnClockModeChanged(SimulationModeChanged change)
        {
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            if (!ClockAvailable)
            {
                statusText = "CLOCK // BOOTSTRAP REQUIRED";
                return;
            }

            MeshUpdateBatcher batcher = ServiceBootstrap.Instance != null
                ? ServiceBootstrap.Instance.MeshUpdateBatcher
                : null;
            string colliderSyncStatus = batcher != null &&
                                        batcher.LastColliderSyncTimeSeconds >= 0d
                ? batcher.LastColliderSyncTimeSeconds.ToString("F3", CultureInfo.InvariantCulture) + "s"
                : "Never";
            string colliderPolicyStatus = batcher != null
                ? batcher.LastColliderPolicy.ToString()
                : ColliderUpdatePolicy.StaticProxy.ToString();
            if (batcher != null &&
                batcher.LastColliderPolicy == ColliderUpdatePolicy.StaticProxy &&
                batcher.LastColliderDirty)
            {
                colliderPolicyStatus += "/INTENTIONAL";
            }
            else if (batcher != null &&
                     batcher.LastColliderPolicy == ColliderUpdatePolicy.ImmediateReference)
            {
                colliderPolicyStatus += "/DEBUG";
            }

            string meshStatus = batcher != null && batcher.IsInitialized
                ? string.Format(
                    CultureInfo.InvariantCulture,
                    "MESH READY PENDING {0} POS {1}/{2} NRM {3}/{4} TAN {5}/{6} " +
                    "LAST #{7} DIRTY {8}v/{9}t/{10}n FALL {11}n/{12}s TIME {13:F3}/{14:F3}/{15:F3} ms " +
                    "COL {16} DIRTY {17} SYNC {18} RECOOK {19}/{20} CTIME {21:F3} ms GEN {22}/{23}",
                    batcher.PendingTargetCount,
                    batcher.PlannedPositionUploadCount,
                    batcher.CompletedPositionUploadCount,
                    batcher.PlannedNormalUploadCount,
                    batcher.CompletedNormalUploadCount,
                    batcher.PlannedTangentRebuildCount,
                    batcher.CompletedTangentRebuildCount,
                    batcher.LastDiagnosticTargetId,
                    batcher.LastDirtyVertexCount,
                    batcher.LastDirtyTriangleCount,
                    batcher.LastNormalClosureVertexCount,
                    batcher.LastNormalFullFallbackCount,
                    batcher.LastSpatialFullScanFallbackCount,
                    StopwatchTicksToMilliseconds(batcher.LastSpatialQueryStopwatchTicks),
                    StopwatchTicksToMilliseconds(batcher.LastNormalSolveStopwatchTicks),
                    StopwatchTicksToMilliseconds(batcher.LastMeshUploadStopwatchTicks),
                    colliderPolicyStatus,
                    batcher.LastColliderDirty,
                    colliderSyncStatus,
                    batcher.LastColliderRecookCount,
                    batcher.CompletedColliderRecookCount,
                    StopwatchTicksToMilliseconds(batcher.LastColliderSyncStopwatchTicks),
                    batcher.LastGeometryGeneration,
                    batcher.LastColliderSyncedGeneration)
                : "MESH BATCHER MISSING";

            statusText = string.Format(
                CultureInfo.InvariantCulture,
                "CLOCK // {0}   SIM {1:F3} s   TICK {2}   SEQ {3}   UI {4:F3} s   FIXED {5:F6} s   {6}",
                boundClock.Mode,
                boundClock.SimulationTimeSeconds,
                boundClock.TickIndex,
                boundClock.LastIssuedSequenceId,
                boundClock.UnscaledUiTimeSeconds,
                boundClock.FixedTickSeconds,
                meshStatus);
        }

        private static double StopwatchTicksToMilliseconds(long ticks)
        {
            return ticks <= 0L ? 0d : ticks * 1000d / Stopwatch.Frequency;
        }
#endif
    }
}
