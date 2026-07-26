using System;
using ImpactLab.Impacts;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using UnityEngine;

namespace ImpactLab.Weapons
{
    public enum WeaponFireMode
    {
        SemiAutomatic = 0,
        Automatic = 1
    }

    public enum WeaponReloadMode
    {
        Magazine = 0,
        PerShell = 1
    }

    public enum WeaponState
    {
        Unequipped = 0,
        Equipping = 1,
        Idle = 2,
        Firing = 3,
        Cooldown = 4,
        Reloading = 5
    }

    public enum WeaponTransitionCause
    {
        None = 0,
        EquipRequested = 1,
        EquipCompleted = 2,
        FireStarted = 3,
        FireCommitted = 4,
        CooldownCompleted = 5,
        ReloadStarted = 6,
        ReloadCompleted = 7,
        Unequipped = 8,
        ReloadInterrupted = 9
    }

    public enum SpreadSeedPolicy
    {
        SimulationEvent = 0,
        StableWeaponSequence = 1
    }

    public enum WeaponAimPresentationMode
    {
        Standard = 0,
        ScopeOverlay = 1
    }

    public enum WeaponFireRejection
    {
        None = 0,
        NotInitialized = 1,
        SimulationNotLive = 2,
        NoWeaponEquipped = 3,
        WeaponBusy = 4,
        EmptyMagazine = 5,
        InvalidDefinition = 6,
        InvalidAim = 7,
        MuzzleObstructed = 8,
        PoolUnavailable = 9,
        PoolCapacityInsufficient = 10,
        ProjectileSpawnFailed = 11
    }

    [Flags]
    public enum FireRequestValidationError
    {
        None = 0,
        InvalidTimestamp = 1 << 0,
        InvalidWeaponId = 1 << 1,
        InvalidSlot = 1 << 2,
        InvalidShotSequence = 1 << 3,
        InvalidArchetype = 1 << 4,
        InvalidMuzzle = 1 << 5,
        InvalidAimPoint = 1 << 6,
        InvalidDirection = 1 << 7,
        InvalidMuzzleVelocity = 1 << 8,
        InvalidProjectileMass = 1 << 9,
        InvalidGravity = 1 << 10,
        InvalidDrag = 1 << 11,
        InvalidLifetime = 1 << 12,
        InvalidRange = 1 << 13,
        InvalidPelletCount = 1 << 14,
        InvalidSpread = 1 << 15,
        InvalidDeformationMultiplier = 1 << 16,
        InvalidImpactRadius = 1 << 17
    }

    public readonly struct WeaponStateTransition
    {
        internal WeaponStateTransition(
            WeaponState previous,
            WeaponState current,
            WeaponTransitionCause cause,
            double atSimulationSeconds)
        {
            Previous = previous;
            Current = current;
            Cause = cause;
            AtSimulationSeconds = atSimulationSeconds;
        }

        public WeaponState Previous { get; }
        public WeaponState Current { get; }
        public WeaponTransitionCause Cause { get; }
        public double AtSimulationSeconds { get; }
        public bool IsValid => Previous != Current && IsFinite(AtSimulationSeconds);

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0d;
        }
    }

    public readonly struct AmmoSnapshot
    {
        public AmmoSnapshot(int magazineCapacity, int magazineRounds, int reserveRounds)
        {
            MagazineCapacity = magazineCapacity;
            MagazineRounds = magazineRounds;
            ReserveRounds = reserveRounds;
        }

        public int MagazineCapacity { get; }
        public int MagazineRounds { get; }
        public int ReserveRounds { get; }
        public bool CanFire => MagazineRounds > 0;
        public bool CanReload =>
            MagazineRounds < MagazineCapacity && ReserveRounds > 0;
    }

    /// <summary>
    /// Mutable runtime ammunition state. It is a reference type deliberately: an inventory slot
    /// cannot accidentally mutate a copied struct and lose a round transfer.
    /// </summary>
    public sealed class AmmoState
    {
        public AmmoState(int magazineCapacity, int magazineRounds, int reserveRounds)
        {
            if (magazineCapacity <= 0 ||
                magazineRounds < 0 ||
                magazineRounds > magazineCapacity ||
                reserveRounds < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(magazineCapacity),
                    "Weapon ammunition counts must be non-negative and fit the magazine.");
            }

            MagazineCapacity = magazineCapacity;
            MagazineRounds = magazineRounds;
            ReserveRounds = reserveRounds;
        }

        public int MagazineCapacity { get; }
        public int MagazineRounds { get; private set; }
        public int ReserveRounds { get; private set; }
        public bool CanFire => MagazineRounds > 0;
        public bool CanReload =>
            MagazineRounds < MagazineCapacity && ReserveRounds > 0;
        public AmmoSnapshot Snapshot =>
            new AmmoSnapshot(MagazineCapacity, MagazineRounds, ReserveRounds);

        public bool TryConsumeRound()
        {
            if (MagazineRounds <= 0)
            {
                return false;
            }

            MagazineRounds--;
            return true;
        }

        public int CompleteReload()
        {
            return CompleteReload(int.MaxValue);
        }

        public int CompleteReload(int maximumRounds)
        {
            if (maximumRounds <= 0)
            {
                return 0;
            }

            int room = Mathf.Min(
                MagazineCapacity - MagazineRounds,
                maximumRounds);
            int transferred = Mathf.Min(room, ReserveRounds);
            MagazineRounds += transferred;
            ReserveRounds -= transferred;
            return transferred;
        }
    }

    /// <summary>
    /// Immutable, allocation-free and replay-safe description of one accepted trigger pull.
    /// It records the physical Muzzle origin separately from the camera-derived convergence point.
    /// </summary>
    public readonly struct FireRequest
    {
        private readonly byte factoryMarker;

        private FireRequest(
            in SimulationTimestamp timestamp,
            uint weaponId,
            int slotIndex,
            ulong shotSequence,
            ProjectileArchetype archetype,
            Vector3 muzzlePositionMeters,
            Vector3 aimPointMeters,
            Vector3 baseDirection,
            float muzzleVelocityMetersPerSecond,
            float projectileMassKilograms,
            float gravityScale,
            float linearDragPerSecond,
            float maximumLifetimeSeconds,
            float maximumRangeMeters,
            float requestedImpactRadiusMeters,
            int pelletCount,
            float spreadHalfAngleDegrees,
            uint spreadSeed,
            float deformationEnergyMultiplier,
            float deformationRadiusMultiplier)
        {
            Timestamp = timestamp;
            WeaponId = weaponId;
            SlotIndex = slotIndex;
            ShotSequence = shotSequence;
            Archetype = archetype;
            MuzzlePositionMeters = muzzlePositionMeters;
            AimPointMeters = aimPointMeters;
            BaseDirection = baseDirection;
            MuzzleVelocityMetersPerSecond = muzzleVelocityMetersPerSecond;
            ProjectileMassKilograms = projectileMassKilograms;
            GravityScale = gravityScale;
            LinearDragPerSecond = linearDragPerSecond;
            MaximumLifetimeSeconds = maximumLifetimeSeconds;
            MaximumRangeMeters = maximumRangeMeters;
            RequestedImpactRadiusMeters = requestedImpactRadiusMeters;
            PelletCount = pelletCount;
            SpreadHalfAngleDegrees = spreadHalfAngleDegrees;
            SpreadSeed = spreadSeed;
            DeformationEnergyMultiplier = deformationEnergyMultiplier;
            DeformationRadiusMultiplier = deformationRadiusMultiplier;
            factoryMarker = 1;
        }

        public SimulationTimestamp Timestamp { get; }
        public uint WeaponId { get; }
        public int SlotIndex { get; }
        public ulong ShotSequence { get; }
        public ProjectileArchetype Archetype { get; }
        public Vector3 MuzzlePositionMeters { get; }
        public Vector3 AimPointMeters { get; }
        public Vector3 BaseDirection { get; }
        public float MuzzleVelocityMetersPerSecond { get; }
        public float ProjectileMassKilograms { get; }
        public float GravityScale { get; }
        public float LinearDragPerSecond { get; }
        public float MaximumLifetimeSeconds { get; }
        public float MaximumRangeMeters { get; }
        public float RequestedImpactRadiusMeters { get; }
        public int PelletCount { get; }
        public float SpreadHalfAngleDegrees { get; }
        public uint SpreadSeed { get; }
        public float DeformationEnergyMultiplier { get; }
        public float DeformationRadiusMultiplier { get; }
        public bool IsValid => factoryMarker == 1;

        public static bool TryCreate(
            in SimulationTimestamp timestamp,
            uint weaponId,
            int slotIndex,
            ulong shotSequence,
            ProjectileArchetype archetype,
            Vector3 muzzlePositionMeters,
            Vector3 aimPointMeters,
            Vector3 baseDirection,
            float muzzleVelocityMetersPerSecond,
            float projectileMassKilograms,
            float gravityScale,
            float linearDragPerSecond,
            float maximumLifetimeSeconds,
            float maximumRangeMeters,
            float requestedImpactRadiusMeters,
            int pelletCount,
            float spreadHalfAngleDegrees,
            uint spreadSeed,
            float deformationEnergyMultiplier,
            float deformationRadiusMultiplier,
            out FireRequest request,
            out FireRequestValidationError errors)
        {
            errors = FireRequestValidationError.None;
            if (!timestamp.IsClockIssued)
            {
                errors |= FireRequestValidationError.InvalidTimestamp;
            }

            if (weaponId == 0u)
            {
                errors |= FireRequestValidationError.InvalidWeaponId;
            }

            if (slotIndex < 0 || slotIndex >= Player.PlayerWeaponViewmodel.RequiredSlotCount)
            {
                errors |= FireRequestValidationError.InvalidSlot;
            }

            if (shotSequence == 0UL)
            {
                errors |= FireRequestValidationError.InvalidShotSequence;
            }

            if (archetype < ProjectileArchetype.PistolBullet ||
                archetype > ProjectileArchetype.GrenadeShell)
            {
                errors |= FireRequestValidationError.InvalidArchetype;
            }

            if (!IsFinite(muzzlePositionMeters))
            {
                errors |= FireRequestValidationError.InvalidMuzzle;
            }

            if (!IsFinite(aimPointMeters))
            {
                errors |= FireRequestValidationError.InvalidAimPoint;
            }

            if (!ImpactUnitValidator.TryNormalizeDirection(
                    baseDirection,
                    out Vector3 normalizedDirection))
            {
                errors |= FireRequestValidationError.InvalidDirection;
            }

            if (!IsFiniteInRange(muzzleVelocityMetersPerSecond, 0.01f, 20000f))
            {
                errors |= FireRequestValidationError.InvalidMuzzleVelocity;
            }

            if (!IsFiniteInRange(projectileMassKilograms, 0.0001f, 1000f))
            {
                errors |= FireRequestValidationError.InvalidProjectileMass;
            }

            if (!IsFiniteInRange(gravityScale, 0f, 10f))
            {
                errors |= FireRequestValidationError.InvalidGravity;
            }

            if (!IsFiniteInRange(linearDragPerSecond, 0f, 10f))
            {
                errors |= FireRequestValidationError.InvalidDrag;
            }

            if (!IsFiniteInRange(maximumLifetimeSeconds, 0.01f, 60f))
            {
                errors |= FireRequestValidationError.InvalidLifetime;
            }

            if (!IsFiniteInRange(maximumRangeMeters, 0.01f, 5000f))
            {
                errors |= FireRequestValidationError.InvalidRange;
            }

            if (!IsFiniteInRange(requestedImpactRadiusMeters, 0.001f, 10f))
            {
                errors |= FireRequestValidationError.InvalidImpactRadius;
            }

            if (pelletCount < 1 || pelletCount > 64)
            {
                errors |= FireRequestValidationError.InvalidPelletCount;
            }

            if (!IsFiniteInRange(spreadHalfAngleDegrees, 0f, 20f))
            {
                errors |= FireRequestValidationError.InvalidSpread;
            }

            if (!IsFiniteInRange(deformationEnergyMultiplier, 0.01f, 100f) ||
                !IsFiniteInRange(deformationRadiusMultiplier, 0.01f, 100f))
            {
                errors |= FireRequestValidationError.InvalidDeformationMultiplier;
            }

            if (errors != FireRequestValidationError.None)
            {
                request = default;
                return false;
            }

            request = new FireRequest(
                in timestamp,
                weaponId,
                slotIndex,
                shotSequence,
                archetype,
                muzzlePositionMeters,
                aimPointMeters,
                normalizedDirection,
                muzzleVelocityMetersPerSecond,
                projectileMassKilograms,
                gravityScale,
                linearDragPerSecond,
                maximumLifetimeSeconds,
                maximumRangeMeters,
                requestedImpactRadiusMeters,
                pelletCount,
                spreadHalfAngleDegrees,
                spreadSeed,
                deformationEnergyMultiplier,
                deformationRadiusMultiplier);
            return true;
        }

        public bool TryGetProjectileDirection(int pelletIndex, out Vector3 direction)
        {
            if (!IsValid || pelletIndex < 0 || pelletIndex >= PelletCount)
            {
                direction = default;
                return false;
            }

            if (PelletCount == 1 || SpreadHalfAngleDegrees <= 0f)
            {
                direction = BaseDirection;
                return true;
            }

            if (!TryGetPelletSeed(pelletIndex, out uint pelletSeed))
            {
                direction = default;
                return false;
            }

            return DeterministicImpactRandom.TrySampleConeDirection(
                BaseDirection,
                SpreadHalfAngleDegrees,
                pelletSeed,
                0u,
                out direction);
        }

        public bool TryGetPelletSeed(int pelletIndex, out uint pelletSeed)
        {
            if (!IsValid || pelletIndex < 0 || pelletIndex >= PelletCount)
            {
                pelletSeed = 0u;
                return false;
            }

            pelletSeed = DeterministicImpactRandom.Hash(
                SpreadSeed,
                unchecked((uint)pelletIndex + 1u));
            if (pelletSeed == 0u)
            {
                pelletSeed = 1u;
            }

            return true;
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFiniteInRange(float value, float minimum, float maximum)
        {
            return IsFinite(value) && value >= minimum && value <= maximum;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    public readonly struct WeaponSelectionEvent
    {
        public WeaponSelectionEvent(
            int previousSlotIndex,
            int currentSlotIndex,
            uint weaponId,
            string displayName)
        {
            PreviousSlotIndex = previousSlotIndex;
            CurrentSlotIndex = currentSlotIndex;
            WeaponId = weaponId;
            DisplayName = displayName;
        }

        public int PreviousSlotIndex { get; }
        public int CurrentSlotIndex { get; }
        public uint WeaponId { get; }
        public string DisplayName { get; }
    }

    public readonly struct WeaponAmmoEvent
    {
        public WeaponAmmoEvent(
            int slotIndex,
            uint weaponId,
            in AmmoSnapshot ammunition)
        {
            SlotIndex = slotIndex;
            WeaponId = weaponId;
            Ammunition = ammunition;
        }

        public int SlotIndex { get; }
        public uint WeaponId { get; }
        public AmmoSnapshot Ammunition { get; }
    }

    public readonly struct WeaponStateEvent
    {
        public WeaponStateEvent(
            int slotIndex,
            uint weaponId,
            in WeaponStateTransition transition)
        {
            SlotIndex = slotIndex;
            WeaponId = weaponId;
            Transition = transition;
        }

        public int SlotIndex { get; }
        public uint WeaponId { get; }
        public WeaponStateTransition Transition { get; }
    }

    public readonly struct WeaponFireResult
    {
        public WeaponFireResult(
            in FireRequest request,
            WeaponFireRejection rejection,
            int spawnedProjectileCount,
            in ProjectileHandle firstProjectile)
        {
            Request = request;
            Rejection = rejection;
            SpawnedProjectileCount = spawnedProjectileCount;
            FirstProjectile = firstProjectile;
        }

        public FireRequest Request { get; }
        public WeaponFireRejection Rejection { get; }
        public int SpawnedProjectileCount { get; }
        public ProjectileHandle FirstProjectile { get; }
        public bool Accepted =>
            Rejection == WeaponFireRejection.None &&
            SpawnedProjectileCount == Request.PelletCount;
    }

    /// <summary>
    /// Allocation-free summary of the last trigger transaction. Per-pellet handles remain
    /// queryable from WeaponController so diagnostics and replay do not allocate a collection.
    /// </summary>
    public readonly struct WeaponShotDiagnostics
    {
        internal WeaponShotDiagnostics(
            uint weaponId,
            ulong shotSequence,
            uint shotSeed,
            int requestedProjectileCount,
            int spawnedProjectileCount,
            WeaponFireRejection rejection)
        {
            WeaponId = weaponId;
            ShotSequence = shotSequence;
            ShotSeed = shotSeed;
            RequestedProjectileCount = requestedProjectileCount;
            SpawnedProjectileCount = spawnedProjectileCount;
            Rejection = rejection;
        }

        public uint WeaponId { get; }
        public ulong ShotSequence { get; }
        public uint ShotSeed { get; }
        public int RequestedProjectileCount { get; }
        public int SpawnedProjectileCount { get; }
        public int PelletCount => RequestedProjectileCount;
        public WeaponFireRejection Rejection { get; }
        public bool Accepted =>
            Rejection == WeaponFireRejection.None &&
            RequestedProjectileCount > 0 &&
            SpawnedProjectileCount == RequestedProjectileCount;
    }
}
