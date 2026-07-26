using System;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Replay;
using ImpactLab.Simulation;
using Unity.Profiling;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Weapons
{
    [AddComponentMenu("Impact Lab/Weapons/Weapon Controller")]
    [DefaultExecutionOrder(-90)]
    [DisallowMultipleComponent]
    public sealed class WeaponController : MonoBehaviour
    {
        private const int AimHitCapacity = 32;
        private const float AimDistanceMinimumMeters = 1f;
        private const float AimDistanceMaximumMeters = 5000f;
        private const float AimTieEpsilonMeters = 0.000001f;
        private const int MaximumProjectilesPerShot = 64;

        private static readonly ProfilerMarker FireMarker =
            new ProfilerMarker("ImpactLab.WeaponController.Fire");
        private static readonly ProfilerMarker AimMarker =
            new ProfilerMarker("ImpactLab.WeaponController.Aim");

        [SerializeField]
        [Tooltip("Four-slot data-driven inventory on this player root.")]
        private WeaponInventory inventory;

        [SerializeField]
        [Tooltip("World/overlay camera stack used for convergence aim and aim FOV.")]
        private FirstPersonCameraRig cameraRig;

        [SerializeField]
        [Tooltip("Root hierarchy ignored by camera aim and every spawned projectile.")]
        private Transform ownerRoot;

        [SerializeField]
        [Tooltip("First-person look owner receiving data-driven camera recoil.")]
        private FirstPersonPlayerController playerController;

        [SerializeField]
        [Tooltip("Passive non-interactive scope presentation driven by this controller.")]
        private WeaponScopeOverlay scopeOverlay;

        [SerializeField]
        [Tooltip("World layers eligible for the camera convergence ray. PlayerWeapon and ReplayGhost are always excluded.")]
        private LayerMask aimCollisionMask = ~0;

        [SerializeField]
        [Tooltip("Maximum camera aim distance in metres when no collider is hit.")]
        [Range(AimDistanceMinimumMeters, AimDistanceMaximumMeters)]
        private float maximumAimDistanceMeters = 1000f;

        private readonly RaycastHit[] aimHits = new RaycastHit[AimHitCapacity];
        private readonly ProjectileHandle[] lastSpawnedProjectileHandles =
            new ProjectileHandle[MaximumProjectilesPerShot];
        private readonly uint[] lastSpawnedProjectileSeeds =
            new uint[MaximumProjectilesPerShot];
        private ISimulationClock simulationClock;
        private ProjectilePool projectilePool;
        private TimelineRecorder timelineRecorder;
        private ulong nextShotSequence = 1UL;
        private int excludedAimLayerMask;
        private float hipWorldFieldOfView;
        private float hipWeaponFieldOfView;
        private bool initialized;
        private bool aimRequested;
        private bool effectiveAiming;
        private bool triggerHeld;
        private Vector2 presentationLookInput;
        private long acceptedFireCount;
        private long rejectedFireCount;
        private WeaponFireRejection lastFireRejection;
        private int lastSpawnedProjectileCount;
        private WeaponShotDiagnostics lastShotDiagnostics;

        public event Action<FireRequest> FireRequested;
        public event Action<WeaponFireResult> FireCompleted;
        public event Action<WeaponFireRejection> FireRejected;

        public bool IsInitialized => initialized;
        public WeaponInventory Inventory => inventory;
        public FirstPersonCameraRig CameraRig => cameraRig;
        public long AcceptedFireCount => acceptedFireCount;
        public long RejectedFireCount => rejectedFireCount;
        public WeaponFireRejection LastFireRejection => lastFireRejection;
        public int LastSpawnedProjectileCount => lastSpawnedProjectileCount;
        public WeaponShotDiagnostics LastShotDiagnostics => lastShotDiagnostics;
        public bool AimRequested => aimRequested;
        public bool IsAiming => effectiveAiming;
        public WeaponScopeOverlay ScopeOverlay => scopeOverlay;
        public float HipWorldFieldOfView => hipWorldFieldOfView;
        public float HipWeaponFieldOfView => hipWeaponFieldOfView;
        public float LookSensitivityScale
        {
            get
            {
                Camera worldCamera =
                    cameraRig != null ? cameraRig.WorldCamera : null;
                if (worldCamera == null ||
                    hipWorldFieldOfView <= 0f ||
                    float.IsNaN(worldCamera.fieldOfView) ||
                    float.IsInfinity(worldCamera.fieldOfView))
                {
                    return 1f;
                }

                float currentHalfRadians =
                    worldCamera.fieldOfView * Mathf.Deg2Rad * 0.5f;
                float hipHalfRadians =
                    hipWorldFieldOfView * Mathf.Deg2Rad * 0.5f;
                float denominator = Mathf.Tan(hipHalfRadians);
                if (denominator <= 0.000001f)
                {
                    return 1f;
                }

                return Mathf.Clamp(
                    Mathf.Tan(currentHalfRadians) / denominator,
                    0.1f,
                    1f);
            }
        }

        private void Awake()
        {
            if (!Initialize())
            {
                enabled = false;
            }
        }

        private void Update()
        {
            if (!initialized)
            {
                return;
            }

            TickInternal(ResolveNowSeconds(), Time.unscaledDeltaTime);
        }

        private void OnDisable()
        {
            aimRequested = false;
            effectiveAiming = false;
            triggerHeld = false;
            if (inventory != null && inventory.WeaponViewmodel != null)
            {
                inventory.WeaponViewmodel.SetAiming(false);
                inventory.WeaponViewmodel.SetSwayInput(Vector2.zero);
                inventory.WeaponViewmodel.SetScopeOccluded(false);
            }

            if (scopeOverlay != null)
            {
                scopeOverlay.SetPresentation(visible: false, alpha: 0f);
            }

            if (cameraRig != null)
            {
                if (cameraRig.WorldCamera != null && hipWorldFieldOfView > 0f)
                {
                    cameraRig.WorldCamera.fieldOfView = hipWorldFieldOfView;
                }

                if (cameraRig.WeaponCamera != null && hipWeaponFieldOfView > 0f)
                {
                    cameraRig.WeaponCamera.fieldOfView = hipWeaponFieldOfView;
                }
            }
        }

        private void OnDestroy()
        {
            timelineRecorder?.UnregisterWeaponSource(this);
            timelineRecorder = null;
        }

        public bool Initialize()
        {
            if (initialized)
            {
                return true;
            }

            if (inventory == null)
            {
                inventory = GetComponent<WeaponInventory>();
            }

            if (cameraRig == null)
            {
                cameraRig = GetComponent<FirstPersonCameraRig>();
            }

            if (ownerRoot == null)
            {
                ownerRoot = transform;
            }

            if (playerController == null)
            {
                playerController = GetComponent<FirstPersonPlayerController>();
            }

            if (scopeOverlay == null)
            {
                scopeOverlay = GetComponentInChildren<WeaponScopeOverlay>(
                    includeInactive: true);
            }

            if (inventory == null ||
                cameraRig == null ||
                cameraRig.WorldCamera == null ||
                cameraRig.WeaponCamera == null ||
                !TryBuildExcludedLayerMask(out excludedAimLayerMask) ||
                !inventory.Initialize(ResolveNowSeconds()))
            {
                Debug.LogError(
                    "[ImpactLab] WeaponController requires inventory, camera rig, " +
                    "PlayerWeapon/ReplayGhost layers and four valid weapon definitions.",
                    this);
                return false;
            }

            maximumAimDistanceMeters = ClampFinite(
                maximumAimDistanceMeters,
                AimDistanceMinimumMeters,
                AimDistanceMaximumMeters,
                1000f);
            hipWorldFieldOfView = cameraRig.WorldCamera.fieldOfView;
            hipWeaponFieldOfView = cameraRig.WeaponCamera.fieldOfView;
            ResolveServices();
            initialized = true;
            return true;
        }

        public void SetPresentationInput(
            bool wantsAim,
            Vector2 lookInput,
            bool wantsFireHeld)
        {
            aimRequested = wantsAim;
            presentationLookInput = lookInput;
            triggerHeld = wantsFireHeld;
        }

        public bool TryFire()
        {
            using (FireMarker.Auto())
            {
                if (!initialized && !Initialize())
                {
                    return RejectFire(WeaponFireRejection.NotInitialized);
                }

                ResolveServices();
                if (simulationClock == null ||
                    simulationClock.IsDisposed ||
                    simulationClock.Mode != SimulationMode.LiveRecording)
                {
                    return RejectFire(WeaponFireRejection.SimulationNotLive);
                }

                if (projectilePool == null || !projectilePool.IsConfigured)
                {
                    return RejectFire(WeaponFireRejection.PoolUnavailable);
                }

                WeaponDefinition definition = inventory.CurrentDefinition;
                if (definition == null)
                {
                    return RejectFire(WeaponFireRejection.NoWeaponEquipped);
                }

                bool canInterruptPerShellReload =
                    inventory.CurrentState == WeaponState.Reloading &&
                    definition.ReloadMode == WeaponReloadMode.PerShell &&
                    inventory.CurrentAmmunition.CanFire;
                if (inventory.CurrentState != WeaponState.Idle &&
                    !canInterruptPerShellReload)
                {
                    return RejectFire(WeaponFireRejection.WeaponBusy);
                }

                if (!inventory.CurrentAmmunition.CanFire)
                {
                    return RejectFire(WeaponFireRejection.EmptyMagazine);
                }

                if (!projectilePool.CanSpawnBatch(
                        definition.ProjectileArchetype,
                        definition.PelletsPerShot))
                {
                    return RejectFire(
                        WeaponFireRejection.PoolCapacityInsufficient);
                }

                if (!TryBuildAimSolution(
                        out Vector3 muzzlePosition,
                        out Vector3 aimPoint,
                        out Vector3 baseDirection,
                        out WeaponFireRejection aimFailure))
                {
                    return RejectFire(aimFailure);
                }

                if (nextShotSequence == 0UL)
                {
                    return RejectFire(WeaponFireRejection.InvalidDefinition);
                }

                SimulationTimestamp timestamp =
                    simulationClock.CreateEventTimestamp();
                ulong shotSequence = nextShotSequence;
                nextShotSequence++;
                uint spreadSeed = BuildSpreadSeed(
                    definition,
                    in timestamp,
                    shotSequence);
                if (!FireRequest.TryCreate(
                        in timestamp,
                        definition.StableId,
                        inventory.SelectedSlotIndex,
                        shotSequence,
                        definition.ProjectileArchetype,
                        muzzlePosition,
                        aimPoint,
                        baseDirection,
                        definition.MuzzleVelocityMetersPerSecond,
                        definition.ProjectileMassKilograms,
                        definition.GravityScale,
                        definition.LinearDragPerSecond,
                        definition.MaximumLifetimeSeconds,
                        definition.MaximumRangeMeters,
                        definition.RequestedImpactRadiusMeters,
                        definition.PelletsPerShot,
                        definition.SpreadHalfAngleDegrees,
                        spreadSeed,
                        definition.DeformationEnergyMultiplier,
                        definition.DeformationRadiusMultiplier,
                        out FireRequest request,
                        out _))
                {
                    return RejectFire(WeaponFireRejection.InvalidDefinition);
                }

                float finalRadius =
                    definition.RequestedImpactRadiusMeters *
                    definition.DeformationRadiusMultiplier;
                if (!ProjectileLaunchParameters.TryCreate(
                        definition.ProjectileMassKilograms,
                        definition.GravityScale,
                        definition.LinearDragPerSecond,
                        definition.MaximumLifetimeSeconds,
                        definition.MaximumRangeMeters,
                        finalRadius,
                        definition.DeformationEnergyMultiplier,
                        out ProjectileLaunchParameters launchParameters))
                {
                    return RejectFire(WeaponFireRejection.InvalidDefinition);
                }

                GrenadeFlightParameters grenadeParameters = default;
                if (definition.ProjectileArchetype ==
                        ProjectileArchetype.GrenadeShell &&
                    !definition.TryBuildGrenadeFlightParameters(
                        out grenadeParameters))
                {
                    return RejectFire(WeaponFireRejection.InvalidDefinition);
                }

                double nowSeconds = simulationClock.SimulationTimeSeconds;
                if (!inventory.TryBeginFire(
                        nowSeconds,
                        out WeaponStateTransition beginTransition))
                {
                    return RejectFire(
                        inventory.CurrentAmmunition.CanFire
                            ? WeaponFireRejection.WeaponBusy
                            : WeaponFireRejection.EmptyMagazine);
                }

                int spawnedCount = 0;
                lastSpawnedProjectileCount = 0;
                ProjectileHandle firstHandle = default;
                for (int pelletIndex = 0;
                     pelletIndex < request.PelletCount;
                     pelletIndex++)
                {
                    if (!request.TryGetProjectileDirection(
                            pelletIndex,
                            out Vector3 pelletDirection) ||
                        !request.TryGetPelletSeed(
                            pelletIndex,
                            out uint pelletSeed) ||
                        !ProjectileReplayIdentity.TryCreate(
                            request.WeaponId,
                            request.ShotSequence,
                            pelletIndex,
                            pelletSeed,
                            out ProjectileReplayIdentity replayIdentity))
                    {
                        inventory.CompleteFailedFire(
                            nowSeconds,
                            in beginTransition);
                        return CompleteRejectedRequest(
                            in request,
                            WeaponFireRejection.InvalidDefinition,
                            spawnedCount,
                            in firstHandle);
                    }

                    var spawnRequest = new ProjectileSpawnRequest(
                        request.Archetype,
                        request.MuzzlePositionMeters,
                        pelletDirection *
                        request.MuzzleVelocityMetersPerSecond,
                        ownerRoot,
                        in launchParameters,
                        in replayIdentity,
                        in grenadeParameters);
                    if (!projectilePool.TrySpawn(
                            in spawnRequest,
                            out ProjectileHandle handle,
                            out _))
                    {
                        inventory.CompleteFailedFire(
                            nowSeconds,
                            in beginTransition);
                        return CompleteRejectedRequest(
                            in request,
                            WeaponFireRejection.ProjectileSpawnFailed,
                            spawnedCount,
                            in firstHandle);
                    }

                    if (spawnedCount == 0)
                    {
                        firstHandle = handle;
                    }

                    lastSpawnedProjectileHandles[spawnedCount] = handle;
                    lastSpawnedProjectileSeeds[spawnedCount] = pelletSeed;
                    spawnedCount++;
                }

                if (!inventory.CommitFire(
                        nowSeconds,
                        in beginTransition,
                        out _))
                {
                    return CompleteRejectedRequest(
                        in request,
                        WeaponFireRejection.ProjectileSpawnFailed,
                        spawnedCount,
                        in firstHandle);
                }

                inventory.WeaponViewmodel.NotifyFire();
                if (playerController != null)
                {
                    playerController.ApplyCameraRecoil(
                        definition.CameraRecoilPitchDegrees,
                        definition.CameraRecoilRecoveryDegreesPerSecond);
                }

                FireRequested?.Invoke(request);
                acceptedFireCount++;
                lastFireRejection = WeaponFireRejection.None;
                lastSpawnedProjectileCount = spawnedCount;
                lastShotDiagnostics = new WeaponShotDiagnostics(
                    request.WeaponId,
                    request.ShotSequence,
                    request.SpreadSeed,
                    request.PelletCount,
                    spawnedCount,
                    WeaponFireRejection.None);
                var result = new WeaponFireResult(
                    in request,
                    WeaponFireRejection.None,
                    spawnedCount,
                    in firstHandle);
                FireCompleted?.Invoke(result);
                return true;
            }
        }

        public bool TryReload()
        {
            if (!initialized && !Initialize())
            {
                return false;
            }

            ResolveServices();
            if (simulationClock == null ||
                simulationClock.IsDisposed ||
                simulationClock.Mode != SimulationMode.LiveRecording)
            {
                return false;
            }

            return inventory.TryBeginReload(
                simulationClock.SimulationTimeSeconds);
        }

        public bool TryGetLastSpawnedProjectile(
            int projectileIndex,
            out ProjectileHandle handle,
            out uint pelletSeed)
        {
            if (projectileIndex < 0 ||
                projectileIndex >= lastSpawnedProjectileCount)
            {
                handle = default;
                pelletSeed = 0u;
                return false;
            }

            handle = lastSpawnedProjectileHandles[projectileIndex];
            pelletSeed = lastSpawnedProjectileSeeds[projectileIndex];
            return handle.IsValid && pelletSeed != 0u;
        }

        public bool TrySelectSlot(int zeroBasedIndex)
        {
            if (!CanProcessGameplayCommand())
            {
                return false;
            }

            return inventory.TrySelectSlot(
                zeroBasedIndex,
                simulationClock.SimulationTimeSeconds);
        }

        public bool SelectNext()
        {
            if (!CanProcessGameplayCommand())
            {
                return false;
            }

            return inventory.SelectNext(simulationClock.SimulationTimeSeconds);
        }

        public bool SelectPrevious()
        {
            if (!CanProcessGameplayCommand())
            {
                return false;
            }

            return inventory.SelectPrevious(simulationClock.SimulationTimeSeconds);
        }

        internal bool TryResolveAimForTests(
            out Vector3 muzzlePosition,
            out Vector3 aimPoint,
            out Vector3 direction,
            out WeaponFireRejection rejection)
        {
            return TryBuildAimSolution(
                out muzzlePosition,
                out aimPoint,
                out direction,
                out rejection);
        }

        internal void TickForTests(double nowSeconds, float unscaledDeltaTimeSeconds)
        {
            TickInternal(nowSeconds, unscaledDeltaTimeSeconds);
        }

        internal void ConfigureForTests(
            WeaponInventory configuredInventory,
            FirstPersonCameraRig configuredCameraRig,
            ISimulationClock clock,
            ProjectilePool pool,
            Transform configuredOwnerRoot,
            int collisionMask,
            FirstPersonPlayerController configuredPlayerController = null,
            WeaponScopeOverlay configuredScopeOverlay = null)
        {
            inventory = configuredInventory;
            cameraRig = configuredCameraRig;
            simulationClock = clock;
            projectilePool = pool;
            ownerRoot = configuredOwnerRoot;
            playerController = configuredPlayerController;
            scopeOverlay = configuredScopeOverlay;
            aimCollisionMask = collisionMask;
            initialized = false;
        }

        private void TickInternal(double nowSeconds, float unscaledDeltaTimeSeconds)
        {
            ResolveServices();
            bool gameplayStateMayAdvance =
                simulationClock == null ||
                (!simulationClock.IsDisposed &&
                 simulationClock.Mode == SimulationMode.LiveRecording);
            if (gameplayStateMayAdvance)
            {
                inventory.AdvanceCurrent(nowSeconds);
            }

            WeaponDefinition definition = inventory.CurrentDefinition;
            effectiveAiming =
                aimRequested &&
                definition != null &&
                IsAimPresentationState(inventory.CurrentState);
            PlayerWeaponViewmodel viewmodel = inventory.WeaponViewmodel;
            if (viewmodel != null)
            {
                viewmodel.SetAiming(effectiveAiming);
                viewmodel.SetSwayInput(presentationLookInput);
                viewmodel.SetOperationState(
                    inventory.CurrentState,
                    inventory.GetCurrentStateProgress(nowSeconds));
                viewmodel.TickPresentation(unscaledDeltaTimeSeconds);
            }

            TickFieldOfView(definition, unscaledDeltaTimeSeconds);
            TickScopePresentation(definition, viewmodel);
            if (gameplayStateMayAdvance &&
                triggerHeld &&
                definition != null &&
                definition.FireMode == WeaponFireMode.Automatic &&
                inventory.CurrentState == WeaponState.Idle)
            {
                TryFire();
            }
        }

        private void TickFieldOfView(
            WeaponDefinition definition,
            float unscaledDeltaTimeSeconds)
        {
            if (cameraRig == null ||
                cameraRig.WorldCamera == null ||
                cameraRig.WeaponCamera == null ||
                definition == null ||
                float.IsNaN(unscaledDeltaTimeSeconds) ||
                float.IsInfinity(unscaledDeltaTimeSeconds) ||
                unscaledDeltaTimeSeconds <= 0f)
            {
                return;
            }

            float worldTarget =
                effectiveAiming
                    ? definition.AimFieldOfViewDegrees
                    : hipWorldFieldOfView;
            float weaponTarget = effectiveAiming
                ? Mathf.Max(
                    10f,
                    hipWeaponFieldOfView *
                    definition.AimFieldOfViewDegrees /
                    Mathf.Max(1f, hipWorldFieldOfView))
                : hipWeaponFieldOfView;
            float transitionSeconds =
                Mathf.Max(0.03f, definition.AimTransitionSeconds);
            float worldStep =
                Mathf.Abs(hipWorldFieldOfView - definition.AimFieldOfViewDegrees) /
                transitionSeconds *
                unscaledDeltaTimeSeconds;
            float weaponAimFieldOfView = Mathf.Max(
                10f,
                hipWeaponFieldOfView *
                definition.AimFieldOfViewDegrees /
                Mathf.Max(1f, hipWorldFieldOfView));
            float weaponStep =
                Mathf.Abs(hipWeaponFieldOfView - weaponAimFieldOfView) /
                transitionSeconds *
                unscaledDeltaTimeSeconds;
            cameraRig.WorldCamera.fieldOfView = Mathf.MoveTowards(
                cameraRig.WorldCamera.fieldOfView,
                worldTarget,
                worldStep);
            cameraRig.WeaponCamera.fieldOfView = Mathf.MoveTowards(
                cameraRig.WeaponCamera.fieldOfView,
                weaponTarget,
                weaponStep);
        }

        private void TickScopePresentation(
            WeaponDefinition definition,
            PlayerWeaponViewmodel viewmodel)
        {
            bool scopeRequested =
                effectiveAiming &&
                definition != null &&
                definition.AimPresentationMode ==
                    WeaponAimPresentationMode.ScopeOverlay;
            float alpha =
                scopeRequested && viewmodel != null ? viewmodel.AimBlend : 0f;
            if (scopeOverlay != null)
            {
                scopeOverlay.SetPresentation(scopeRequested, alpha);
            }

            if (viewmodel != null)
            {
                viewmodel.SetScopeOccluded(
                    scopeRequested && alpha > 0.0001f);
            }
        }

        private static bool IsAimPresentationState(WeaponState state)
        {
            return state == WeaponState.Idle ||
                   state == WeaponState.Firing ||
                   state == WeaponState.Cooldown;
        }

        private bool TryBuildAimSolution(
            out Vector3 muzzlePosition,
            out Vector3 aimPoint,
            out Vector3 direction,
            out WeaponFireRejection rejection)
        {
            using (AimMarker.Auto())
            {
                muzzlePosition = default;
                aimPoint = default;
                direction = default;
                rejection = WeaponFireRejection.InvalidAim;
                Camera worldCamera = cameraRig != null
                    ? cameraRig.WorldCamera
                    : null;
                Transform muzzle = inventory != null
                    ? inventory.CurrentMuzzle
                    : null;
                if (worldCamera == null || muzzle == null)
                {
                    return false;
                }

                Vector3 cameraOrigin = worldCamera.transform.position;
                Vector3 cameraForward = worldCamera.transform.forward;
                muzzlePosition = muzzle.position;
                if (!IsFinite(cameraOrigin) ||
                    !IsFinite(cameraForward) ||
                    !IsFinite(muzzlePosition) ||
                    cameraForward.sqrMagnitude <= 0.000000000001f)
                {
                    return false;
                }

                cameraForward.Normalize();
                PhysicsScene physicsScene =
                    worldCamera.gameObject.scene.GetPhysicsScene();
                int effectiveMask = aimCollisionMask.value & ~excludedAimLayerMask;
                if (!physicsScene.IsValid() || effectiveMask == 0)
                {
                    return false;
                }

                Vector3 cameraToMuzzle = muzzlePosition - cameraOrigin;
                float cameraToMuzzleDistance = cameraToMuzzle.magnitude;
                bool pathOverflow = false;
                if (cameraToMuzzleDistance > 0.0001f &&
                    TryFindNearestValidHit(
                        physicsScene,
                        cameraOrigin,
                        cameraToMuzzle / cameraToMuzzleDistance,
                        cameraToMuzzleDistance,
                        effectiveMask,
                        out _,
                        out pathOverflow))
                {
                    rejection = pathOverflow
                        ? WeaponFireRejection.InvalidAim
                        : WeaponFireRejection.MuzzleObstructed;
                    return false;
                }

                if (pathOverflow)
                {
                    rejection = WeaponFireRejection.InvalidAim;
                    return false;
                }

                bool hasAimHit = TryFindNearestValidHit(
                    physicsScene,
                    cameraOrigin,
                    cameraForward,
                    maximumAimDistanceMeters,
                    effectiveMask,
                    out RaycastHit aimHit,
                    out bool aimOverflow);
                if (aimOverflow)
                {
                    rejection = WeaponFireRejection.InvalidAim;
                    return false;
                }

                if (hasAimHit)
                {
                    float muzzleProjection =
                        Vector3.Dot(cameraToMuzzle, cameraForward);
                    if (muzzleProjection > 0f &&
                        aimHit.distance + AimTieEpsilonMeters <
                        muzzleProjection)
                    {
                        rejection = WeaponFireRejection.MuzzleObstructed;
                        return false;
                    }

                    aimPoint = aimHit.point;
                }
                else
                {
                    aimPoint =
                        cameraOrigin +
                        cameraForward * maximumAimDistanceMeters;
                }

                Vector3 muzzleToAim = aimPoint - muzzlePosition;
                if (!ImpactUnitValidator.TryNormalizeDirection(
                        muzzleToAim,
                        out direction) ||
                    Vector3.Dot(direction, cameraForward) <= 0.0001f)
                {
                    rejection = WeaponFireRejection.InvalidAim;
                    return false;
                }

                rejection = WeaponFireRejection.None;
                return true;
            }
        }

        private bool TryFindNearestValidHit(
            PhysicsScene physicsScene,
            Vector3 origin,
            Vector3 direction,
            float maximumDistance,
            int mask,
            out RaycastHit nearest,
            out bool bufferOverflow)
        {
            nearest = default;
            bufferOverflow = false;
            int hitCount = physicsScene.Raycast(
                origin,
                direction,
                aimHits,
                maximumDistance,
                mask,
                QueryTriggerInteraction.Ignore);
            if (hitCount >= aimHits.Length)
            {
                bufferOverflow = true;
                return false;
            }

            float nearestDistance = float.PositiveInfinity;
            int nearestColliderId = int.MaxValue;
            bool found = false;
            for (int index = 0; index < hitCount; index++)
            {
                RaycastHit hit = aimHits[index];
                Collider collider = hit.collider;
                if (collider == null ||
                    hit.distance < 0f ||
                    hit.distance > maximumDistance + AimTieEpsilonMeters ||
                    IsOwnerCollider(collider))
                {
                    continue;
                }

                int colliderId = collider.GetInstanceID();
                if (!found ||
                    hit.distance < nearestDistance - AimTieEpsilonMeters ||
                    (Mathf.Abs(hit.distance - nearestDistance) <=
                     AimTieEpsilonMeters &&
                     colliderId < nearestColliderId))
                {
                    nearest = hit;
                    nearestDistance = hit.distance;
                    nearestColliderId = colliderId;
                    found = true;
                }
            }

            return found;
        }

        private bool CanProcessGameplayCommand()
        {
            if (!initialized && !Initialize())
            {
                return false;
            }

            ResolveServices();
            return simulationClock != null &&
                   !simulationClock.IsDisposed &&
                   simulationClock.Mode == SimulationMode.LiveRecording;
        }

        private bool IsOwnerCollider(Collider collider)
        {
            if (ownerRoot == null || collider == null)
            {
                return false;
            }

            Transform colliderTransform = collider.transform;
            return colliderTransform == ownerRoot ||
                   colliderTransform.IsChildOf(ownerRoot);
        }

        private uint BuildSpreadSeed(
            WeaponDefinition definition,
            in SimulationTimestamp timestamp,
            ulong shotSequence)
        {
            if (definition.SpreadSeedPolicy == SpreadSeedPolicy.SimulationEvent)
            {
                return timestamp.DeterministicSeed != 0u
                    ? timestamp.DeterministicSeed
                    : 1u;
            }

            uint sequenceLow = unchecked((uint)shotSequence);
            uint sequenceHigh = unchecked((uint)(shotSequence >> 32));
            // Separate hash rounds avoid the cancellation that occurs when two counters advance
            // in lockstep. Both halves remain part of the replay-stable shot identity.
            uint seed = DeterministicImpactRandom.Hash(
                definition.StableId,
                sequenceLow ^ 0xA511E9B3u);
            seed = DeterministicImpactRandom.Hash(
                seed,
                sequenceHigh ^ 0x63D83595u);
            return seed != 0u ? seed : 1u;
        }

        private bool RejectFire(WeaponFireRejection rejection)
        {
            rejectedFireCount++;
            lastFireRejection = rejection;
            FireRejected?.Invoke(rejection);
            return false;
        }

        private bool CompleteRejectedRequest(
            in FireRequest request,
            WeaponFireRejection rejection,
            int spawnedCount,
            in ProjectileHandle firstHandle)
        {
            rejectedFireCount++;
            lastFireRejection = rejection;
            lastSpawnedProjectileCount = spawnedCount;
            lastShotDiagnostics = new WeaponShotDiagnostics(
                request.WeaponId,
                request.ShotSequence,
                request.SpreadSeed,
                request.PelletCount,
                spawnedCount,
                rejection);
            FireRejected?.Invoke(rejection);
            var result = new WeaponFireResult(
                in request,
                rejection,
                spawnedCount,
                in firstHandle);
            FireCompleted?.Invoke(result);
            return false;
        }

        private void ResolveServices()
        {
            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            TimelineRecorder currentRecorder =
                bootstrap != null ? bootstrap.TimelineRecorder : null;
            if (!ReferenceEquals(timelineRecorder, currentRecorder))
            {
                timelineRecorder?.UnregisterWeaponSource(this);
                timelineRecorder = currentRecorder;
                timelineRecorder?.RegisterWeaponSource(this);
            }

            if (simulationClock != null &&
                !simulationClock.IsDisposed &&
                projectilePool != null)
            {
                return;
            }

            if (bootstrap != null)
            {
                simulationClock = bootstrap.SimulationClock;
                projectilePool = bootstrap.ProjectilePool;
            }
        }

        private double ResolveNowSeconds()
        {
            ResolveServices();
            return simulationClock != null && !simulationClock.IsDisposed
                ? simulationClock.SimulationTimeSeconds
                : Time.unscaledTimeAsDouble;
        }

        private static bool TryBuildExcludedLayerMask(out int mask)
        {
            mask = 0;
            int playerWeaponLayer =
                LayerMask.NameToLayer(FirstPersonCameraRig.PlayerWeaponLayerName);
            int replayGhostLayer = LayerMask.NameToLayer("ReplayGhost");
            if (playerWeaponLayer < 0 || replayGhostLayer < 0)
            {
                return false;
            }

            mask = (1 << playerWeaponLayer) | (1 << replayGhostLayer);
            return true;
        }

        private void OnValidate()
        {
            maximumAimDistanceMeters = ClampFinite(
                maximumAimDistanceMeters,
                AimDistanceMinimumMeters,
                AimDistanceMaximumMeters,
                1000f);
        }

        private static float ClampFinite(
            float value,
            float minimum,
            float maximum,
            float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? fallback
                : Mathf.Clamp(value, minimum, maximum);
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) &&
                   !float.IsInfinity(value.x) &&
                   !float.IsNaN(value.y) &&
                   !float.IsInfinity(value.y) &&
                   !float.IsNaN(value.z) &&
                   !float.IsInfinity(value.z);
        }
    }
}
