using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor
{
    /// <summary>
    /// Preservation-safe Stage 13 authoring pass for the isolated PerformanceLab collision rig.
    /// It creates only scene overrides and never applies or unpacks the production target prefab.
    /// </summary>
    public static class ImpactLabStage13CollisionSetup
    {
        private const string ScenePath = "Assets/ImpactLab/Scenes/PerformanceLab.unity";
        private const string TargetPrefabPath =
            "Assets/ImpactLab/Prefabs/Targets/TGT_CorrugatedSteelDoor_Candidate.prefab";
        private const string RamMaterialPath =
            "Assets/ImpactLab/Art/FirstParty/Materials/Stage6Candidates/MAT_WPN_SafetyAccent.mat";
        private const string RamShaftMaterialPath =
            "Assets/ImpactLab/Art/FirstParty/Materials/Stage6Candidates/MAT_WPN_Gunmetal.mat";

        private const string DemoRootName = "Stage13 Collision Ram Demo";
        private const string RamStartName = "Ram Start";
        private const string RamName = "Heavy Ram";
        private const string RamShaftName = "Ram Shaft";
        private const string TargetName = "TGT_CorrugatedSteelDoor_Candidate";
        private const string LightName = "Demo Key Light";

        private const uint SourceId = 13001u;
        // The production T03 prefab keeps ID 3001. Stage 20 assigns deterministic,
        // globally unique scene IDs to PerformanceLab instances; T03 is the first
        // external target in that ordering and therefore uses this scene override.
        private const uint TargetId = 21000u;
        private const float RamMassKilograms = 80f;
        private const float LaunchSpeedMetersPerSecond = 7f;
        private const float MinimumImpulseNewtonSeconds = 25f;
        private const float MinimumClosingSpeedMetersPerSecond = 2f;
        private const float RequestedRadiusMeters = 0.36f;
        private const float CooldownSeconds = 0.35f;
        private const int CooldownCapacity = 8;

        private static readonly Vector3 RamStartPosition = new Vector3(0f, 1.15f, -1f);
        private static readonly Vector3 RamScale = new Vector3(0.6f, 0.6f, 0.8f);
        private static readonly Vector3 RamShaftLocalPosition = new Vector3(0f, 0f, -1.1f);
        private static readonly Quaternion RamShaftLocalRotation = Quaternion.Euler(90f, 0f, 0f);
        private static readonly Vector3 RamShaftLocalScale = new Vector3(0.3f, 0.9f, 0.3f);
        private static readonly Vector3 TargetPosition = new Vector3(0f, 0f, 2f);
        private static readonly Vector3 LightPosition = new Vector3(0f, 3f, -2f);
        private static readonly Quaternion LightRotation = Quaternion.Euler(35f, -30f, 0f);
        private static readonly Vector3 CameraPosition = new Vector3(2.8f, 1.8f, -4.5f);
        private static readonly Vector3 CameraLookAt = new Vector3(0f, 1.1f, 0.9f);
        private static readonly Quaternion CameraRotation = Quaternion.LookRotation(
            CameraLookAt - CameraPosition,
            Vector3.up);
        private static readonly Color CameraBackground = new Color(0.025f, 0.035f, 0.055f, 1f);

        [MenuItem("Tools/Impact Lab/Stage 13/Build Collision Ram Demo")]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string signature = ExecuteWithSceneRestore(useUndo: true);
            Debug.Log("[ImpactLab] Stage 13 collision ram demo validated twice. SIGNATURE=" + signature);
        }

        /// <summary>Command-line entry point used with -executeMethod.</summary>
        public static void RunBatch()
        {
            try
            {
                string signature = ExecuteWithSceneRestore(useUndo: false);
                Debug.Log(
                    "[ImpactLab] Stage 13 collision ram demo validated twice. SIGNATURE=" +
                    signature);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                    return;
                }

                throw;
            }
        }

        /// <summary>Renders the authored PerformanceLab camera for batch visual evidence.</summary>
        public static void CapturePreviewBatch()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                const string outputPath =
                    "work/stage13/visual/performance_lab_stage13.png";
                _ = ImpactLabPathGuard.ProjectRoot;
                ImpactLabPathGuard.EnsureParentDirectory(outputPath);
                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                ValidateScene(
                    scene,
                    LoadRequiredAsset<GameObject>(TargetPrefabPath),
                    LoadRequiredAsset<Material>(RamMaterialPath),
                    LoadRequiredAsset<Material>(RamShaftMaterialPath));
                Camera sceneCamera = FindPrimarySceneCamera(scene, FindManagedRoot(scene));
                RenderScenePreview(sceneCamera, outputPath);
                Debug.Log(
                    "[ImpactLab] Stage 13 PerformanceLab preview rendered: " +
                    ImpactLabPathGuard.ResolveProjectRelativePath(outputPath));
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                    return;
                }

                throw;
            }
            finally
            {
                if (previousSetup != null && previousSetup.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                }
            }
        }

        /// <summary>Test entry that performs the same two-pass setup without exiting batchmode.</summary>
        public static string RunForTests()
        {
            return ExecuteWithSceneRestore(useUndo: false);
        }

        private static string ExecuteWithSceneRestore(bool useUndo)
        {
            _ = ImpactLabPathGuard.ProjectRoot;
            ImpactLabPathGuard.ResolveProjectRelativePath(ScenePath);
            ImpactLabPathGuard.ResolveProjectRelativePath(TargetPrefabPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(RamMaterialPath);
            ImpactLabPathGuard.ResolveProjectRelativePath(RamShaftMaterialPath);

            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                return BuildValidateAndVerify(useUndo);
            }
            finally
            {
                if (previousSetup != null && previousSetup.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                }
            }
        }

        private static string BuildValidateAndVerify(bool useUndo)
        {
            GameObject targetPrefab = LoadRequiredAsset<GameObject>(TargetPrefabPath);
            Material ramMaterial = LoadRequiredAsset<Material>(RamMaterialPath);
            Material ramShaftMaterial = LoadRequiredAsset<Material>(RamShaftMaterialPath);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            bool firstPassModified = false;
            EnsureFixture(
                scene,
                targetPrefab,
                ramMaterial,
                ramShaftMaterial,
                useUndo,
                ref firstPassModified);
            ValidateScene(scene, targetPrefab, ramMaterial, ramShaftMaterial);
            if (firstPassModified)
            {
                EditorSceneManager.MarkSceneDirty(scene);
            }

            SaveSceneChecked(scene);

            // Reopen the serialized result so the idempotence check covers real Unity persistence,
            // not only the in-memory objects created during the first pass.
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Fixture persisted = ValidateScene(scene, targetPrefab, ramMaterial, ramShaftMaterial);
            string firstSignature = BuildSignature(persisted);

            bool secondPassModified = false;
            EnsureFixture(
                scene,
                targetPrefab,
                ramMaterial,
                ramShaftMaterial,
                useUndo: false,
                ref secondPassModified);
            Fixture verified = ValidateScene(scene, targetPrefab, ramMaterial, ramShaftMaterial);
            string secondSignature = BuildSignature(verified);
            if (secondPassModified)
            {
                throw new InvalidOperationException(
                    "Stage 13 collision setup changed its already persisted fixture on pass two.");
            }

            if (!string.Equals(firstSignature, secondSignature, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Stage 13 collision fixture signature changed between idempotent passes: " +
                    firstSignature + " != " + secondSignature);
            }

            SaveSceneChecked(scene);
            return secondSignature;
        }

        private static void EnsureFixture(
            Scene scene,
            GameObject targetPrefab,
            Material ramMaterial,
            Material ramShaftMaterial,
            bool useUndo,
            ref bool modified)
        {
            Transform managedRoot = FindManagedRoot(scene);
            Camera sceneCamera = FindPrimarySceneCamera(scene, managedRoot);
            if (sceneCamera.GetComponentInParent<FirstPersonPlayerController>() == null)
            {
                ConfigureDemoCamera(sceneCamera, useUndo, ref modified);
            }

            CollisionRamDemoController controller = FindSingleSceneComponent<CollisionRamDemoController>(
                scene,
                allowMissing: true);

            GameObject demoRoot;
            if (controller != null)
            {
                demoRoot = controller.gameObject;
                if (demoRoot.transform.parent != managedRoot)
                {
                    throw new InvalidOperationException(
                        "Existing CollisionRamDemoController is outside the PerformanceLab managed root.");
                }

                GameObject namedRoot = FindUniqueDirectChild(managedRoot, DemoRootName);
                if (namedRoot != null && namedRoot != demoRoot)
                {
                    throw new InvalidOperationException(
                        "PerformanceLab contains a second object named '" + DemoRootName + "'.");
                }
            }
            else
            {
                demoRoot = FindUniqueDirectChild(managedRoot, DemoRootName) ??
                           CreateEmptySceneObject(scene, DemoRootName, managedRoot, useUndo);
                if (demoRoot.transform.parent != managedRoot)
                {
                    throw new InvalidOperationException("Collision demo root is not a direct managed child.");
                }

                controller = EnsureSingleComponent<CollisionRamDemoController>(
                    demoRoot,
                    useUndo,
                    ref modified);
                modified = true;
            }

            EnsureName(demoRoot, DemoRootName, useUndo, ref modified);
            EnsureIdentityTransform(demoRoot.transform, useUndo, ref modified);
            EnsureActive(demoRoot, useUndo, ref modified);
            EnsureNotStatic(demoRoot, useUndo, ref modified);
            EnsureEnabled(controller, useUndo, ref modified);

            GameObject ramStartObject = FindUniqueDirectChild(demoRoot.transform, RamStartName) ??
                                        CreateEmptySceneObject(
                                            scene,
                                            RamStartName,
                                            demoRoot.transform,
                                            useUndo);
            if (ramStartObject.transform.parent != demoRoot.transform)
            {
                throw new InvalidOperationException("Ram Start must be a direct demo child.");
            }

            EnsureTransform(
                ramStartObject.transform,
                RamStartPosition,
                Quaternion.identity,
                Vector3.one,
                useUndo,
                ref modified);
            EnsureActive(ramStartObject, useUndo, ref modified);
            EnsureNotStatic(ramStartObject, useUndo, ref modified);

            GameObject ram = FindUniqueDirectChild(demoRoot.transform, RamName);
            if (ram == null)
            {
                ram = CreatePrimitiveSceneObject(
                    scene,
                    PrimitiveType.Cube,
                    RamName,
                    demoRoot.transform,
                    useUndo);
                modified = true;
            }

            EnsureTransform(
                ram.transform,
                RamStartPosition,
                Quaternion.identity,
                RamScale,
                useUndo,
                ref modified);
            EnsureActive(ram, useUndo, ref modified);
            EnsureNotStatic(ram, useUndo, ref modified);

            MeshFilter ramFilter = EnsureSingleComponent<MeshFilter>(ram, useUndo, ref modified);
            MeshRenderer ramRenderer = EnsureSingleComponent<MeshRenderer>(ram, useUndo, ref modified);
            BoxCollider ramCollider = EnsureSingleComponent<BoxCollider>(ram, useUndo, ref modified);
            Rigidbody ramBody = EnsureSingleComponent<Rigidbody>(ram, useUndo, ref modified);
            CollisionImpactEmitter emitter = EnsureSingleComponent<CollisionImpactEmitter>(
                ram,
                useUndo,
                ref modified);

            ConfigureRamVisual(ramFilter, ramRenderer, ramMaterial, useUndo, ref modified);
            ConfigureRamCollider(ramCollider, useUndo, ref modified);
            ConfigureRamBody(ramBody, useUndo, ref modified);
            ConfigureEmitter(emitter, useUndo, ref modified);
            EnsureEnabled(ramRenderer, useUndo, ref modified);
            EnsureEnabled(ramCollider, useUndo, ref modified);
            EnsureEnabled(emitter, useUndo, ref modified);

            GameObject ramShaft = FindUniqueDirectChild(ram.transform, RamShaftName);
            if (ramShaft == null)
            {
                ramShaft = CreatePrimitiveSceneObject(
                    scene,
                    PrimitiveType.Cylinder,
                    RamShaftName,
                    ram.transform,
                    useUndo);
                Collider generatedCollider = ramShaft.GetComponent<Collider>();
                if (generatedCollider != null)
                {
                    DestroyOwnedObject(generatedCollider, useUndo);
                }

                modified = true;
            }

            EnsureTransform(
                ramShaft.transform,
                RamShaftLocalPosition,
                RamShaftLocalRotation,
                RamShaftLocalScale,
                useUndo,
                ref modified);
            EnsureActive(ramShaft, useUndo, ref modified);
            EnsureNotStatic(ramShaft, useUndo, ref modified);
            MeshFilter shaftFilter = EnsureSingleComponent<MeshFilter>(
                ramShaft,
                useUndo,
                ref modified);
            MeshRenderer shaftRenderer = EnsureSingleComponent<MeshRenderer>(
                ramShaft,
                useUndo,
                ref modified);
            ConfigureRamShaft(
                shaftFilter,
                shaftRenderer,
                ramShaftMaterial,
                useUndo,
                ref modified);
            EnsureEnabled(shaftRenderer, useUndo, ref modified);

            GameObject target = FindOrCreateTarget(
                scene,
                demoRoot.transform,
                targetPrefab,
                useUndo,
                ref modified);
            EnsureName(target, TargetName, useUndo, ref modified);
            EnsureTransform(
                target.transform,
                TargetPosition,
                Quaternion.identity,
                Vector3.one,
                useUndo,
                ref modified);
            EnsureActive(target, useUndo, ref modified);

            DeformableMesh[] deformables = target.GetComponentsInChildren<DeformableMesh>(true);
            if (deformables.Length != 1)
            {
                throw new InvalidOperationException(
                    "Stage 13 T03 target must expose exactly one DeformableMesh; found " +
                    deformables.Length + ".");
            }

            DeformationCollisionReceiver receiver = EnsureSingleComponent<DeformationCollisionReceiver>(
                target,
                useUndo,
                ref modified);
            ConfigureReceiver(receiver, deformables[0], useUndo, ref modified);
            EnsureEnabled(receiver, useUndo, ref modified);

            GameObject lightObject = FindUniqueDirectChild(demoRoot.transform, LightName) ??
                                     CreateEmptySceneObject(
                                         scene,
                                         LightName,
                                         demoRoot.transform,
                                         useUndo);
            EnsureTransform(
                lightObject.transform,
                LightPosition,
                LightRotation,
                Vector3.one,
                useUndo,
                ref modified);
            EnsureActive(lightObject, useUndo, ref modified);
            EnsureNotStatic(lightObject, useUndo, ref modified);
            Light keyLight = EnsureSingleComponent<Light>(lightObject, useUndo, ref modified);
            ConfigureLight(keyLight, useUndo, ref modified);

            ConfigureController(
                controller,
                ramBody,
                emitter,
                receiver,
                deformables[0],
                ramStartObject.transform,
                useUndo,
                ref modified);
        }

        private static Fixture ValidateScene(
            Scene scene,
            GameObject targetPrefab,
            Material ramMaterial,
            Material ramShaftMaterial)
        {
            Transform managedRoot = FindManagedRoot(scene);
            Camera sceneCamera = FindPrimarySceneCamera(scene, managedRoot);
            FirstPersonPlayerController player =
                sceneCamera.GetComponentInParent<FirstPersonPlayerController>();
            if (player == null)
            {
                ValidateTransform(
                    sceneCamera.transform,
                    CameraPosition,
                    CameraRotation,
                    Vector3.one,
                    "PerformanceLab Camera");
                Require(sceneCamera.enabled &&
                        sceneCamera.clearFlags == CameraClearFlags.SolidColor &&
                        Approximately(sceneCamera.backgroundColor, CameraBackground) &&
                        Approximately(sceneCamera.fieldOfView, 45f) &&
                        Approximately(sceneCamera.nearClipPlane, 0.05f) &&
                        Approximately(sceneCamera.farClipPlane, 100f),
                    "PerformanceLab camera framing contract failed.");
            }
            else
            {
                FirstPersonCameraRig cameraRig = player.GetComponent<FirstPersonCameraRig>();
                Require(cameraRig != null &&
                        cameraRig.WorldCamera == sceneCamera &&
                        cameraRig.WeaponCamera != null &&
                        sceneCamera.enabled &&
                        cameraRig.WeaponCamera.enabled,
                    "PerformanceLab Stage 15 player camera stack is incomplete.");
            }

            CollisionRamDemoController controller = FindSingleSceneComponent<CollisionRamDemoController>(
                scene,
                allowMissing: false);
            GameObject demoRoot = controller.gameObject;
            Require(demoRoot.name == DemoRootName, "Collision demo root has an unexpected name.");
            Require(demoRoot.transform.parent == managedRoot, "Collision demo is outside managed root.");
            Require(demoRoot.activeSelf && controller.enabled, "Collision demo/controller is disabled.");
            Require(demoRoot.transform.childCount == 4, "Collision demo must have exactly four children.");
            Require(demoRoot.GetComponents<Component>().Length == 2,
                "Collision demo root must contain only Transform and CollisionRamDemoController.");
            ValidateTransform(demoRoot.transform, Vector3.zero, Quaternion.identity, Vector3.one, DemoRootName);

            GameObject ramStartObject = RequireDirectChild(demoRoot.transform, RamStartName);
            GameObject ram = RequireDirectChild(demoRoot.transform, RamName);
            GameObject target = RequireDirectChild(demoRoot.transform, TargetName);
            GameObject lightObject = RequireDirectChild(demoRoot.transform, LightName);

            Require(ramStartObject.GetComponents<Component>().Length == 1,
                "Ram Start may contain only Transform.");
            ValidateTransform(
                ramStartObject.transform,
                RamStartPosition,
                Quaternion.identity,
                Vector3.one,
                RamStartName);

            MeshFilter ramFilter = RequireSingleComponent<MeshFilter>(ram);
            MeshRenderer ramRenderer = RequireSingleComponent<MeshRenderer>(ram);
            BoxCollider ramCollider = RequireSingleComponent<BoxCollider>(ram);
            Rigidbody ramBody = RequireSingleComponent<Rigidbody>(ram);
            CollisionImpactEmitter emitter = RequireSingleComponent<CollisionImpactEmitter>(ram);
            Require(ram.GetComponents<Component>().Length == 6,
                "Heavy Ram must contain only Transform, visual, BoxCollider, Rigidbody and emitter.");
            Require(ram.transform.childCount == 1,
                "Heavy Ram must contain exactly one visual-only shaft child.");
            ValidateTransform(
                ram.transform,
                RamStartPosition,
                Quaternion.identity,
                RamScale,
                RamName);
            Require(ramFilter.sharedMesh != null, "Heavy Ram has no cube Mesh.");
            Require(ramRenderer.enabled && ramRenderer.sharedMaterial == ramMaterial,
                "Heavy Ram material/renderer contract failed.");
            Require(ramCollider.enabled && !ramCollider.isTrigger &&
                    Approximately(ramCollider.center, Vector3.zero) &&
                    Approximately(ramCollider.size, Vector3.one),
                "Heavy Ram BoxCollider contract failed.");
            Require(Approximately(ramBody.mass, RamMassKilograms) && !ramBody.useGravity &&
                    ramBody.isKinematic && ramBody.detectCollisions &&
                    ramBody.constraints == RigidbodyConstraints.FreezeRotation &&
                    ramBody.interpolation == RigidbodyInterpolation.Interpolate &&
                    ramBody.collisionDetectionMode == CollisionDetectionMode.ContinuousSpeculative,
                "Heavy Ram Rigidbody contract failed.");
            Require(emitter.enabled && emitter.StableSourceId == SourceId &&
                    Approximately(emitter.MinimumImpulseNewtonSeconds, MinimumImpulseNewtonSeconds) &&
                    Approximately(
                        emitter.MinimumClosingSpeedMetersPerSecond,
                        MinimumClosingSpeedMetersPerSecond) &&
                    Approximately(emitter.RequestedRadiusMeters, RequestedRadiusMeters) &&
                    Approximately(emitter.PerReceiverCooldownSeconds, CooldownSeconds) &&
                    emitter.CooldownTargetCapacity == CooldownCapacity,
                "CollisionImpactEmitter defaults do not match the Stage 13 fixture contract.");

            GameObject ramShaft = RequireDirectChild(ram.transform, RamShaftName);
            MeshFilter shaftFilter = RequireSingleComponent<MeshFilter>(ramShaft);
            MeshRenderer shaftRenderer = RequireSingleComponent<MeshRenderer>(ramShaft);
            Require(ramShaft.GetComponents<Component>().Length == 3 &&
                    ramShaft.GetComponentsInChildren<Collider>(true).Length == 0 &&
                    ramShaft.GetComponentsInChildren<Rigidbody>(true).Length == 0,
                "Ram Shaft must remain visual-only without physics components.");
            ValidateTransform(
                ramShaft.transform,
                RamShaftLocalPosition,
                RamShaftLocalRotation,
                RamShaftLocalScale,
                RamShaftName);
            Require(shaftFilter.sharedMesh != null && shaftRenderer.enabled &&
                    shaftRenderer.sharedMaterial == ramShaftMaterial,
                "Ram Shaft mesh/material contract failed.");

            Require(PrefabUtility.GetNearestPrefabInstanceRoot(target) == target,
                "T03 must remain a connected nested prefab instance root.");
            Require(PrefabUtility.GetPrefabInstanceStatus(target) == PrefabInstanceStatus.Connected,
                "T03 prefab instance is not connected.");
            Require(string.Equals(
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(target),
                    TargetPrefabPath,
                    StringComparison.Ordinal),
                "Collision demo references an unexpected target prefab.");
            Require(target.transform.parent == demoRoot.transform,
                "T03 target must be a direct demo child.");
            ValidateTransform(
                target.transform,
                TargetPosition,
                Quaternion.identity,
                Vector3.one,
                TargetName);

            DeformationCollisionReceiver receiver = RequireSingleComponent<DeformationCollisionReceiver>(
                target);
            DeformableMesh[] deformables = target.GetComponentsInChildren<DeformableMesh>(true);
            Require(deformables.Length == 1, "T03 must contain exactly one DeformableMesh.");
            DeformableMesh deformable = deformables[0];
            Require(deformable.StableTargetId == TargetId && deformable.DeformationProfile != null,
                "T03 deformable binding/profile was changed.");
            Require(receiver.enabled && receiver.ReceiverBehaviour == deformable &&
                    receiver.TryInitialize() && receiver.IsInitialized,
                "DeformationCollisionReceiver is not bound to the T03 deformable shell.");
            Require(PrefabUtility.GetCorrespondingObjectFromSource(receiver) == null,
                "Collision receiver must remain a scene-only added component override.");

            Require(target.GetComponentsInChildren<Rigidbody>(true).Length == 0,
                "Stage 13 must not add a Rigidbody to the static target.");
            Require(target.GetComponentsInChildren<MeshCollider>(true).Length == 0,
                "Stage 13 must not add a MeshCollider to the target.");
            Transform collisionProxy = target.transform.Find("CollisionProxy");
            Require(collisionProxy != null && collisionProxy.parent == target.transform,
                "T03 CollisionProxy hierarchy is missing.");
            Collider[] targetColliders = target.GetComponentsInChildren<Collider>(true);
            Require(targetColliders.Length == 5, "T03 must retain its five authored proxy colliders.");
            for (int index = 0; index < targetColliders.Length; index++)
            {
                Collider collider = targetColliders[index];
                bool primitive = collider is BoxCollider || collider is SphereCollider ||
                                 collider is CapsuleCollider;
                Require(primitive && collider.transform.IsChildOf(collisionProxy),
                    "All T03 colliders must remain primitive children of CollisionProxy.");
            }

            Require(targetPrefab.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                    targetPrefab.GetComponentsInChildren<MeshCollider>(true).Length == 0 &&
                    targetPrefab.GetComponentsInChildren<DeformationCollisionReceiver>(true).Length == 0,
                "Production T03 prefab asset was unexpectedly modified by Stage 13.");

            Light keyLight = RequireSingleComponent<Light>(lightObject);
            Require(lightObject.GetComponents<Component>().Length == 2,
                "Demo Key Light may contain only Transform and Light.");
            ValidateTransform(
                lightObject.transform,
                LightPosition,
                LightRotation,
                Vector3.one,
                LightName);
            Require(keyLight.enabled && keyLight.type == LightType.Directional &&
                    Approximately(keyLight.intensity, 1.1f) &&
                    keyLight.shadows == LightShadows.Soft,
                "Demo Key Light contract failed.");

            Require(controller.RamBody == ramBody && controller.ImpactEmitter == emitter &&
                    controller.TargetReceiver == receiver &&
                    controller.DeformableTarget == deformable &&
                    controller.RamStart == ramStartObject.transform,
                "CollisionRamDemoController references are incomplete or foreign.");
            Require(Approximately(controller.RamMassKilograms, RamMassKilograms) &&
                    Approximately(
                        controller.LaunchSpeedMetersPerSecond,
                        LaunchSpeedMetersPerSecond) &&
                    !controller.AutoLaunch,
                "CollisionRamDemoController defaults are invalid; autoLaunch must remain false.");

            Require(demoRoot.GetComponentsInChildren<Rigidbody>(true).Length == 1 &&
                    demoRoot.GetComponentsInChildren<Collider>(true).Length == 6,
                "The managed demo subtree contains unexpected physics components.");
            Require(
                GetComponentsInScene<CollisionImpactEmitter>(scene).Count == 1 &&
                demoRoot.GetComponentsInChildren<CollisionImpactEmitter>(true).Length ==
                    1 &&
                demoRoot.GetComponentsInChildren<DeformationCollisionReceiver>(true)
                    .Length == 1,
                "PerformanceLab must contain exactly one managed Stage 13 emitter/receiver pair.");

            ValidateControllerPanel(controller);
            return new Fixture(
                demoRoot,
                controller,
                ramStartObject.transform,
                ram,
                ramBody,
                ramCollider,
                emitter,
                target,
                receiver,
                deformable,
                keyLight,
                targetColliders);
        }

        private static string BuildSignature(Fixture fixture)
        {
            var builder = new StringBuilder(2048);
            AppendTransform(builder, fixture.DemoRoot.transform);
            AppendTransform(builder, fixture.RamStart);
            AppendTransform(builder, fixture.Ram.transform);
            AppendTransform(
                builder,
                RequireDirectChild(fixture.Ram.transform, RamShaftName).transform);
            AppendTransform(builder, fixture.Target.transform);
            AppendTransform(builder, fixture.KeyLight.transform);
            builder.Append("|targetPrefab=").Append(
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(fixture.Target));
            builder.Append("|targetId=").Append(fixture.Deformable.StableTargetId);
            builder.Append("|receiver=").Append(GetHierarchyPath(
                fixture.DemoRoot.transform,
                fixture.Receiver.transform));
            builder.Append("|body=")
                .Append(Float(fixture.RamBody.mass)).Append(',')
                .Append(fixture.RamBody.useGravity).Append(',')
                .Append(fixture.RamBody.isKinematic).Append(',')
                .Append((int)fixture.RamBody.constraints).Append(',')
                .Append((int)fixture.RamBody.collisionDetectionMode);
            builder.Append("|box=");
            AppendVector(builder, fixture.RamCollider.center);
            AppendVector(builder, fixture.RamCollider.size);
            builder.Append("|emitter=")
                .Append(fixture.Emitter.StableSourceId).Append(',')
                .Append(Float(fixture.Emitter.MinimumImpulseNewtonSeconds)).Append(',')
                .Append(Float(fixture.Emitter.MinimumClosingSpeedMetersPerSecond)).Append(',')
                .Append(Float(fixture.Emitter.RequestedRadiusMeters)).Append(',')
                .Append(Float(fixture.Emitter.PerReceiverCooldownSeconds)).Append(',')
                .Append(fixture.Emitter.CooldownTargetCapacity);
            builder.Append("|controller=")
                .Append(Float(fixture.Controller.RamMassKilograms)).Append(',')
                .Append(Float(fixture.Controller.LaunchSpeedMetersPerSecond)).Append(',')
                .Append(fixture.Controller.AutoLaunch);

            var colliderSignatures = new List<string>(fixture.TargetColliders.Length);
            for (int index = 0; index < fixture.TargetColliders.Length; index++)
            {
                Collider collider = fixture.TargetColliders[index];
                var colliderBuilder = new StringBuilder(160);
                colliderBuilder.Append(GetHierarchyPath(fixture.Target.transform, collider.transform))
                    .Append('|').Append(collider.GetType().FullName)
                    .Append('|').Append(collider.enabled)
                    .Append('|').Append(collider.isTrigger);
                if (collider is BoxCollider box)
                {
                    AppendVector(colliderBuilder, box.center);
                    AppendVector(colliderBuilder, box.size);
                }

                colliderSignatures.Add(colliderBuilder.ToString());
            }

            colliderSignatures.Sort(StringComparer.Ordinal);
            for (int index = 0; index < colliderSignatures.Count; index++)
            {
                builder.Append("|proxy=").Append(colliderSignatures[index]);
            }

            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString()));
                var hex = new StringBuilder(hash.Length * 2);
                for (int index = 0; index < hash.Length; index++)
                {
                    hex.Append(hash[index].ToString("X2", CultureInfo.InvariantCulture));
                }

                return hex.ToString();
            }
        }

        private static void RenderScenePreview(Camera camera, string outputPath)
        {
            const int width = 1600;
            const int height = 900;
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture renderTexture = null;
            Texture2D readback = null;
            try
            {
                renderTexture = new RenderTexture(
                    width,
                    height,
                    24,
                    RenderTextureFormat.ARGB32)
                {
                    antiAliasing = 4,
                    name = "ImpactLab_Stage13_PerformanceLab_Preview"
                };
                renderTexture.Create();
                camera.targetTexture = renderTexture;
                camera.Render();
                RenderTexture.active = renderTexture;
                readback = new Texture2D(width, height, TextureFormat.RGB24, false, true);
                readback.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                readback.Apply(false, false);

                byte[] png = readback.EncodeToPNG();
                if (png == null || png.Length < 4096)
                {
                    throw new InvalidOperationException(
                        "PerformanceLab preview is unexpectedly empty.");
                }

                string absolutePath =
                    ImpactLabPathGuard.ResolveProjectRelativePath(outputPath);
                File.WriteAllBytes(absolutePath, png);
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                if (readback != null)
                {
                    UnityEngine.Object.DestroyImmediate(readback);
                }

                if (renderTexture != null)
                {
                    renderTexture.Release();
                    UnityEngine.Object.DestroyImmediate(renderTexture);
                }
            }
        }

        private static void ConfigureEmitter(
            CollisionImpactEmitter emitter,
            bool useUndo,
            ref bool modified)
        {
            var serialized = new SerializedObject(emitter);
            SerializedProperty source = RequireProperty(serialized, "stableSourceId");
            SerializedProperty impulse = RequireProperty(serialized, "minimumImpulseNewtonSeconds");
            SerializedProperty speed = RequireProperty(serialized, "minimumClosingSpeedMetersPerSecond");
            SerializedProperty radius = RequireProperty(serialized, "requestedRadiusMeters");
            SerializedProperty cooldown = RequireProperty(serialized, "perReceiverCooldownSeconds");
            SerializedProperty capacity = RequireProperty(serialized, "cooldownTargetCapacity");
            bool changed = source.longValue != SourceId ||
                           !Approximately(impulse.floatValue, MinimumImpulseNewtonSeconds) ||
                           !Approximately(speed.floatValue, MinimumClosingSpeedMetersPerSecond) ||
                           !Approximately(radius.floatValue, RequestedRadiusMeters) ||
                           !Approximately(cooldown.floatValue, CooldownSeconds) ||
                           capacity.intValue != CooldownCapacity;
            if (!changed)
            {
                return;
            }

            RecordObject(emitter, useUndo, "Configure Stage 13 collision emitter");
            source.longValue = SourceId;
            impulse.floatValue = MinimumImpulseNewtonSeconds;
            speed.floatValue = MinimumClosingSpeedMetersPerSecond;
            radius.floatValue = RequestedRadiusMeters;
            cooldown.floatValue = CooldownSeconds;
            capacity.intValue = CooldownCapacity;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(emitter);
            modified = true;
        }

        private static void ConfigureReceiver(
            DeformationCollisionReceiver receiver,
            DeformableMesh deformable,
            bool useUndo,
            ref bool modified)
        {
            var serialized = new SerializedObject(receiver);
            SerializedProperty target = RequireProperty(serialized, "receiverBehaviour");
            if (target.objectReferenceValue == deformable)
            {
                return;
            }

            RecordObject(receiver, useUndo, "Bind Stage 13 deformation receiver");
            target.objectReferenceValue = deformable;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(receiver);
            modified = true;
        }

        private static void ConfigureController(
            CollisionRamDemoController controller,
            Rigidbody body,
            CollisionImpactEmitter emitter,
            DeformationCollisionReceiver receiver,
            DeformableMesh deformable,
            Transform ramStart,
            bool useUndo,
            ref bool modified)
        {
            var serialized = new SerializedObject(controller);
            SerializedProperty bodyProperty = RequireProperty(serialized, "ramBody");
            SerializedProperty emitterProperty = RequireProperty(serialized, "impactEmitter");
            SerializedProperty receiverProperty = RequireProperty(serialized, "targetReceiver");
            SerializedProperty deformableProperty = RequireProperty(serialized, "deformableTarget");
            SerializedProperty startProperty = RequireProperty(serialized, "ramStart");
            SerializedProperty massProperty = RequireProperty(serialized, "ramMassKilograms");
            SerializedProperty speedProperty = RequireProperty(serialized, "launchSpeedMetersPerSecond");
            SerializedProperty autoProperty = RequireProperty(serialized, "autoLaunch");
            SerializedProperty positionProperty = RequireProperty(serialized, "screenPosition");
            SerializedProperty widthProperty = RequireProperty(serialized, "displayWidth");
            bool changed = bodyProperty.objectReferenceValue != body ||
                           emitterProperty.objectReferenceValue != emitter ||
                           receiverProperty.objectReferenceValue != receiver ||
                           deformableProperty.objectReferenceValue != deformable ||
                           startProperty.objectReferenceValue != ramStart ||
                           !Approximately(massProperty.floatValue, RamMassKilograms) ||
                           !Approximately(speedProperty.floatValue, LaunchSpeedMetersPerSecond) ||
                           autoProperty.boolValue ||
                           !Approximately(positionProperty.vector2Value, new Vector2(16f, 104f)) ||
                           !Approximately(widthProperty.floatValue, 560f);
            if (!changed)
            {
                return;
            }

            RecordObject(controller, useUndo, "Configure Stage 13 ram controller");
            bodyProperty.objectReferenceValue = body;
            emitterProperty.objectReferenceValue = emitter;
            receiverProperty.objectReferenceValue = receiver;
            deformableProperty.objectReferenceValue = deformable;
            startProperty.objectReferenceValue = ramStart;
            massProperty.floatValue = RamMassKilograms;
            speedProperty.floatValue = LaunchSpeedMetersPerSecond;
            autoProperty.boolValue = false;
            positionProperty.vector2Value = new Vector2(16f, 104f);
            widthProperty.floatValue = 560f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            modified = true;
        }

        private static void ConfigureRamVisual(
            MeshFilter filter,
            MeshRenderer renderer,
            Material material,
            bool useUndo,
            ref bool modified)
        {
            if (filter.sharedMesh == null)
            {
                Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                if (cube == null)
                {
                    throw new InvalidOperationException("Unity built-in Cube Mesh is unavailable.");
                }

                RecordObject(filter, useUndo, "Repair Stage 13 ram visual");
                filter.sharedMesh = cube;
                EditorUtility.SetDirty(filter);
                modified = true;
            }

            if (renderer.sharedMaterial != material)
            {
                RecordObject(renderer, useUndo, "Set Stage 13 ram material");
                renderer.sharedMaterial = material;
                EditorUtility.SetDirty(renderer);
                modified = true;
            }
        }

        private static void ConfigureRamShaft(
            MeshFilter filter,
            MeshRenderer renderer,
            Material material,
            bool useUndo,
            ref bool modified)
        {
            if (filter.sharedMesh == null)
            {
                Mesh cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
                if (cylinder == null)
                {
                    throw new InvalidOperationException(
                        "Unity built-in Cylinder Mesh is unavailable.");
                }

                RecordObject(filter, useUndo, "Repair Stage 13 ram shaft visual");
                filter.sharedMesh = cylinder;
                EditorUtility.SetDirty(filter);
                modified = true;
            }

            if (renderer.sharedMaterial != material)
            {
                RecordObject(renderer, useUndo, "Set Stage 13 ram shaft material");
                renderer.sharedMaterial = material;
                EditorUtility.SetDirty(renderer);
                modified = true;
            }
        }

        private static void ConfigureRamCollider(
            BoxCollider collider,
            bool useUndo,
            ref bool modified)
        {
            if (Approximately(collider.center, Vector3.zero) &&
                Approximately(collider.size, Vector3.one) && !collider.isTrigger)
            {
                return;
            }

            RecordObject(collider, useUndo, "Configure Stage 13 ram collider");
            collider.center = Vector3.zero;
            collider.size = Vector3.one;
            collider.isTrigger = false;
            EditorUtility.SetDirty(collider);
            modified = true;
        }

        private static void ConfigureRamBody(
            Rigidbody body,
            bool useUndo,
            ref bool modified)
        {
            bool changed = !Approximately(body.mass, RamMassKilograms) || body.useGravity ||
                           !body.isKinematic || !body.detectCollisions ||
                           body.constraints != RigidbodyConstraints.FreezeRotation ||
                           body.interpolation != RigidbodyInterpolation.Interpolate ||
                           body.collisionDetectionMode != CollisionDetectionMode.ContinuousSpeculative;
            if (!changed)
            {
                return;
            }

            RecordObject(body, useUndo, "Configure Stage 13 ram Rigidbody");
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.mass = RamMassKilograms;
            body.useGravity = false;
            body.detectCollisions = true;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.isKinematic = true;
            EditorUtility.SetDirty(body);
            modified = true;
        }

        private static void ConfigureLight(Light light, bool useUndo, ref bool modified)
        {
            Color expectedColor = new Color(0.95f, 0.97f, 1f, 1f);
            bool changed = light.type != LightType.Directional ||
                           !Approximately(light.intensity, 1.1f) ||
                           !Approximately(light.color, expectedColor) ||
                           light.shadows != LightShadows.Soft;
            if (changed)
            {
                RecordObject(light, useUndo, "Configure Stage 13 key light");
                light.type = LightType.Directional;
                light.intensity = 1.1f;
                light.color = expectedColor;
                light.shadows = LightShadows.Soft;
                EditorUtility.SetDirty(light);
                modified = true;
            }

            EnsureEnabled(light, useUndo, ref modified);
        }

        private static void ConfigureDemoCamera(
            Camera camera,
            bool useUndo,
            ref bool modified)
        {
            EnsureTransform(
                camera.transform,
                CameraPosition,
                CameraRotation,
                Vector3.one,
                useUndo,
                ref modified);
            bool changed = camera.clearFlags != CameraClearFlags.SolidColor ||
                           !Approximately(camera.backgroundColor, CameraBackground) ||
                           !Approximately(camera.fieldOfView, 45f) ||
                           !Approximately(camera.nearClipPlane, 0.05f) ||
                           !Approximately(camera.farClipPlane, 100f);
            if (changed)
            {
                RecordObject(camera, useUndo, "Frame Stage 13 collision demo");
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = CameraBackground;
                camera.fieldOfView = 45f;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 100f;
                EditorUtility.SetDirty(camera);
                modified = true;
            }

            EnsureEnabled(camera, useUndo, ref modified);
        }

        private static void ValidateControllerPanel(CollisionRamDemoController controller)
        {
            var serialized = new SerializedObject(controller);
            Require(Approximately(
                    RequireProperty(serialized, "screenPosition").vector2Value,
                    new Vector2(16f, 104f)) &&
                    Approximately(RequireProperty(serialized, "displayWidth").floatValue, 560f),
                "Collision telemetry panel layout is invalid.");
        }

        private static GameObject FindOrCreateTarget(
            Scene scene,
            Transform demoRoot,
            GameObject targetPrefab,
            bool useUndo,
            ref bool modified)
        {
            GameObject found = null;
            for (int index = 0; index < demoRoot.childCount; index++)
            {
                GameObject child = demoRoot.GetChild(index).gameObject;
                if (PrefabUtility.GetNearestPrefabInstanceRoot(child) != child)
                {
                    continue;
                }

                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child);
                if (!string.Equals(path, TargetPrefabPath, StringComparison.Ordinal))
                {
                    continue;
                }

                if (found != null)
                {
                    throw new InvalidOperationException("Collision demo contains multiple T03 instances.");
                }

                found = child;
            }

            GameObject named = FindUniqueDirectChild(demoRoot, TargetName);
            if (found != null && named != null && found != named)
            {
                throw new InvalidOperationException(
                    "Collision demo contains a non-T03 object using the reserved target name.");
            }

            if (found != null)
            {
                return found;
            }

            if (named != null)
            {
                throw new InvalidOperationException(
                    "Reserved target object is not a connected T03 prefab instance.");
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(targetPrefab, scene) as GameObject;
            if (instance == null)
            {
                throw new InvalidOperationException("Unity could not instantiate the T03 target prefab.");
            }

            if (useUndo)
            {
                Undo.RegisterCreatedObjectUndo(instance, "Create Stage 13 collision target");
                Undo.SetTransformParent(instance.transform, demoRoot, "Parent Stage 13 collision target");
            }
            else
            {
                instance.transform.SetParent(demoRoot, worldPositionStays: false);
            }

            modified = true;
            return instance;
        }

        private static Transform FindManagedRoot(Scene scene)
        {
            List<SceneIdentity> identities = GetComponentsInScene<SceneIdentity>(scene);
            if (identities.Count != 1 || identities[0].SceneKind != ImpactLabSceneKind.PerformanceLab)
            {
                throw new InvalidOperationException(
                    "PerformanceLab must contain exactly one PerformanceLab SceneIdentity.");
            }

            Transform root = identities[0].transform;
            if (root.parent != null || !root.gameObject.activeSelf)
            {
                throw new InvalidOperationException("PerformanceLab managed root is invalid or disabled.");
            }

            return root;
        }

        private static Camera FindPrimarySceneCamera(Scene scene, Transform managedRoot)
        {
            List<FirstPersonPlayerController> players =
                GetComponentsInScene<FirstPersonPlayerController>(scene);
            List<Camera> cameras = GetComponentsInScene<Camera>(scene);
            if (players.Count == 0)
            {
                if (cameras.Count != 1 ||
                    !cameras[0].transform.IsChildOf(managedRoot))
                {
                    throw new InvalidOperationException(
                        "PerformanceLab legacy camera infrastructure is incomplete.");
                }

                return cameras[0];
            }

            if (players.Count != 1 ||
                cameras.Count != 2 ||
                !players[0].transform.IsChildOf(managedRoot))
            {
                throw new InvalidOperationException(
                    "PerformanceLab Stage 15 player camera infrastructure is incomplete.");
            }

            FirstPersonCameraRig rig = players[0].GetComponent<FirstPersonCameraRig>();
            if (rig == null ||
                rig.WorldCamera == null ||
                rig.WeaponCamera == null ||
                !cameras.Contains(rig.WorldCamera) ||
                !cameras.Contains(rig.WeaponCamera))
            {
                throw new InvalidOperationException(
                    "PerformanceLab Stage 15 Base/Overlay camera references are invalid.");
            }

            return rig.WorldCamera;
        }

        private static T FindSingleSceneComponent<T>(Scene scene, bool allowMissing)
            where T : Component
        {
            List<T> components = GetComponentsInScene<T>(scene);
            if (components.Count > 1 || (!allowMissing && components.Count != 1))
            {
                throw new InvalidOperationException(
                    "Scene must contain " + (allowMissing ? "at most" : "exactly") + " one " +
                    typeof(T).Name + ". Found " + components.Count + ".");
            }

            return components.Count == 1 ? components[0] : null;
        }

        private static List<T> GetComponentsInScene<T>(Scene scene)
            where T : Component
        {
            var result = new List<T>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                T[] components = roots[rootIndex].GetComponentsInChildren<T>(true);
                for (int index = 0; index < components.Length; index++)
                {
                    if (components[index].gameObject.scene == scene)
                    {
                        result.Add(components[index]);
                    }
                }
            }

            return result;
        }

        private static GameObject FindUniqueDirectChild(Transform parent, string name)
        {
            GameObject found = null;
            for (int index = 0; index < parent.childCount; index++)
            {
                GameObject child = parent.GetChild(index).gameObject;
                if (!string.Equals(child.name, name, StringComparison.Ordinal))
                {
                    continue;
                }

                if (found != null)
                {
                    throw new InvalidOperationException(
                        "Multiple direct children named '" + name + "' under '" + parent.name + "'.");
                }

                found = child;
            }

            return found;
        }

        private static GameObject RequireDirectChild(Transform parent, string name)
        {
            GameObject child = FindUniqueDirectChild(parent, name);
            if (child == null || child.transform.parent != parent)
            {
                throw new InvalidOperationException(
                    "Missing direct child '" + name + "' under '" + parent.name + "'.");
            }

            return child;
        }

        private static GameObject CreateEmptySceneObject(
            Scene scene,
            string name,
            Transform parent,
            bool useUndo)
        {
            var gameObject = new GameObject(name);
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            if (useUndo)
            {
                Undo.RegisterCreatedObjectUndo(gameObject, "Create " + name);
                Undo.SetTransformParent(gameObject.transform, parent, "Parent " + name);
            }
            else
            {
                gameObject.transform.SetParent(parent, worldPositionStays: false);
            }

            return gameObject;
        }

        private static GameObject CreatePrimitiveSceneObject(
            Scene scene,
            PrimitiveType primitive,
            string name,
            Transform parent,
            bool useUndo)
        {
            GameObject gameObject = GameObject.CreatePrimitive(primitive);
            gameObject.name = name;
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            if (useUndo)
            {
                Undo.RegisterCreatedObjectUndo(gameObject, "Create " + name);
                Undo.SetTransformParent(gameObject.transform, parent, "Parent " + name);
            }
            else
            {
                gameObject.transform.SetParent(parent, worldPositionStays: false);
            }

            return gameObject;
        }

        private static void DestroyOwnedObject(UnityEngine.Object target, bool useUndo)
        {
            if (target == null)
            {
                return;
            }

            if (useUndo)
            {
                Undo.DestroyObjectImmediate(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static T EnsureSingleComponent<T>(
            GameObject owner,
            bool useUndo,
            ref bool modified)
            where T : Component
        {
            T[] components = owner.GetComponents<T>();
            if (components.Length > 1)
            {
                throw new InvalidOperationException(
                    owner.name + " contains multiple " + typeof(T).Name + " components.");
            }

            if (components.Length == 1)
            {
                return components[0];
            }

            modified = true;
            return useUndo ? Undo.AddComponent<T>(owner) : owner.AddComponent<T>();
        }

        private static T RequireSingleComponent<T>(GameObject owner)
            where T : Component
        {
            T[] components = owner.GetComponents<T>();
            if (components.Length != 1)
            {
                throw new InvalidOperationException(
                    owner.name + " must contain exactly one " + typeof(T).Name + ".");
            }

            return components[0];
        }

        private static void EnsureName(
            GameObject target,
            string expected,
            bool useUndo,
            ref bool modified)
        {
            if (target.name == expected)
            {
                return;
            }

            RecordObject(target, useUndo, "Rename Stage 13 fixture object");
            target.name = expected;
            EditorUtility.SetDirty(target);
            modified = true;
        }

        private static void EnsureIdentityTransform(
            Transform target,
            bool useUndo,
            ref bool modified)
        {
            EnsureTransform(
                target,
                Vector3.zero,
                Quaternion.identity,
                Vector3.one,
                useUndo,
                ref modified);
        }

        private static void EnsureTransform(
            Transform target,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale,
            bool useUndo,
            ref bool modified)
        {
            if (Approximately(target.localPosition, position) &&
                Approximately(target.localRotation, rotation) &&
                Approximately(target.localScale, scale))
            {
                return;
            }

            RecordObject(target, useUndo, "Configure Stage 13 fixture transform");
            target.localPosition = position;
            target.localRotation = rotation;
            target.localScale = scale;
            EditorUtility.SetDirty(target);
            if (PrefabUtility.IsPartOfPrefabInstance(target))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            }

            modified = true;
        }

        private static void EnsureActive(
            GameObject target,
            bool useUndo,
            ref bool modified)
        {
            if (target.activeSelf)
            {
                return;
            }

            RecordObject(target, useUndo, "Activate Stage 13 fixture object");
            target.SetActive(true);
            EditorUtility.SetDirty(target);
            modified = true;
        }

        private static void EnsureEnabled(
            Behaviour target,
            bool useUndo,
            ref bool modified)
        {
            if (target.enabled)
            {
                return;
            }

            RecordObject(target, useUndo, "Enable Stage 13 fixture component");
            target.enabled = true;
            EditorUtility.SetDirty(target);
            modified = true;
        }

        private static void EnsureEnabled(
            Renderer target,
            bool useUndo,
            ref bool modified)
        {
            if (target.enabled)
            {
                return;
            }

            RecordObject(target, useUndo, "Enable Stage 13 fixture renderer");
            target.enabled = true;
            EditorUtility.SetDirty(target);
            modified = true;
        }

        private static void EnsureEnabled(
            Collider target,
            bool useUndo,
            ref bool modified)
        {
            if (target.enabled)
            {
                return;
            }

            RecordObject(target, useUndo, "Enable Stage 13 fixture collider");
            target.enabled = true;
            EditorUtility.SetDirty(target);
            modified = true;
        }

        private static void EnsureNotStatic(
            GameObject target,
            bool useUndo,
            ref bool modified)
        {
            if (GameObjectUtility.GetStaticEditorFlags(target) == 0)
            {
                return;
            }

            RecordObject(target, useUndo, "Clear Stage 13 fixture static flags");
            GameObjectUtility.SetStaticEditorFlags(target, 0);
            EditorUtility.SetDirty(target);
            modified = true;
        }

        private static void ValidateTransform(
            Transform target,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale,
            string label)
        {
            Require(Approximately(target.localPosition, position) &&
                    Approximately(target.localRotation, rotation) &&
                    Approximately(target.localScale, scale),
                label + " transform is outside the authored Stage 13 contract.");
        }

        private static void AppendTransform(StringBuilder builder, Transform transform)
        {
            builder.Append('|').Append(transform.name).Append(':');
            AppendVector(builder, transform.localPosition);
            builder.Append(',');
            AppendQuaternion(builder, transform.localRotation);
            builder.Append(',');
            AppendVector(builder, transform.localScale);
        }

        private static void AppendVector(StringBuilder builder, Vector3 value)
        {
            builder.Append(Float(value.x)).Append(',')
                .Append(Float(value.y)).Append(',')
                .Append(Float(value.z));
        }

        private static void AppendQuaternion(StringBuilder builder, Quaternion value)
        {
            builder.Append(Float(value.x)).Append(',')
                .Append(Float(value.y)).Append(',')
                .Append(Float(value.z)).Append(',')
                .Append(Float(value.w));
        }

        private static string GetHierarchyPath(Transform root, Transform candidate)
        {
            if (candidate == root)
            {
                return root.name;
            }

            var parts = new List<string>(8);
            Transform current = candidate;
            while (current != null && current != root)
            {
                parts.Add(current.name);
                current = current.parent;
            }

            if (current != root)
            {
                throw new InvalidOperationException("Transform is outside the Stage 13 fixture root.");
            }

            var builder = new StringBuilder(root.name);
            for (int index = parts.Count - 1; index >= 0; index--)
            {
                builder.Append('/').Append(parts[index]);
            }

            return builder.ToString();
        }

        private static T LoadRequiredAsset<T>(string assetPath)
            where T : UnityEngine.Object
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(assetPath);
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                throw new InvalidOperationException("Missing required Stage 13 asset: " + assetPath);
            }

            return asset;
        }

        private static void SaveSceneChecked(Scene scene)
        {
            ImpactLabPathGuard.ResolveProjectRelativePath(ScenePath);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException("Unity could not save PerformanceLab: " + ScenePath);
            }
        }

        private static SerializedProperty RequireProperty(
            SerializedObject serialized,
            string propertyName)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new MissingFieldException(serialized.targetObject.GetType().Name, propertyName);
            }

            return property;
        }

        private static void RecordObject(
            UnityEngine.Object target,
            bool useUndo,
            string operation)
        {
            if (useUndo)
            {
                Undo.RecordObject(target, operation);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static bool Approximately(float left, float right)
        {
            return Mathf.Abs(left - right) <= 0.00001f;
        }

        private static bool Approximately(Vector2 left, Vector2 right)
        {
            return (left - right).sqrMagnitude <= 0.0000000001f;
        }

        private static bool Approximately(Vector3 left, Vector3 right)
        {
            return (left - right).sqrMagnitude <= 0.0000000001f;
        }

        private static bool Approximately(Quaternion left, Quaternion right)
        {
            return 1f - Mathf.Abs(Quaternion.Dot(left, right)) <= 0.000001f;
        }

        private static bool Approximately(Color left, Color right)
        {
            return Approximately(left.r, right.r) && Approximately(left.g, right.g) &&
                   Approximately(left.b, right.b) && Approximately(left.a, right.a);
        }

        private static string Float(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private sealed class Fixture
        {
            public Fixture(
                GameObject demoRoot,
                CollisionRamDemoController controller,
                Transform ramStart,
                GameObject ram,
                Rigidbody ramBody,
                BoxCollider ramCollider,
                CollisionImpactEmitter emitter,
                GameObject target,
                DeformationCollisionReceiver receiver,
                DeformableMesh deformable,
                Light keyLight,
                Collider[] targetColliders)
            {
                DemoRoot = demoRoot;
                Controller = controller;
                RamStart = ramStart;
                Ram = ram;
                RamBody = ramBody;
                RamCollider = ramCollider;
                Emitter = emitter;
                Target = target;
                Receiver = receiver;
                Deformable = deformable;
                KeyLight = keyLight;
                TargetColliders = targetColliders;
            }

            public GameObject DemoRoot { get; }
            public CollisionRamDemoController Controller { get; }
            public Transform RamStart { get; }
            public GameObject Ram { get; }
            public Rigidbody RamBody { get; }
            public BoxCollider RamCollider { get; }
            public CollisionImpactEmitter Emitter { get; }
            public GameObject Target { get; }
            public DeformationCollisionReceiver Receiver { get; }
            public DeformableMesh Deformable { get; }
            public Light KeyLight { get; }
            public Collider[] TargetColliders { get; }
        }
    }
}
