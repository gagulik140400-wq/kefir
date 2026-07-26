using System;
using System.Reflection;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEngine;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage24WeaponPresentationPlayModeTests
    {
        [Test]
        public void FourFamiliesStayPrewarmedAndSelectedSlotsEmitMatchingVisuals()
        {
            using (var fixture = new WeaponFeedbackFixture())
            {
                Assert.That(fixture.Feedback.MuzzleFamilyCount, Is.EqualTo(4));
                Assert.That(fixture.Feedback.ShellFamilyCount, Is.EqualTo(4));
                Assert.That(fixture.Feedback.TotalMuzzleInstanceCount, Is.EqualTo(8));
                Assert.That(fixture.Feedback.TotalShellInstanceCount, Is.EqualTo(8));
                Assert.That(fixture.Feedback.AudioVoiceCapacity, Is.EqualTo(2));

                int[] beforeIds = fixture.GetPooledVisualInstanceIds();
                int childCountBefore = fixture.Root.transform.childCount;
                double nowSeconds = 2d;
                long muzzleBefore = fixture.Feedback.EmittedMuzzleCount;
                long shellBefore = fixture.Feedback.EmittedShellCount;

                for (int slot = 0; slot < WeaponInventory.RequiredWeaponCount; slot++)
                {
                    fixture.SelectSlot(slot, ref nowSeconds);
                    fixture.EmitAccepted(slot, (uint)(2400 + slot));
                    fixture.AssertOnlyExpectedFamiliesAreActive(slot);
                    fixture.Feedback.TickForTests(nowSeconds + 2d);
                    nowSeconds += 3d;
                }

                for (int iteration = 0; iteration < 12; iteration++)
                {
                    int slot = iteration % WeaponInventory.RequiredWeaponCount;
                    fixture.SelectSlot(slot, ref nowSeconds);
                    fixture.EmitAccepted(slot, (uint)(2500 + iteration));
                    fixture.Feedback.TickForTests(nowSeconds + 2d);
                    nowSeconds += 3d;
                }

                Assert.That(
                    fixture.Feedback.EmittedMuzzleCount,
                    Is.EqualTo(muzzleBefore + 16));
                Assert.That(
                    fixture.Feedback.EmittedShellCount,
                    Is.EqualTo(shellBefore + 16));
                Assert.That(fixture.Root.transform.childCount, Is.EqualTo(childCountBefore));
                CollectionAssert.AreEqual(beforeIds, fixture.GetPooledVisualInstanceIds());
            }
        }

        [Test]
        public void AudioVisualAndShellStateReturnToCachedRestValues()
        {
            using (var fixture = new WeaponFeedbackFixture())
            {
                double nowSeconds = 2d;
                fixture.SelectSlot(0, ref nowSeconds);
                fixture.EmitAccepted(0, 2601u);

                Assert.That(fixture.AudioTemplate.clip, Is.SameAs(fixture.Clip));
                fixture.AudioTemplate.pitch = 1.67f;
                fixture.AudioTemplate.volume = 0.93f;
                fixture.AudioTemplate.loop = true;
                fixture.AudioTemplate.playOnAwake = true;
                fixture.AudioTemplate.time = 0.03f;

                GameObject muzzle = fixture.FindActiveVisual(
                    fixture.MuzzleTemplates[0].name,
                    "Muzzle");
                GameObject shell = fixture.FindActiveVisual(
                    fixture.ShellTemplates[0].name,
                    "Shell");
                Assert.That(muzzle, Is.Not.Null);
                Assert.That(shell, Is.Not.Null);

                TrailRenderer muzzleTrail = muzzle.GetComponent<TrailRenderer>();
                ParticleSystem muzzleParticles = muzzle.GetComponent<ParticleSystem>();
                AudioSource muzzleAudio = muzzle.GetComponent<AudioSource>();
                TrailRenderer shellTrail = shell.GetComponent<TrailRenderer>();
                ParticleSystem shellParticles = shell.GetComponent<ParticleSystem>();
                Assert.That(muzzleTrail.emitting, Is.True);
                Assert.That(shellTrail.emitting, Is.True);
                muzzleTrail.AddPosition(muzzle.transform.position);
                shellTrail.AddPosition(shell.transform.position);
                muzzleParticles.Emit(4);
                shellParticles.Emit(3);
                Assert.That(muzzleParticles.particleCount, Is.GreaterThan(0));
                Assert.That(shellParticles.particleCount, Is.GreaterThan(0));
                muzzleAudio.clip = fixture.Clip;
                muzzleAudio.loop = true;
                muzzleAudio.playOnAwake = true;
                muzzleAudio.pitch = 1.8f;
                muzzleAudio.volume = 0.95f;
                muzzleAudio.time = 0.02f;

                fixture.Feedback.TickForTests(nowSeconds + 2d);

                AssertAudioRest(
                    fixture.AudioTemplate,
                    fixture.Clip,
                    0.83f,
                    0.41f);
                Assert.That(muzzle.activeSelf, Is.False);
                Assert.That(shell.activeSelf, Is.False);
                Assert.That(muzzleTrail.emitting, Is.False);
                Assert.That(muzzleTrail.positionCount, Is.Zero);
                Assert.That(shellTrail.emitting, Is.False);
                Assert.That(shellTrail.positionCount, Is.Zero);
                Assert.That(muzzleParticles.particleCount, Is.Zero);
                Assert.That(muzzleParticles.isPlaying, Is.False);
                Assert.That(shellParticles.particleCount, Is.Zero);
                Assert.That(shellParticles.isPlaying, Is.False);
                AssertAudioRest(muzzleAudio, fixture.Clip, 0.67f, 0.23f);

                fixture.EmitAccepted(0, 2602u);
                AudioSource secondVoice = fixture.Root.transform
                    .Find("WeaponAudioVoice_Pooled_1")
                    .GetComponent<AudioSource>();
                Assert.That(secondVoice.clip, Is.SameAs(fixture.Clip));
                secondVoice.pitch = 1.55f;
                secondVoice.volume = 0.91f;
                fixture.Feedback.TickForTests(nowSeconds + 4d);
                AssertAudioRest(secondVoice, fixture.Clip, 0.83f, 0.41f);

                fixture.EmitAccepted(0, 2603u);
                Assert.That(fixture.AudioTemplate.clip, Is.SameAs(fixture.Clip));
                Assert.That(fixture.Feedback.EmittedAudioCount, Is.EqualTo(3));
                Assert.That(fixture.Feedback.AudioVoiceCapacity, Is.EqualTo(2));
            }
        }

        [Test]
        public void GrenadeSmokeAndTracerClearOnProjectilePoolReturn()
        {
            var projectileObject = new GameObject("Stage24 Grenade Pool Fixture");
            try
            {
                TrailRenderer trail = projectileObject.AddComponent<TrailRenderer>();
                trail.autodestruct = false;
                trail.emitting = false;
                trail.time = 0.4f;

                var smokeObject = new GameObject("Stage24_GrenadeSmokeTrail");
                smokeObject.transform.SetParent(projectileObject.transform, false);
                ParticleSystem smoke = smokeObject.AddComponent<ParticleSystem>();
                ParticleSystem.MainModule main = smoke.main;
                main.playOnAwake = false;
                main.loop = true;
                main.startLifetime = 4f;
                main.stopAction = ParticleSystemStopAction.None;

                BallisticProjectile visual =
                    projectileObject.AddComponent<BallisticProjectile>();
                Assert.That(visual.Warm(1), Is.True);
                visual.PrepareForSpawn(
                    1u,
                    Vector3.zero,
                    Vector3.forward * 18f);
                smoke.Emit(8);
                trail.AddPosition(Vector3.zero);
                trail.AddPosition(Vector3.forward);

                Assert.That(projectileObject.activeSelf, Is.True);
                Assert.That(trail.emitting, Is.True);
                Assert.That(trail.positionCount, Is.GreaterThan(0));
                Assert.That(smoke.particleCount, Is.GreaterThan(0));

                visual.ReturnToPool();

                Assert.That(projectileObject.activeSelf, Is.False);
                Assert.That(trail.emitting, Is.False);
                Assert.That(trail.positionCount, Is.Zero);
                Assert.That(smoke.particleCount, Is.Zero);
                Assert.That(smoke.isPlaying, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(projectileObject);
            }
        }

        [Test]
        public void PresentationShakeIsRenderOnlyAndResetsForReplayAndUiLocks()
        {
            using (var fixture = new WeaponFeedbackFixture())
            {
                fixture.Root.transform.rotation = Quaternion.Euler(0f, 33f, 0f);
                SetPrivateField(fixture.Player, "pitchDegrees", 12f);
                fixture.Player.ApplyCameraRecoil(1.25f, 12f);

                float pitchBefore = fixture.Player.PitchDegrees;
                float displayedBefore = fixture.Player.DisplayedPitchDegrees;
                float recoilBefore = fixture.Player.CameraRecoilPitchOffsetDegrees;
                Quaternion rootBefore = fixture.Root.transform.rotation;
                Vector3 authoritativeAimBefore =
                    rootBefore *
                    Quaternion.Euler(displayedBefore, 0f, 0f) *
                    Vector3.forward;

                fixture.Player.ApplyPresentationCameraShake(1.2f, 0.65f, 0.3f, 2711u);
                InvokePrivate(
                    fixture.Player,
                    "TickPresentationCameraShake",
                    0.016f);

                Quaternion basePitch = Quaternion.Euler(displayedBefore, 0f, 0f);
                Assert.That(fixture.Player.PresentationCameraShakeActive, Is.True);
                Assert.That(
                    Quaternion.Angle(fixture.PitchPivot.localRotation, basePitch),
                    Is.GreaterThan(0.001f));
                Assert.That(fixture.Player.PitchDegrees, Is.EqualTo(pitchBefore));
                Assert.That(fixture.Player.DisplayedPitchDegrees, Is.EqualTo(displayedBefore));
                Assert.That(
                    fixture.Player.CameraRecoilPitchOffsetDegrees,
                    Is.EqualTo(recoilBefore));
                Assert.That(
                    Quaternion.Angle(fixture.Root.transform.rotation, rootBefore),
                    Is.LessThan(0.0001f));
                Vector3 authoritativeAimAfter =
                    fixture.Root.transform.rotation *
                    Quaternion.Euler(fixture.Player.DisplayedPitchDegrees, 0f, 0f) *
                    Vector3.forward;
                Assert.That(
                    Vector3.Angle(authoritativeAimBefore, authoritativeAimAfter),
                    Is.LessThan(0.0001f));

                fixture.Player.ResetPresentationCameraShake();
                Assert.That(fixture.Player.PresentationCameraShakeActive, Is.False);
                Assert.That(
                    Quaternion.Angle(fixture.PitchPivot.localRotation, basePitch),
                    Is.LessThan(0.0001f));

                double nowSeconds = 3d;
                fixture.SelectSlot(0, ref nowSeconds);
                fixture.EmitAccepted(0, 2712u);
                Assert.That(fixture.Player.PresentationCameraShakeActive, Is.True);
                Assert.That(fixture.Clock.SetMode(SimulationMode.Playback), Is.True);
                InvokePrivate(fixture.Feedback, "Update");
                Assert.That(fixture.Player.PresentationCameraShakeActive, Is.False);

                Assert.That(fixture.Clock.SetMode(SimulationMode.LiveRecording), Is.True);
                InvokePrivate(fixture.Feedback, "Update");
                fixture.EmitAccepted(0, 2713u);
                Assert.That(fixture.Player.PresentationCameraShakeActive, Is.True);
                Assert.That(fixture.Clock.SetMode(SimulationMode.Scrubbing), Is.True);
                InvokePrivate(fixture.Feedback, "Update");
                Assert.That(fixture.Player.PresentationCameraShakeActive, Is.False);

                Assert.That(fixture.Clock.SetMode(SimulationMode.LiveRecording), Is.True);
                fixture.Router.RefreshBlockReasonsForTests(
                    SimulationMode.LiveRecording,
                    uiFocus: false,
                    sliderDrag: false,
                    applicationFocused: true);
                InvokePrivate(fixture.Feedback, "Update");
                fixture.EmitAccepted(0, 2714u);
                Assert.That(fixture.Player.PresentationCameraShakeActive, Is.True);
                fixture.Router.RefreshBlockReasonsForTests(
                    SimulationMode.LiveRecording,
                    uiFocus: true,
                    sliderDrag: false,
                    applicationFocused: true);
                InvokePrivate(fixture.Feedback, "Update");
                Assert.That(fixture.Player.PresentationCameraShakeActive, Is.False);

                long muzzleBeforeLock = fixture.Feedback.EmittedMuzzleCount;
                long audioBeforeLock = fixture.Feedback.EmittedAudioCount;
                fixture.EmitAccepted(0, 2715u);
                Assert.That(fixture.Feedback.EmittedMuzzleCount, Is.EqualTo(muzzleBeforeLock));
                Assert.That(fixture.Feedback.EmittedAudioCount, Is.EqualTo(audioBeforeLock));
            }
        }

        private static void AssertAudioRest(
            AudioSource source,
            AudioClip verificationClip,
            float expectedPitch,
            float expectedVolume)
        {
            Assert.That(source.isPlaying, Is.False);
            Assert.That(source.clip, Is.Null);
            Assert.That(source.loop, Is.False);
            Assert.That(source.playOnAwake, Is.False);
            // Unity 6 warns when AudioSource.time is read without a clip. Reattach the fixture
            // clip only for observation; the cached time must still be the zero written by the
            // pool reset, then return the test voice to its expected null state.
            source.clip = verificationClip;
            Assert.That(source.time, Is.EqualTo(0f).Within(0.0001f));
            source.clip = null;
            Assert.That(source.pitch, Is.EqualTo(expectedPitch).Within(0.0001f));
            Assert.That(source.volume, Is.EqualTo(expectedVolume).Within(0.0001f));
        }

        private static void InvokePrivate(
            object target,
            string methodName,
            params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName);
            method.Invoke(target, arguments);
        }

        private static void SetPrivateField<T>(
            object target,
            string fieldName,
            T value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(target, value);
        }

        private sealed class WeaponFeedbackFixture : IDisposable
        {
            private readonly GameObject controllerObject;
            private readonly GameObject projectileTemplate;
            private readonly WeaponDefinition[] definitions;
            private readonly GameObject[] allEffectTemplates;

            public WeaponFeedbackFixture()
            {
                Clock = new SimulationClock(0.02d, 24024u);
                Root = new GameObject("Stage24 Weapon Feedback Fixture");
                Root.SetActive(false);
                Root.AddComponent<CharacterController>();

                PitchPivot = CreateChild(Root.transform, "PitchPivot").transform;
                Player = Root.AddComponent<FirstPersonPlayerController>();
                SetPrivateField(Player, "pitchPivot", PitchPivot);
                Router = Root.AddComponent<PlayerInputRouter>();
                Router.enabled = false;

                GameObject viewmodelHost =
                    CreateChild(PitchPivot, "ViewmodelHost");
                GameObject motionRoot =
                    CreateChild(viewmodelHost.transform, "MotionRoot");
                var slots = new GameObject[PlayerWeaponViewmodel.RequiredSlotCount];
                for (int index = 0; index < slots.Length; index++)
                {
                    GameObject slot = CreateChild(
                        motionRoot.transform,
                        "VM_Stage24_Fixture_" + (index + 1));
                    slots[index] = slot;
                    CreateChild(slot.transform, "Muzzle");
                    CreateChild(slot.transform, "AimReference");
                    CreateChild(slot.transform, "MuzzleFlashAnchor");
                    CreateChild(slot.transform, "ShellEject");
                }

                PlayerWeaponViewmodel viewmodel =
                    viewmodelHost.AddComponent<PlayerWeaponViewmodel>();
                SetPrivateField(viewmodel, "motionRoot", motionRoot.transform);
                SetPrivateField(viewmodel, "weaponSlots", slots);
                SetPrivateField(viewmodel, "hipLocalPosition", Vector3.zero);
                SetPrivateField(viewmodel, "aimLocalPosition", Vector3.zero);
                SetPrivateField(viewmodel, "restLocalEulerDegrees", Vector3.zero);

                Clip = AudioClip.Create(
                    "Stage24 Test Clip",
                    5760,
                    1,
                    48000,
                    false);
                AudioTemplate = Root.AddComponent<AudioSource>();
                AudioTemplate.playOnAwake = false;
                AudioTemplate.pitch = 0.83f;
                AudioTemplate.volume = 0.41f;

                projectileTemplate = new GameObject("PV_Stage24_Fixture");
                projectileTemplate.SetActive(false);
                projectileTemplate.AddComponent<BallisticProjectile>();
                TrailRenderer projectileTrail =
                    projectileTemplate.AddComponent<TrailRenderer>();
                projectileTrail.autodestruct = false;
                projectileTrail.emitting = false;

                MuzzleTemplates = new GameObject[WeaponInventory.RequiredWeaponCount];
                ShellTemplates = new GameObject[WeaponInventory.RequiredWeaponCount];
                allEffectTemplates =
                    new GameObject[WeaponInventory.RequiredWeaponCount * 2];
                definitions =
                    new WeaponDefinition[WeaponInventory.RequiredWeaponCount];
                for (int index = 0; index < WeaponInventory.RequiredWeaponCount; index++)
                {
                    MuzzleTemplates[index] = CreateEffectTemplate(
                        "Stage24_MuzzleFamily_" + (index + 1),
                        Clip);
                    ShellTemplates[index] = CreateEffectTemplate(
                        "Stage24_ShellFamily_" + (index + 1),
                        Clip);
                    allEffectTemplates[index * 2] = MuzzleTemplates[index];
                    allEffectTemplates[(index * 2) + 1] = ShellTemplates[index];
                    definitions[index] = CreateDefinition(
                        index,
                        slots[index],
                        projectileTemplate,
                        MuzzleTemplates[index],
                        ShellTemplates[index],
                        Clip);
                }

                Inventory = Root.AddComponent<WeaponInventory>();
                Inventory.ConfigureForTests(definitions, viewmodel);
                Assert.That(Inventory.Initialize(0d), Is.True);
                Assert.That(Inventory.AdvanceCurrent(1d), Is.True);

                controllerObject = new GameObject("Stage24 Inactive Weapon Controller");
                controllerObject.SetActive(false);
                WeaponController controller =
                    controllerObject.AddComponent<WeaponController>();
                Feedback = Root.AddComponent<WeaponFeedbackPool>();
                Feedback.ConfigureForTests(
                    controller,
                    Inventory,
                    AudioTemplate,
                    null,
                    null,
                    Clock,
                    configuredMuzzleCapacity: 2,
                    configuredShellCapacity: 2);
                SetPrivateField(Feedback, "audioVoiceCapacity", 2);
                SetPrivateField(Feedback, "playerController", Player);
                SetPrivateField(Feedback, "inputRouter", Router);
                Assert.That(Feedback.Initialize(), Is.True);

                Root.SetActive(true);
            }

            public SimulationClock Clock { get; }
            public GameObject Root { get; }
            public Transform PitchPivot { get; }
            public FirstPersonPlayerController Player { get; }
            public PlayerInputRouter Router { get; }
            public WeaponInventory Inventory { get; }
            public WeaponFeedbackPool Feedback { get; }
            public AudioSource AudioTemplate { get; }
            public AudioClip Clip { get; }
            public GameObject[] MuzzleTemplates { get; }
            public GameObject[] ShellTemplates { get; }

            public void SelectSlot(int slotIndex, ref double nowSeconds)
            {
                Assert.That(Inventory.TrySelectSlot(slotIndex, nowSeconds), Is.True);
                nowSeconds += 0.1d;
                Inventory.AdvanceCurrent(nowSeconds);
                Assert.That(Inventory.SelectedSlotIndex, Is.EqualTo(slotIndex));
                Assert.That(Inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            }

            public void EmitAccepted(int slotIndex, uint seed)
            {
                WeaponFireResult result = CreateAcceptedResult(
                    Clock,
                    definitions[slotIndex],
                    slotIndex,
                    seed);
                Assert.That(result.Accepted, Is.True);
                Feedback.EmitForTests(in result);
            }

            public void AssertOnlyExpectedFamiliesAreActive(int slotIndex)
            {
                Transform[] transforms = Root.GetComponentsInChildren<Transform>(true);
                string expectedMuzzle = MuzzleTemplates[slotIndex].name + "_Muzzle_Pooled_";
                string expectedShell = ShellTemplates[slotIndex].name + "_Shell_Pooled_";
                int activeMuzzles = 0;
                int activeShells = 0;
                for (int index = 0; index < transforms.Length; index++)
                {
                    GameObject current = transforms[index].gameObject;
                    if (current.name.Contains("_Muzzle_Pooled_") && current.activeSelf)
                    {
                        activeMuzzles++;
                        Assert.That(current.name.StartsWith(expectedMuzzle), Is.True);
                    }

                    if (current.name.Contains("_Shell_Pooled_") && current.activeSelf)
                    {
                        activeShells++;
                        Assert.That(current.name.StartsWith(expectedShell), Is.True);
                    }
                }

                Assert.That(activeMuzzles, Is.EqualTo(1));
                Assert.That(activeShells, Is.EqualTo(1));
            }

            public GameObject FindActiveVisual(string prefabName, string familyLabel)
            {
                string prefix = prefabName + "_" + familyLabel + "_Pooled_";
                Transform[] transforms = Root.GetComponentsInChildren<Transform>(true);
                for (int index = 0; index < transforms.Length; index++)
                {
                    GameObject current = transforms[index].gameObject;
                    if (current.activeSelf && current.name.StartsWith(prefix))
                    {
                        return current;
                    }
                }

                return null;
            }

            public int[] GetPooledVisualInstanceIds()
            {
                Transform[] transforms = Root.GetComponentsInChildren<Transform>(true);
                int count = 0;
                for (int index = 0; index < transforms.Length; index++)
                {
                    string name = transforms[index].name;
                    if (name.Contains("_Muzzle_Pooled_") ||
                        name.Contains("_Shell_Pooled_"))
                    {
                        count++;
                    }
                }

                var ids = new int[count];
                int output = 0;
                for (int index = 0; index < transforms.Length; index++)
                {
                    string name = transforms[index].name;
                    if (name.Contains("_Muzzle_Pooled_") ||
                        name.Contains("_Shell_Pooled_"))
                    {
                        ids[output++] = transforms[index].gameObject.GetInstanceID();
                    }
                }

                Array.Sort(ids);
                return ids;
            }

            public void Dispose()
            {
                if (Root != null)
                {
                    UnityEngine.Object.DestroyImmediate(Root);
                }

                if (controllerObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(controllerObject);
                }

                for (int index = 0; index < definitions.Length; index++)
                {
                    UnityEngine.Object.DestroyImmediate(definitions[index]);
                }

                for (int index = 0; index < allEffectTemplates.Length; index++)
                {
                    UnityEngine.Object.DestroyImmediate(allEffectTemplates[index]);
                }

                UnityEngine.Object.DestroyImmediate(projectileTemplate);
                UnityEngine.Object.DestroyImmediate(Clip);
                Clock.Dispose();
            }

            private static GameObject CreateEffectTemplate(
                string name,
                AudioClip clip)
            {
                var instance = new GameObject(name);
                TrailRenderer trail = instance.AddComponent<TrailRenderer>();
                trail.autodestruct = false;
                trail.emitting = false;
                trail.time = 0.25f;
                ParticleSystem particles = instance.AddComponent<ParticleSystem>();
                ParticleSystem.MainModule main = particles.main;
                main.playOnAwake = false;
                main.loop = false;
                main.startLifetime = 3f;
                main.stopAction = ParticleSystemStopAction.None;
                AudioSource source = instance.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.clip = clip;
                source.pitch = 0.67f;
                source.volume = 0.23f;
                instance.SetActive(false);
                return instance;
            }

            private static WeaponDefinition CreateDefinition(
                int slotIndex,
                GameObject viewmodel,
                GameObject projectile,
                GameObject muzzle,
                GameObject shell,
                AudioClip clip)
            {
                WeaponDefinition definition =
                    ScriptableObject.CreateInstance<WeaponDefinition>();
                definition.name = "WD_Stage24_Fixture_" + (slotIndex + 1);
                SetPrivateField(definition, "stableId", (uint)(24001 + slotIndex));
                SetPrivateField(
                    definition,
                    "displayName",
                    "Stage 24 Fixture " + (slotIndex + 1));
                SetPrivateField(definition, "equipDurationSeconds", 0.01f);
                SetPrivateField(definition, "projectilePrefab", projectile);
                SetPrivateField(definition, "viewmodelPrefab", viewmodel);
                SetPrivateField(definition, "muzzleVfxPrefab", muzzle);
                SetPrivateField(definition, "shellEjectionPrefab", shell);
                SetPrivateField(definition, "shellLifetimeSeconds", 0.12f);
                SetPrivateField(
                    definition,
                    "cameraRecoilPitchDegrees",
                    1f + slotIndex * 0.5f);
                SetPrivateField(definition, "fireAudioClip", clip);
                SetPrivateField(definition, "reloadAudioClip", clip);
                Assert.That(
                    definition.TryValidate(out string error),
                    Is.True,
                    error);
                return definition;
            }

            private static WeaponFireResult CreateAcceptedResult(
                SimulationClock clock,
                WeaponDefinition definition,
                int slotIndex,
                uint seed)
            {
                SimulationTimestamp timestamp = clock.CreateEventTimestamp();
                Assert.That(
                    FireRequest.TryCreate(
                        in timestamp,
                        definition.StableId,
                        slotIndex,
                        seed,
                        definition.ProjectileArchetype,
                        Vector3.zero,
                        Vector3.forward * 25f,
                        Vector3.forward,
                        definition.MuzzleVelocityMetersPerSecond,
                        definition.ProjectileMassKilograms,
                        definition.GravityScale,
                        definition.LinearDragPerSecond,
                        definition.MaximumLifetimeSeconds,
                        definition.MaximumRangeMeters,
                        definition.RequestedImpactRadiusMeters,
                        definition.PelletsPerShot,
                        definition.SpreadHalfAngleDegrees,
                        seed,
                        definition.DeformationEnergyMultiplier,
                        definition.DeformationRadiusMultiplier,
                        out FireRequest request,
                        out FireRequestValidationError errors),
                    Is.True,
                    errors.ToString());
                ProjectileHandle handle = default;
                return new WeaponFireResult(
                    in request,
                    WeaponFireRejection.None,
                    definition.PelletsPerShot,
                    in handle);
            }

            private static GameObject CreateChild(Transform parent, string name)
            {
                var child = new GameObject(name);
                child.transform.SetParent(parent, false);
                return child;
            }
        }
    }
}
