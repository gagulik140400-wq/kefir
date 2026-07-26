using System;
using ImpactLab.Deformation;
using ImpactLab.Explosions;
using ImpactLab.Projectiles;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using ImpactLab.Targets;
using ImpactLab.UI;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab
{
    [AddComponentMenu("Impact Lab/Service Bootstrap")]
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshUpdateBatcher))]
    [RequireComponent(typeof(ExplosionService))]
    [RequireComponent(typeof(ProjectilePool))]
    public sealed class ServiceBootstrap : MonoBehaviour
    {
        private static ServiceBootstrap instance;

        [SerializeField]
        [Tooltip("Keep this root and its infrastructure alive when the Bootstrap scene loads the main scene.")]
        private bool persistAcrossScenes = true;

        [SerializeField]
        [Tooltip("Fixed simulation tick in seconds. Default is 1/60 s; it is independent of Time.timeScale.")]
        [Range(0.004166667f, 0.1f)]
        private float fixedTickSeconds = 1f / 60f;

        [SerializeField]
        [Tooltip("Maximum fixed ticks processed by one render-frame Update. Per-frame work is bounded; excess catch-up debt is retained instead of being dropped.")]
        [Range(1, 256)]
        private int maximumTicksPerAdvance =
            ImpactLab.Simulation.SimulationClock.DefaultMaximumTicksPerAdvance;

        [SerializeField]
        [Tooltip("Stable root seed for the deterministic per-event seed sequence.")]
        private int deterministicSeed = 170017;

        [SerializeField]
        [Tooltip("Retained projectile/event timeline history in seconds. Stage 25 supports a bounded 20–30 second window.")]
        [Range(20f, 30f)]
        private float replayHistorySeconds =
            (float)ReplaySession.DefaultHistorySeconds;

        [SerializeField]
        [Tooltip("Hard replay backend memory budget in MiB. Storage is retained and reused across session clears.")]
        [Range(48, ReplaySession.MaximumMemoryBudgetMiB)]
        private int replayMemoryBudgetMiB =
            ReplaySession.DefaultMemoryBudgetMiB;

        private BootstrapHealthStatus healthStatus = BootstrapHealthStatus.NotInitialized;
        private SimulationClock simulationClock;
        private ISimulationClock simulationClockAccess;
        private MeshUpdateBatcher meshUpdateBatcher;
        private ExplosionService explosionService;
        private ProjectilePool projectilePool;
        private TargetService targetService;
        private TimelineRecorder timelineRecorder;
        private ReplayController replayController;
        private TimelineSliderPresenter timelineSliderPresenter;

        public static ServiceBootstrap Instance => instance;

        public BootstrapHealthStatus HealthStatus => healthStatus;

        public ISimulationClock SimulationClock => simulationClockAccess;

        public MeshUpdateBatcher MeshUpdateBatcher => meshUpdateBatcher;

        public ExplosionService ExplosionService => explosionService;

        public ProjectilePool ProjectilePool => projectilePool;

        public TargetService TargetService => targetService;

        public TimelineRecorder TimelineRecorder => timelineRecorder;

        public ReplayController ReplayController =>
            replayController;

        public TimelineSliderPresenter TimelineSliderPresenter =>
            timelineSliderPresenter;

        public bool IsPrimaryInstance => instance == this;

        private void Awake()
        {
            Initialize();
        }

        public bool Initialize()
        {
            if (instance == this)
            {
                bool clockReady = simulationClock != null && !simulationClock.IsDisposed;
                bool batcherReady = meshUpdateBatcher != null && meshUpdateBatcher.IsInitialized;
                bool explosionReady =
                    explosionService != null && explosionService.IsInitialized;
                bool projectilePoolReady =
                    projectilePool != null && projectilePool.IsInitialized;
                bool targetServiceReady = targetService != null && !targetService.IsDisposed;
                bool timelineRecorderReady =
                    timelineRecorder != null &&
                    timelineRecorder.IsInitialized;
                bool replayControllerReady =
                    replayController != null;
                healthStatus =
                    clockReady &&
                    batcherReady &&
                    explosionReady &&
                    projectilePoolReady &&
                    targetServiceReady &&
                    timelineRecorderReady &&
                    replayControllerReady
                    ? BootstrapHealthStatus.Healthy
                    : !clockReady
                        ? BootstrapHealthStatus.SimulationClockInitializationFailed
                        : !batcherReady
                            ? BootstrapHealthStatus.MeshUpdateBatcherInitializationFailed
                            : !explosionReady
                                ? BootstrapHealthStatus.ExplosionServiceInitializationFailed
                            : !projectilePoolReady
                                ? BootstrapHealthStatus.ProjectilePoolInitializationFailed
                            : !targetServiceReady
                                ? BootstrapHealthStatus.TargetServiceInitializationFailed
                                : BootstrapHealthStatus.TimelineRecorderInitializationFailed;
                if (clockReady &&
                    batcherReady &&
                    explosionReady &&
                    projectilePoolReady &&
                    targetServiceReady &&
                    timelineRecorderReady &&
                    replayControllerReady)
                {
                    enabled = true;
                }

                return clockReady &&
                       batcherReady &&
                       explosionReady &&
                       projectilePoolReady &&
                       targetServiceReady &&
                       timelineRecorderReady &&
                       replayControllerReady;
            }

            if (instance != null)
            {
                healthStatus = BootstrapHealthStatus.DuplicateRejected;
                enabled = false;

                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }

                return false;
            }

            if (persistAcrossScenes && transform.parent != null)
            {
                healthStatus = BootstrapHealthStatus.InvalidHierarchy;
                enabled = false;
                return false;
            }

            try
            {
                simulationClock = new SimulationClock(
                    fixedTickSeconds,
                    unchecked((uint)deterministicSeed),
                    maximumTicksPerAdvance);
                simulationClockAccess = new SimulationClockAccess(simulationClock);
                meshUpdateBatcher = GetComponent<MeshUpdateBatcher>();
                if (meshUpdateBatcher == null ||
                    !meshUpdateBatcher.InitializeOwned(simulationClockAccess))
                {
                    meshUpdateBatcher = null;
                    simulationClock.Dispose();
                    simulationClock = null;
                    simulationClockAccess = null;
                    healthStatus = BootstrapHealthStatus.MeshUpdateBatcherInitializationFailed;
                    enabled = false;
                    return false;
                }

                explosionService = GetComponent<ExplosionService>();
                if (explosionService == null ||
                    !explosionService.InitializeOwned(simulationClockAccess))
                {
                    explosionService = null;
                    meshUpdateBatcher.ShutdownOwned();
                    meshUpdateBatcher = null;
                    simulationClock.Dispose();
                    simulationClock = null;
                    simulationClockAccess = null;
                    healthStatus =
                        BootstrapHealthStatus.ExplosionServiceInitializationFailed;
                    enabled = false;
                    return false;
                }

                projectilePool = GetComponent<ProjectilePool>();
                if (projectilePool == null ||
                    !projectilePool.InitializeOwned(
                        simulationClockAccess,
                        explosionService))
                {
                    projectilePool = null;
                    explosionService.ShutdownOwned();
                    explosionService = null;
                    meshUpdateBatcher.ShutdownOwned();
                    meshUpdateBatcher = null;
                    simulationClock.Dispose();
                    simulationClock = null;
                    simulationClockAccess = null;
                    healthStatus = BootstrapHealthStatus.ProjectilePoolInitializationFailed;
                    enabled = false;
                    return false;
                }

                targetService = new TargetService(simulationClockAccess);
                timelineRecorder = new TimelineRecorder(
                    simulationClockAccess,
                    projectilePool,
                    explosionService,
                    targetService,
                    unchecked((uint)deterministicSeed),
                    replayHistorySeconds,
                    replayMemoryBudgetMiB);
                replayController = new ReplayController(
                    simulationClockAccess,
                    meshUpdateBatcher,
                    projectilePool,
                    targetService,
                    timelineRecorder,
                    transform);
                var presenterRoot = new GameObject(
                    "Timeline Slider Presenter");
                presenterRoot.transform.SetParent(transform, false);
                timelineSliderPresenter =
                    presenterRoot.AddComponent<
                        TimelineSliderPresenter>();
                if (!timelineSliderPresenter.Initialize(
                        replayController))
                {
                    throw new InvalidOperationException(
                        "TimelineSliderPresenter initialization failed.");
                }
            }
            catch (Exception exception)
            {
                bool clockWasReady =
                    simulationClock != null && !simulationClock.IsDisposed;
                bool batcherWasReady =
                    meshUpdateBatcher != null && meshUpdateBatcher.IsInitialized;
                bool explosionWasReady =
                    explosionService != null && explosionService.IsInitialized;
                bool projectilePoolWasReady =
                    projectilePool != null && projectilePool.IsInitialized;
                bool targetServiceWasReady =
                    targetService != null && !targetService.IsDisposed;
                DestroyTimelinePresenter();
                replayController?.Dispose();
                replayController = null;
                timelineRecorder?.Dispose();
                timelineRecorder = null;
                targetService?.Dispose();
                targetService = null;
                projectilePool?.ShutdownOwned();
                projectilePool = null;
                explosionService?.ShutdownOwned();
                explosionService = null;
                meshUpdateBatcher?.ShutdownOwned();
                meshUpdateBatcher = null;
                simulationClock?.Dispose();
                simulationClock = null;
                simulationClockAccess = null;
                healthStatus = !clockWasReady
                    ? BootstrapHealthStatus.SimulationClockInitializationFailed
                    : !batcherWasReady
                        ? BootstrapHealthStatus.MeshUpdateBatcherInitializationFailed
                        : !explosionWasReady
                            ? BootstrapHealthStatus.ExplosionServiceInitializationFailed
                        : !projectilePoolWasReady
                            ? BootstrapHealthStatus.ProjectilePoolInitializationFailed
                        : !targetServiceWasReady
                            ? BootstrapHealthStatus.TargetServiceInitializationFailed
                            : BootstrapHealthStatus.TimelineRecorderInitializationFailed;
                enabled = false;
                Debug.LogException(exception, this);
                return false;
            }

            instance = this;
            healthStatus = BootstrapHealthStatus.Healthy;
            enabled = true;

            if (persistAcrossScenes && Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            return true;
        }

        public static BootstrapHealthReport GetHealthReport()
        {
            ServiceBootstrap current = instance;
            if (current == null)
            {
                return new BootstrapHealthReport(
                    BootstrapHealthStatus.NotInitialized,
                    0,
                    0,
                    simulationClockReady: false,
                    meshUpdateBatcherReady: false,
                    targetServiceReady: false,
                    projectilePoolReady: false,
                    explosionServiceReady: false,
                    timelineRecorderReady: false);
            }

            return new BootstrapHealthReport(
                current.healthStatus,
                1,
                current.GetInstanceID(),
                current.simulationClock != null && !current.simulationClock.IsDisposed,
                current.meshUpdateBatcher != null && current.meshUpdateBatcher.IsInitialized,
                current.targetService != null && !current.targetService.IsDisposed,
                current.projectilePool != null && current.projectilePool.IsInitialized,
                current.explosionService != null &&
                current.explosionService.IsInitialized,
                current.timelineRecorder != null &&
                current.timelineRecorder.IsInitialized);
        }

        private void Update()
        {
            if (instance == this && simulationClock != null && !simulationClock.IsDisposed)
            {
                simulationClock.Advance(Time.unscaledDeltaTime);
                replayController?.UpdateAfterClockAdvance();
            }
        }

        internal int AdvanceForTests(
            double unscaledDeltaSeconds)
        {
            if (instance != this ||
                simulationClock == null ||
                simulationClock.IsDisposed)
            {
                return 0;
            }

            int executedTicks =
                simulationClock.Advance(unscaledDeltaSeconds);
            replayController?.UpdateAfterClockAdvance();
            return executedTicks;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                DestroyTimelinePresenter();
                replayController?.Dispose();
                replayController = null;
                timelineRecorder?.Dispose();
                timelineRecorder = null;
                targetService?.Dispose();
                targetService = null;
                projectilePool?.ShutdownOwned();
                projectilePool = null;
                explosionService?.ShutdownOwned();
                explosionService = null;
                meshUpdateBatcher?.ShutdownOwned();
                meshUpdateBatcher = null;
                simulationClock?.Dispose();
                simulationClock = null;
                simulationClockAccess = null;
                instance = null;
            }
        }

        private void OnValidate()
        {
            if (float.IsNaN(fixedTickSeconds) ||
                float.IsInfinity(fixedTickSeconds) ||
                fixedTickSeconds < 0.004166667f ||
                fixedTickSeconds > 0.1f)
            {
                fixedTickSeconds = 1f / 60f;
            }

            maximumTicksPerAdvance = Mathf.Clamp(maximumTicksPerAdvance, 1, 256);
            replayHistorySeconds = Mathf.Clamp(
                replayHistorySeconds,
                20f,
                30f);
            replayMemoryBudgetMiB = Mathf.Clamp(
                replayMemoryBudgetMiB,
                48,
                ReplaySession.MaximumMemoryBudgetMiB);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            if (instance != null)
            {
                instance.DestroyTimelinePresenter();
                instance.replayController?.Dispose();
                instance.replayController = null;
                instance.timelineRecorder?.Dispose();
                instance.timelineRecorder = null;
                instance.targetService?.Dispose();
                instance.targetService = null;
                instance.projectilePool?.ShutdownOwned();
                instance.projectilePool = null;
                instance.explosionService?.ShutdownOwned();
                instance.explosionService = null;
                instance.meshUpdateBatcher?.ShutdownOwned();
                instance.meshUpdateBatcher = null;
                instance.simulationClock?.Dispose();
                instance.simulationClock = null;
                instance.simulationClockAccess = null;
            }

            instance = null;
        }

        private void DestroyTimelinePresenter()
        {
            if (timelineSliderPresenter == null)
            {
                return;
            }

            GameObject root =
                timelineSliderPresenter.gameObject;
            timelineSliderPresenter = null;
            if (root == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(root);
            }
            else
            {
                DestroyImmediate(root);
            }
        }

        private sealed class SimulationClockAccess : ISimulationClock
        {
            private readonly SimulationClock owner;

            public SimulationClockAccess(SimulationClock owner)
            {
                this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
            }

            public event Action<SimulationModeChanged> ModeChanged
            {
                add => owner.ModeChanged += value;
                remove => owner.ModeChanged -= value;
            }

            public SimulationMode Mode => owner.Mode;
            public double FixedTickSeconds => owner.FixedTickSeconds;
            public double SimulationTimeSeconds => owner.SimulationTimeSeconds;
            public double UnscaledUiTimeSeconds => owner.UnscaledUiTimeSeconds;
            public double PendingSimulationSeconds => owner.PendingSimulationSeconds;
            public double PlaybackSpeed => owner.PlaybackSpeed;
            public long TickIndex => owner.TickIndex;
            public ulong LastIssuedSequenceId => owner.LastIssuedSequenceId;
            public int RegisteredTickableCount => owner.RegisteredTickableCount;
            public bool IsDisposed => owner.IsDisposed;

            public bool SetMode(SimulationMode newMode)
            {
                return owner.SetMode(newMode);
            }

            public bool SetPlaybackSpeed(double speed)
            {
                return owner.SetPlaybackSpeed(speed);
            }

            public bool TrySetSimulationTime(double requestedTimeSeconds)
            {
                return owner.TrySetSimulationTime(requestedTimeSeconds);
            }

            public SimulationTimestamp CreateEventTimestamp()
            {
                return owner.CreateEventTimestamp();
            }

            public bool Register(ISimulationTickable tickable)
            {
                return owner.Register(tickable);
            }

            public bool Unregister(ISimulationTickable tickable)
            {
                return owner.Unregister(tickable);
            }
        }
    }
}
