using ImpactLab.Editor;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage20ShotgunSystemTests
    {
        private const string ShotgunDefinitionPath =
            "Assets/ImpactLab/Data/Weapons/WD_Shotgun.asset";
        private const string PistolDefinitionPath =
            "Assets/ImpactLab/Data/Weapons/WD_Pistol.asset";
        private const string SniperDefinitionPath =
            "Assets/ImpactLab/Data/Weapons/WD_SniperRifle.asset";
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";
        private const string CandidatePrefabPath =
            "Assets/ImpactLab/Prefabs/Weapons/WPN_PumpShotgun_Candidate.prefab";
        private const string PelletPrefabPath =
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_ShotgunPellet.prefab";
        private const int ShotgunSlotIndex = 1;
        private const int ExpectedPelletCount = 10;
        private const uint FixedShotSeed = 0x20A020u;

        [Test]
        public void AuthoringIsIdempotentAndFinishedShotgunContractIsComplete()
        {
            ImpactLabStage20ShotgunSetup.RunForTests();
            ImpactLabStage20ShotgunSetup.RunForTests();
            ImpactLabStage20ShotgunSetup.ValidateForTests();

            WeaponDefinition shotgun =
                LoadRequired<WeaponDefinition>(ShotgunDefinitionPath);
            WeaponDefinition pistol =
                LoadRequired<WeaponDefinition>(PistolDefinitionPath);
            WeaponDefinition sniper =
                LoadRequired<WeaponDefinition>(SniperDefinitionPath);

            Assert.That(shotgun.StableId, Is.EqualTo(1702u));
            Assert.That(shotgun.DisplayName, Does.Contain("Shotgun"));
            Assert.That(shotgun.FireMode, Is.EqualTo(WeaponFireMode.SemiAutomatic));
            Assert.That(shotgun.MagazineCapacity, Is.InRange(5, 8));
            Assert.That(shotgun.PelletsPerShot, Is.EqualTo(ExpectedPelletCount));
            Assert.That(
                shotgun.ProjectileArchetype,
                Is.EqualTo(ProjectileArchetype.ShotgunPellet));
            Assert.That(
                shotgun.MuzzleVelocityMetersPerSecond,
                Is.GreaterThan(pistol.MuzzleVelocityMetersPerSecond));
            Assert.That(
                shotgun.MuzzleVelocityMetersPerSecond,
                Is.LessThan(sniper.MuzzleVelocityMetersPerSecond));
            Assert.That(shotgun.MaximumRangeMeters, Is.LessThanOrEqualTo(75f));
            Assert.That(
                shotgun.SpreadHalfAngleDegrees,
                Is.EqualTo(2.75f).Within(0.00001f));
            Assert.That(shotgun.RecoilPitchDegrees, Is.GreaterThan(7f));
            Assert.That(shotgun.CameraRecoilPitchDegrees, Is.GreaterThan(1.2f));
            Assert.That(shotgun.MuzzleVfxPrefab, Is.Not.Null);
            Assert.That(shotgun.ShellEjectionPrefab, Is.Not.Null);
            Assert.That(shotgun.FireAudioClip, Is.Not.Null);
            Assert.That(shotgun.ReloadAudioClip, Is.Not.Null);
            Assert.That(shotgun.TryValidate(out string error), Is.True, error);

            var serialized = new SerializedObject(shotgun);
            Assert.That(
                RequireProperty(serialized, "reloadMode").enumValueIndex,
                Is.EqualTo((int)WeaponReloadMode.PerShell));
            Assert.That(
                RequireProperty(serialized, "usesProceduralPump").boolValue,
                Is.True);
            Assert.That(
                RequireProperty(serialized, "pumpTravelMeters").floatValue,
                Is.InRange(0.05f, 0.15f));

            GameObject candidate = LoadRequired<GameObject>(CandidatePrefabPath);
            Assert.That(
                WeaponDefinition.FindNamedDescendant(
                    candidate.transform,
                    "ProceduralPumpHandle"),
                Is.Null,
                "The approved source candidate must remain immutable; the pump overlay belongs to the player instance.");

            GameObject playerRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Assert.That(playerRoot, Is.Not.Null);
            try
            {
                PlayerWeaponViewmodel viewmodel =
                    playerRoot.GetComponentInChildren<PlayerWeaponViewmodel>(true);
                Assert.That(viewmodel, Is.Not.Null);
                GameObject shotgunSlot = viewmodel.GetSlotRoot(ShotgunSlotIndex);
                Assert.That(shotgunSlot, Is.Not.Null);
                Transform pump = WeaponDefinition.FindNamedDescendant(
                    shotgunSlot.transform,
                    "ProceduralPumpHandle");
                Assert.That(pump, Is.Not.Null);
                Assert.That(
                    pump.gameObject.layer,
                    Is.EqualTo(LayerMask.NameToLayer("PlayerWeapon")));
                Assert.That(
                    pump.GetComponentsInChildren<Collider>(true),
                    Is.Empty);
                Assert.That(
                    pump.GetComponentsInChildren<Rigidbody>(true),
                    Is.Empty);
                Assert.That(
                    shotgunSlot.GetComponentsInChildren<Animator>(true),
                    Is.Empty,
                    "Clock-normalized pump motion must not depend on an empty Animator state.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(playerRoot);
            }

            GameObject pelletPrefab = LoadRequired<GameObject>(PelletPrefabPath);
            TrailRenderer trail = pelletPrefab.GetComponent<TrailRenderer>();
            Assert.That(trail, Is.Not.Null);
            Assert.That(trail.autodestruct, Is.False);
            Assert.That(trail.time, Is.InRange(0.02f, 0.06f));
            Assert.That(trail.startWidth, Is.InRange(0.002f, 0.008f));
            Assert.That(trail.endWidth, Is.LessThan(trail.startWidth));
            Assert.That(
                pelletPrefab.GetComponentsInChildren<Collider>(true),
                Is.Empty);
            Assert.That(
                pelletPrefab.GetComponentsInChildren<Rigidbody>(true),
                Is.Empty);
        }

        [Test]
        public void FixedShotSeedDerivesTenStableUniquePelletSeedsAndDirections()
        {
            using (var clock = new SimulationClock(
                       1d / 60d,
                       initialDeterministicSeed: 20020u,
                       maximumTicksPerAdvance: 64))
            {
                SimulationTimestamp timestamp = clock.CreateEventTimestamp();
                Assert.That(
                    TryCreateShotgunRequest(
                        in timestamp,
                        FixedShotSeed,
                        out FireRequest first,
                        out FireRequestValidationError errors),
                    Is.True,
                    errors.ToString());
                Assert.That(
                    TryCreateShotgunRequest(
                        in timestamp,
                        FixedShotSeed,
                        out FireRequest repeated,
                        out errors),
                    Is.True,
                    errors.ToString());

                Random.State randomBefore = Random.state;
                var seeds = new uint[ExpectedPelletCount];
                for (int pelletIndex = 0;
                     pelletIndex < ExpectedPelletCount;
                     pelletIndex++)
                {
                    Assert.That(
                        first.TryGetPelletSeed(pelletIndex, out uint pelletSeed),
                        Is.True);
                    Assert.That(pelletSeed, Is.Not.Zero);
                    Assert.That(
                        repeated.TryGetPelletSeed(
                            pelletIndex,
                            out uint repeatedSeed),
                        Is.True);
                    Assert.That(repeatedSeed, Is.EqualTo(pelletSeed));
                    seeds[pelletIndex] = pelletSeed;

                    Assert.That(
                        first.TryGetProjectileDirection(
                            pelletIndex,
                            out Vector3 direction),
                        Is.True);
                    Assert.That(
                        repeated.TryGetProjectileDirection(
                            pelletIndex,
                            out Vector3 repeatedDirection),
                        Is.True);
                    AssertVectorApproximately(direction, repeatedDirection, 0.0000001f);
                    Assert.That(direction.magnitude, Is.EqualTo(1f).Within(0.000001f));
                    Assert.That(
                        Vector3.Angle(Vector3.forward, direction),
                        Is.LessThanOrEqualTo(2.7501f));

                    Assert.That(
                        DeterministicImpactRandom.TrySampleConeDirection(
                            Vector3.forward,
                            2.75f,
                            pelletSeed,
                            0u,
                            out Vector3 directionFromDerivedSeed),
                        Is.True);
                    AssertVectorApproximately(
                        directionFromDerivedSeed,
                        direction,
                        0.0000001f);
                }

                for (int left = 0; left < seeds.Length; left++)
                {
                    for (int right = left + 1; right < seeds.Length; right++)
                    {
                        Assert.That(
                            seeds[right],
                            Is.Not.EqualTo(seeds[left]),
                            "Pellets " + left + " and " + right +
                            " reused one derived replay seed.");
                    }
                }

                Assert.That(first.TryGetPelletSeed(-1, out _), Is.False);
                Assert.That(
                    first.TryGetPelletSeed(ExpectedPelletCount, out _),
                    Is.False);
                Assert.That(Random.state, Is.EqualTo(randomBefore));
            }
        }

        [Test]
        public void PerShellAmmoTransferIsBoundedAndNeverFillsTheTubeAtomically()
        {
            var ammunition = new AmmoState(
                magazineCapacity: 6,
                magazineRounds: 2,
                reserveRounds: 8);

            Assert.That(ammunition.CompleteReload(maximumRounds: 1), Is.EqualTo(1));
            Assert.That(ammunition.MagazineRounds, Is.EqualTo(3));
            Assert.That(ammunition.ReserveRounds, Is.EqualTo(7));

            Assert.That(ammunition.CompleteReload(maximumRounds: 2), Is.EqualTo(2));
            Assert.That(ammunition.MagazineRounds, Is.EqualTo(5));
            Assert.That(ammunition.ReserveRounds, Is.EqualTo(5));

            Assert.That(ammunition.CompleteReload(maximumRounds: 1), Is.EqualTo(1));
            Assert.That(ammunition.MagazineRounds, Is.EqualTo(6));
            Assert.That(ammunition.ReserveRounds, Is.EqualTo(4));
            Assert.That(ammunition.CompleteReload(maximumRounds: 1), Is.Zero);
        }

        private static bool TryCreateShotgunRequest(
            in SimulationTimestamp timestamp,
            uint shotSeed,
            out FireRequest request,
            out FireRequestValidationError errors)
        {
            return FireRequest.TryCreate(
                in timestamp,
                weaponId: 1702u,
                slotIndex: ShotgunSlotIndex,
                shotSequence: 20UL,
                ProjectileArchetype.ShotgunPellet,
                Vector3.zero,
                Vector3.forward * 20f,
                Vector3.forward,
                muzzleVelocityMetersPerSecond: 320f,
                projectileMassKilograms: 0.0032f,
                gravityScale: 1f,
                linearDragPerSecond: 0.035f,
                maximumLifetimeSeconds: 0.55f,
                maximumRangeMeters: 45f,
                requestedImpactRadiusMeters: 0.045f,
                pelletCount: ExpectedPelletCount,
                spreadHalfAngleDegrees: 2.75f,
                spreadSeed: shotSeed,
                deformationEnergyMultiplier: 0.72f,
                deformationRadiusMultiplier: 0.9f,
                out request,
                out errors);
        }

        private static T LoadRequired<T>(string assetPath)
            where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            Assert.That(asset, Is.Not.Null, assetPath);
            return asset;
        }

        private static SerializedProperty RequireProperty(
            SerializedObject serialized,
            string propertyName)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            Assert.That(
                property,
                Is.Not.Null,
                serialized.targetObject.name + "." + propertyName +
                " is missing.");
            return property;
        }

        private static void AssertVectorApproximately(
            Vector3 expected,
            Vector3 actual,
            float tolerance)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(tolerance));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(tolerance));
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(tolerance));
        }
    }
}
