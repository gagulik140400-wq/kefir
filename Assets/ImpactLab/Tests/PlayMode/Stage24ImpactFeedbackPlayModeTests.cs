using System;
using System.Collections;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed partial class Stage24ImpactFeedbackPlayModeTests
    {
        [UnityTest]
        public IEnumerator PresenterPrewarmsAllCapacitiesAndAllSixteenTracks()
        {
            int[] capacities = { 1, 2, 3, 4, 5 };
            using (PresentationFixture fixture =
                   PresentationFixture.Create(capacities))
            {
                yield return null;

                Assert.That(fixture.Presenter.IsInitialized, Is.True,
                    fixture.Presenter.LastInitializationError);
                ImpactEffectPresenterDiagnostics diagnostics =
                    fixture.Presenter.Diagnostics;
                Assert.That(diagnostics.ProfileCount, Is.EqualTo(5));
                Assert.That(diagnostics.SourceCount, Is.EqualTo(16));
                Assert.That(diagnostics.PrewarmedInstanceCount,
                    Is.EqualTo(15));
                Assert.That(diagnostics.ActiveInstanceCount, Is.Zero);
                Assert.That(
                    fixture.Presenter.GetComponentsInChildren<
                        ImpactEffectInstance>(true),
                    Has.Length.EqualTo(15));

                for (int profileIndex = 0;
                     profileIndex < capacities.Length;
                     profileIndex++)
                {
                    for (int instanceIndex = 0;
                         instanceIndex < capacities[profileIndex];
                         instanceIndex++)
                    {
                        ImpactEffectInstance instance =
                            fixture.Presenter.GetPooledInstanceForTests(
                                profileIndex,
                                instanceIndex);
                        Assert.That(instance, Is.Not.Null,
                            "profile=" + profileIndex +
                            " instance=" + instanceIndex);
                        Assert.That(instance.IsWarmed, Is.True);
                        Assert.That(instance.IsActive, Is.False);
                        Assert.That(instance.HasResidualTransientState(),
                            Is.False);
                    }
                }
            }

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ReplayPoliciesDedupeScrubbingAndCapacityOneResetAreSafe()
        {
            int[] capacities = { 1, 1, 1, 1, 1 };
            using (PresentationFixture fixture =
                   PresentationFixture.Create(capacities))
            {
                yield return null;
                ImpactEffectPresenter presenter = fixture.Presenter;
                Assert.That(presenter.IsInitialized, Is.True,
                    presenter.LastInitializationError);

                ImpactEffectPresentationEvent observed = default;
                int observedCount = 0;
                presenter.PresentationOccurred += value =>
                {
                    observed = value;
                    observedCount++;
                };

                ImpactEffectEvent fullEvent = fixture.CreateEvent(
                    profileIndex: 0,
                    targetId: 1001u,
                    sourceId: 24001u,
                    new Vector3(1f, 2f, 3f));
                ImpactEffectPresentationResult full =
                    presenter.PresentRecorded(
                        in fullEvent,
                        ImpactEffectReplayPolicy.Full);
                Assert.That(full.Status,
                    Is.EqualTo(ImpactEffectPresentationStatus.Presented));
                Assert.That(full.VisualPlayed, Is.True);
                Assert.That(full.AudioPlayed, Is.True);
                Assert.That(full.ReusedActiveInstance, Is.False);
                Assert.That(observedCount, Is.EqualTo(1));
                Assert.That(observed.SourceEvent.Timestamp,
                    Is.EqualTo(fullEvent.Timestamp));
                Assert.That(observed.SourceEvent.SourceId,
                    Is.EqualTo(fullEvent.SourceId));
                Assert.That(observed.SourceEvent.TargetId,
                    Is.EqualTo(fullEvent.TargetId));
                Assert.That(observed.Signature,
                    Is.EqualTo(fixture.Profiles[0].PresentationSignature));
                Assert.That(observed.Signature.MaterialKind,
                    Is.EqualTo(ImpactMaterialKind.Wood));
                Assert.That(observed.RecordedReplay, Is.True);

                ImpactEffectPresentationResult duplicate =
                    presenter.PresentRecorded(
                        in fullEvent,
                        ImpactEffectReplayPolicy.Full);
                Assert.That(duplicate.Status,
                    Is.EqualTo(
                        ImpactEffectPresentationStatus.DuplicateRecordedEvent));
                Assert.That(observedCount, Is.EqualTo(1));

                ImpactEffectInstance capacityOne =
                    presenter.GetPooledInstanceForTests(0, 0);
                Assert.That(capacityOne.IsActive, Is.True);
                Renderer probeRenderer =
                    capacityOne.GetComponentInChildren<Renderer>(true);
                Assert.That(probeRenderer, Is.Not.Null);
                var probeBlock = new MaterialPropertyBlock();
                probeBlock.SetFloat("_Stage24ResetProbe", 1f);
                probeRenderer.SetPropertyBlock(probeBlock);
                Assert.That(probeRenderer.HasPropertyBlock(), Is.True);

                ImpactEffectEvent replacementEvent = fixture.CreateEvent(
                    profileIndex: 0,
                    targetId: 1001u,
                    sourceId: 24002u,
                    new Vector3(-3f, 1f, 5f));
                ImpactEffectPresentationResult replacement =
                    presenter.PresentRecorded(
                        in replacementEvent,
                        ImpactEffectReplayPolicy.Full);
                Assert.That(replacement.Status,
                    Is.EqualTo(ImpactEffectPresentationStatus.Presented));
                Assert.That(replacement.PoolSlotId,
                    Is.EqualTo(full.PoolSlotId));
                Assert.That(replacement.ReusedActiveInstance, Is.True);
                var reusedBlock = new MaterialPropertyBlock();
                probeRenderer.GetPropertyBlock(reusedBlock);
                Assert.That(
                    reusedBlock.GetFloat("_Stage24ResetProbe"),
                    Is.EqualTo(0f),
                    "Capacity-one reuse retained the previous authored MPB value.");
                Assert.That(capacityOne.transform.position,
                    Is.EqualTo(replacementEvent.WorldPointMeters));
                AudioSource resetVoice =
                    capacityOne.GetComponentInChildren<AudioSource>(true);
                Assert.That(resetVoice, Is.Not.Null);
                resetVoice.loop = true;
                resetVoice.playOnAwake = true;
                resetVoice.volume = 0.11f;
                resetVoice.pitch = 1.61f;

                presenter.ClearRecordedReplayState();
                Assert.That(capacityOne.IsActive, Is.False);
                Assert.That(capacityOne.gameObject.activeSelf, Is.False);
                Assert.That(capacityOne.transform.localPosition,
                    Is.EqualTo(Vector3.zero));
                Assert.That(capacityOne.transform.localRotation,
                    Is.EqualTo(Quaternion.identity));
                Assert.That(capacityOne.transform.localScale,
                    Is.EqualTo(Vector3.one));
                Assert.That(capacityOne.HasResidualTransientState(), Is.False);
                Assert.That(probeRenderer.HasPropertyBlock(), Is.False);
                ParticleSystem[] particles =
                    capacityOne.GetComponentsInChildren<ParticleSystem>(true);
                for (int index = 0; index < particles.Length; index++)
                {
                    Assert.That(particles[index].isPlaying, Is.False);
                    Assert.That(particles[index].particleCount, Is.Zero);
                }

                TrailRenderer[] trails =
                    capacityOne.GetComponentsInChildren<TrailRenderer>(true);
                for (int index = 0; index < trails.Length; index++)
                {
                    Assert.That(trails[index].emitting, Is.False);
                    Assert.That(trails[index].positionCount, Is.Zero);
                }

                Assert.That(resetVoice.isPlaying, Is.False);
                Assert.That(resetVoice.clip, Is.Null);
                Assert.That(resetVoice.loop, Is.False);
                Assert.That(resetVoice.playOnAwake, Is.False);
                Assert.That(resetVoice.volume, Is.EqualTo(0.42f));
                Assert.That(resetVoice.pitch, Is.EqualTo(0.97f));

                ImpactEffectEvent visualEvent = fixture.CreateEvent(
                    profileIndex: 1,
                    targetId: 1002u,
                    sourceId: 24003u,
                    new Vector3(2f, 0f, 4f));
                ImpactEffectPresentationResult visualOnly =
                    presenter.PresentRecorded(
                        in visualEvent,
                        ImpactEffectReplayPolicy.VisualOnly);
                Assert.That(visualOnly.Status,
                    Is.EqualTo(ImpactEffectPresentationStatus.Presented));
                Assert.That(visualOnly.VisualPlayed, Is.True);
                Assert.That(visualOnly.AudioPlayed, Is.False);
                ImpactEffectInstance visualInstance =
                    presenter.GetPooledInstanceForTests(1, 0);
                Assert.That(
                    visualInstance.GetComponentInChildren<AudioSource>(true).clip,
                    Is.Null);

                ImpactEffectEvent suppressedEvent = fixture.CreateEvent(
                    profileIndex: 2,
                    targetId: 1003u,
                    sourceId: 24004u,
                    new Vector3(3f, 0f, 4f));
                int activeBeforeSuppressed =
                    presenter.Diagnostics.ActiveInstanceCount;
                ImpactEffectPresentationResult suppressed =
                    presenter.PresentRecorded(
                        in suppressedEvent,
                        ImpactEffectReplayPolicy.Suppressed);
                Assert.That(suppressed.Status,
                    Is.EqualTo(
                        ImpactEffectPresentationStatus.SuppressedByPolicy));
                Assert.That(presenter.Diagnostics.ActiveInstanceCount,
                    Is.EqualTo(activeBeforeSuppressed));

                ImpactEffectEvent scrubSeed = fixture.CreateEvent(
                    profileIndex: 3,
                    targetId: 1004u,
                    sourceId: 24005u,
                    new Vector3(4f, 0f, 4f));
                Assert.That(
                    presenter.PresentRecorded(
                        in scrubSeed,
                        ImpactEffectReplayPolicy.Full).Succeeded,
                    Is.True);
                Assert.That(presenter.Diagnostics.ActiveInstanceCount,
                    Is.GreaterThan(0));
                Assert.That(fixture.Clock.SetMode(SimulationMode.Scrubbing),
                    Is.True);
                Assert.That(presenter.Diagnostics.ActiveInstanceCount, Is.Zero,
                    "Entering Scrubbing did not clear active heavy one-shots.");

                long presentedBeforeScrub = presenter.Diagnostics.PresentedCount;
                long scrubSuppressedBefore =
                    presenter.Diagnostics.ScrubbingSuppressionCount;
                ImpactEffectEvent lastScrubEvent = default;
                for (int index = 0; index < 12; index++)
                {
                    lastScrubEvent = fixture.CreateEvent(
                        profileIndex: 4,
                        targetId: 5001u,
                        sourceId: (uint)(25000 + index),
                        new Vector3(index * 0.01f, 0f, 2f));
                    ImpactEffectPresentationResult scrubbed =
                        presenter.PresentRecorded(
                            in lastScrubEvent,
                            ImpactEffectReplayPolicy.Full);
                    Assert.That(scrubbed.Status,
                        Is.EqualTo(
                            ImpactEffectPresentationStatus
                                .SuppressedWhileScrubbing));
                }

                Assert.That(presenter.Diagnostics.PresentedCount,
                    Is.EqualTo(presentedBeforeScrub));
                Assert.That(presenter.Diagnostics.ActiveInstanceCount, Is.Zero);
                Assert.That(
                    presenter.Diagnostics.ScrubbingSuppressionCount -
                    scrubSuppressedBefore,
                    Is.EqualTo(12));

                Assert.That(fixture.Clock.SetMode(SimulationMode.Playback),
                    Is.True);
                ImpactEffectPresentationResult afterScrub =
                    presenter.PresentRecorded(
                        in lastScrubEvent,
                        ImpactEffectReplayPolicy.Full);
                Assert.That(afterScrub.Status,
                    Is.EqualTo(ImpactEffectPresentationStatus.Presented));
                Assert.That(afterScrub.Signature.MaterialKind,
                    Is.EqualTo(ImpactMaterialKind.SoftTarget));
                Assert.That(
                    presenter.PresentRecorded(
                        in lastScrubEvent,
                        ImpactEffectReplayPolicy.Full).Status,
                    Is.EqualTo(
                        ImpactEffectPresentationStatus.DuplicateRecordedEvent));
            }

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        private sealed class PresentationFixture : IDisposable
        {
            private readonly GameObject[] sourceObjects;
            private readonly DeformationProfile[] deformationProfiles;
            private readonly DeformationMeshBakeData dummyBakeData;
            private readonly GameObject[] effectTemplates;
            private readonly AudioClip[] clips;

            private PresentationFixture(
                SimulationClock clock,
                ImpactEffectPresenter presenter,
                MaterialImpactEffectProfile[] profiles,
                GameObject[] sourceObjects,
                DeformationProfile[] deformationProfiles,
                DeformationMeshBakeData dummyBakeData,
                GameObject[] effectTemplates,
                AudioClip[] clips)
            {
                Clock = clock;
                Presenter = presenter;
                Profiles = profiles;
                this.sourceObjects = sourceObjects;
                this.deformationProfiles = deformationProfiles;
                this.dummyBakeData = dummyBakeData;
                this.effectTemplates = effectTemplates;
                this.clips = clips;
            }

            public SimulationClock Clock { get; }
            public ImpactEffectPresenter Presenter { get; }
            public MaterialImpactEffectProfile[] Profiles { get; }

            public static PresentationFixture Create(int[] capacities)
            {
                Assert.That(capacities, Has.Length.EqualTo(5));
                var clock = new SimulationClock(0.02d, 0x240024u);
                var profiles = new MaterialImpactEffectProfile[5];
                var deformationProfiles = new DeformationProfile[5];
                var templates = new GameObject[5];
                var clips = new AudioClip[5];
                Color[] colors =
                {
                    new Color(0.95f, 0.48f, 0.12f, 1f),
                    new Color(0.16f, 0.13f, 0.20f, 1f),
                    new Color(0.25f, 0.75f, 1f, 1f),
                    new Color(0.78f, 0.74f, 0.62f, 1f),
                    new Color(0.72f, 0.32f, 0.58f, 1f)
                };
                for (int index = 0; index < profiles.Length; index++)
                {
                    templates[index] = CreateEffectTemplate(
                        "Stage24 Effect Template " + index,
                        colors[index]);
                    clips[index] = AudioClip.Create(
                        "Stage24 Licensed Fixture Clip " + index,
                        512,
                        1,
                        8000,
                        false);
                    profiles[index] =
                        ScriptableObject.CreateInstance<
                            MaterialImpactEffectProfile>();
                    profiles[index].ConfigureForEditor(
                        24801 + index,
                        colors[index],
                        templates[index],
                        null,
                        clips[index]);
                    profiles[index].ConfigurePresentationForEditor(
                        (ImpactMaterialKind)(index + 1),
                        templates[index],
                        clips[index],
                        capacities[index],
                        0.5f,
                        1f,
                        0.8f,
                        0.04f);

                    deformationProfiles[index] =
                        ScriptableObject.CreateInstance<DeformationProfile>();
                    deformationProfiles[index].ConfigureForEditor(
                        configuredHardnessJoules: 100f + index * 10f,
                        configuredRadiusMultiplier: 1f,
                        configuredDepthMultiplier: 0.2f,
                        configuredMaximumCumulativeDisplacementMeters: 0.08f,
                        configuredFalloffMode: DeformationFalloffMode.SmoothStep,
                        configuredRimStrength: 0f,
                        configuredNoiseAmplitudeFraction: 0f,
                        configuredNoiseFrequencyCyclesPerMeter: 0f,
                        configuredAnisotropyAxisLocal: Vector3.right,
                        configuredAnisotropyAmount: 0f,
                        configuredNormalDirectionBlend: 1f,
                        configuredRecoveryMode: DeformationRecoveryMode.None,
                        configuredRecoverySpeedMetersPerSecond: 0f,
                        configuredRecoveryFraction: 0f,
                        configuredTangentQualityMode: TangentQualityMode.Off,
                        configuredColliderPolicy: ColliderUpdatePolicy.StaticProxy,
                        configuredEffectProfile: profiles[index]);
                }

                DeformationMeshBakeData dummyBakeData =
                    ScriptableObject.CreateInstance<DeformationMeshBakeData>();
                var sources = new DeformableMesh[16];
                var sourceObjects = new GameObject[sources.Length];
                for (int index = 0; index < sources.Length; index++)
                {
                    int profileIndex = index < 4 ? index : 4;
                    uint targetId = index < 4
                        ? (uint)(1001 + index)
                        : (uint)(5001 + index - 4);
                    GameObject sourceObject =
                        new GameObject("Stage24 Source " + targetId);
                    sourceObject.SetActive(false);
                    DeformableMesh source =
                        sourceObject.AddComponent<DeformableMesh>();
                    source.ConfigureForEditor(
                        deformationProfiles[profileIndex],
                        dummyBakeData,
                        targetId);
                    sources[index] = source;
                    sourceObjects[index] = sourceObject;
                }

                GameObject presenterObject =
                    new GameObject("Stage24 Impact Effect Presenter Fixture");
                presenterObject.SetActive(false);
                ImpactEffectPresenter presenter =
                    presenterObject.AddComponent<ImpactEffectPresenter>();
                presenter.ConfigureForTests(
                    sources,
                    profiles,
                    clock,
                    configuredRecordedDedupeCapacity: 32);
                presenterObject.SetActive(true);
                return new PresentationFixture(
                    clock,
                    presenter,
                    profiles,
                    sourceObjects,
                    deformationProfiles,
                    dummyBakeData,
                    templates,
                    clips);
            }

            public ImpactEffectEvent CreateEvent(
                int profileIndex,
                uint targetId,
                uint sourceId,
                Vector3 worldPoint)
            {
                SimulationTimestamp timestamp = Clock.CreateEventTimestamp();
                return new ImpactEffectEvent(
                    in timestamp,
                    targetId,
                    sourceId,
                    ImpactKind.Bullet,
                    Profiles[profileIndex].StableEffectId,
                    worldPoint,
                    Vector3.forward,
                    0.18f,
                    0.025f,
                    17);
            }

            public void Dispose()
            {
                if (Presenter != null)
                {
                    UnityEngine.Object.DestroyImmediate(Presenter.gameObject);
                }

                for (int index = 0; index < sourceObjects.Length; index++)
                {
                    if (sourceObjects[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(sourceObjects[index]);
                    }
                }

                for (int index = 0; index < deformationProfiles.Length; index++)
                {
                    if (deformationProfiles[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(
                            deformationProfiles[index]);
                    }

                    if (Profiles[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(Profiles[index]);
                    }

                    if (effectTemplates[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(effectTemplates[index]);
                    }

                    if (clips[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(clips[index]);
                    }
                }

                if (dummyBakeData != null)
                {
                    UnityEngine.Object.DestroyImmediate(dummyBakeData);
                }

                Clock.Dispose();
            }

            private static GameObject CreateEffectTemplate(
                string name,
                Color color)
            {
                var root = new GameObject(name);
                root.SetActive(false);
                root.AddComponent<ImpactEffectInstance>();
                ParticleSystem particles = root.AddComponent<ParticleSystem>();
                ParticleSystem.MainModule main = particles.main;
                main.stopAction = ParticleSystemStopAction.None;
                main.duration = 0.3f;
                main.startLifetime = 0.2f;
                main.startSpeed = 0.6f;
                main.startSize = 0.08f;
                main.startColor = color;
                ParticleSystem.EmissionModule emission = particles.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[]
                {
                    new ParticleSystem.Burst(0f, 6)
                });
                TrailRenderer trail = root.AddComponent<TrailRenderer>();
                trail.autodestruct = false;
                trail.emitting = false;
                trail.time = 0.2f;
                AudioSource voice = root.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.loop = false;
                voice.volume = 0.42f;
                voice.pitch = 0.97f;
                voice.spatialBlend = 1f;
                return root;
            }
        }
    }
}
