using System;
using System.Reflection;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage12ColliderPolicyTests
    {
        private const string WoodenGateBakeDataPath =
            "Assets/ImpactLab/Art/FirstParty/GeneratedMeshes/WoodenGate/" +
            "SM_TGT_WoodenGate_DeformableShell_BakeData.asset";

        private static readonly string[] ProfilePaths =
        {
            "Assets/ImpactLab/Data/DeformationProfiles/DP_Wood_Anisotropic.asset",
            "Assets/ImpactLab/Data/DeformationProfiles/DP_Basalt_RigidNoisy.asset",
            "Assets/ImpactLab/Data/DeformationProfiles/DP_Steel_WidePlastic.asset",
            "Assets/ImpactLab/Data/DeformationProfiles/DP_Concrete_Granular.asset",
            "Assets/ImpactLab/Data/DeformationProfiles/DP_Soft_Sandbag.asset"
        };

        private static readonly string[] TargetPrefabPaths =
        {
            "Assets/ImpactLab/Prefabs/Targets/TGT_WoodenGate_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_BasaltBoulder_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_ConcreteJerseyBarrier_Candidate.prefab",
            "Assets/ImpactLab/Prefabs/Targets/TGT_SoftTarget_Candidate.prefab"
        };

        [Test]
        public void ColliderUpdatePolicyValuesAreStableAndComplete()
        {
            Array values = Enum.GetValues(typeof(ColliderUpdatePolicy));
            Assert.That(values.Length, Is.EqualTo(4));
            Assert.That((int)ColliderUpdatePolicy.StaticProxy, Is.Zero);
            Assert.That((int)ColliderUpdatePolicy.ThrottledMeshCollider, Is.EqualTo(1));
            Assert.That((int)ColliderUpdatePolicy.OnDeformationEnd, Is.EqualTo(2));
            Assert.That((int)ColliderUpdatePolicy.ImmediateReference, Is.EqualTo(3));
        }

        [Test]
        public void DeformationProfileDefaultsAndInspectorMetadataAreSafe()
        {
            DeformationProfile profile = ScriptableObject.CreateInstance<DeformationProfile>();
            try
            {
                Assert.That(profile.ColliderPolicy, Is.EqualTo(ColliderUpdatePolicy.StaticProxy));
                Assert.That(profile.ColliderSyncIntervalSeconds, Is.EqualTo(0.15f).Within(0.000001f));

                DeformationProfileValidationError defaultErrors = profile.Validate();
                Assert.That(
                    defaultErrors.HasFlag(DeformationProfileValidationError.MissingEffectProfile),
                    Is.True);
                Assert.That(
                    defaultErrors.HasFlag(DeformationProfileValidationError.InvalidColliderPolicy),
                    Is.False);
                Assert.That(
                    defaultErrors.HasFlag(
                        DeformationProfileValidationError.InvalidColliderSyncIntervalSeconds),
                    Is.False);

                const BindingFlags privateInstance =
                    BindingFlags.Instance | BindingFlags.NonPublic;
                FieldInfo policyField = typeof(DeformationProfile).GetField(
                    "colliderPolicy",
                    privateInstance);
                FieldInfo intervalField = typeof(DeformationProfile).GetField(
                    "colliderSyncIntervalSeconds",
                    privateInstance);
                Assert.That(policyField, Is.Not.Null);
                Assert.That(intervalField, Is.Not.Null);
                Assert.That(policyField.GetCustomAttribute<SerializeField>(), Is.Not.Null);
                Assert.That(policyField.GetCustomAttribute<TooltipAttribute>(), Is.Not.Null);
                Assert.That(intervalField.GetCustomAttribute<SerializeField>(), Is.Not.Null);

                TooltipAttribute intervalTooltip =
                    intervalField.GetCustomAttribute<TooltipAttribute>();
                Assert.That(intervalTooltip, Is.Not.Null);
                Assert.That(intervalTooltip.tooltip, Does.Contain("seconds"));

                UnityEngine.RangeAttribute intervalRange =
                    intervalField.GetCustomAttribute<UnityEngine.RangeAttribute>();
                Assert.That(intervalRange, Is.Not.Null);
                Assert.That(intervalRange.min, Is.EqualTo(0.05f).Within(0.000001f));
                Assert.That(intervalRange.max, Is.EqualTo(1f).Within(0.000001f));
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void ColliderSyncIntervalValidationAcceptsBoundariesAndRejectsUnsafeValues()
        {
            var effect = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
            var profile = ScriptableObject.CreateInstance<DeformationProfile>();
            try
            {
                effect.ConfigureForEditor(12001, Color.yellow);
                ConfigureValidProfile(
                    profile,
                    effect,
                    ColliderUpdatePolicy.ThrottledMeshCollider,
                    0.05f);
                Assert.That(profile.Validate(), Is.EqualTo(DeformationProfileValidationError.None));
                Assert.That(profile.TryBuildSnapshot(out DeformationProfileSnapshot minimum, out _), Is.True);
                Assert.That(minimum.ColliderSyncIntervalSeconds, Is.EqualTo(0.05f).Within(0.000001f));

                ConfigureValidProfile(
                    profile,
                    effect,
                    ColliderUpdatePolicy.ThrottledMeshCollider,
                    1f);
                Assert.That(profile.Validate(), Is.EqualTo(DeformationProfileValidationError.None));

                FieldInfo intervalField = typeof(DeformationProfile).GetField(
                    "colliderSyncIntervalSeconds",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(intervalField, Is.Not.Null);
                AssertInvalidInterval(profile, intervalField, 0.049f);
                AssertInvalidInterval(profile, intervalField, 1.001f);
                AssertInvalidInterval(profile, intervalField, float.NaN);
                AssertInvalidInterval(profile, intervalField, float.PositiveInfinity);

                intervalField.SetValue(profile, 0.15f);
                FieldInfo policyField = typeof(DeformationProfile).GetField(
                    "colliderPolicy",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(policyField, Is.Not.Null);
                policyField.SetValue(profile, (ColliderUpdatePolicy)99);
                DeformationProfileValidationError invalidPolicyErrors = profile.Validate();
                Assert.That(
                    invalidPolicyErrors.HasFlag(
                        DeformationProfileValidationError.InvalidColliderPolicy),
                    Is.True);
                Assert.That(profile.TryBuildSnapshot(out _, out _), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(profile);
                Object.DestroyImmediate(effect);
            }
        }

        [Test]
        public void FiveProductionProfilesUseStaticProxyPolicy()
        {
            Assert.That(ProfilePaths.Length, Is.EqualTo(5));
            for (int index = 0; index < ProfilePaths.Length; index++)
            {
                string path = ProfilePaths[index];
                DeformationProfile profile =
                    AssetDatabase.LoadAssetAtPath<DeformationProfile>(path);
                Assert.That(profile, Is.Not.Null, path);
                Assert.That(profile.Validate(), Is.EqualTo(DeformationProfileValidationError.None), path);
                Assert.That(profile.ColliderPolicy, Is.EqualTo(ColliderUpdatePolicy.StaticProxy), path);
                Assert.That(profile.ColliderSyncIntervalSeconds, Is.InRange(0.05f, 1f), path);
            }
        }

        [Test]
        public void FiveProductionTargetsUseSixteenDeformablesAndPrimitiveStaticCollisionProxies()
        {
            Assert.That(TargetPrefabPaths.Length, Is.EqualTo(5));
            int totalDeformableCount = 0;
            for (int pathIndex = 0; pathIndex < TargetPrefabPaths.Length; pathIndex++)
            {
                string path = TargetPrefabPaths[pathIndex];
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                Assert.That(root, Is.Not.Null, path);
                try
                {
                    Transform collisionProxy = root.transform.Find("CollisionProxy");
                    Assert.That(collisionProxy, Is.Not.Null, path);
                    Assert.That(collisionProxy.parent, Is.SameAs(root.transform), path);

                    DeformableMesh[] deformables =
                        root.GetComponentsInChildren<DeformableMesh>(true);
                    int expectedCount = pathIndex == 4 ? 12 : 1;
                    Assert.That(deformables.Length, Is.EqualTo(expectedCount), path);
                    totalDeformableCount += deformables.Length;
                    for (int index = 0; index < deformables.Length; index++)
                    {
                        Assert.That(deformables[index].DeformationProfile, Is.Not.Null, path);
                        Assert.That(
                            deformables[index].DeformationProfile.ColliderPolicy,
                            Is.EqualTo(ColliderUpdatePolicy.StaticProxy),
                            path + " :: " + deformables[index].name);
                    }

                    Assert.That(root.GetComponentsInChildren<Rigidbody>(true).Length, Is.Zero, path);
                    Assert.That(root.GetComponentsInChildren<MeshCollider>(true).Length, Is.Zero, path);

                    Collider[] allColliders = root.GetComponentsInChildren<Collider>(true);
                    Collider[] proxyColliders =
                        collisionProxy.GetComponentsInChildren<Collider>(true);
                    Assert.That(proxyColliders.Length, Is.GreaterThan(0), path);
                    Assert.That(allColliders.Length, Is.EqualTo(proxyColliders.Length), path);
                    for (int index = 0; index < proxyColliders.Length; index++)
                    {
                        Collider collider = proxyColliders[index];
                        bool isPrimitive = collider is BoxCollider ||
                                           collider is SphereCollider ||
                                           collider is CapsuleCollider;
                        Assert.That(
                            isPrimitive,
                            Is.True,
                            path + " :: " + collider.GetType().Name);
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            Assert.That(totalDeformableCount, Is.EqualTo(16));
        }

        [TestCase(ColliderUpdatePolicy.ThrottledMeshCollider)]
        [TestCase(ColliderUpdatePolicy.OnDeformationEnd)]
        [TestCase(ColliderUpdatePolicy.ImmediateReference)]
        public void NonKinematicRigidbodyWithRuntimeColliderPolicyFailsClosed(
            ColliderUpdatePolicy policy)
        {
            DeformationMeshBakeData bakeData =
                AssetDatabase.LoadAssetAtPath<DeformationMeshBakeData>(WoodenGateBakeDataPath);
            Assert.That(bakeData, Is.Not.Null, WoodenGateBakeDataPath);
            Assert.That(bakeData.Mesh, Is.Not.Null, WoodenGateBakeDataPath);

            var effect = ScriptableObject.CreateInstance<MaterialImpactEffectProfile>();
            var profile = ScriptableObject.CreateInstance<DeformationProfile>();
            var root = new GameObject("Stage12 Unsafe Rigidbody Fixture");
            try
            {
                root.SetActive(false);
                effect.ConfigureForEditor(12002 + (int)policy, Color.red);
                ConfigureValidProfile(profile, effect, policy, 0.15f);

                MeshFilter filter = root.AddComponent<MeshFilter>();
                filter.sharedMesh = bakeData.Mesh;
                Rigidbody body = root.AddComponent<Rigidbody>();
                body.useGravity = false;
                body.isKinematic = false;
                MeshCollider meshCollider = root.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = null;
                Assert.That(meshCollider.GetComponentInParent<Rigidbody>(true), Is.SameAs(body));

                DeformableMesh deformable = root.AddComponent<DeformableMesh>();
                deformable.ConfigureForEditor(profile, bakeData, 12020u + (uint)policy);

                Assert.That(
                    deformable.TryInitialize(out DeformableMeshInitializationFailure failure),
                    Is.False);
                Assert.That(
                    failure,
                    Is.EqualTo(DeformableMeshInitializationFailure.NonKinematicRigidbody));
                Assert.That(deformable.IsInitialized, Is.False);
                Assert.That(deformable.RuntimeMesh, Is.Null);
                Assert.That(filter.sharedMesh, Is.SameAs(bakeData.Mesh));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(profile);
                Object.DestroyImmediate(effect);
            }
        }

        private static void AssertInvalidInterval(
            DeformationProfile profile,
            FieldInfo intervalField,
            float value)
        {
            intervalField.SetValue(profile, value);
            DeformationProfileValidationError errors = profile.Validate();
            Assert.That(
                errors.HasFlag(
                    DeformationProfileValidationError.InvalidColliderSyncIntervalSeconds),
                Is.True,
                value.ToString("R"));
            Assert.That(profile.TryBuildSnapshot(out _, out _), Is.False, value.ToString("R"));
        }

        private static void ConfigureValidProfile(
            DeformationProfile profile,
            MaterialImpactEffectProfile effect,
            ColliderUpdatePolicy policy,
            float colliderSyncIntervalSeconds)
        {
            profile.ConfigureForEditor(
                100f,
                1f,
                0.25f,
                0.05f,
                DeformationFalloffMode.SmoothStep,
                0.1f,
                0.05f,
                10f,
                Vector3.right,
                0f,
                0.8f,
                DeformationRecoveryMode.None,
                0f,
                0f,
                TangentQualityMode.Debounced,
                policy,
                effect,
                colliderSyncIntervalSeconds);
        }
    }
}
