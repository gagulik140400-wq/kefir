using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage8ImpactContractTests
    {
        private const string ProfileRoot = "Assets/ImpactLab/Data/DeformationProfiles";

        private static readonly string[] ProfilePaths =
        {
            ProfileRoot + "/DP_Wood_Anisotropic.asset",
            ProfileRoot + "/DP_Basalt_RigidNoisy.asset",
            ProfileRoot + "/DP_Steel_WidePlastic.asset",
            ProfileRoot + "/DP_Concrete_Granular.asset",
            ProfileRoot + "/DP_Soft_Sandbag.asset"
        };

        private static readonly string[] EffectPaths =
        {
            "Assets/ImpactLab/Data/ImpactEffects/FXP_Wood.asset",
            "Assets/ImpactLab/Data/ImpactEffects/FXP_Basalt.asset",
            "Assets/ImpactLab/Data/ImpactEffects/FXP_Steel.asset",
            "Assets/ImpactLab/Data/ImpactEffects/FXP_Concrete.asset",
            "Assets/ImpactLab/Data/ImpactEffects/FXP_Soft_Sandbag.asset"
        };

        [Test]
        public void ImpactKindValuesAreStableAndComplete()
        {
            Array values = Enum.GetValues(typeof(ImpactKind));
            Assert.That(values.Length, Is.EqualTo(5));
            Assert.That((int)ImpactKind.Bullet, Is.Zero);
            Assert.That((int)ImpactKind.Pellet, Is.EqualTo(1));
            Assert.That((int)ImpactKind.Collision, Is.EqualTo(2));
            Assert.That((int)ImpactKind.Explosion, Is.EqualTo(3));
            Assert.That((int)ImpactKind.Debug, Is.EqualTo(4));
        }

        [Test]
        public void ImpactDataIsReadonlyValueTypeWithGetOnlyContract()
        {
            Type type = typeof(ImpactData);
            Assert.That(type.IsValueType, Is.True);
            Assert.That(type.GetCustomAttribute<IsReadOnlyAttribute>(), Is.Not.Null);

            FieldInfo[] fields = type.GetFields(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(fields.Length, Is.GreaterThan(0));
            for (int index = 0; index < fields.Length; index++)
            {
                Assert.That(fields[index].IsInitOnly, Is.True, fields[index].Name);
                Assert.That(
                    typeof(UnityEngine.Object).IsAssignableFrom(fields[index].FieldType),
                    Is.False,
                    fields[index].Name);
                Assert.That(fields[index].FieldType, Is.Not.EqualTo(typeof(string)), fields[index].Name);
            }

            Assert.That(typeof(ImpactData).Assembly.GetName().Name, Is.EqualTo("ImpactLab.Runtime"));
        }

        [Test]
        public void FactoriesPreserveSiValuesNormalizeDirectionsAndUseDocumentedEnergyMath()
        {
            bool kineticCreated = ImpactData.TryCreateKinetic(
                ImpactKind.Bullet,
                new Vector3(1f, 2f, 3f),
                new Vector3(0f, 0f, -5f),
                new Vector3(0f, 0f, 3f),
                new Vector3(0f, 0f, 3f),
                2f,
                0.2f,
                12.5d,
                123u,
                7u,
                out ImpactData kinetic,
                out ImpactValidationError kineticErrors);
            Assert.That(kineticCreated, Is.True, kineticErrors.ToString());
            Assert.That(kinetic.EffectiveEnergyJoules, Is.EqualTo(9d).Within(0.000001d));
            Assert.That(kinetic.SurfaceNormalWorld.magnitude, Is.EqualTo(1f).Within(0.000001f));
            Assert.That(kinetic.IncomingDirectionWorld.magnitude, Is.EqualTo(1f).Within(0.000001f));
            Assert.That(kinetic.RequestedRadiusMeters, Is.EqualTo(0.2f));
            Assert.That(kinetic.SimulationTimestampSeconds, Is.EqualTo(12.5d));
            Assert.That(kinetic.SourceId, Is.EqualTo(7u));

            bool impulseCreated = ImpactData.TryCreateImpulse(
                ImpactKind.Collision,
                Vector3.zero,
                Vector3.back,
                Vector3.forward,
                new Vector3(0f, 0f, 3f),
                4f,
                0.25f,
                1d,
                99u,
                11u,
                out ImpactData impulse,
                out ImpactValidationError impulseErrors);
            Assert.That(impulseCreated, Is.True, impulseErrors.ToString());
            Assert.That(impulse.EffectiveEnergyJoules, Is.EqualTo(6d).Within(0.000001d));

            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Debug,
                    Vector3.zero,
                    new Vector3(float.MaxValue, float.MaxValue, 0f),
                    new Vector3(-float.MaxValue, -float.MaxValue, 0f),
                    Vector3.zero,
                    1f,
                    0.1f,
                    0d,
                    1u,
                    1u,
                    out ImpactData hugeFiniteDirections,
                    out ImpactValidationError hugeDirectionErrors),
                Is.True,
                hugeDirectionErrors.ToString());
            Assert.That(hugeFiniteDirections.IsValid, Is.True);
            Assert.That(hugeFiniteDirections.SurfaceNormalWorld.magnitude, Is.EqualTo(1f).Within(0.001f));

            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Debug,
                    Vector3.zero,
                    Vector3.back,
                    Vector3.back,
                    Vector3.zero,
                    1f,
                    0.1f,
                    0d,
                    1u,
                    1u,
                    out _,
                    out ImpactValidationError orientationErrors),
                Is.False);
            Assert.That(
                orientationErrors.HasFlag(
                    ImpactValidationError.IncomingDirectionDoesNotEnterSurface),
                Is.True);
        }

        [Test]
        public void AllImpactKindsTraverseOneReceiverContract()
        {
            var receiver = new ReceiverSpy();
            Array values = Enum.GetValues(typeof(ImpactKind));
            for (int index = 0; index < values.Length; index++)
            {
                ImpactKind kind = (ImpactKind)values.GetValue(index);
                Assert.That(
                    ImpactData.TryCreateEnergy(
                        kind,
                        Vector3.zero,
                        Vector3.back,
                        Vector3.forward,
                        Vector3.zero,
                        100f + index,
                        0.2f,
                        index,
                        (uint)(1000 + index),
                        (uint)(2000 + index),
                        out ImpactData impact,
                        out ImpactValidationError errors),
                    Is.True,
                    errors.ToString());
                receiver.ReceiveImpact(impact);
            }

            Assert.That(receiver.Count, Is.EqualTo(5));
            Assert.That(receiver.KindMask, Is.EqualTo(0b11111));

            MethodInfo method = typeof(IImpactReceiver).GetMethod(nameof(IImpactReceiver.ReceiveImpact));
            ParameterInfo[] parameters = method.GetParameters();
            Assert.That(parameters.Length, Is.EqualTo(1));
            Assert.That(parameters[0].ParameterType, Is.EqualTo(typeof(ImpactData).MakeByRefType()));
            Assert.That(parameters[0].IsIn, Is.True);
        }

        [Test]
        public void IdenticalImpactProfileAndSeedProduceBitExactResponseAndSpread()
        {
            DeformationProfile profile = LoadProfile(0);
            ImpactData impact = CreateEnergyImpact(ImpactKind.Pellet, 750f, 0.22f, 0xCAFEu);

            Assert.That(
                ImpactResponseCalculator.TryCalculate(
                    impact,
                    profile,
                    out ImpactResponse first,
                    out ImpactResponseDiagnostics firstDiagnostics),
                Is.True,
                firstDiagnostics.Failure.ToString());
            Assert.That(
                ImpactResponseCalculator.TryCalculate(
                    impact,
                    profile,
                    out ImpactResponse second,
                    out ImpactResponseDiagnostics secondDiagnostics),
                Is.True,
                secondDiagnostics.Failure.ToString());
            AssertResponsesExactlyEqual(first, second);

            Vector2 spreadA = DeterministicImpactRandom.SampleUnitDisk(impact.DeterministicSeed, 4u);
            Vector2 spreadB = DeterministicImpactRandom.SampleUnitDisk(impact.DeterministicSeed, 4u);
            Assert.That(spreadA, Is.EqualTo(spreadB));

            ImpactData differentSeedImpact = CreateEnergyImpact(
                ImpactKind.Pellet,
                750f,
                0.22f,
                0xCAFFu);
            Assert.That(
                ImpactResponseCalculator.TryCalculate(
                    differentSeedImpact,
                    profile,
                    out ImpactResponse differentSeedResponse,
                    out _),
                Is.True);
            Assert.That(
                differentSeedResponse.DeterministicNoisePhase01,
                Is.Not.EqualTo(first.DeterministicNoisePhase01));

            UnityEngine.Random.State originalState = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(98765);
                float expectedUnityRandom = UnityEngine.Random.value;
                UnityEngine.Random.InitState(98765);
                _ = DeterministicImpactRandom.SampleUnitDisk(impact.DeterministicSeed, 19u);
                float actualUnityRandom = UnityEngine.Random.value;
                Assert.That(actualUnityRandom, Is.EqualTo(expectedUnityRandom));
            }
            finally
            {
                UnityEngine.Random.state = originalState;
            }
        }

        [Test]
        public void EnergyMonotonicallyIncreasesDepthUntilProfileCap()
        {
            float[] energies = { 1f, 10f, 100f, 500f, 3000f, 100000f };
            for (int profileIndex = 0; profileIndex < ProfilePaths.Length; profileIndex++)
            {
                DeformationProfile profile = LoadProfile(profileIndex);
                float previousDepth = -1f;
                float previousRadius = -1f;
                bool observedStrictIncrease = false;
                for (int energyIndex = 0; energyIndex < energies.Length; energyIndex++)
                {
                    ImpactData impact = CreateEnergyImpact(
                        ImpactKind.Bullet,
                        energies[energyIndex],
                        0.25f,
                        77u);
                    Assert.That(
                        ImpactResponseCalculator.TryCalculate(
                            impact,
                            profile,
                            out ImpactResponse response,
                            out ImpactResponseDiagnostics diagnostics),
                        Is.True,
                        diagnostics.Failure.ToString());
                    Assert.That(response.DepthMeters, Is.GreaterThanOrEqualTo(previousDepth));
                    Assert.That(response.RadiusMeters, Is.GreaterThanOrEqualTo(previousRadius));
                    Assert.That(
                        response.DepthMeters,
                        Is.LessThanOrEqualTo(profile.MaximumCumulativeDisplacementMeters));
                    observedStrictIncrease |= response.DepthMeters > previousDepth + 0.0000001f;
                    previousDepth = response.DepthMeters;
                    previousRadius = response.RadiusMeters;
                }

                Assert.That(observedStrictIncrease, Is.True, ProfilePaths[profileIndex]);
                Assert.That(
                    previousDepth,
                    Is.EqualTo(profile.MaximumCumulativeDisplacementMeters).Within(0.000001f),
                    ProfilePaths[profileIndex]);
            }
        }

        [Test]
        public void ImpulseMonotonicallyIncreasesCollisionResponse()
        {
            DeformationProfile profile = LoadProfile(3);
            float[] impulses = { 0.1f, 1f, 10f, 100f, 1000f };
            float previousRadius = -1f;
            float previousDepth = -1f;
            for (int index = 0; index < impulses.Length; index++)
            {
                Assert.That(
                    ImpactData.TryCreateImpulse(
                        ImpactKind.Collision,
                        Vector3.zero,
                        Vector3.back,
                        Vector3.forward,
                        new Vector3(0f, 0f, 25f),
                        impulses[index],
                        0.22f,
                        index,
                        800u,
                        81u,
                        out ImpactData impact,
                        out ImpactValidationError errors),
                    Is.True,
                    errors.ToString());
                Assert.That(
                    ImpactResponseCalculator.TryCalculate(
                        impact,
                        profile,
                        out ImpactResponse response,
                        out ImpactResponseDiagnostics diagnostics),
                    Is.True,
                    diagnostics.Failure.ToString());
                Assert.That(response.RadiusMeters, Is.GreaterThanOrEqualTo(previousRadius));
                Assert.That(response.DepthMeters, Is.GreaterThanOrEqualTo(previousDepth));
                previousRadius = response.RadiusMeters;
                previousDepth = response.DepthMeters;
            }
        }

        [Test]
        public void FiveCanonicalProfilesAreValidDistinctAndMatchTargetResponseRanges()
        {
            string[] guids = AssetDatabase.FindAssets("t:DeformationProfile", new[] { ProfileRoot });
            Assert.That(guids.Length, Is.EqualTo(5));

            float[] minimumRadius = { 0.14f, 0.16f, 0.32f, 0.22f, 0.25f };
            float[] maximumRadius = { 0.28f, 0.22f, 0.42f, 0.30f, 0.35f };
            float[] minimumDepth = { 0.025f, 0.015f, 0.06f, 0.035f, 0.10f };
            float[] maximumDepth = { 0.045f, 0.040f, 0.12f, 0.085f, 0.18f };
            float[] minimumNoise = { 0.05f, 0.20f, 0f, 0.10f, 0.10f };
            float[] maximumNoise = { 0.12f, 0.35f, 0.0499f, 0.20f, 0.18f };
            int[] expectedEffectIds = { 801, 802, 803, 804, 805 };
            Color32[] expectedDebugColors =
            {
                new Color32(230, 159, 0, 255),
                new Color32(123, 97, 168, 255),
                new Color32(0, 166, 214, 255),
                new Color32(217, 194, 122, 255),
                new Color32(204, 121, 167, 255)
            };
            var signatures = new HashSet<string>(StringComparer.Ordinal);
            var effectIds = new HashSet<int>();
            var debugColors = new HashSet<string>(StringComparer.Ordinal);

            string[] effectGuids = AssetDatabase.FindAssets(
                "t:MaterialImpactEffectProfile",
                new[] { "Assets/ImpactLab/Data/ImpactEffects" });
            Assert.That(effectGuids.Length, Is.EqualTo(5));

            for (int index = 0; index < ProfilePaths.Length; index++)
            {
                DeformationProfile profile = LoadProfile(index);
                Assert.That(profile.Validate(), Is.EqualTo(DeformationProfileValidationError.None));
                Assert.That(profile.EffectProfile, Is.Not.Null, ProfilePaths[index]);
                Assert.That(
                    AssetDatabase.GetAssetPath(profile.EffectProfile),
                    Is.EqualTo(EffectPaths[index]),
                    ProfilePaths[index]);
                Assert.That(
                    profile.EffectProfile.StableEffectId,
                    Is.EqualTo(expectedEffectIds[index]),
                    ProfilePaths[index]);
                Assert.That(
                    (Color32)profile.EffectProfile.DebugColor,
                    Is.EqualTo(expectedDebugColors[index]),
                    ProfilePaths[index]);
                Assert.That(effectIds.Add(profile.EffectProfile.StableEffectId), Is.True, ProfilePaths[index]);
                Color color = profile.EffectProfile.DebugColor;
                Assert.That(
                    debugColors.Add(color.r.ToString("R") + "|" + color.g.ToString("R") + "|" + color.b.ToString("R")),
                    Is.True,
                    ProfilePaths[index]);
                Assert.That(
                    profile.ColliderPolicy,
                    Is.EqualTo(ColliderUpdatePolicy.StaticProxy),
                    ProfilePaths[index]);
                Assert.That(
                    profile.NoiseAmplitudeFraction,
                    Is.InRange(minimumNoise[index], maximumNoise[index]),
                    ProfilePaths[index]);

                ImpactData impact = CreateEnergyImpact(
                    ImpactKind.Debug,
                    100000000f,
                    0.22f,
                    1234u);
                Assert.That(
                    ImpactResponseCalculator.TryCalculate(
                        impact,
                        profile,
                        out ImpactResponse response,
                        out ImpactResponseDiagnostics diagnostics),
                    Is.True,
                    diagnostics.Failure.ToString());
                Assert.That(response.RadiusMeters, Is.InRange(minimumRadius[index], maximumRadius[index]));
                Assert.That(response.DepthMeters, Is.InRange(minimumDepth[index], maximumDepth[index]));
                Assert.That(
                    response.DepthMeters + response.DeterministicNoiseDisplacementMeters,
                    Is.InRange(0f, profile.MaximumCumulativeDisplacementMeters),
                    ProfilePaths[index]);

                string signature = response.RadiusMeters.ToString("R") + "|" +
                                   response.DepthMeters.ToString("R") + "|" +
                                   response.RimStrength.ToString("R") + "|" +
                                   response.NoiseAmplitudeFraction.ToString("R") + "|" +
                                   ((int)response.FalloffMode) + "|" +
                                   ((int)response.RecoveryMode) + "|" +
                                   response.AnisotropyAmount.ToString("R");
                Assert.That(signatures.Add(signature), Is.True, "Duplicate response signature: " + signature);
            }

            Assert.That(LoadProfile(0).AnisotropyAmount, Is.GreaterThanOrEqualTo(0.5f));
            Assert.That(LoadProfile(4).RecoveryMode, Is.EqualTo(DeformationRecoveryMode.PartialLinear));
            Assert.That(LoadProfile(4).RecoverySpeedMetersPerSecond, Is.EqualTo(0.012f).Within(0.000001f));
        }

        [Test]
        public void InvalidAndExtremeInputsFailClosedOrRemainSafelyCapped()
        {
            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Bullet,
                    new Vector3(float.NaN, 0f, 0f),
                    Vector3.back,
                    Vector3.forward,
                    Vector3.zero,
                    10f,
                    0.2f,
                    1d,
                    1u,
                    1u,
                    out _,
                    out ImpactValidationError pointErrors),
                Is.False);
            Assert.That(pointErrors.HasFlag(ImpactValidationError.InvalidWorldPointMeters), Is.True);

            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Bullet,
                    Vector3.zero,
                    Vector3.zero,
                    Vector3.forward,
                    Vector3.zero,
                    float.PositiveInfinity,
                    -1f,
                    -1d,
                    1u,
                    0u,
                    out _,
                    out ImpactValidationError aggregateErrors),
                Is.False);
            Assert.That(aggregateErrors, Is.Not.EqualTo(ImpactValidationError.None));

            Assert.That(
                ImpactResponseCalculator.TryCalculate(
                    default,
                    LoadProfile(0),
                    out ImpactResponse invalidResponse,
                    out ImpactResponseDiagnostics invalidDiagnostics),
                Is.False);
            Assert.That(invalidResponse.RadiusMeters, Is.Zero);
            Assert.That(
                invalidDiagnostics.Failure.HasFlag(ImpactResponseFailure.InvalidImpact),
                Is.True);

            Assert.That(
                ImpactResponseCalculator.TryCalculate(
                    CreateEnergyImpact(ImpactKind.Debug, 10f, 0.2f, 1u),
                    null,
                    out _,
                    out ImpactResponseDiagnostics missingProfileDiagnostics),
                Is.False);
            Assert.That(
                missingProfileDiagnostics.Failure,
                Is.EqualTo(ImpactResponseFailure.MissingProfile));

            DeformationProfile invalidProfile = ScriptableObject.CreateInstance<DeformationProfile>();
            try
            {
                Assert.That(
                    ImpactResponseCalculator.TryCalculate(
                        CreateEnergyImpact(ImpactKind.Debug, 10f, 0.2f, 1u),
                        invalidProfile,
                        out _,
                        out ImpactResponseDiagnostics invalidProfileDiagnostics),
                    Is.False);
                Assert.That(
                    invalidProfileDiagnostics.Failure,
                    Is.EqualTo(ImpactResponseFailure.InvalidProfile));
                Assert.That(
                    invalidProfileDiagnostics.ProfileErrors.HasFlag(
                        DeformationProfileValidationError.MissingEffectProfile),
                    Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(invalidProfile);
            }

            ImpactData extreme = CreateEnergyImpact(
                ImpactKind.Explosion,
                ImpactUnitLimits.MaximumAcceptedEnergyJoules,
                ImpactUnitLimits.MaximumRequestedRadiusMeters,
                uint.MaxValue);
            Assert.That(
                ImpactResponseCalculator.TryCalculate(
                    extreme,
                    LoadProfile(4),
                    out ImpactResponse capped,
                    out ImpactResponseDiagnostics cappedDiagnostics),
                Is.True,
                cappedDiagnostics.Failure.ToString());
            Assert.That(capped.RadiusMeters, Is.LessThanOrEqualTo(ImpactResponseCalculator.MaximumResponseRadiusMeters));
            Assert.That(capped.DepthMeters, Is.LessThanOrEqualTo(ImpactResponseCalculator.MaximumResponseDepthMeters));
            Assert.That(float.IsNaN(capped.DepthMeters) || float.IsInfinity(capped.DepthMeters), Is.False);
            Assert.That(capped.CapFlags, Is.Not.EqualTo(ImpactResponseCapFlags.None));
        }

        [Test]
        public void InvalidPhysicsDriversAndEnumAreRejectedWithSpecificFlags()
        {
            Assert.That(
                ImpactData.TryCreateEnergy(
                    (ImpactKind)99,
                    Vector3.zero,
                    Vector3.back,
                    Vector3.forward,
                    Vector3.zero,
                    1f,
                    0.1f,
                    0d,
                    1u,
                    1u,
                    out _,
                    out ImpactValidationError kindErrors),
                Is.False);
            Assert.That(kindErrors.HasFlag(ImpactValidationError.UnsupportedKind), Is.True);

            Assert.That(
                ImpactData.TryCreateKinetic(
                    ImpactKind.Bullet,
                    Vector3.zero,
                    Vector3.back,
                    Vector3.forward,
                    Vector3.forward,
                    -1f,
                    0.1f,
                    0d,
                    1u,
                    1u,
                    out _,
                    out ImpactValidationError massErrors),
                Is.False);
            Assert.That(massErrors.HasFlag(ImpactValidationError.InvalidMassKilograms), Is.True);

            Assert.That(
                ImpactData.TryCreateKinetic(
                    ImpactKind.Bullet,
                    Vector3.zero,
                    Vector3.back,
                    Vector3.forward,
                    Vector3.forward * (ImpactUnitLimits.MaximumVelocityMetersPerSecond + 1f),
                    1f,
                    0.1f,
                    0d,
                    1u,
                    1u,
                    out _,
                    out ImpactValidationError velocityErrors),
                Is.False);
            Assert.That(
                velocityErrors.HasFlag(ImpactValidationError.InvalidVelocityMetersPerSecond),
                Is.True);

            Assert.That(
                ImpactData.TryCreateImpulse(
                    ImpactKind.Collision,
                    Vector3.zero,
                    Vector3.back,
                    Vector3.forward,
                    Vector3.forward,
                    -1f,
                    0.1f,
                    0d,
                    1u,
                    1u,
                    out _,
                    out ImpactValidationError impulseErrors),
                Is.False);
            Assert.That(
                impulseErrors.HasFlag(ImpactValidationError.InvalidImpulseNewtonSeconds),
                Is.True);
        }

        [Test]
        public void ResponseDoesNotDependOnProfileEffectObjectOrMaterialNames()
        {
            DeformationProfile source = LoadProfile(0);
            MaterialImpactEffectProfile effectClone = UnityEngine.Object.Instantiate(source.EffectProfile);
            DeformationProfile profileClone = UnityEngine.Object.Instantiate(source);
            try
            {
                effectClone.name = "Pistol_Material_Name_Must_Not_Matter";
                effectClone.ConfigureForEditor(
                    source.EffectProfile.StableEffectId,
                    source.EffectProfile.DebugColor,
                    source.EffectProfile.ImpactVfxPrefab,
                    source.EffectProfile.DecalMaterial,
                    source.EffectProfile.ImpactAudioClip);
                profileClone.name = "GameObject_And_Material_Are_Not_Dispatch_Keys";
                profileClone.ConfigureForEditor(
                    source.HardnessJoules,
                    source.RadiusMultiplier,
                    source.DepthMultiplier,
                    source.MaximumCumulativeDisplacementMeters,
                    source.FalloffMode,
                    source.RimStrength,
                    source.NoiseAmplitudeFraction,
                    source.NoiseFrequencyCyclesPerMeter,
                    source.AnisotropyAxisLocal,
                    source.AnisotropyAmount,
                    source.NormalDirectionBlend,
                    source.RecoveryMode,
                    source.RecoverySpeedMetersPerSecond,
                    source.RecoveryFraction,
                    source.TangentQualityMode,
                    source.ColliderPolicy,
                    effectClone);

                ImpactData impact = CreateEnergyImpact(ImpactKind.Bullet, 500f, 0.22f, 55u);
                Assert.That(
                    ImpactResponseCalculator.TryCalculate(
                        impact,
                        source,
                        out ImpactResponse expected,
                        out _),
                    Is.True);
                Assert.That(
                    ImpactResponseCalculator.TryCalculate(
                        impact,
                        profileClone,
                        out ImpactResponse actual,
                        out _),
                    Is.True);
                AssertResponsesExactlyEqual(expected, actual);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profileClone);
                UnityEngine.Object.DestroyImmediate(effectClone);
            }

            string runtimeRoot = ProjectAbsolutePath("Assets/ImpactLab/Runtime");
            string[] sourcePaths = Directory.GetFiles(runtimeRoot, "*.cs", SearchOption.AllDirectories);
            for (int index = 0; index < sourcePaths.Length; index++)
            {
                string lower = File.ReadAllText(sourcePaths[index]).ToLowerInvariant();
                Assert.That(lower, Does.Not.Contain("material.name"), sourcePaths[index]);
                Assert.That(lower, Does.Not.Contain("gameobject.name"), sourcePaths[index]);
                Assert.That(lower, Does.Not.Contain("\"pistol\""), sourcePaths[index]);
                Assert.That(lower, Does.Not.Contain("\"shotgun\""), sourcePaths[index]);
                Assert.That(lower, Does.Not.Contain("\"sniper\""), sourcePaths[index]);
                Assert.That(lower, Does.Not.Contain("\"grenade launcher\""), sourcePaths[index]);
            }
        }

        [Test]
        public void EffectRoutingIdDoesNotChangePhysicalResponse()
        {
            DeformationProfile source = LoadProfile(1);
            MaterialImpactEffectProfile effectClone = UnityEngine.Object.Instantiate(source.EffectProfile);
            DeformationProfile profileClone = UnityEngine.Object.Instantiate(source);
            try
            {
                effectClone.ConfigureForEditor(
                    source.EffectProfile.StableEffectId + 10000,
                    source.EffectProfile.DebugColor);
                profileClone.ConfigureForEditor(
                    source.HardnessJoules,
                    source.RadiusMultiplier,
                    source.DepthMultiplier,
                    source.MaximumCumulativeDisplacementMeters,
                    source.FalloffMode,
                    source.RimStrength,
                    source.NoiseAmplitudeFraction,
                    source.NoiseFrequencyCyclesPerMeter,
                    source.AnisotropyAxisLocal,
                    source.AnisotropyAmount,
                    source.NormalDirectionBlend,
                    source.RecoveryMode,
                    source.RecoverySpeedMetersPerSecond,
                    source.RecoveryFraction,
                    source.TangentQualityMode,
                    source.ColliderPolicy,
                    effectClone);

                ImpactData impact = CreateEnergyImpact(ImpactKind.Debug, 800f, 0.22f, 500u);
                Assert.That(ImpactResponseCalculator.TryCalculate(impact, source, out ImpactResponse first, out _), Is.True);
                Assert.That(ImpactResponseCalculator.TryCalculate(impact, profileClone, out ImpactResponse second, out _), Is.True);
                AssertGeometryResponseExactlyEqual(first, second);
                Assert.That(second.StableEffectId, Is.Not.EqualTo(first.StableEffectId));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profileClone);
                UnityEngine.Object.DestroyImmediate(effectClone);
            }
        }

        [Test]
        public void ProfileSetupIsIdempotentAndCalculatorDoesNotMutateAssets()
        {
            string[] guidsBefore = CaptureStage8AssetGuids();
            Assert.DoesNotThrow(
                ImpactLab.Editor.ImpactLabStage8ProfileSetup.CreateOrUpdateSurfaceProfilesBatch);
            string[] guidsAfter = CaptureStage8AssetGuids();
            Assert.That(guidsAfter, Is.EqualTo(guidsBefore));

            DeformationProfile profile = LoadProfile(3);
            string serializedBefore = EditorJsonUtility.ToJson(profile, false);
            for (int index = 0; index < 32; index++)
            {
                ImpactData impact = CreateEnergyImpact(
                    ImpactKind.Collision,
                    50f + (index * 25f),
                    0.22f,
                    (uint)index + 1u);
                Assert.That(
                    ImpactResponseCalculator.TryCalculate(impact, profile, out _, out _),
                    Is.True);
            }

            string serializedAfter = EditorJsonUtility.ToJson(profile, false);
            Assert.That(serializedAfter, Is.EqualTo(serializedBefore));
        }

        [Test]
        public void DesignerFacingProfileFieldsExposeInspectorGuidance()
        {
            FieldInfo[] fields = typeof(DeformationProfile).GetFields(
                BindingFlags.Instance | BindingFlags.NonPublic);
            int serializedFieldCount = 0;
            for (int index = 0; index < fields.Length; index++)
            {
                FieldInfo field = fields[index];
                if (field.GetCustomAttribute<SerializeField>() == null)
                {
                    continue;
                }

                serializedFieldCount++;
                Assert.That(field.GetCustomAttribute<TooltipAttribute>(), Is.Not.Null, field.Name);
                if (field.FieldType == typeof(float))
                {
                    bool hasRange = field.GetCustomAttribute<UnityEngine.RangeAttribute>() != null;
                    bool hasMinimum = field.GetCustomAttribute<MinAttribute>() != null;
                    Assert.That(hasRange || hasMinimum, Is.True, field.Name);
                }
            }

            Assert.That(serializedFieldCount, Is.EqualTo(18));
        }

        private static ImpactData CreateEnergyImpact(
            ImpactKind kind,
            float energyJoules,
            float radiusMeters,
            uint seed)
        {
            bool created = ImpactData.TryCreateEnergy(
                kind,
                new Vector3(0.5f, 1.2f, -2f),
                Vector3.back,
                Vector3.forward,
                Vector3.zero,
                energyJoules,
                radiusMeters,
                4.25d,
                seed,
                42u,
                out ImpactData impact,
                out ImpactValidationError errors);
            Assert.That(created, Is.True, errors.ToString());
            return impact;
        }

        private static DeformationProfile LoadProfile(int index)
        {
            DeformationProfile profile =
                AssetDatabase.LoadAssetAtPath<DeformationProfile>(ProfilePaths[index]);
            Assert.That(profile, Is.Not.Null, ProfilePaths[index]);
            return profile;
        }

        private static void AssertResponsesExactlyEqual(ImpactResponse expected, ImpactResponse actual)
        {
            AssertGeometryResponseExactlyEqual(expected, actual);
            Assert.That(actual.StableEffectId, Is.EqualTo(expected.StableEffectId));
            Assert.That(actual.CapFlags, Is.EqualTo(expected.CapFlags));
        }

        private static void AssertGeometryResponseExactlyEqual(ImpactResponse expected, ImpactResponse actual)
        {
            Assert.That(actual.EffectiveEnergyJoules, Is.EqualTo(expected.EffectiveEnergyJoules));
            Assert.That(actual.NormalizedEnergy, Is.EqualTo(expected.NormalizedEnergy));
            Assert.That(actual.UncappedRadiusMeters, Is.EqualTo(expected.UncappedRadiusMeters));
            Assert.That(actual.RadiusMeters, Is.EqualTo(expected.RadiusMeters));
            Assert.That(actual.UncappedDepthMeters, Is.EqualTo(expected.UncappedDepthMeters));
            Assert.That(actual.DepthMeters, Is.EqualTo(expected.DepthMeters));
            Assert.That(actual.DisplacementDirectionWorld, Is.EqualTo(expected.DisplacementDirectionWorld));
            Assert.That(
                actual.DeterministicNoiseDisplacementMeters,
                Is.EqualTo(expected.DeterministicNoiseDisplacementMeters));
            Assert.That(actual.DeterministicNoisePhase01, Is.EqualTo(expected.DeterministicNoisePhase01));
            Assert.That(actual.AnisotropyAxisLocal, Is.EqualTo(expected.AnisotropyAxisLocal));
            Assert.That(actual.CapFlags, Is.EqualTo(expected.CapFlags));
        }

        private static string[] CaptureStage8AssetGuids()
        {
            var guids = new string[ProfilePaths.Length * 2];
            for (int index = 0; index < ProfilePaths.Length; index++)
            {
                guids[index] = AssetDatabase.AssetPathToGUID(ProfilePaths[index]);
                Assert.That(string.IsNullOrEmpty(guids[index]), Is.False, ProfilePaths[index]);
            }

            string[] effectGuids = AssetDatabase.FindAssets(
                "t:MaterialImpactEffectProfile",
                new[] { "Assets/ImpactLab/Data/ImpactEffects" });
            Array.Sort(effectGuids, StringComparer.Ordinal);
            Assert.That(effectGuids.Length, Is.EqualTo(ProfilePaths.Length));
            for (int index = 0; index < effectGuids.Length; index++)
            {
                guids[ProfilePaths.Length + index] = effectGuids[index];
            }

            return guids;
        }

        private static string ProjectAbsolutePath(string projectRelativePath)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string fullPath = Path.GetFullPath(Path.Combine(
                root,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar)));
            if (!fullPath.StartsWith(
                    root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Test path escaped project root: " + fullPath);
            }

            return fullPath;
        }

        private sealed class ReceiverSpy : IImpactReceiver
        {
            public int Count { get; private set; }
            public int KindMask { get; private set; }

            public void ReceiveImpact(in ImpactData impact)
            {
                Count++;
                KindMask |= 1 << (int)impact.Kind;
            }
        }
    }
}
