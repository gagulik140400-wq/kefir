using System;
using System.Collections.Generic;
using System.IO;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage19SniperSystemTests
    {
        private const string DefinitionPath =
            "Assets/ImpactLab/Data/Weapons/WD_SniperRifle.asset";
        private const string SourceCandidatePath =
            "Assets/ImpactLab/Prefabs/Weapons/WPN_BoltActionSniper_Candidate.prefab";
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";
        private const string SniperProjectilePath =
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_SniperBullet.prefab";
        private const string CorrugatedSteelTargetPath =
            "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab";
        private const string BootstrapScenePath =
            "Assets/ImpactLab/Scenes/Bootstrap.unity";
        private const string PolygonScenePath =
            "Assets/ImpactLab/Scenes/Polygon17.unity";
        private const string PerformanceScenePath =
            "Assets/ImpactLab/Scenes/PerformanceLab.unity";

        private const float FloatTolerance = 0.000001f;

        [Test]
        public void AuthoringIsIdempotentAndValidatesActualStage19Content()
        {
            Assert.DoesNotThrow(
                ImpactLab.Editor.ImpactLabStage19SniperSetup.RunForTests);
            Assert.DoesNotThrow(
                ImpactLab.Editor.ImpactLabStage19SniperSetup.RunForTests);
            Assert.DoesNotThrow(
                ImpactLab.Editor.ImpactLabStage19SniperSetup.ValidateForTests);
        }

        [Test]
        public void SniperDefinitionMatchesTheDetailedReferenceConfiguration()
        {
            WeaponDefinition definition =
                AssetDatabase.LoadAssetAtPath<WeaponDefinition>(DefinitionPath);
            Assert.That(definition, Is.Not.Null);
            Assert.That(definition.StableId, Is.EqualTo(1703u));
            Assert.That(definition.DisplayName, Is.EqualTo("Sniper Rifle"));
            Assert.That(
                definition.FireMode,
                Is.EqualTo(WeaponFireMode.SemiAutomatic));
            AssertFloat(40f, definition.RoundsPerMinute);
            Assert.That(definition.MagazineCapacity, Is.EqualTo(5));
            Assert.That(definition.ReserveRounds, Is.EqualTo(25));
            AssertFloat(2.35f, definition.ReloadDurationSeconds);
            AssertFloat(0.34f, definition.EquipDurationSeconds);

            Assert.That(
                definition.ProjectileArchetype,
                Is.EqualTo(ProjectileArchetype.SniperBullet));
            Assert.That(definition.ProjectilePrefab, Is.Not.Null);
            Assert.That(
                AssetDatabase.GetAssetPath(definition.ProjectilePrefab),
                Is.EqualTo(SniperProjectilePath));
            AssertFloat(900f, definition.MuzzleVelocityMetersPerSecond);
            AssertFloat(0.0113f, definition.ProjectileMassKilograms);
            AssertFloat(0.001f, definition.LinearDragPerSecond);
            AssertFloat(1f, definition.GravityScale);
            AssertFloat(4f, definition.MaximumLifetimeSeconds);
            AssertFloat(1500f, definition.MaximumRangeMeters);
            AssertFloat(0.11f, definition.RequestedImpactRadiusMeters);
            Assert.That(definition.PelletsPerShot, Is.EqualTo(1));
            AssertFloat(0.02f, definition.SpreadHalfAngleDegrees);
            Assert.That(
                definition.SpreadSeedPolicy,
                Is.EqualTo(SpreadSeedPolicy.StableWeaponSequence));

            AssertFloat(0.072f, definition.RecoilDistanceMeters);
            AssertFloat(11f, definition.RecoilPitchDegrees);
            AssertFloat(0.42f, definition.RecoilReturnMetersPerSecond);
            AssertFloat(0.0035f, definition.SwayDistanceMeters);
            AssertFloat(0.75f, definition.SwayRotationDegrees);
            AssertFloat(8.5f, definition.SwayResponsePerSecond);
            AssertFloat(24f, definition.AimFieldOfViewDegrees);
            AssertFloat(0.22f, definition.AimTransitionSeconds);
            Assert.That(
                definition.AimPresentationMode,
                Is.EqualTo(WeaponAimPresentationMode.ScopeOverlay));
            AssertFloat(5.2f, definition.CameraRecoilPitchDegrees);
            AssertFloat(
                8f,
                definition.CameraRecoilRecoveryDegreesPerSecond);

            Assert.That(definition.UsesProceduralBolt, Is.True);
            AssertFloat(0.075f, definition.BoltTravelMeters);
            AssertFloat(55f, definition.BoltLiftDegrees);
            Assert.That(
                definition.ShotIntervalSeconds,
                Is.EqualTo(1.5d).Within(0.000000001d));
            Assert.That(
                definition.TryValidate(out string error),
                Is.True,
                error);
        }

        [Test]
        public void SniperEnergyProducesFiveBoundedProfileDominatedResponses()
        {
            WeaponDefinition definition =
                AssetDatabase.LoadAssetAtPath<WeaponDefinition>(DefinitionPath);
            double kineticEnergy =
                0.5d *
                definition.ProjectileMassKilograms *
                definition.MuzzleVelocityMetersPerSecond *
                definition.MuzzleVelocityMetersPerSecond;
            Assert.That(kineticEnergy, Is.EqualTo(4576.5d).Within(0.001d));
            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Bullet,
                    Vector3.zero,
                    Vector3.back,
                    Vector3.forward,
                    Vector3.forward *
                    definition.MuzzleVelocityMetersPerSecond,
                    (float)(kineticEnergy *
                            definition.DeformationEnergyMultiplier),
                    definition.RequestedImpactRadiusMeters *
                    definition.DeformationRadiusMultiplier,
                    1d,
                    190019u,
                    definition.StableId,
                    out ImpactData impact,
                    out ImpactValidationError errors),
                Is.True,
                errors.ToString());

            string[] profileNames =
            {
                "DP_Basalt_RigidNoisy",
                "DP_Concrete_Granular",
                "DP_Soft_Sandbag",
                "DP_Steel_WidePlastic",
                "DP_Wood_Anisotropic"
            };
            float[] expectedNormalizedEnergy =
            {
                0.835661f,
                0.875634f,
                0.990263f,
                0.915941f,
                0.966220f
            };
            float[] expectedRadius =
            {
                0.085473f,
                0.118373f,
                0.169668f,
                0.178968f,
                0.097314f
            };
            float[] expectedDepth =
            {
                0.016546f,
                0.036601f,
                0.089322f,
                0.055414f,
                0.021257f
            };
            var responses = new ImpactResponse[profileNames.Length];
            for (int index = 0; index < profileNames.Length; index++)
            {
                string path =
                    "Assets/ImpactLab/Data/DeformationProfiles/" +
                    profileNames[index] +
                    ".asset";
                DeformationProfile profile =
                    AssetDatabase.LoadAssetAtPath<DeformationProfile>(path);
                Assert.That(profile, Is.Not.Null, path);
                Assert.That(
                    ImpactResponseCalculator.TryCalculate(
                        in impact,
                        profile,
                        out responses[index],
                        out ImpactResponseDiagnostics diagnostics),
                    Is.True,
                    diagnostics.Failure.ToString());
                Assert.That(
                    responses[index].NormalizedEnergy,
                    Is.EqualTo(expectedNormalizedEnergy[index]).Within(0.00001f),
                    profileNames[index]);
                Assert.That(
                    responses[index].RadiusMeters,
                    Is.EqualTo(expectedRadius[index]).Within(0.00001f),
                    profileNames[index]);
                Assert.That(
                    responses[index].DepthMeters,
                    Is.EqualTo(expectedDepth[index]).Within(0.00001f),
                    profileNames[index]);
                Assert.That(
                    responses[index].CapFlags,
                    Is.EqualTo(ImpactResponseCapFlags.None),
                    profileNames[index]);
            }

            Assert.That(
                responses[2].DepthMeters,
                Is.GreaterThan(responses[3].DepthMeters));
            Assert.That(
                responses[3].DepthMeters,
                Is.GreaterThan(responses[1].DepthMeters));
            Assert.That(
                responses[0].RadiusMeters,
                Is.LessThan(responses[3].RadiusMeters));
        }

        [Test]
        public void LicensedSourceCandidateRemainsAnUnmodifiedRenderOnlyAsset()
        {
            Assert.That(
                AssetDatabase.AssetPathToGUID(SourceCandidatePath),
                Is.EqualTo("9da8613981006284ebd1495996049489"));
            GameObject candidate =
                AssetDatabase.LoadAssetAtPath<GameObject>(SourceCandidatePath);
            Assert.That(candidate, Is.Not.Null);
            Assert.That(
                candidate.name,
                Is.EqualTo("WPN_BoltActionSniper_Candidate"));

            Transform[] transforms =
                candidate.GetComponentsInChildren<Transform>(includeInactive: true);
            Assert.That(transforms, Has.Length.EqualTo(7));
            var actualNames = new List<string>(transforms.Length);
            for (int index = 0; index < transforms.Length; index++)
            {
                actualNames.Add(transforms[index].name);
            }

            Assert.That(
                actualNames,
                Is.EquivalentTo(
                    new[]
                    {
                        "WPN_BoltActionSniper_Candidate",
                        "ViewModelRoot",
                        "Visual",
                        "SM_WPN_BoltActionSniper",
                        "Muzzle",
                        "AimReference",
                        "ShellEject"
                    }));
            Assert.That(
                candidate.GetComponentsInChildren<MonoBehaviour>(
                    includeInactive: true),
                Is.Empty);
            Assert.That(
                candidate.GetComponentsInChildren<Collider>(
                    includeInactive: true),
                Is.Empty);
            Assert.That(
                candidate.GetComponentsInChildren<Rigidbody>(
                    includeInactive: true),
                Is.Empty);
            Assert.That(
                candidate.GetComponentsInChildren<Animator>(
                    includeInactive: true),
                Is.Empty);
            Assert.That(
                candidate.GetComponentsInChildren<MeshFilter>(
                    includeInactive: true),
                Has.Length.EqualTo(1));
            Assert.That(
                candidate.GetComponentsInChildren<MeshRenderer>(
                    includeInactive: true),
                Has.Length.EqualTo(1));
            Assert.That(
                FindNamedDescendants(
                    candidate.transform,
                    "ProceduralBoltHandle"),
                Is.Empty);
            Assert.That(
                FindNamedDescendants(
                    candidate.transform,
                    "MuzzleFlashAnchor"),
                Is.Empty);
        }

        [Test]
        public void PlayerOwnsOnePassiveScopeAndOneRenderOnlySniperMechanism()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                WeaponInventory inventory = root.GetComponent<WeaponInventory>();
                WeaponController controller =
                    root.GetComponent<WeaponController>();
                Assert.That(inventory, Is.Not.Null);
                Assert.That(controller, Is.Not.Null);
                Assert.That(inventory.WeaponViewmodel, Is.Not.Null);

                WeaponScopeOverlay[] overlays =
                    root.GetComponentsInChildren<WeaponScopeOverlay>(
                        includeInactive: true);
                Canvas[] canvases =
                    root.GetComponentsInChildren<Canvas>(includeInactive: true);
                Assert.That(overlays, Has.Length.EqualTo(1));
                Assert.That(canvases, Has.Length.EqualTo(1));
                WeaponScopeOverlay overlay = overlays[0];
                Assert.That(overlay.name, Is.EqualTo("Sniper Scope Overlay"));
                Assert.That(controller.ScopeOverlay, Is.SameAs(overlay));
                Assert.That(
                    overlay.GetComponent<Canvas>(),
                    Is.SameAs(canvases[0]));
                Assert.That(
                    canvases[0].renderMode,
                    Is.EqualTo(RenderMode.ScreenSpaceOverlay));
                Assert.That(canvases[0].worldCamera, Is.Null);

                CanvasGroup group = overlay.GetComponent<CanvasGroup>();
                Assert.That(group, Is.Not.Null);
                Assert.That(group.interactable, Is.False);
                Assert.That(group.blocksRaycasts, Is.False);
                Assert.That(
                    root.GetComponentsInChildren<GraphicRaycaster>(
                        includeInactive: true),
                    Is.Empty);
                Graphic[] graphics =
                    overlay.GetComponentsInChildren<Graphic>(
                        includeInactive: true);
                Assert.That(graphics, Is.Not.Empty);
                for (int index = 0; index < graphics.Length; index++)
                {
                    Assert.That(
                        graphics[index].raycastTarget,
                        Is.False,
                        graphics[index].name);
                }

                Assert.That(
                    root.GetComponentsInChildren<Camera>(includeInactive: true),
                    Has.Length.EqualTo(2));
                Assert.That(
                    root.GetComponentsInChildren<AudioListener>(
                        includeInactive: true),
                    Has.Length.EqualTo(1));
                Assert.That(
                    overlay.GetComponentsInChildren<Camera>(
                        includeInactive: true),
                    Is.Empty);
                Assert.That(
                    overlay.GetComponentsInChildren<AudioListener>(
                        includeInactive: true),
                    Is.Empty);

                GameObject sniper =
                    inventory.WeaponViewmodel.GetSlotRoot(2);
                Assert.That(sniper, Is.Not.Null);
                Transform muzzle =
                    RequireSingleNamedDescendant(sniper.transform, "Muzzle");
                RequireSingleNamedDescendant(
                    sniper.transform,
                    "AimReference");
                RequireSingleNamedDescendant(
                    sniper.transform,
                    "ShellEject");
                Transform muzzleFlash =
                    RequireSingleNamedDescendant(
                        sniper.transform,
                        "MuzzleFlashAnchor");
                Transform mechanism =
                    RequireSingleNamedDescendant(
                        sniper.transform,
                        "SniperMechanismRoot");
                Transform bolt =
                    RequireSingleNamedDescendant(
                        sniper.transform,
                        "ProceduralBoltHandle");
                Assert.That(muzzleFlash.parent, Is.SameAs(muzzle));
                Assert.That(bolt.parent, Is.SameAs(mechanism));
                Assert.That(bolt.Find("BoltStem"), Is.Not.Null);
                Assert.That(bolt.Find("BoltKnob"), Is.Not.Null);
                Assert.That(
                    bolt.GetComponentsInChildren<MeshRenderer>(
                        includeInactive: true),
                    Is.Not.Empty);
                Assert.That(
                    FindNamedDescendants(
                        root.transform,
                        "ProceduralBoltHandle"),
                    Has.Count.EqualTo(1));

                Assert.That(
                    sniper.GetComponentsInChildren<Collider>(
                        includeInactive: true),
                    Is.Empty);
                Assert.That(
                    sniper.GetComponentsInChildren<Rigidbody>(
                        includeInactive: true),
                    Is.Empty);
                Assert.That(
                    sniper.GetComponentsInChildren<Animator>(
                        includeInactive: true),
                    Is.Empty);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void PolygonContainsAnExactOneHundredTwentyMetreSniperLane()
        {
            InspectScene(
                PolygonScenePath,
                scene =>
                {
                    GameObject stageRoot =
                        RequireSingleRoot(
                            scene,
                            "Stage19 Sniper Long Range");
                    Transform firingMark =
                        RequireDirectChild(stageRoot.transform, "Firing Mark 120m");
                    Transform aimOrigin =
                        RequireDirectChild(stageRoot.transform, "Aim Origin");
                    Transform target =
                        RequireDirectChild(
                            stageRoot.transform,
                            "Long Range Steel Target");
                    Assert.That(stageRoot.activeSelf, Is.True);
                    Assert.That(
                        HorizontalDistance(
                            aimOrigin.position,
                            target.position),
                        Is.EqualTo(120f).Within(0.05f));
                    Assert.That(
                        ContainsPrefabInstanceFromPath(
                            target,
                            CorrugatedSteelTargetPath),
                        Is.True);
                    Assert.That(
                        target.GetComponentsInChildren<DeformableMesh>(
                            includeInactive: true),
                        Is.Not.Empty);
                    Assert.That(
                        target.GetComponentsInChildren<Rigidbody>(
                            includeInactive: true),
                        Is.Empty,
                        "The long-range target must remain a static physics body.");
                });
        }

        [Test]
        public void PerformanceLabContainsAStaticTwoMillimetreSweptRelay()
        {
            InspectScene(
                PerformanceScenePath,
                scene =>
                {
                    GameObject stageRoot =
                        RequireSingleRoot(
                            scene,
                            "Stage19 Sniper Thin Surface Lane");
                    Transform firingMark =
                        RequireDirectChild(
                            stageRoot.transform,
                            "Thin Lane Firing Mark");
                    Transform target =
                        RequireDirectChild(
                            stageRoot.transform,
                            "Thin Surface Steel Target");
                    Transform proxy =
                        RequireDirectChild(
                            stageRoot.transform,
                            "Thin 2mm Swept Proxy");

                    Assert.That(stageRoot.activeSelf, Is.True);
                    Assert.That(
                        HorizontalDistance(
                            firingMark.position,
                            proxy.position),
                        Is.GreaterThan(5f));
                    Assert.That(
                        ContainsPrefabInstanceFromPath(
                            target,
                            CorrugatedSteelTargetPath),
                        Is.True);

                    BoxCollider collider = proxy.GetComponent<BoxCollider>();
                    MeshFilter meshFilter =
                        proxy.GetComponentInChildren<MeshFilter>(
                            includeInactive: true);
                    Assert.That(collider, Is.Not.Null);
                    Assert.That(collider.enabled, Is.True);
                    Assert.That(collider.isTrigger, Is.False);
                    Assert.That(meshFilter, Is.Not.Null);
                    Assert.That(meshFilter.sharedMesh, Is.Not.Null);
                    Assert.That(
                        meshFilter.sharedMesh.name,
                        Does.Contain("Cube").IgnoreCase);
                    Vector3 scaledSize = Vector3.Scale(
                        collider.size,
                        Abs(proxy.lossyScale));
                    float thickness =
                        Mathf.Min(
                            scaledSize.x,
                            Mathf.Min(scaledSize.y, scaledSize.z));
                    Assert.That(
                        thickness,
                        Is.EqualTo(0.002f).Within(0.00001f));
                    Assert.That(
                        proxy.GetComponents<Rigidbody>(),
                        Is.Empty);
                    Assert.That(
                        target.GetComponentsInChildren<Rigidbody>(
                            includeInactive: true),
                        Is.Empty);
                    Assert.That(
                        proxy.GetComponents<MeshCollider>(),
                        Is.Empty);

                    DeformationCollisionReceiver relay =
                        proxy.GetComponent<DeformationCollisionReceiver>();
                    Assert.That(relay, Is.Not.Null);
                    Assert.That(relay.ReceiverBehaviour, Is.Not.Null);
                    Assert.That(
                        relay.ReceiverBehaviour,
                        Is.InstanceOf<IImpactReceiver>());
                    Assert.That(
                        relay.ReceiverBehaviour.transform == target ||
                        relay.ReceiverBehaviour.transform.IsChildOf(target),
                        Is.True);
                });
        }

        [Test]
        public void SniperProjectileKeepsAVisibleHeadButUsesAThinPhysicalSweep()
        {
            GameObject projectile =
                PrefabUtility.LoadPrefabContents(SniperProjectilePath);
            try
            {
                Assert.That(
                    projectile.GetComponent<BallisticProjectile>(),
                    Is.Not.Null);
                TrailRenderer[] trails =
                    projectile.GetComponentsInChildren<TrailRenderer>(
                        includeInactive: true);
                Assert.That(trails, Has.Length.EqualTo(1));
                Assert.That(trails[0].transform, Is.SameAs(projectile.transform));
                Assert.That(trails[0].autodestruct, Is.False);
                AssertFloat(0.002f, trails[0].time);
                Assert.That(
                    projectile.GetComponentsInChildren<Collider>(
                        includeInactive: true),
                    Is.Empty);
                Assert.That(
                    projectile.GetComponentsInChildren<Rigidbody>(
                        includeInactive: true),
                    Is.Empty);

                Renderer[] renderers =
                    projectile.GetComponentsInChildren<Renderer>(
                        includeInactive: true);
                Assert.That(renderers, Is.Not.Empty);
                float largestVisualDimension = 0f;
                for (int index = 0; index < renderers.Length; index++)
                {
                    if (renderers[index] is TrailRenderer)
                    {
                        continue;
                    }

                    Vector3 size = renderers[index].bounds.size;
                    largestVisualDimension = Mathf.Max(
                        largestVisualDimension,
                        Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
                }

                Assert.That(
                    largestVisualDimension,
                    Is.GreaterThan(0.0025f * 2f));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(projectile);
            }

            InspectScene(
                BootstrapScenePath,
                scene =>
                {
                    ProjectilePool[] pools =
                        GetSceneComponents<ProjectilePool>(scene);
                    Assert.That(pools, Has.Length.EqualTo(1));
                    var serializedPool = new SerializedObject(pools[0]);
                    SerializedProperty definitions =
                        serializedPool.FindProperty("definitions");
                    Assert.That(definitions, Is.Not.Null);
                    int sniperDefinitions = 0;
                    for (int index = 0;
                         index < definitions.arraySize;
                         index++)
                    {
                        SerializedProperty definition =
                            definitions.GetArrayElementAtIndex(index);
                        SerializedProperty archetype =
                            definition.FindPropertyRelative("archetype");
                        if (archetype.intValue !=
                            (int)ProjectileArchetype.SniperBullet)
                        {
                            continue;
                        }

                        sniperDefinitions++;
                        Assert.That(
                            definition
                                .FindPropertyRelative("physicalRadiusMeters")
                                .floatValue,
                            Is.EqualTo(0.0025f).Within(FloatTolerance));
                        UnityEngine.Object visual =
                            definition
                                .FindPropertyRelative("visualPrefab")
                                .objectReferenceValue;
                        Assert.That(visual, Is.Not.Null);
                        Assert.That(
                            AssetDatabase.GetAssetPath(visual),
                            Is.EqualTo(SniperProjectilePath));
                    }

                    Assert.That(sniperDefinitions, Is.EqualTo(1));
                });
        }

        [Test]
        public void WeaponAimRayCannotBypassTheProjectileSphereSweep()
        {
            string projectRoot =
                Directory.GetParent(Application.dataPath).FullName;
            string controllerPath = Path.Combine(
                projectRoot,
                "Assets",
                "ImpactLab",
                "Runtime",
                "Weapons",
                "WeaponController.cs");
            string poolPath = Path.Combine(
                projectRoot,
                "Assets",
                "ImpactLab",
                "Runtime",
                "Projectiles",
                "ProjectilePool.cs");
            string controllerSource = File.ReadAllText(controllerPath);
            string poolSource = File.ReadAllText(poolPath);

            Assert.That(
                CountOccurrences(
                    controllerSource,
                    "physicsScene.Raycast("),
                Is.EqualTo(1),
                "WeaponController may own exactly one camera aim ray.");
            string aimQuery = ExtractSection(
                controllerSource,
                "private bool TryFindNearestValidHit(",
                "private bool CanProcessGameplayCommand()");
            Assert.That(
                aimQuery,
                Does.Contain("physicsScene.Raycast("));
            Assert.That(controllerSource, Does.Not.Contain("SphereCast("));
            Assert.That(controllerSource, Does.Not.Contain("ReceiveImpact("));
            Assert.That(
                controllerSource,
                Does.Not.Contain("ImpactData.TryCreate"));
            Assert.That(
                controllerSource,
                Does.Contain("projectilePool.TrySpawn("));

            Assert.That(
                CountOccurrences(poolSource, "physicsScene.SphereCast("),
                Is.EqualTo(1));
            Assert.That(poolSource, Does.Not.Contain("physicsScene.Raycast("));
            Assert.That(
                poolSource,
                Does.Contain("definition.PhysicalRadiusMeters"));
            Assert.That(
                poolSource,
                Does.Contain("FindImpactReceiver(nearestHit.collider)"));
        }

        private static void AssertFloat(float expected, float actual)
        {
            Assert.That(
                actual,
                Is.EqualTo(expected).Within(FloatTolerance));
        }

        private static List<Transform> FindNamedDescendants(
            Transform root,
            string name)
        {
            Transform[] transforms =
                root.GetComponentsInChildren<Transform>(includeInactive: true);
            var matches = new List<Transform>();
            for (int index = 0; index < transforms.Length; index++)
            {
                if (string.Equals(
                        transforms[index].name,
                        name,
                        StringComparison.Ordinal))
                {
                    matches.Add(transforms[index]);
                }
            }

            return matches;
        }

        private static Transform RequireSingleNamedDescendant(
            Transform root,
            string name)
        {
            List<Transform> matches = FindNamedDescendants(root, name);
            Assert.That(
                matches,
                Has.Count.EqualTo(1),
                root.name + " requires exactly one " + name + ".");
            return matches[0];
        }

        private static GameObject RequireSingleRoot(
            Scene scene,
            string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            GameObject match = null;
            int count = 0;
            for (int index = 0; index < roots.Length; index++)
            {
                if (!string.Equals(
                        roots[index].name,
                        name,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                count++;
                match = roots[index];
            }

            Assert.That(
                count,
                Is.EqualTo(1),
                scene.path + " requires exactly one root named " + name + ".");
            return match;
        }

        private static Transform RequireDirectChild(
            Transform parent,
            string name)
        {
            Transform match = null;
            int count = 0;
            for (int index = 0; index < parent.childCount; index++)
            {
                Transform child = parent.GetChild(index);
                if (!string.Equals(
                        child.name,
                        name,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                count++;
                match = child;
            }

            Assert.That(
                count,
                Is.EqualTo(1),
                parent.name + " requires exactly one direct child " + name + ".");
            return match;
        }

        private static bool ContainsPrefabInstanceFromPath(
            Transform root,
            string expectedPath)
        {
            Transform[] transforms =
                root.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int index = 0; index < transforms.Length; index++)
            {
                string path =
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(
                        transforms[index].gameObject);
                if (string.Equals(
                        path,
                        expectedPath,
                        StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static float HorizontalDistance(Vector3 first, Vector3 second)
        {
            return Vector2.Distance(
                new Vector2(first.x, first.z),
                new Vector2(second.x, second.z));
        }

        private static Vector3 Abs(Vector3 value)
        {
            return new Vector3(
                Mathf.Abs(value.x),
                Mathf.Abs(value.y),
                Mathf.Abs(value.z));
        }

        private static T[] GetSceneComponents<T>(Scene scene)
            where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            var components = new List<T>();
            for (int index = 0; index < roots.Length; index++)
            {
                components.AddRange(
                    roots[index].GetComponentsInChildren<T>(
                        includeInactive: true));
            }

            return components.ToArray();
        }

        private static void InspectScene(
            string scenePath,
            Action<Scene> inspection)
        {
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool openedForInspection = !scene.IsValid() || !scene.isLoaded;
            Scene previousActive = SceneManager.GetActiveScene();
            if (openedForInspection)
            {
                scene = EditorSceneManager.OpenScene(
                    scenePath,
                    OpenSceneMode.Additive);
            }

            try
            {
                Assert.That(scene.IsValid(), Is.True, scenePath);
                Assert.That(scene.isLoaded, Is.True, scenePath);
                inspection(scene);
            }
            finally
            {
                if (openedForInspection)
                {
                    if (previousActive.IsValid() && previousActive.isLoaded)
                    {
                        SceneManager.SetActiveScene(previousActive);
                    }

                    EditorSceneManager.CloseScene(scene, removeScene: true);
                }
            }
        }

        private static int CountOccurrences(string source, string token)
        {
            int count = 0;
            int position = 0;
            while (position < source.Length)
            {
                int match = source.IndexOf(
                    token,
                    position,
                    StringComparison.Ordinal);
                if (match < 0)
                {
                    break;
                }

                count++;
                position = match + token.Length;
            }

            return count;
        }

        private static string ExtractSection(
            string source,
            string startToken,
            string endToken)
        {
            int start = source.IndexOf(
                startToken,
                StringComparison.Ordinal);
            int end = source.IndexOf(
                endToken,
                start,
                StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0));
            Assert.That(end, Is.GreaterThan(start));
            return source.Substring(start, end - start);
        }
    }
}
