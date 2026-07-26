using System.IO;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage17WeaponSystemTests
    {
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";
        private const string InputActionsPath =
            "Assets/InputSystem_Actions.inputactions";

        [Test]
        public void StateMachineTraversesAllClockDrivenStatesWithoutAnimationEvents()
        {
            var machine = new WeaponStateMachine();
            Assert.That(machine.State, Is.EqualTo(WeaponState.Unequipped));

            Assert.That(
                machine.TryBeginEquip(
                    1d,
                    0.25d,
                    out WeaponStateTransition equip),
                Is.True);
            AssertTransition(
                equip,
                WeaponState.Unequipped,
                WeaponState.Equipping,
                WeaponTransitionCause.EquipRequested);
            Assert.That(
                machine.TryAdvance(1.249999d, out _, out _),
                Is.False);
            Assert.That(
                machine.TryAdvance(
                    1.25d,
                    out WeaponStateTransition equipped,
                    out bool equipReloadFlag),
                Is.True);
            Assert.That(equipReloadFlag, Is.False);
            AssertTransition(
                equipped,
                WeaponState.Equipping,
                WeaponState.Idle,
                WeaponTransitionCause.EquipCompleted);

            Assert.That(
                machine.TryBeginFire(
                    1.25d,
                    0.2d,
                    out WeaponStateTransition firing),
                Is.True);
            AssertTransition(
                firing,
                WeaponState.Idle,
                WeaponState.Firing,
                WeaponTransitionCause.FireStarted);
            Assert.That(
                machine.CompleteFire(
                    1.25d,
                    out WeaponStateTransition cooldown),
                Is.True);
            AssertTransition(
                cooldown,
                WeaponState.Firing,
                WeaponState.Cooldown,
                WeaponTransitionCause.FireCommitted);
            Assert.That(
                machine.TryAdvance(1.449999d, out _, out _),
                Is.False);
            Assert.That(
                machine.TryAdvance(
                    1.45d,
                    out WeaponStateTransition cooled,
                    out _),
                Is.True);
            AssertTransition(
                cooled,
                WeaponState.Cooldown,
                WeaponState.Idle,
                WeaponTransitionCause.CooldownCompleted);

            Assert.That(
                machine.TryBeginReload(
                    1.45d,
                    0.5d,
                    out WeaponStateTransition reloading),
                Is.True);
            AssertTransition(
                reloading,
                WeaponState.Idle,
                WeaponState.Reloading,
                WeaponTransitionCause.ReloadStarted);
            Assert.That(
                machine.TryAdvance(
                    1.95d,
                    out WeaponStateTransition reloaded,
                    out bool reloadCompleted),
                Is.True);
            Assert.That(reloadCompleted, Is.True);
            AssertTransition(
                reloaded,
                WeaponState.Reloading,
                WeaponState.Idle,
                WeaponTransitionCause.ReloadCompleted);

            Assert.That(
                machine.Unequip(
                    2d,
                    out WeaponStateTransition unequipped),
                Is.True);
            AssertTransition(
                unequipped,
                WeaponState.Idle,
                WeaponState.Unequipped,
                WeaponTransitionCause.Unequipped);
        }

        [Test]
        public void CooldownRejectsFireBeforeDeadlineAndAcceptsAtDeadline()
        {
            var machine = new WeaponStateMachine();
            Assert.That(machine.TryBeginEquip(0d, 0d, out _), Is.True);
            Assert.That(machine.TryAdvance(0d, out _, out _), Is.True);
            Assert.That(machine.TryBeginFire(0d, 0.1d, out _), Is.True);
            Assert.That(machine.CompleteFire(0d, out _), Is.True);
            Assert.That(machine.TryBeginFire(0.099999d, 0.1d, out _), Is.False);
            Assert.That(machine.TryAdvance(0.099999d, out _, out _), Is.False);
            Assert.That(machine.TryAdvance(0.1d, out _, out _), Is.True);
            Assert.That(machine.TryBeginFire(0.1d, 0.1d, out _), Is.True);
        }

        [Test]
        public void AmmoTransfersOnlyAtReloadCompletionAndSwitchCancelsTransfer()
        {
            var ammo = new AmmoState(
                magazineCapacity: 6,
                magazineRounds: 6,
                reserveRounds: 10);
            Assert.That(ammo.TryConsumeRound(), Is.True);
            Assert.That(ammo.TryConsumeRound(), Is.True);
            Assert.That(ammo.Snapshot.MagazineRounds, Is.EqualTo(4));

            var machine = new WeaponStateMachine();
            machine.TryBeginEquip(0d, 0d, out _);
            machine.TryAdvance(0d, out _, out _);
            Assert.That(machine.TryBeginReload(0d, 1d, out _), Is.True);
            Assert.That(ammo.Snapshot.MagazineRounds, Is.EqualTo(4));
            Assert.That(machine.TryAdvance(0.999d, out _, out _), Is.False);
            Assert.That(ammo.Snapshot.MagazineRounds, Is.EqualTo(4));
            Assert.That(machine.Unequip(0.999d, out _), Is.True);
            Assert.That(machine.TryAdvance(2d, out _, out bool cancelledCompletion), Is.False);
            Assert.That(cancelledCompletion, Is.False);
            Assert.That(ammo.Snapshot.MagazineRounds, Is.EqualTo(4));

            var completingMachine = new WeaponStateMachine();
            completingMachine.TryBeginEquip(2d, 0d, out _);
            completingMachine.TryAdvance(2d, out _, out _);
            completingMachine.TryBeginReload(2d, 1d, out _);
            Assert.That(
                completingMachine.TryAdvance(
                    3d,
                    out _,
                    out bool completed),
                Is.True);
            Assert.That(completed, Is.True);
            Assert.That(ammo.CompleteReload(), Is.EqualTo(2));
            Assert.That(ammo.Snapshot.MagazineRounds, Is.EqualTo(6));
            Assert.That(ammo.Snapshot.ReserveRounds, Is.EqualTo(8));
        }

        [Test]
        public void FireRequestIsReplaySafeAndPelletDirectionsAreDeterministic()
        {
            using (var clock = new SimulationClock(
                       1d / 60d,
                       initialDeterministicSeed: 17017u,
                       maximumTicksPerAdvance: 64))
            {
                SimulationTimestamp timestamp = clock.CreateEventTimestamp();
                Random.State randomBefore = Random.state;
                Assert.That(
                    FireRequest.TryCreate(
                        in timestamp,
                        weaponId: 1702u,
                        slotIndex: 1,
                        shotSequence: 9UL,
                        ProjectileArchetype.ShotgunPellet,
                        new Vector3(1f, 2f, 3f),
                        new Vector3(1f, 2f, 30f),
                        Vector3.forward,
                        muzzleVelocityMetersPerSecond: 370f,
                        projectileMassKilograms: 0.0035f,
                        gravityScale: 1f,
                        linearDragPerSecond: 0.02f,
                        maximumLifetimeSeconds: 2f,
                        maximumRangeMeters: 150f,
                        requestedImpactRadiusMeters: 0.055f,
                        pelletCount: 10,
                        spreadHalfAngleDegrees: 3.5f,
                        spreadSeed: 991u,
                        deformationEnergyMultiplier: 1f,
                        deformationRadiusMultiplier: 1f,
                        out FireRequest first,
                        out FireRequestValidationError errors),
                    Is.True,
                    errors.ToString());
                Assert.That(first.IsValid, Is.True);
                Assert.That(first.Timestamp, Is.EqualTo(timestamp));
                Assert.That(first.MuzzlePositionMeters, Is.EqualTo(new Vector3(1f, 2f, 3f)));
                Assert.That(first.AimPointMeters, Is.EqualTo(new Vector3(1f, 2f, 30f)));

                for (int pellet = 0; pellet < first.PelletCount; pellet++)
                {
                    Assert.That(
                        first.TryGetProjectileDirection(
                            pellet,
                            out Vector3 directionA),
                        Is.True);
                    Assert.That(
                        first.TryGetProjectileDirection(
                            pellet,
                            out Vector3 directionB),
                        Is.True);
                    Assert.That(directionA, Is.EqualTo(directionB));
                    Assert.That(directionA.magnitude, Is.EqualTo(1f).Within(0.000001f));
                    Assert.That(Vector3.Angle(Vector3.forward, directionA), Is.LessThanOrEqualTo(3.51f));
                }

                Assert.That(Random.state, Is.EqualTo(randomBefore));
            }
        }

        [Test]
        public void FireRequestAndLaunchOverridesRejectInvalidPhysicalData()
        {
            SimulationTimestamp invalidTimestamp = default;
            Assert.That(
                FireRequest.TryCreate(
                    in invalidTimestamp,
                    weaponId: 0u,
                    slotIndex: -1,
                    shotSequence: 0UL,
                    ProjectileArchetype.PistolBullet,
                    Vector3.zero,
                    Vector3.forward,
                    Vector3.zero,
                    muzzleVelocityMetersPerSecond: 0f,
                    projectileMassKilograms: 0f,
                    gravityScale: -1f,
                    linearDragPerSecond: -1f,
                    maximumLifetimeSeconds: 0f,
                    maximumRangeMeters: 0f,
                    requestedImpactRadiusMeters: 0f,
                    pelletCount: 0,
                    spreadHalfAngleDegrees: 90f,
                    spreadSeed: 0u,
                    deformationEnergyMultiplier: 0f,
                    deformationRadiusMultiplier: 0f,
                    out _,
                    out FireRequestValidationError errors),
                Is.False);
            Assert.That(errors, Is.Not.EqualTo(FireRequestValidationError.None));
            Assert.That(
                ProjectileLaunchParameters.TryCreate(
                    0.008f,
                    1f,
                    0.002f,
                    3f,
                    500f,
                    0.08f,
                    1f,
                    out ProjectileLaunchParameters valid),
                Is.True);
            Assert.That(valid.HasOverrides, Is.True);
            Assert.That(
                ProjectileLaunchParameters.TryCreate(
                    float.NaN,
                    1f,
                    0f,
                    1f,
                    1f,
                    0.1f,
                    1f,
                    out _),
                Is.False);
        }

        [Test]
        public void FourDefinitionAssetsAndPlayerPrefabAreFullyWired()
        {
            string[] paths =
            {
                "Assets/ImpactLab/Data/Weapons/WD_Pistol.asset",
                "Assets/ImpactLab/Data/Weapons/WD_Shotgun.asset",
                "Assets/ImpactLab/Data/Weapons/WD_SniperRifle.asset",
                "Assets/ImpactLab/Data/Weapons/WD_GrenadeLauncher.asset"
            };
            uint[] ids = { 1701u, 1702u, 1703u, 1704u };
            for (int index = 0; index < paths.Length; index++)
            {
                WeaponDefinition definition =
                    AssetDatabase.LoadAssetAtPath<WeaponDefinition>(paths[index]);
                Assert.That(definition, Is.Not.Null, paths[index]);
                Assert.That(definition.StableId, Is.EqualTo(ids[index]));
                Assert.That(definition.ProjectilePrefab, Is.Not.Null);
                Assert.That(definition.ViewmodelPrefab, Is.Not.Null);
                Assert.That(definition.TryValidate(out string error), Is.True, error);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                WeaponInventory inventory = root.GetComponent<WeaponInventory>();
                WeaponController controller = root.GetComponent<WeaponController>();
                PlayerInputRouter router = root.GetComponent<PlayerInputRouter>();
                Assert.That(inventory, Is.Not.Null);
                Assert.That(controller, Is.Not.Null);
                Assert.That(router.WeaponController, Is.SameAs(controller));
                Assert.That(controller.Inventory, Is.SameAs(inventory));
                for (int index = 0; index < paths.Length; index++)
                {
                    Assert.That(
                        inventory.GetConfiguredDefinition(index),
                        Is.SameAs(
                            AssetDatabase.LoadAssetAtPath<WeaponDefinition>(
                                paths[index])));
                }

                Assert.That(
                    root.GetComponentsInChildren<Animator>(includeInactive: true),
                    Is.Empty);
                Assert.That(
                    root.GetComponentsInChildren<AudioListener>(includeInactive: true),
                    Has.Length.EqualTo(1));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void Stage17BindingsUseRSlotsWheelQEAndShiftFWithoutOverlap()
        {
            InputActionMap gameplay =
                AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath)
                    .FindActionMap("Gameplay", true);
            Assert.That(HasBinding(gameplay.FindAction("Reload", true), "<Keyboard>/r"), Is.True);
            for (int slot = 1; slot <= 4; slot++)
            {
                Assert.That(
                    HasBinding(
                        gameplay.FindAction("WeaponSlot" + slot, true),
                        "<Keyboard>/digit" + slot),
                    Is.True);
            }

            Assert.That(
                HasDirectionalWheelComposite(
                    gameplay.FindAction("WeaponNext", true),
                    expectsNegativeDirection: false),
                Is.True);
            Assert.That(
                HasDirectionalWheelComposite(
                    gameplay.FindAction("WeaponPrevious", true),
                    expectsNegativeDirection: true),
                Is.True);
            Assert.That(HasBinding(gameplay.FindAction("WeaponNext", true), "<Keyboard>/e"), Is.False);
            Assert.That(HasBinding(gameplay.FindAction("WeaponPrevious", true), "<Keyboard>/q"), Is.False);
            Assert.That(HasBinding(gameplay.FindAction("TargetNext", true), "<Keyboard>/q"), Is.True);
            Assert.That(HasBinding(gameplay.FindAction("TargetPrevious", true), "<Keyboard>/e"), Is.True);
            Assert.That(HasBinding(gameplay.FindAction("RestoreCurrent", true), "<Keyboard>/f"), Is.True);
            Assert.That(HasShiftFComposite(gameplay.FindAction("RestoreAll", true)), Is.True);
        }

        [Test]
        public void Stage17AuthoringIsIdempotentAndRuntimeHasNoAnimationEventDependency()
        {
            string first =
                ImpactLab.Editor.ImpactLabStage17WeaponSetup.RunForTests();
            string second =
                ImpactLab.Editor.ImpactLabStage17WeaponSetup.RunForTests();
            Assert.That(first, Is.Not.Empty);
            Assert.That(second, Is.EqualTo(first));
            Assert.DoesNotThrow(
                ImpactLab.Editor.ImpactLabStage17WeaponSetup.ValidateForTests);

            string root = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            string[] runtimeFiles =
            {
                "Assets/ImpactLab/Runtime/Weapons/WeaponController.cs",
                "Assets/ImpactLab/Runtime/Weapons/WeaponInventory.cs",
                "Assets/ImpactLab/Runtime/Weapons/WeaponStateMachine.cs"
            };
            for (int index = 0; index < runtimeFiles.Length; index++)
            {
                string source = File.ReadAllText(
                    Path.Combine(root, runtimeFiles[index]));
                Assert.That(source, Does.Not.Contain("AnimationEvent"));
                Assert.That(source, Does.Not.Contain("GetComponent<Animator>"));
                Assert.That(source, Does.Not.Contain("UnityEngine.Input."));
            }
        }

        private static void AssertTransition(
            in WeaponStateTransition transition,
            WeaponState expectedPrevious,
            WeaponState expectedCurrent,
            WeaponTransitionCause expectedCause)
        {
            Assert.That(transition.IsValid, Is.True);
            Assert.That(transition.Previous, Is.EqualTo(expectedPrevious));
            Assert.That(transition.Current, Is.EqualTo(expectedCurrent));
            Assert.That(transition.Cause, Is.EqualTo(expectedCause));
        }

        private static bool HasBinding(InputAction action, string path)
        {
            for (int index = 0; index < action.bindings.Count; index++)
            {
                InputBinding binding = action.bindings[index];
                if (!binding.isComposite &&
                    !binding.isPartOfComposite &&
                    string.Equals(
                        binding.path,
                        path,
                        System.StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasDirectionalWheelComposite(
            InputAction action,
            bool expectsNegativeDirection)
        {
            string expectedMinimum = expectsNegativeDirection
                ? "min=-1"
                : "min=0";
            string expectedMaximum = expectsNegativeDirection
                ? "max=0"
                : "max=1";
            for (int index = 0; index < action.bindings.Count; index++)
            {
                InputBinding binding = action.bindings[index];
                string processors = binding.processors ?? string.Empty;
                if (binding.isPartOfComposite &&
                    string.Equals(
                        binding.path,
                        "<Mouse>/scroll/y",
                        System.StringComparison.OrdinalIgnoreCase) &&
                    processors.IndexOf(
                        "clamp",
                        System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                    processors.IndexOf(
                        expectedMinimum,
                        System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                    processors.IndexOf(
                        expectedMaximum,
                        System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasShiftFComposite(InputAction action)
        {
            for (int index = 0; index < action.bindings.Count; index++)
            {
                InputBinding binding = action.bindings[index];
                if (!binding.isComposite ||
                    binding.path == null ||
                    !binding.path.Contains("ButtonWithOneModifier"))
                {
                    continue;
                }

                bool modifier = false;
                bool button = false;
                for (int part = index + 1;
                     part < action.bindings.Count &&
                     action.bindings[part].isPartOfComposite;
                     part++)
                {
                    modifier |=
                        action.bindings[part].name == "Modifier" &&
                        action.bindings[part].path == "<Keyboard>/shift";
                    button |=
                        action.bindings[part].name == "Button" &&
                        action.bindings[part].path == "<Keyboard>/f";
                }

                if (modifier && button)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
