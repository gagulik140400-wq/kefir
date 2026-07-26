using ImpactLab.Explosions;
using ImpactLab.Projectiles;
using UnityEngine;

namespace ImpactLab.Weapons
{
    [CreateAssetMenu(
        fileName = "WD_NewWeapon",
        menuName = "Impact Lab/Weapons/Weapon Definition")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField]
        [Tooltip("Stable non-zero numeric ID recorded by UI and future replay events.")]
        private uint stableId = 1701u;

        [SerializeField]
        [Tooltip("Designer-facing weapon name.")]
        private string displayName = "Weapon";

        [Header("State and ammunition")]
        [SerializeField]
        [Tooltip("Trigger behavior. Automatic still obeys the clock-driven rate of fire.")]
        private WeaponFireMode fireMode = WeaponFireMode.SemiAutomatic;

        [SerializeField]
        [Tooltip("Maximum accepted trigger rate in rounds per minute.")]
        [Range(1f, 1800f)]
        private float roundsPerMinute = 300f;

        [SerializeField]
        [Tooltip("Rounds loaded when runtime inventory is initialized.")]
        [Range(1, 256)]
        private int magazineCapacity = 12;

        [SerializeField]
        [Tooltip("Spare rounds available when runtime inventory is initialized.")]
        [Range(0, 4096)]
        private int reserveRounds = 72;

        [SerializeField]
        [Tooltip("Clock time in seconds before ammunition is transferred into the magazine.")]
        [Range(0.05f, 10f)]
        private float reloadDurationSeconds = 1.2f;

        [SerializeField]
        [Tooltip("Magazine transfers all missing rounds at once; Per Shell transfers one round per clock-driven reload cycle.")]
        private WeaponReloadMode reloadMode = WeaponReloadMode.Magazine;

        [SerializeField]
        [Tooltip("Clock time in seconds before a newly selected weapon can fire.")]
        [Range(0f, 5f)]
        private float equipDurationSeconds = 0.2f;

        [Header("Projectile")]
        [SerializeField]
        [Tooltip("Logical family prewarmed by the central ProjectilePool.")]
        private ProjectileArchetype projectileArchetype =
            ProjectileArchetype.PistolBullet;

        [SerializeField]
        [Tooltip("Visual prefab expected for this projectile family. It is validated against the pool composition.")]
        private GameObject projectilePrefab;

        [SerializeField]
        [Tooltip("Physical muzzle speed in metres per second.")]
        [Range(0.01f, 20000f)]
        private float muzzleVelocityMetersPerSecond = 320f;

        [SerializeField]
        [Tooltip("Projectile mass in kilograms used for kinetic energy.")]
        [Range(0.0001f, 1000f)]
        private float projectileMassKilograms = 0.008f;

        [SerializeField]
        [Tooltip("Multiplier applied to Physics.gravity by the ballistic integrator.")]
        [Range(0f, 10f)]
        private float gravityScale = 1f;

        [SerializeField]
        [Tooltip("Linear drag coefficient in inverse seconds.")]
        [Range(0f, 10f)]
        private float linearDragPerSecond = 0.002f;

        [SerializeField]
        [Tooltip("Maximum flight time in seconds before pool return.")]
        [Range(0.01f, 60f)]
        private float maximumLifetimeSeconds = 3f;

        [SerializeField]
        [Tooltip("Maximum accumulated physical flight distance in metres.")]
        [Range(0.01f, 5000f)]
        private float maximumRangeMeters = 500f;

        [SerializeField]
        [Tooltip("Base deformation request radius in metres before the radius multiplier.")]
        [Range(0.001f, 10f)]
        private float requestedImpactRadiusMeters = 0.08f;

        [Header("Pellets and deformation")]
        [SerializeField]
        [Tooltip("Physical projectiles emitted by one accepted trigger pull. One ammunition round is consumed for the group.")]
        [Range(1, 64)]
        private int pelletsPerShot = 1;

        [SerializeField]
        [Tooltip("Deterministic cone half-angle in degrees.")]
        [Range(0f, 20f)]
        private float spreadHalfAngleDegrees = 0.15f;

        [SerializeField]
        [Tooltip("Policy used to derive replay-stable pellet spread.")]
        private SpreadSeedPolicy spreadSeedPolicy = SpreadSeedPolicy.SimulationEvent;

        [SerializeField]
        [Tooltip("Multiplier applied to physical kinetic energy before deformation dispatch.")]
        [Range(0.01f, 100f)]
        private float deformationEnergyMultiplier = 1f;

        [SerializeField]
        [Tooltip("Multiplier applied to the requested deformation radius.")]
        [Range(0.01f, 100f)]
        private float deformationRadiusMultiplier = 1f;

        [Header("Grenade flight and explosion")]
        [SerializeField]
        [Tooltip("Contact Or Fuse detonates on the first qualifying swept contact or at the fuse. Fuse Only permits deterministic analytic bounces before the fuse.")]
        private GrenadeDetonationMode grenadeDetonationMode =
            GrenadeDetonationMode.ContactOrFuse;

        [SerializeField]
        [Tooltip("Physical local-flight seconds before detonation. Demonstration speed scales the whole path and never turns this into a hitscan delay.")]
        [Range(0.05f, 60f)]
        private float grenadeFuseSeconds = 2.25f;

        [SerializeField]
        [Tooltip("Minimum swept contact speed in metres per second that qualifies for contact detonation.")]
        [Range(0f, 1000f)]
        private float grenadeMinimumContactSpeedMetersPerSecond = 2f;

        [SerializeField]
        [Tooltip("Maximum deterministic analytic bounces used only by Fuse Only mode. No Rigidbody is attached to the shell.")]
        [Range(0, 2)]
        private int grenadeMaximumBounceCount;

        [SerializeField]
        [Tooltip("Normal velocity retained by one analytic bounce, as a 0–1 coefficient.")]
        [Range(0f, 1f)]
        private float grenadeRestitution = 0.42f;

        [SerializeField]
        [Tooltip("Tangential velocity removed by one analytic bounce, as a 0–1 coefficient.")]
        [Range(0f, 1f)]
        private float grenadeFriction = 0.2f;

        [SerializeField]
        [Tooltip("Render-child axial spin in degrees per physical local-flight second. The projectile root remains at the swept sphere center.")]
        [Range(0f, 5000f)]
        private float grenadeSpinDegreesPerSecond = 720f;

        [SerializeField]
        [Tooltip("Maximum radial blast reach in metres. Receivers outside it receive no request.")]
        [Range(0.05f, 50f)]
        private float explosionRadiusMeters = 4.25f;

        [SerializeField]
        [Tooltip("Explicit deformation energy in joules at the blast centre before distance falloff.")]
        [Range(0.01f, 10000000f)]
        private float explosionPeakEnergyJoules = 2400f;

        [SerializeField]
        [Tooltip("Power applied to normalized linear distance falloff. 1 is strictly linear.")]
        [Range(0.1f, 8f)]
        private float explosionFalloffExponent = 1f;

        [SerializeField]
        [Tooltip("Requested surface deformation footprint in metres before distance scaling.")]
        [Range(0.001f, 10f)]
        private float explosionDeformationRadiusMeters = 0.24f;

        [SerializeField]
        [Tooltip("Virtual radial propagation speed in metres per second recorded in ImpactData. This does not move the explosion instantaneously through projectile space.")]
        [Range(0.1f, 1000f)]
        private float explosionPropagationSpeedMetersPerSecond = 40f;

        [SerializeField]
        [Tooltip("Maximum impulse in newton-seconds delivered to one allowed dynamic Rigidbody at blast centre.")]
        [Range(0f, 100000f)]
        private float explosionMaximumRigidbodyImpulseNewtonSeconds = 120f;

        [Header("First-person presentation")]
        [SerializeField]
        [Tooltip("Imported approved render-only viewmodel prefab for this inventory slot.")]
        private GameObject viewmodelPrefab;

        [SerializeField]
        [Tooltip("Backward local recoil distance in metres.")]
        [Range(0f, 0.15f)]
        private float recoilDistanceMeters = 0.025f;

        [SerializeField]
        [Tooltip("Upward procedural recoil rotation in degrees.")]
        [Range(0f, 45f)]
        private float recoilPitchDegrees = 4f;

        [SerializeField]
        [Tooltip("Procedural recoil recovery speed in metres per second.")]
        [Range(0.05f, 4f)]
        private float recoilReturnMetersPerSecond = 0.7f;

        [SerializeField]
        [Tooltip("Maximum local viewmodel sway displacement in metres.")]
        [Range(0f, 0.05f)]
        private float swayDistanceMeters = 0.009f;

        [SerializeField]
        [Tooltip("Maximum local viewmodel sway rotation in degrees.")]
        [Range(0f, 10f)]
        private float swayRotationDegrees = 1.8f;

        [SerializeField]
        [Tooltip("Procedural sway response in inverse seconds.")]
        [Range(0.1f, 40f)]
        private float swayResponsePerSecond = 12f;

        [SerializeField]
        [Tooltip("World-camera field of view while aiming, in degrees.")]
        [Range(10f, 80f)]
        private float aimFieldOfViewDegrees = 52f;

        [SerializeField]
        [Tooltip("Seconds required for an exact hip-to-aim or aim-to-hip FOV transition.")]
        [Range(0.03f, 1f)]
        private float aimTransitionSeconds = 0.14f;

        [SerializeField]
        [Tooltip("Presentation used while aiming. Scope Overlay adds no camera or gameplay simulation.")]
        private WeaponAimPresentationMode aimPresentationMode =
            WeaponAimPresentationMode.Standard;

        [SerializeField]
        [Tooltip("Upward world-camera kick per accepted shot, in degrees.")]
        [Range(0f, 20f)]
        private float cameraRecoilPitchDegrees = 1.2f;

        [SerializeField]
        [Tooltip("World-camera recoil recovery speed in degrees per unscaled second.")]
        [Range(0.1f, 60f)]
        private float cameraRecoilRecoveryDegreesPerSecond = 12f;

        [Header("Procedural mechanism")]
        [SerializeField]
        [Tooltip("Drive a pre-authored ProceduralBoltHandle from clock-normalized cooldown and reload progress.")]
        private bool usesProceduralBolt;

        [SerializeField]
        [Tooltip("Maximum rearward bolt travel in local metres.")]
        [Range(0f, 0.15f)]
        private float boltTravelMeters = 0.075f;

        [SerializeField]
        [Tooltip("Maximum procedural bolt-handle lift in local degrees.")]
        [Range(0f, 90f)]
        private float boltLiftDegrees = 55f;

        [SerializeField]
        [Tooltip("Drive a pre-authored ProceduralPumpHandle from clock-normalized cooldown progress.")]
        private bool usesProceduralPump;

        [SerializeField]
        [Tooltip("Maximum rearward pump travel in local metres.")]
        [Range(0f, 0.2f)]
        private float pumpTravelMeters = 0.105f;

        [Header("Optional feedback")]
        [SerializeField]
        [Tooltip("Pooled first-party muzzle flash prefab. Detailed weapon passes must assign one.")]
        private GameObject muzzleVfxPrefab;

        [SerializeField]
        [Tooltip("Pooled render-only shell visual emitted from the ShellEject socket.")]
        private GameObject shellEjectionPrefab;

        [SerializeField]
        [Tooltip("Shell visual lifetime in simulation seconds.")]
        [Range(0.05f, 5f)]
        private float shellLifetimeSeconds = 0.9f;

        [SerializeField]
        [Tooltip("Shell ejection speed along the socket local +X axis, in metres per second.")]
        [Range(0f, 20f)]
        private float shellEjectionSpeedMetersPerSecond = 1.8f;

        [SerializeField]
        [Tooltip("Upward shell ejection speed in metres per second.")]
        [Range(0f, 20f)]
        private float shellEjectionUpSpeedMetersPerSecond = 1.2f;

        [SerializeField]
        [Tooltip("Optional licensed fire sound. Missing is supported until the detailed weapon passes.")]
        private AudioClip fireAudioClip;

        [SerializeField]
        [Tooltip("Optional licensed reload sound. Missing is supported until the detailed weapon passes.")]
        private AudioClip reloadAudioClip;

        public uint StableId => stableId;
        public string DisplayName => displayName;
        public WeaponFireMode FireMode => fireMode;
        public float RoundsPerMinute => roundsPerMinute;
        public int MagazineCapacity => magazineCapacity;
        public int ReserveRounds => reserveRounds;
        public float ReloadDurationSeconds => reloadDurationSeconds;
        public WeaponReloadMode ReloadMode => reloadMode;
        public float EquipDurationSeconds => equipDurationSeconds;
        public ProjectileArchetype ProjectileArchetype => projectileArchetype;
        public GameObject ProjectilePrefab => projectilePrefab;
        public float MuzzleVelocityMetersPerSecond => muzzleVelocityMetersPerSecond;
        public float ProjectileMassKilograms => projectileMassKilograms;
        public float GravityScale => gravityScale;
        public float LinearDragPerSecond => linearDragPerSecond;
        public float MaximumLifetimeSeconds => maximumLifetimeSeconds;
        public float MaximumRangeMeters => maximumRangeMeters;
        public float RequestedImpactRadiusMeters => requestedImpactRadiusMeters;
        public int PelletsPerShot => pelletsPerShot;
        public float SpreadHalfAngleDegrees => spreadHalfAngleDegrees;
        public SpreadSeedPolicy SpreadSeedPolicy => spreadSeedPolicy;
        public float DeformationEnergyMultiplier => deformationEnergyMultiplier;
        public float DeformationRadiusMultiplier => deformationRadiusMultiplier;
        public GrenadeDetonationMode GrenadeDetonationMode =>
            grenadeDetonationMode;
        public float GrenadeFuseSeconds => grenadeFuseSeconds;
        public float GrenadeMinimumContactSpeedMetersPerSecond =>
            grenadeMinimumContactSpeedMetersPerSecond;
        public int GrenadeMaximumBounceCount => grenadeMaximumBounceCount;
        public float GrenadeRestitution => grenadeRestitution;
        public float GrenadeFriction => grenadeFriction;
        public float GrenadeSpinDegreesPerSecond => grenadeSpinDegreesPerSecond;
        public float ExplosionRadiusMeters => explosionRadiusMeters;
        public float ExplosionPeakEnergyJoules => explosionPeakEnergyJoules;
        public float ExplosionFalloffExponent => explosionFalloffExponent;
        public float ExplosionDeformationRadiusMeters =>
            explosionDeformationRadiusMeters;
        public float ExplosionPropagationSpeedMetersPerSecond =>
            explosionPropagationSpeedMetersPerSecond;
        public float ExplosionMaximumRigidbodyImpulseNewtonSeconds =>
            explosionMaximumRigidbodyImpulseNewtonSeconds;
        public GameObject ViewmodelPrefab => viewmodelPrefab;
        public float RecoilDistanceMeters => recoilDistanceMeters;
        public float RecoilPitchDegrees => recoilPitchDegrees;
        public float RecoilReturnMetersPerSecond => recoilReturnMetersPerSecond;
        public float SwayDistanceMeters => swayDistanceMeters;
        public float SwayRotationDegrees => swayRotationDegrees;
        public float SwayResponsePerSecond => swayResponsePerSecond;
        public float AimFieldOfViewDegrees => aimFieldOfViewDegrees;
        public float AimTransitionSeconds => aimTransitionSeconds;
        public WeaponAimPresentationMode AimPresentationMode => aimPresentationMode;
        public float CameraRecoilPitchDegrees => cameraRecoilPitchDegrees;
        public float CameraRecoilRecoveryDegreesPerSecond =>
            cameraRecoilRecoveryDegreesPerSecond;
        public bool UsesProceduralBolt => usesProceduralBolt;
        public float BoltTravelMeters => boltTravelMeters;
        public float BoltLiftDegrees => boltLiftDegrees;
        public bool UsesProceduralPump => usesProceduralPump;
        public float PumpTravelMeters => pumpTravelMeters;
        public GameObject MuzzleVfxPrefab => muzzleVfxPrefab;
        public GameObject ShellEjectionPrefab => shellEjectionPrefab;
        public float ShellLifetimeSeconds => shellLifetimeSeconds;
        public float ShellEjectionSpeedMetersPerSecond =>
            shellEjectionSpeedMetersPerSecond;
        public float ShellEjectionUpSpeedMetersPerSecond =>
            shellEjectionUpSpeedMetersPerSecond;
        public AudioClip FireAudioClip => fireAudioClip;
        public AudioClip ReloadAudioClip => reloadAudioClip;
        public double ShotIntervalSeconds => 60d / roundsPerMinute;

        public bool TryValidate(out string error)
        {
            if (stableId == 0u)
            {
                error = name + ": stable ID is zero.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                error = name + ": display name is empty.";
                return false;
            }

            if (projectilePrefab == null || viewmodelPrefab == null)
            {
                error = name + ": projectile or viewmodel prefab is missing.";
                return false;
            }

            if (!IsFiniteInRange(roundsPerMinute, 1f, 1800f) ||
                magazineCapacity < 1 ||
                reserveRounds < 0 ||
                (reloadMode != WeaponReloadMode.Magazine &&
                 reloadMode != WeaponReloadMode.PerShell) ||
                !IsFiniteInRange(reloadDurationSeconds, 0.05f, 10f) ||
                !IsFiniteInRange(equipDurationSeconds, 0f, 5f) ||
                !IsFiniteInRange(muzzleVelocityMetersPerSecond, 0.01f, 20000f) ||
                !IsFiniteInRange(projectileMassKilograms, 0.0001f, 1000f) ||
                !IsFiniteInRange(gravityScale, 0f, 10f) ||
                !IsFiniteInRange(linearDragPerSecond, 0f, 10f) ||
                !IsFiniteInRange(maximumLifetimeSeconds, 0.01f, 60f) ||
                !IsFiniteInRange(maximumRangeMeters, 0.01f, 5000f) ||
                !IsFiniteInRange(requestedImpactRadiusMeters, 0.001f, 10f) ||
                pelletsPerShot < 1 ||
                pelletsPerShot > 64 ||
                !IsFiniteInRange(spreadHalfAngleDegrees, 0f, 20f) ||
                !IsFiniteInRange(deformationEnergyMultiplier, 0.01f, 100f) ||
                !IsFiniteInRange(deformationRadiusMultiplier, 0.01f, 100f) ||
                !IsFiniteInRange(aimTransitionSeconds, 0.03f, 1f) ||
                !IsFiniteInRange(cameraRecoilPitchDegrees, 0f, 20f) ||
                !IsFiniteInRange(
                    cameraRecoilRecoveryDegreesPerSecond,
                    0.1f,
                    60f) ||
                 !IsFiniteInRange(boltTravelMeters, 0f, 0.15f) ||
                 !IsFiniteInRange(boltLiftDegrees, 0f, 90f) ||
                 !IsFiniteInRange(pumpTravelMeters, 0f, 0.2f) ||
                !IsFiniteInRange(shellLifetimeSeconds, 0.05f, 5f) ||
                !IsFiniteInRange(
                    shellEjectionSpeedMetersPerSecond,
                    0f,
                    20f) ||
                !IsFiniteInRange(
                    shellEjectionUpSpeedMetersPerSecond,
                    0f,
                    20f) ||
                requestedImpactRadiusMeters * deformationRadiusMultiplier > 10f ||
                0.5d *
                projectileMassKilograms *
                muzzleVelocityMetersPerSecond *
                muzzleVelocityMetersPerSecond *
                deformationEnergyMultiplier > 1000000000d)
            {
                error = name + ": one or more gameplay values are outside the supported range.";
                return false;
            }

            Transform muzzle = FindNamedDescendant(viewmodelPrefab.transform, "Muzzle");
            Transform aim = FindNamedDescendant(viewmodelPrefab.transform, "AimReference");
            if (muzzle == null || aim == null)
            {
                error = name + ": viewmodel requires Muzzle and AimReference sockets.";
                return false;
            }

            if (shellEjectionPrefab != null &&
                FindNamedDescendant(viewmodelPrefab.transform, "ShellEject") == null)
            {
                error = name + ": shell feedback requires a ShellEject socket.";
                return false;
            }

            if (projectileArchetype == ProjectileArchetype.GrenadeShell)
            {
                if (pelletsPerShot != 1 ||
                    grenadeFuseSeconds > maximumLifetimeSeconds ||
                    !TryBuildGrenadeFlightParameters(out _))
                {
                    error =
                        name +
                        ": grenade requires one shell, a fuse within lifetime, " +
                        "and a valid bounded explosion policy.";
                    return false;
                }
            }

            if (viewmodelPrefab.GetComponentInChildren<Collider>(includeInactive: true) != null ||
                viewmodelPrefab.GetComponentInChildren<Rigidbody>(includeInactive: true) != null)
            {
                error = name + ": render-only viewmodel contains physics components.";
                return false;
            }

            error = null;
            return true;
        }

        public bool TryBuildGrenadeFlightParameters(
            out GrenadeFlightParameters parameters)
        {
            parameters = default;
            if (projectileArchetype != ProjectileArchetype.GrenadeShell ||
                !ExplosionParameters.TryCreate(
                    explosionRadiusMeters,
                    explosionPeakEnergyJoules,
                    explosionFalloffExponent,
                    explosionDeformationRadiusMeters,
                    explosionPropagationSpeedMetersPerSecond,
                    explosionMaximumRigidbodyImpulseNewtonSeconds,
                    out ExplosionParameters explosion))
            {
                return false;
            }

            return GrenadeFlightParameters.TryCreate(
                grenadeDetonationMode,
                grenadeFuseSeconds,
                grenadeMinimumContactSpeedMetersPerSecond,
                grenadeMaximumBounceCount,
                grenadeRestitution,
                grenadeFriction,
                grenadeSpinDegreesPerSecond,
                in explosion,
                out parameters);
        }

        public static Transform FindNamedDescendant(Transform root, string requiredName)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == requiredName)
            {
                return root;
            }

            for (int index = 0; index < root.childCount; index++)
            {
                Transform result =
                    FindNamedDescendant(root.GetChild(index), requiredName);
                if (result != null)
                {
                    return result;
                }
            }

            return null;
        }

        private void OnValidate()
        {
            displayName = string.IsNullOrWhiteSpace(displayName)
                ? name
                : displayName.Trim();
            roundsPerMinute = ClampFinite(roundsPerMinute, 1f, 1800f, 300f);
            magazineCapacity = Mathf.Clamp(magazineCapacity, 1, 256);
            reserveRounds = Mathf.Clamp(reserveRounds, 0, 4096);
            if (reloadMode != WeaponReloadMode.Magazine &&
                reloadMode != WeaponReloadMode.PerShell)
            {
                reloadMode = WeaponReloadMode.Magazine;
            }

            reloadDurationSeconds =
                ClampFinite(reloadDurationSeconds, 0.05f, 10f, 1.2f);
            equipDurationSeconds =
                ClampFinite(equipDurationSeconds, 0f, 5f, 0.2f);
            muzzleVelocityMetersPerSecond =
                ClampFinite(muzzleVelocityMetersPerSecond, 0.01f, 20000f, 320f);
            projectileMassKilograms =
                ClampFinite(projectileMassKilograms, 0.0001f, 1000f, 0.008f);
            gravityScale = ClampFinite(gravityScale, 0f, 10f, 1f);
            linearDragPerSecond =
                ClampFinite(linearDragPerSecond, 0f, 10f, 0.002f);
            maximumLifetimeSeconds =
                ClampFinite(maximumLifetimeSeconds, 0.01f, 60f, 3f);
            maximumRangeMeters =
                ClampFinite(maximumRangeMeters, 0.01f, 5000f, 500f);
            requestedImpactRadiusMeters =
                ClampFinite(requestedImpactRadiusMeters, 0.001f, 10f, 0.08f);
            pelletsPerShot = Mathf.Clamp(pelletsPerShot, 1, 64);
            spreadHalfAngleDegrees =
                ClampFinite(spreadHalfAngleDegrees, 0f, 20f, 0.15f);
            deformationEnergyMultiplier =
                ClampFinite(deformationEnergyMultiplier, 0.01f, 100f, 1f);
            deformationRadiusMultiplier =
                ClampFinite(deformationRadiusMultiplier, 0.01f, 100f, 1f);
            if (grenadeDetonationMode != GrenadeDetonationMode.ContactOrFuse &&
                grenadeDetonationMode != GrenadeDetonationMode.FuseOnly)
            {
                grenadeDetonationMode = GrenadeDetonationMode.ContactOrFuse;
            }

            grenadeFuseSeconds =
                ClampFinite(grenadeFuseSeconds, 0.05f, 60f, 2.25f);
            grenadeMinimumContactSpeedMetersPerSecond =
                ClampFinite(
                    grenadeMinimumContactSpeedMetersPerSecond,
                    0f,
                    1000f,
                    2f);
            grenadeMaximumBounceCount =
                Mathf.Clamp(grenadeMaximumBounceCount, 0, 2);
            grenadeRestitution =
                ClampFinite(grenadeRestitution, 0f, 1f, 0.42f);
            grenadeFriction =
                ClampFinite(grenadeFriction, 0f, 1f, 0.2f);
            grenadeSpinDegreesPerSecond =
                ClampFinite(
                    grenadeSpinDegreesPerSecond,
                    0f,
                    5000f,
                    720f);
            explosionRadiusMeters =
                ClampFinite(explosionRadiusMeters, 0.05f, 50f, 4.25f);
            explosionPeakEnergyJoules =
                ClampFinite(
                    explosionPeakEnergyJoules,
                    0.01f,
                    10000000f,
                    2400f);
            explosionFalloffExponent =
                ClampFinite(explosionFalloffExponent, 0.1f, 8f, 1f);
            explosionDeformationRadiusMeters =
                ClampFinite(
                    explosionDeformationRadiusMeters,
                    0.001f,
                    10f,
                    0.24f);
            explosionPropagationSpeedMetersPerSecond =
                ClampFinite(
                    explosionPropagationSpeedMetersPerSecond,
                    0.1f,
                    1000f,
                    40f);
            explosionMaximumRigidbodyImpulseNewtonSeconds =
                ClampFinite(
                    explosionMaximumRigidbodyImpulseNewtonSeconds,
                    0f,
                    100000f,
                    120f);
            recoilDistanceMeters =
                ClampFinite(recoilDistanceMeters, 0f, 0.15f, 0.025f);
            recoilPitchDegrees =
                ClampFinite(recoilPitchDegrees, 0f, 45f, 4f);
            recoilReturnMetersPerSecond =
                ClampFinite(recoilReturnMetersPerSecond, 0.05f, 4f, 0.7f);
            swayDistanceMeters =
                ClampFinite(swayDistanceMeters, 0f, 0.05f, 0.009f);
            swayRotationDegrees =
                ClampFinite(swayRotationDegrees, 0f, 10f, 1.8f);
            swayResponsePerSecond =
                ClampFinite(swayResponsePerSecond, 0.1f, 40f, 12f);
            aimFieldOfViewDegrees =
                ClampFinite(aimFieldOfViewDegrees, 10f, 80f, 52f);
            aimTransitionSeconds =
                ClampFinite(aimTransitionSeconds, 0.03f, 1f, 0.14f);
            cameraRecoilPitchDegrees =
                ClampFinite(cameraRecoilPitchDegrees, 0f, 20f, 1.2f);
            cameraRecoilRecoveryDegreesPerSecond =
                ClampFinite(
                    cameraRecoilRecoveryDegreesPerSecond,
                    0.1f,
                    60f,
                    12f);
            boltTravelMeters =
                ClampFinite(boltTravelMeters, 0f, 0.15f, 0.075f);
            boltLiftDegrees =
                ClampFinite(boltLiftDegrees, 0f, 90f, 55f);
            pumpTravelMeters =
                ClampFinite(pumpTravelMeters, 0f, 0.2f, 0.105f);
            shellLifetimeSeconds =
                ClampFinite(shellLifetimeSeconds, 0.05f, 5f, 0.9f);
            shellEjectionSpeedMetersPerSecond =
                ClampFinite(shellEjectionSpeedMetersPerSecond, 0f, 20f, 1.8f);
            shellEjectionUpSpeedMetersPerSecond =
                ClampFinite(shellEjectionUpSpeedMetersPerSecond, 0f, 20f, 1.2f);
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

        private static bool IsFiniteInRange(float value, float minimum, float maximum)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value) &&
                   value >= minimum &&
                   value <= maximum;
        }
    }
}
