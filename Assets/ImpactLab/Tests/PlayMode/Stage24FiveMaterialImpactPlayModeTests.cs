using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage24FiveMaterialImpactPlayModeTests
    {
        private const double FixedTickSeconds = 0.02d;
        private const uint PistolSourceId = 240024u;
        private const uint PistolDeterministicSeed = 0x24AB17u;
        private const string CaptureEnvironmentVariable =
            "IMPACTLAB_CAPTURE_STAGE24";
        private const string CaptureCommandLineArgument =
            "-impactLabCaptureStage24";

        [UnityTest]
        public IEnumerator FiveMaterialSamePistolImpactChangesRealGeometryAndRoutesDistinctEffects()
        {
            bool captureEvidence = ShouldCaptureEvidence();
            Texture2D beforeFrame = null;
            Texture2D afterFrame = null;
            using (RealImpactFixture fixture =
                   RealImpactFixture.Create(captureEvidence))
            {
                yield return null;
                Assert.That(fixture.Presenter.IsInitialized, Is.True,
                    fixture.Presenter.LastInitializationError);
                int warmedObjectCount =
                    fixture.Presenter.GetComponentsInChildren<
                        ImpactEffectInstance>(true).Length;
                Assert.That(warmedObjectCount, Is.EqualTo(5));
                Assert.That(
                    fixture.Presenter.Diagnostics.PrewarmedInstanceCount,
                    Is.EqualTo(5));

                if (captureEvidence)
                {
                    beforeFrame = CaptureFrame(fixture.Camera, 1280, 720);
                }

                var observed = new ImpactEffectPresentationEvent[5];
                int observedCount = 0;
                fixture.Presenter.PresentationOccurred += value =>
                {
                    Assert.That(observedCount, Is.LessThan(observed.Length));
                    observed[observedCount++] = value;
                };

                var beforeVertices = new Vector3[fixture.Targets.Length][];
                for (int index = 0; index < fixture.Targets.Length; index++)
                {
                    beforeVertices[index] = CopyVertices(
                        fixture.Targets[index].RuntimeData.CurrentVertices);
                    // The timestamp differs only in ordering identity. All five impacts use the
                    // same pistol source, deterministic seed, kinematics and local contact point.
                    var timestamp = new SimulationTimestamp(
                        fixture.Clock.SimulationTimeSeconds,
                        fixture.Clock.TickIndex,
                        (ulong)(index + 1),
                        PistolDeterministicSeed);
                    DeformableMesh target = fixture.Targets[index];
                    Vector3 incoming = target.transform.TransformDirection(
                        Vector3.forward);
                    Assert.That(
                        ImpactData.TryCreateKinetic(
                            ImpactKind.Bullet,
                            target.transform.TransformPoint(Vector3.zero),
                            target.transform.TransformDirection(Vector3.back),
                            incoming,
                            incoming * 360f,
                            massKilograms: 0.008f,
                            requestedRadiusMeters: 0.18f,
                            in timestamp,
                            PistolSourceId,
                            out ImpactData impact,
                            out ImpactValidationError errors),
                        Is.True,
                        errors.ToString());
                    Assert.That(
                        target.TryQueueImpact(in impact, out DeformationResult queued),
                        Is.True,
                        "target=" + target.StableTargetId +
                        " status=" + queued.Status);
                }

                fixture.Clock.Advance(FixedTickSeconds);
                Assert.That(
                    fixture.Batcher.FlushPendingForTests(frameToken: 240024),
                    Is.EqualTo(5));
                Assert.That(observedCount, Is.EqualTo(5));

                var geometrySignatures = new HashSet<string>(
                    StringComparer.Ordinal);
                var presentationSignatures =
                    new HashSet<ImpactEffectPresentationSignature>();
                for (int index = 0; index < fixture.Targets.Length; index++)
                {
                    DeformableMesh target = fixture.Targets[index];
                    Assert.That(target.LastBatchResult.Status,
                        Is.EqualTo(DeformationResultStatus.Applied),
                        "target=" + target.StableTargetId);
                    Assert.That(target.LastBatchResult.ChangedGeometry, Is.True,
                        "target=" + target.StableTargetId);
                    Assert.That(target.LastBatchResult.AffectedVertexCount,
                        Is.GreaterThan(0),
                        "target=" + target.StableTargetId);
                    Assert.That(
                        HasAnyVertexDifference(
                            beforeVertices[index],
                            target.RuntimeData.CurrentVertices),
                        Is.True,
                        "target=" + target.StableTargetId);

                    ImpactEffectPresentationEvent presentation = observed[index];
                    Assert.That(presentation.IsValid, Is.True,
                        "presentation=" + index);
                    Assert.That(presentation.RecordedReplay, Is.False);
                    Assert.That(presentation.SourceEvent.TargetId,
                        Is.EqualTo(target.StableTargetId));
                    Assert.That(presentation.SourceEvent.SourceId,
                        Is.EqualTo(PistolSourceId));
                    Assert.That(
                        presentation.SourceEvent.Timestamp.DeterministicSeed,
                        Is.EqualTo(PistolDeterministicSeed));
                    Assert.That(presentation.Signature,
                        Is.EqualTo(
                            fixture.Profiles[index].PresentationSignature));
                    Assert.That(
                        presentationSignatures.Add(presentation.Signature),
                        Is.True,
                        "Duplicate material presentation signature at " + index);
                    string geometrySignature =
                        presentation.SourceEvent.ResponseRadiusMeters.ToString("R") +
                        "|" +
                        presentation.SourceEvent.ResponseDepthMeters.ToString("R") +
                        "|" +
                        presentation.SourceEvent.AffectedVertexCount;
                    Assert.That(geometrySignatures.Add(geometrySignature), Is.True,
                        "Same pistol request produced a duplicate geometry signature: " +
                        geometrySignature);
                }

                Assert.That(
                    fixture.Presenter.GetComponentsInChildren<
                        ImpactEffectInstance>(true).Length,
                    Is.EqualTo(warmedObjectCount),
                    "Impact processing grew the warmed pool.");
                Assert.That(fixture.Presenter.Diagnostics.PresentedCount,
                    Is.EqualTo(5));
                Assert.That(fixture.Presenter.Diagnostics.ActiveInstanceCount,
                    Is.EqualTo(5));

                if (captureEvidence)
                {
                    fixture.SimulateActiveEffectsForEvidence(0.08f);
                    afterFrame = CaptureFrame(fixture.Camera, 1280, 720);
                    WriteEvidence(beforeFrame, afterFrame);
                }
            }

            if (beforeFrame != null)
            {
                UnityEngine.Object.DestroyImmediate(beforeFrame);
            }

            if (afterFrame != null)
            {
                UnityEngine.Object.DestroyImmediate(afterFrame);
            }

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        private static bool ShouldCaptureEvidence()
        {
            string environmentValue =
                Environment.GetEnvironmentVariable(CaptureEnvironmentVariable);
            if (string.Equals(environmentValue, "1",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(environmentValue, "true",
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string[] arguments = Environment.GetCommandLineArgs();
            for (int index = 0; index < arguments.Length; index++)
            {
                if (string.Equals(
                        arguments[index],
                        CaptureCommandLineArgument,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static Texture2D CaptureFrame(
            Camera camera,
            int width,
            int height)
        {
            Assert.That(camera, Is.Not.Null);
            var target = new RenderTexture(width, height, 24,
                RenderTextureFormat.ARGB32);
            var texture = new Texture2D(
                width,
                height,
                TextureFormat.RGB24,
                mipChain: false);
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                target.Create();
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                texture.Apply(false, false);
                return texture;
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void WriteEvidence(
            Texture2D beforeFrame,
            Texture2D afterFrame)
        {
            Assert.That(beforeFrame, Is.Not.Null);
            Assert.That(afterFrame, Is.Not.Null);
            Assert.That(beforeFrame.width, Is.EqualTo(1280));
            Assert.That(beforeFrame.height, Is.EqualTo(720));
            Assert.That(afterFrame.width, Is.EqualTo(1280));
            Assert.That(afterFrame.height, Is.EqualTo(720));

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outputDirectory = Path.GetFullPath(Path.Combine(
                projectRoot,
                "work",
                "stage24",
                "visual"));
            string requiredPrefix =
                projectRoot.TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            Assert.That(
                outputDirectory.StartsWith(
                    requiredPrefix,
                    StringComparison.OrdinalIgnoreCase),
                Is.True,
                outputDirectory);
            Directory.CreateDirectory(outputDirectory);

            File.WriteAllBytes(
                Path.Combine(outputDirectory,
                    "five_materials_before_1280x720.png"),
                beforeFrame.EncodeToPNG());
            File.WriteAllBytes(
                Path.Combine(outputDirectory,
                    "five_materials_after_1280x720.png"),
                afterFrame.EncodeToPNG());

            Color32[] beforePixels = beforeFrame.GetPixels32();
            Color32[] afterPixels = afterFrame.GetPixels32();
            var contactPixels = new Color32[1280 * 720];
            for (int y = 0; y < 360; y++)
            {
                int sampledY = y * 2;
                int sourceOffset = sampledY * 1280;
                int afterOffset = y * 1280;
                int beforeOffset = (y + 360) * 1280;
                Array.Copy(
                    afterPixels,
                    sourceOffset,
                    contactPixels,
                    afterOffset,
                    1280);
                Array.Copy(
                    beforePixels,
                    sourceOffset,
                    contactPixels,
                    beforeOffset,
                    1280);
            }

            Color32 divider = new Color32(255, 189, 46, 255);
            for (int y = 356; y < 364; y++)
            {
                int offset = y * 1280;
                for (int x = 0; x < 1280; x++)
                {
                    contactPixels[offset + x] = divider;
                }
            }

            var contactSheet = new Texture2D(
                1280,
                720,
                TextureFormat.RGB24,
                mipChain: false);
            try
            {
                contactSheet.SetPixels32(contactPixels);
                contactSheet.Apply(false, false);
                File.WriteAllBytes(
                    Path.Combine(outputDirectory,
                        "five_materials_ab_contact_1280x720.png"),
                    contactSheet.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(contactSheet);
            }
        }

        private static Vector3[] CopyVertices(
            IReadOnlyList<Vector3> source)
        {
            var result = new Vector3[source.Count];
            for (int index = 0; index < result.Length; index++)
            {
                result[index] = source[index];
            }

            return result;
        }

        private static bool HasAnyVertexDifference(
            IReadOnlyList<Vector3> before,
            IReadOnlyList<Vector3> after)
        {
            if (before.Count != after.Count)
            {
                return true;
            }

            for (int index = 0; index < before.Count; index++)
            {
                if (before[index] != after[index])
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class RealImpactFixture : IDisposable
        {
            private readonly GameObject serviceObject;
            private readonly GameObject presenterObject;
            private readonly GameObject[] targetObjects;
            private readonly GameObject[] effectTemplates;
            private readonly AudioClip[] clips;
            private readonly Material[] materials;
            private readonly DeformationProfile[] deformationProfiles;
            private readonly DeformationMeshBakeData bakeData;
            private readonly Mesh sourceMesh;
            private readonly GameObject cameraRoot;

            private RealImpactFixture(
                SimulationClock clock,
                MeshUpdateBatcher batcher,
                ImpactEffectPresenter presenter,
                MaterialImpactEffectProfile[] profiles,
                DeformableMesh[] targets,
                GameObject serviceObject,
                GameObject presenterObject,
                GameObject[] targetObjects,
                GameObject[] effectTemplates,
                AudioClip[] clips,
                Material[] materials,
                DeformationProfile[] deformationProfiles,
                DeformationMeshBakeData bakeData,
                Mesh sourceMesh,
                GameObject cameraRoot,
                Camera camera)
            {
                Clock = clock;
                Batcher = batcher;
                Presenter = presenter;
                Profiles = profiles;
                Targets = targets;
                this.serviceObject = serviceObject;
                this.presenterObject = presenterObject;
                this.targetObjects = targetObjects;
                this.effectTemplates = effectTemplates;
                this.clips = clips;
                this.materials = materials;
                this.deformationProfiles = deformationProfiles;
                this.bakeData = bakeData;
                this.sourceMesh = sourceMesh;
                this.cameraRoot = cameraRoot;
                Camera = camera;
            }

            public SimulationClock Clock { get; }
            public MeshUpdateBatcher Batcher { get; }
            public ImpactEffectPresenter Presenter { get; }
            public MaterialImpactEffectProfile[] Profiles { get; }
            public DeformableMesh[] Targets { get; }
            public Camera Camera { get; }

            public static RealImpactFixture Create(bool createCamera)
            {
                var clock = new SimulationClock(
                    FixedTickSeconds,
                    0x241724u,
                    maximumTicksPerAdvance: 64);
                var serviceObject =
                    new GameObject("Stage24 Real Impact Services");
                MeshUpdateBatcher batcher =
                    serviceObject.AddComponent<MeshUpdateBatcher>();
                Assert.That(batcher.InitializeOwned(clock), Is.True);

                Mesh mesh = CreateGridMesh();
                CreateOneVertexGroups(
                    mesh.vertexCount,
                    out int[] vertexToGroup,
                    out int[] groupOffsets,
                    out int[] groupVertices);
                DeformationMeshBakeData bakeData =
                    ScriptableObject.CreateInstance<DeformationMeshBakeData>();
                bakeData.SetBakedData(
                    mesh,
                    "Stage24:five-material-real-impact",
                    0.0001f,
                    ComputeGeometryFingerprint(mesh),
                    vertexToGroup,
                    groupOffsets,
                    groupVertices);

                Color[] colors =
                {
                    new Color(0.75f, 0.36f, 0.10f, 1f),
                    new Color(0.10f, 0.09f, 0.13f, 1f),
                    new Color(0.32f, 0.68f, 0.92f, 1f),
                    new Color(0.72f, 0.69f, 0.60f, 1f),
                    new Color(0.62f, 0.28f, 0.50f, 1f)
                };
                float[] hardness = { 80f, 300f, 220f, 180f, 30f };
                float[] radius = { 0.85f, 0.72f, 1.42f, 1.08f, 1.62f };
                float[] depth = { 0.18f, 0.12f, 0.46f, 0.31f, 0.68f };
                float[] maximum = { 0.045f, 0.032f, 0.09f, 0.068f, 0.12f };
                DeformationFalloffMode[] falloff =
                {
                    DeformationFalloffMode.SmoothStep,
                    DeformationFalloffMode.Sharp,
                    DeformationFalloffMode.Gaussian,
                    DeformationFalloffMode.SmoothStep,
                    DeformationFalloffMode.Gaussian
                };
                float[] noise = { 0.08f, 0.24f, 0.02f, 0.16f, 0.12f };
                float[] frequency = { 22f, 36f, 8f, 28f, 14f };
                float[] anisotropy = { 0.55f, 0f, 0.10f, 0f, 0.25f };
                var profiles = new MaterialImpactEffectProfile[5];
                var deformationProfiles = new DeformationProfile[5];
                var templates = new GameObject[5];
                var clips = new AudioClip[5];
                var materials = new Material[10];
                Shader targetShader =
                    Shader.Find("Universal Render Pipeline/Lit") ??
                    Shader.Find("Standard") ??
                    Shader.Find("Unlit/Color");
                Shader particleShader =
                    Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                    Shader.Find("Particles/Standard Unlit") ??
                    Shader.Find("Unlit/Color");
                Assert.That(targetShader, Is.Not.Null);
                Assert.That(particleShader, Is.Not.Null);
                for (int index = 0; index < profiles.Length; index++)
                {
                    Material particleMaterial = new Material(particleShader)
                    {
                        name = "Stage24 Particle Material " + index
                    };
                    SetMaterialColor(particleMaterial, colors[index]);
                    materials[index + 5] = particleMaterial;
                    templates[index] = CreateEffectTemplate(
                        "Stage24 Real Material Effect " + index,
                        colors[index],
                        particleMaterial,
                        index);
                    clips[index] = AudioClip.Create(
                        "Stage24 Fixture Impact " + index,
                        1024,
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
                        configuredPoolCapacity: 1,
                        configuredEffectLifetimeSeconds: 0.8f,
                        configuredEffectScale: 1f + index * 0.08f,
                        configuredAudioVolume: 0.75f,
                        configuredAudioPitchJitter: 0.03f);

                    deformationProfiles[index] =
                        ScriptableObject.CreateInstance<DeformationProfile>();
                    deformationProfiles[index].ConfigureForEditor(
                        hardness[index],
                        radius[index],
                        depth[index],
                        maximum[index],
                        falloff[index],
                        0.05f + index * 0.04f,
                        noise[index],
                        frequency[index],
                        Vector3.up,
                        anisotropy[index],
                        0.82f,
                        DeformationRecoveryMode.None,
                        0f,
                        0f,
                        TangentQualityMode.Off,
                        ColliderUpdatePolicy.StaticProxy,
                        profiles[index]);

                    Material targetMaterial = new Material(targetShader)
                    {
                        name = "Stage24 Target Material " + index
                    };
                    SetMaterialColor(targetMaterial, colors[index]);
                    if (targetMaterial.HasProperty("_Smoothness"))
                    {
                        targetMaterial.SetFloat(
                            "_Smoothness",
                            index == 2 ? 0.75f : 0.18f);
                    }

                    if (targetMaterial.HasProperty("_Cull"))
                    {
                        targetMaterial.SetFloat("_Cull", 0f);
                    }

                    materials[index] = targetMaterial;
                }

                var targetObjects = new GameObject[5];
                var targets = new DeformableMesh[5];
                for (int index = 0; index < targets.Length; index++)
                {
                    GameObject targetObject =
                        new GameObject("Stage24 Real Target " + (index + 1));
                    targetObject.SetActive(false);
                    targetObject.transform.position =
                        new Vector3((index - 2) * 1.22f, 0.28f, 0f);
                    MeshFilter filter = targetObject.AddComponent<MeshFilter>();
                    filter.sharedMesh = mesh;
                    MeshRenderer renderer =
                        targetObject.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = materials[index];
                    DeformableMesh target =
                        targetObject.AddComponent<DeformableMesh>();
                    target.ConfigureForEditor(
                        deformationProfiles[index],
                        bakeData,
                        (uint)(2401 + index));
                    targetObject.SetActive(true);
                    Assert.That(target.IsInitialized, Is.True,
                        target.InitializationFailure.ToString());
                    target.BindServicesForTests(clock, batcher);
                    targetObjects[index] = targetObject;
                    targets[index] = target;
                }

                GameObject presenterObject =
                    new GameObject("Stage24 Real Impact Presenter");
                presenterObject.SetActive(false);
                ImpactEffectPresenter presenter =
                    presenterObject.AddComponent<ImpactEffectPresenter>();
                presenter.ConfigureForTests(
                    targets,
                    profiles,
                    clock,
                    configuredRecordedDedupeCapacity: 32);
                presenterObject.SetActive(true);

                GameObject cameraRoot = null;
                Camera camera = null;
                if (createCamera)
                {
                    cameraRoot = new GameObject("Stage24 Evidence Camera Root");
                    camera = cameraRoot.AddComponent<Camera>();
                    camera.enabled = false;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor =
                        new Color(0.012f, 0.017f, 0.026f, 1f);
                    camera.fieldOfView = 43f;
                    camera.nearClipPlane = 0.05f;
                    camera.farClipPlane = 50f;
                    camera.transform.position = new Vector3(0f, 0.35f, -7.2f);
                    camera.transform.LookAt(new Vector3(0f, 0.28f, 0f));
                    cameraRoot.AddComponent<AudioListener>();
                    GameObject lightObject = new GameObject("Stage24 Evidence Light");
                    lightObject.transform.SetParent(cameraRoot.transform, false);
                    lightObject.transform.localRotation =
                        Quaternion.Euler(32f, -38f, 0f);
                    Light light = lightObject.AddComponent<Light>();
                    light.type = LightType.Directional;
                    light.intensity = 1.25f;
                    light.color = new Color(1f, 0.91f, 0.76f, 1f);
                }

                return new RealImpactFixture(
                    clock,
                    batcher,
                    presenter,
                    profiles,
                    targets,
                    serviceObject,
                    presenterObject,
                    targetObjects,
                    templates,
                    clips,
                    materials,
                    deformationProfiles,
                    bakeData,
                    mesh,
                    cameraRoot,
                    camera);
            }

            public void SimulateActiveEffectsForEvidence(float seconds)
            {
                for (int profileIndex = 0;
                     profileIndex < Profiles.Length;
                     profileIndex++)
                {
                    ImpactEffectInstance instance =
                        Presenter.GetPooledInstanceForTests(profileIndex, 0);
                    ParticleSystem[] particles =
                        instance.GetComponentsInChildren<ParticleSystem>(true);
                    for (int particleIndex = 0;
                         particleIndex < particles.Length;
                         particleIndex++)
                    {
                        particles[particleIndex].Simulate(
                            seconds,
                            withChildren: false,
                            restart: false,
                            fixedTimeStep: false);
                    }
                }
            }

            public void Dispose()
            {
                if (presenterObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(presenterObject);
                }

                for (int index = 0; index < Targets.Length; index++)
                {
                    if (Targets[index] != null)
                    {
                        Targets[index].DisposeRuntimeMesh();
                    }

                    if (targetObjects[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(targetObjects[index]);
                    }
                }

                if (Batcher != null)
                {
                    Batcher.ShutdownOwned();
                }

                if (serviceObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(serviceObject);
                }

                if (cameraRoot != null)
                {
                    UnityEngine.Object.DestroyImmediate(cameraRoot);
                }

                for (int index = 0; index < Profiles.Length; index++)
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

                for (int index = 0; index < materials.Length; index++)
                {
                    if (materials[index] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(materials[index]);
                    }
                }

                if (bakeData != null)
                {
                    UnityEngine.Object.DestroyImmediate(bakeData);
                }

                if (sourceMesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(sourceMesh);
                }

                Clock.Dispose();
            }

            private static GameObject CreateEffectTemplate(
                string name,
                Color color,
                Material particleMaterial,
                int materialIndex)
            {
                var root = new GameObject(name);
                root.SetActive(false);
                root.AddComponent<ImpactEffectInstance>();
                ParticleSystem particles = root.AddComponent<ParticleSystem>();
                ParticleSystem.MainModule main = particles.main;
                main.stopAction = ParticleSystemStopAction.None;
                main.duration = 0.45f;
                main.startLifetime = 0.20f + materialIndex * 0.025f;
                main.startSpeed = 0.65f + materialIndex * 0.10f;
                main.startSize = 0.035f + materialIndex * 0.012f;
                main.startColor = color;
                ParticleSystem.ShapeModule shape = particles.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 18f + materialIndex * 5f;
                shape.radius = 0.015f + materialIndex * 0.004f;
                ParticleSystem.EmissionModule emission = particles.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[]
                {
                    new ParticleSystem.Burst(
                        0f,
                        (short)(8 + materialIndex * 3))
                });
                ParticleSystemRenderer particleRenderer =
                    root.GetComponent<ParticleSystemRenderer>();
                particleRenderer.sharedMaterial = particleMaterial;

                TrailRenderer trail = root.AddComponent<TrailRenderer>();
                trail.sharedMaterial = particleMaterial;
                trail.autodestruct = false;
                trail.emitting = false;
                trail.time = 0.18f;
                trail.startWidth = 0.018f + materialIndex * 0.002f;
                trail.endWidth = 0f;
                trail.startColor = color;
                trail.endColor = new Color(color.r, color.g, color.b, 0f);
                AudioSource voice = root.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.loop = false;
                voice.spatialBlend = 1f;
                voice.volume = 0.45f;
                voice.pitch = 1f;
                return root;
            }

            private static Mesh CreateGridMesh()
            {
                const int side = 21;
                const float spacing = 0.05f;
                var mesh = new Mesh
                {
                    name = "Stage24_FiveMaterialGrid"
                };
                var vertices = new Vector3[side * side];
                var normals = new Vector3[vertices.Length];
                var tangents = new Vector4[vertices.Length];
                var uv = new Vector2[vertices.Length];
                float half = (side - 1) * spacing * 0.5f;
                for (int y = 0; y < side; y++)
                {
                    for (int x = 0; x < side; x++)
                    {
                        int index = y * side + x;
                        vertices[index] = new Vector3(
                            x * spacing - half,
                            y * spacing - half,
                            0f);
                        normals[index] = Vector3.back;
                        tangents[index] = new Vector4(1f, 0f, 0f, 1f);
                        uv[index] = new Vector2(
                            x / (float)(side - 1),
                            y / (float)(side - 1));
                    }
                }

                var triangles = new int[(side - 1) * (side - 1) * 6];
                int triangleIndex = 0;
                for (int y = 0; y < side - 1; y++)
                {
                    for (int x = 0; x < side - 1; x++)
                    {
                        int a = y * side + x;
                        int b = a + 1;
                        int c = a + side;
                        int d = c + 1;
                        triangles[triangleIndex++] = a;
                        triangles[triangleIndex++] = c;
                        triangles[triangleIndex++] = b;
                        triangles[triangleIndex++] = b;
                        triangles[triangleIndex++] = c;
                        triangles[triangleIndex++] = d;
                    }
                }

                mesh.vertices = vertices;
                mesh.normals = normals;
                mesh.tangents = tangents;
                mesh.uv = uv;
                mesh.triangles = triangles;
                mesh.RecalculateBounds();
                return mesh;
            }

            private static void CreateOneVertexGroups(
                int vertexCount,
                out int[] vertexToGroup,
                out int[] groupOffsets,
                out int[] groupVertices)
            {
                vertexToGroup = new int[vertexCount];
                groupOffsets = new int[vertexCount + 1];
                groupVertices = new int[vertexCount];
                for (int index = 0; index < vertexCount; index++)
                {
                    vertexToGroup[index] = index;
                    groupOffsets[index] = index;
                    groupVertices[index] = index;
                }

                groupOffsets[vertexCount] = vertexCount;
            }

            private static string ComputeGeometryFingerprint(Mesh mesh)
            {
                byte[] serializedGeometry;
                using (var memory = new MemoryStream())
                {
                    using (var writer = new BinaryWriter(
                               memory,
                               Encoding.UTF8,
                               true))
                    {
                        writer.Write("ImpactLab.Geometry.v1");
                        Vector3[] vertices = mesh.vertices;
                        writer.Write(vertices.Length);
                        for (int vertexIndex = 0;
                             vertexIndex < vertices.Length;
                             vertexIndex++)
                        {
                            writer.Write(vertices[vertexIndex].x);
                            writer.Write(vertices[vertexIndex].y);
                            writer.Write(vertices[vertexIndex].z);
                        }

                        writer.Write(mesh.subMeshCount);
                        for (int submeshIndex = 0;
                             submeshIndex < mesh.subMeshCount;
                             submeshIndex++)
                        {
                            writer.Write((int)mesh.GetTopology(submeshIndex));
                            int[] indices = mesh.GetIndices(
                                submeshIndex,
                                applyBaseVertex: true);
                            writer.Write(indices.Length);
                            for (int index = 0; index < indices.Length; index++)
                            {
                                writer.Write(indices[index]);
                            }
                        }

                        writer.Flush();
                        serializedGeometry = memory.ToArray();
                    }
                }

                byte[] digest;
                using (SHA256 sha256 = SHA256.Create())
                {
                    digest = sha256.ComputeHash(serializedGeometry);
                }

                var builder = new StringBuilder(digest.Length * 2);
                for (int index = 0; index < digest.Length; index++)
                {
                    builder.Append(digest[index].ToString("x2"));
                }

                return builder.ToString();
            }

            private static void SetMaterialColor(Material material, Color color)
            {
                if (material.HasProperty("_BaseColor"))
                {
                    material.SetColor("_BaseColor", color);
                }

                if (material.HasProperty("_Color"))
                {
                    material.SetColor("_Color", color);
                }
            }
        }
    }
}
