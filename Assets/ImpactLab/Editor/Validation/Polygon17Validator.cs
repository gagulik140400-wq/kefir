using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ImpactLab.Editor.Validation
{
    /// <summary>
    /// Scene-scoped, validation-only contract for the hand-authored Polygon17 layout.
    /// The validator may load the scene additively for inspection, but never authors or
    /// serializes scene or asset state.
    /// </summary>
    public static class Polygon17Validator
    {
        public const string ScenePath = ImpactLabProjectPaths.Polygon17Scene;
        public const string ProductionRootName = "Stage 22 Polygon17 Production";
        public const string GalleryControllerTypeName =
            "Polygon17TargetGalleryController";

        public const string DeployedTargetAnchorName =
            "Deployed Target Anchor";
        public const string ShotgunMarkName =
            "SHOTGUN // CLOSE (12 m)";
        public const string PistolMarkName =
            "PISTOL // MID (28 m)";
        public const string SniperMarkName =
            "SNIPER // LONG (120 m)";

        private const string RajdhaniSemiBoldPath =
            "Assets/ImpactLab/Art/ThirdParty/IndianTypeFoundry/Rajdhani/" +
            "Source/Fonts/Rajdhani-SemiBold.ttf";
        private const string RajdhaniLicensePath =
            "Assets/ImpactLab/Docs/Licenses/IndianTypeFoundry/" +
            "Rajdhani_OFL-1.1.txt";
        private const string FactoryAssetPrefix =
            "Assets/ImpactLab/Art/ThirdParty/Kenney/FactoryKit/";
        private const string CityAssetPrefix =
            "Assets/ImpactLab/Art/ThirdParty/Kenney/CityKitIndustrial/";
        private const string PolyHavenAssetPrefix =
            "Assets/ImpactLab/Art/ThirdParty/PolyHaven/";

        private static readonly string[] RequiredDirectZones =
        {
            "Environment",
            "Player Route",
            "Protected Firing Position",
            "Material Test Bay",
            "Target Gallery",
            "Grenade Arc & Blast Cell",
            "Collision Service Bay",
            "Replay Control Console",
            "Quarry Edge & Industrial Backdrop",
            "Closed Boundaries",
            "Lighting & Atmosphere",
            "Signage"
        };

        private static readonly string[] StorageAnchorNames =
        {
            "Storage Anchor T01 Wood",
            "Storage Anchor T02 Basalt",
            "Storage Anchor T03 Corrugated Steel",
            "Storage Anchor T04 Concrete",
            "Storage Anchor T05 Soft Target"
        };

        private static readonly string[] TargetNameTokens =
        {
            "WoodenGate",
            "BasaltBoulder",
            "CorrugatedSteelDoor",
            "ConcreteJerseyBarrier",
            "SoftTarget"
        };

        private static readonly uint[] PrimaryTargetIds =
        {
            1001u,
            2001u,
            3001u,
            4001u,
            5001u
        };

        private static readonly string[] RequiredSignTexts =
        {
            "POLYGON 17 // IMPACT LAB",
            "FIRE LINE",
            "SHOTGUN // CLOSE",
            "PISTOL // MID",
            "SNIPER // LONG",
            "BLAST CELL",
            "REPLAY CONTROL",
            "T01",
            "T02",
            "T03",
            "T04",
            "T05"
        };

        [MenuItem("Impact Lab/Stage 22/Validate Polygon17 (Read Only)")]
        public static void ValidateFromMenu()
        {
            Polygon17ValidationReport report = RunForTests();
            if (report.IsValid)
            {
                Debug.Log(report.ToString());
            }
            else
            {
                Debug.LogError(report.ToString());
            }
        }

        /// <summary>
        /// Entry point suitable for Unity -executeMethod. An invalid scene raises an exception so
        /// batch automation receives a non-success exit code.
        /// </summary>
        public static void RunBatch()
        {
            Polygon17ValidationReport report = RunForTests();
            Debug.Log(report.ToString());
            if (!report.IsValid)
            {
                throw new InvalidOperationException(report.ToString());
            }
        }

        /// <summary>
        /// Loads Polygon17 additively only when it is not already loaded and returns a deterministic
        /// report. Any additively opened scene is removed again in the finally path.
        /// </summary>
        public static Polygon17ValidationReport RunForTests()
        {
            PolygonSceneLease lease = PolygonSceneLease.Acquire();
            try
            {
                return ValidateLoadedSceneForTests(lease.Scene);
            }
            finally
            {
                lease.Dispose();
            }
        }

        public static Polygon17ValidationReport ValidateLoadedSceneForTests(
            Scene scene)
        {
            var result = new ValidationAccumulator();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                result.Error(
                    "P17V001",
                    "Polygon17 scene is not valid and loaded.");
                return result.Finish();
            }

            if (!PathsEqual(scene.path, ScenePath))
            {
                result.Error(
                    "P17V002",
                    "Validator received an unexpected scene path: '" +
                    scene.path + "'.");
            }

            var context = new ValidationContext(scene, result);
            ValidateIdentityAndZones(context);
            if (context.ProductionRoot == null)
            {
                return result.Finish();
            }

            ValidateGallery(context);
            ValidatePlayer(context);
            ValidateEnvironmentAndMaterials(context);
            ValidateBoundariesAndFloor(context);
            ValidateFiringMarksAndSightlines(context);
            ValidateGrenadeContainment(context);
            ValidateCollisionServiceBay(context);
            ValidateLightingAndAtmosphere(context);
            ValidateSignageAndLicenses(context);
            ValidateReservedLayers(context);
            return result.Finish();
        }

        private static void ValidateIdentityAndZones(ValidationContext context)
        {
            List<SceneIdentity> identities =
                FindComponentsInScene<SceneIdentity>(context.Scene);
            if (identities.Count != 1)
            {
                context.Result.Error(
                    "P17V010",
                    "Polygon17 must contain exactly one SceneIdentity; found " +
                    identities.Count + ".");
            }
            else if (identities[0].SceneKind != ImpactLabSceneKind.Polygon17)
            {
                context.Result.Error(
                    "P17V011",
                    "SceneIdentity must declare Polygon17.");
            }

            context.ProductionRoot = FindUniqueRoot(
                context.Scene,
                ProductionRootName,
                context.Result,
                "P17V012");
            if (context.ProductionRoot == null)
            {
                return;
            }

            if (!context.ProductionRoot.gameObject.activeSelf)
            {
                context.Result.Error(
                    "P17V013",
                    "Stage 22 production root must be active.");
            }

            if (!IsIdentityTransform(context.ProductionRoot))
            {
                context.Result.Error(
                    "P17V014",
                    "Stage 22 production root must use identity local transform.");
            }

            for (int index = 0; index < RequiredDirectZones.Length; index++)
            {
                string name = RequiredDirectZones[index];
                Transform zone = FindDirectChild(context.ProductionRoot, name);
                if (zone == null)
                {
                    context.Result.Error(
                        "P17V015",
                        "Missing direct Stage 22 zone '" + name + "'.");
                    continue;
                }

                context.Zones[name] = zone;
                context.Result.ZoneCount++;
                if (!zone.gameObject.activeSelf)
                {
                    context.Result.Error(
                        "P17V016",
                        "Required Stage 22 zone is inactive: '" + name + "'.");
                }
            }
        }

        private static void ValidateGallery(ValidationContext context)
        {
            Transform gallery = context.GetZone("Target Gallery");
            if (gallery == null)
            {
                return;
            }

            Transform deployed = FindUniqueDescendant(
                gallery,
                DeployedTargetAnchorName,
                context.Result,
                "P17V020");
            if (deployed != null)
            {
                context.DeployedTargetAnchor = deployed;
                if (Vector3.Distance(
                        deployed.position,
                        new Vector3(0f, 0f, 28f)) > 0.08f)
                {
                    context.Result.Error(
                        "P17V021",
                        "Deployed Target Anchor must be at world (0,0,28).");
                }
            }

            var storageAnchors = new Transform[StorageAnchorNames.Length];
            for (int index = 0; index < StorageAnchorNames.Length; index++)
            {
                storageAnchors[index] = FindUniqueDescendant(
                    gallery,
                    StorageAnchorNames[index],
                    context.Result,
                    "P17V022");
            }

            Component controller = FindComponentByTypeName(
                gallery.gameObject,
                GalleryControllerTypeName);
            if (controller == null)
            {
                context.Result.Error(
                    "P17V023",
                    "Target Gallery must own one " +
                    GalleryControllerTypeName + ".");
                return;
            }

            var serialized = new SerializedObject(controller);
            SerializedProperty deployedProperty =
                serialized.FindProperty("deployedTargetAnchor");
            SerializedProperty storageProperty =
                serialized.FindProperty("storageAnchors");
            SerializedProperty rootsProperty =
                serialized.FindProperty("targetRoots");
            SerializedProperty idsProperty =
                serialized.FindProperty("primaryTargetIds");
            SerializedProperty initialProperty =
                serialized.FindProperty("initialSelectedSlot");

            RequireObjectReference(
                deployedProperty,
                deployed,
                context.Result,
                "P17V024",
                "Gallery deployedTargetAnchor");
            RequireTransformArray(
                storageProperty,
                storageAnchors,
                context.Result,
                "P17V025",
                "Gallery storageAnchors");

            if (initialProperty == null || initialProperty.intValue != 0)
            {
                context.Result.Error(
                    "P17V026",
                    "Gallery initialSelectedSlot must be T01 / slot 0.");
            }

            if (rootsProperty == null || !rootsProperty.isArray ||
                rootsProperty.arraySize != 5)
            {
                context.Result.Error(
                    "P17V027",
                    "Gallery targetRoots must contain exactly five persistent roots.");
                return;
            }

            if (idsProperty == null || !idsProperty.isArray ||
                idsProperty.arraySize != 5)
            {
                context.Result.Error(
                    "P17V028",
                    "Gallery primaryTargetIds must contain exactly five IDs.");
            }

            var instanceIds = new HashSet<int>();
            for (int index = 0; index < rootsProperty.arraySize; index++)
            {
                Transform targetRoot = ResolveTransform(
                    rootsProperty.GetArrayElementAtIndex(index)
                        .objectReferenceValue);
                if (targetRoot == null)
                {
                    context.Result.Error(
                        "P17V029",
                        "Gallery targetRoots[" + index + "] is missing.");
                    continue;
                }

                context.TargetRoots.Add(targetRoot);
                context.Result.LogicalTargetCount++;
                if (!instanceIds.Add(targetRoot.GetInstanceID()))
                {
                    context.Result.Error(
                        "P17V030",
                        "Gallery target roots must be distinct.");
                }

                if (targetRoot.gameObject.scene != context.Scene)
                {
                    context.Result.Error(
                        "P17V031",
                        "Gallery target root belongs to another scene: '" +
                        targetRoot.name + "'.");
                }

                if (!targetRoot.gameObject.activeInHierarchy)
                {
                    context.Result.Error(
                        "P17V032",
                        "Persistent gallery target root is inactive: '" +
                        targetRoot.name + "'.");
                }
                else
                {
                    context.Result.ActiveTargetRootCount++;
                }

                if (targetRoot.name.IndexOf(
                        TargetNameTokens[index],
                        StringComparison.Ordinal) < 0)
                {
                    context.Result.Error(
                        "P17V033",
                        "Gallery slot " + index +
                        " has the wrong canonical target root: '" +
                        targetRoot.name + "'.");
                }

                if (idsProperty != null && idsProperty.isArray &&
                    idsProperty.arraySize == 5)
                {
                    uint id = unchecked((uint)idsProperty
                        .GetArrayElementAtIndex(index).longValue);
                    if (id != PrimaryTargetIds[index])
                    {
                        context.Result.Error(
                            "P17V034",
                            "Gallery primary target ID mismatch at slot " +
                            index + ".");
                    }
                }

                ValidateTargetRoot(context, targetRoot, index);
            }

            if (deployed != null && context.TargetRoots.Count == 5 &&
                Vector3.Distance(
                    context.TargetRoots[0].position,
                    deployed.position) > 0.08f)
            {
                context.Result.Error(
                    "P17V035",
                    "Initial T01 root must occupy Deployed Target Anchor.");
            }

            for (int index = 1;
                 index < context.TargetRoots.Count &&
                 index < storageAnchors.Length;
                 index++)
            {
                if (storageAnchors[index] != null &&
                    Vector3.Distance(
                        context.TargetRoots[index].position,
                        storageAnchors[index].position) > 0.08f)
                {
                    context.Result.Error(
                        "P17V036",
                        "Initial target slot " + index +
                        " must occupy its storage anchor.");
                }
            }
        }

        private static void ValidateTargetRoot(
            ValidationContext context,
            Transform targetRoot,
            int slotIndex)
        {
            Transform[] transforms =
                targetRoot.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < transforms.Length; index++)
            {
                Transform current = transforms[index];
                if (current.gameObject.isStatic ||
                    GameObjectUtility.GetStaticEditorFlags(current.gameObject) !=
                    (StaticEditorFlags)0)
                {
                    context.Result.Error(
                        "P17V040",
                        "Deformable target hierarchy may not be Static: '" +
                        GetHierarchyPath(current) + "'.");
                }
            }

            DeformableMesh[] deformables =
                targetRoot.GetComponentsInChildren<DeformableMesh>(true);
            if (deformables.Length < 1)
            {
                context.Result.Error(
                    "P17V041",
                    "Gallery target has no DeformableMesh: '" +
                    targetRoot.name + "'.");
            }
            else
            {
                bool foundPrimary = false;
                for (int index = 0; index < deformables.Length; index++)
                {
                    if (deformables[index].StableTargetId ==
                        PrimaryTargetIds[slotIndex])
                    {
                        foundPrimary = true;
                    }
                }

                if (!foundPrimary)
                {
                    context.Result.Error(
                        "P17V042",
                        "Gallery target lacks its primary stable target ID: '" +
                        targetRoot.name + "'.");
                }
            }

            Renderer[] renderers =
                targetRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                context.Result.Error(
                    "P17V043",
                    "Gallery target has no renderer: '" + targetRoot.name + "'.");
            }

            for (int index = 0; index < renderers.Length; index++)
            {
                Renderer renderer = renderers[index];
                if (renderer.lightProbeUsage == LightProbeUsage.Off)
                {
                    context.Result.Error(
                        "P17V044",
                        "Target renderer must use light probes: '" +
                        GetHierarchyPath(renderer.transform) + "'.");
                }

                if (renderer.reflectionProbeUsage ==
                    ReflectionProbeUsage.Off)
                {
                    context.Result.Error(
                        "P17V045",
                        "Target renderer must use reflection probes: '" +
                        GetHierarchyPath(renderer.transform) + "'.");
                }
            }

            Rigidbody[] bodies =
                targetRoot.GetComponentsInChildren<Rigidbody>(true);
            for (int index = 0; index < bodies.Length; index++)
            {
                if (!bodies[index].isKinematic)
                {
                    context.Result.Error(
                        "P17V046",
                        "Gallery targets must remain physically static: '" +
                        GetHierarchyPath(bodies[index].transform) + "'.");
                }
            }
        }

        private static void ValidatePlayer(ValidationContext context)
        {
            List<FirstPersonPlayerController> players =
                FindComponentsInScene<FirstPersonPlayerController>(
                    context.Scene);
            if (players.Count != 1)
            {
                context.Result.Error(
                    "P17V050",
                    "Polygon17 must contain exactly one first-person player; found " +
                    players.Count + ".");
                return;
            }

            FirstPersonPlayerController player = players[0];
            context.PlayerRoot = player.transform;
            CharacterController character =
                player.GetComponent<CharacterController>();
            if (character == null || !character.enabled)
            {
                context.Result.Error(
                    "P17V051",
                    "Player must have an enabled CharacterController.");
            }

            Camera[] playerCameras =
                player.GetComponentsInChildren<Camera>(true);
            AudioListener[] listeners =
                player.GetComponentsInChildren<AudioListener>(true);
            context.Result.CameraCount = playerCameras.Length;
            context.Result.AudioListenerCount = listeners.Length;
            if (playerCameras.Length != 2)
            {
                context.Result.Error(
                    "P17V052",
                    "Player must contain exactly two cameras.");
            }

            if (listeners.Length != 1)
            {
                context.Result.Error(
                    "P17V053",
                    "Player must contain exactly one AudioListener.");
            }

            List<Camera> sceneCameras =
                FindComponentsInScene<Camera>(context.Scene);
            List<AudioListener> sceneListeners =
                FindComponentsInScene<AudioListener>(context.Scene);
            if (sceneCameras.Count != 2 || sceneListeners.Count != 1)
            {
                context.Result.Error(
                    "P17V054",
                    "Polygon17 scene camera/listener total must remain 2/1.");
            }

            int playerWeaponLayer = LayerMask.NameToLayer("PlayerWeapon");
            Camera world = FindNamedComponent(playerCameras, "WorldCamera");
            Camera weapon = FindNamedComponent(playerCameras, "WeaponCamera");
            if (world == null || weapon == null)
            {
                context.Result.Error(
                    "P17V055",
                    "Player cameras must retain WorldCamera and WeaponCamera names.");
            }
            else if (playerWeaponLayer >= 0)
            {
                int bit = 1 << playerWeaponLayer;
                if ((world.cullingMask & bit) != 0 ||
                    (weapon.cullingMask & bit) == 0)
                {
                    context.Result.Error(
                        "P17V056",
                        "World/weapon camera masks do not isolate PlayerWeapon.");
                }
            }

            Rigidbody playerBody = player.GetComponent<Rigidbody>();
            if (playerBody != null && !playerBody.isKinematic)
            {
                context.Result.Error(
                    "P17V057",
                    "CharacterController player may not own a dynamic Rigidbody.");
            }
        }

        private static void ValidateEnvironmentAndMaterials(
            ValidationContext context)
        {
            Collider[] colliders =
                context.ProductionRoot.GetComponentsInChildren<Collider>(true);
            int playerWeaponLayer = LayerMask.NameToLayer("PlayerWeapon");
            int replayGhostLayer = LayerMask.NameToLayer("ReplayGhost");
            Transform service = context.GetZone("Collision Service Bay");
            Transform gallery = context.GetZone("Target Gallery");

            for (int index = 0; index < colliders.Length; index++)
            {
                Collider collider = colliders[index];
                if (collider == null)
                {
                    continue;
                }

                // CharacterController and any optional weapon-side colliders belong to the
                // player, not the static environment contract.
                if (IsDescendantOrSelf(
                        collider.transform,
                        context.PlayerRoot))
                {
                    continue;
                }

                bool serviceOwned =
                    IsDescendantOrSelf(collider.transform, service);
                bool galleryOwned =
                    IsDescendantOrSelf(collider.transform, gallery);
                int layer = collider.gameObject.layer;
                if (layer == playerWeaponLayer || layer == replayGhostLayer)
                {
                    context.Result.Error(
                        "P17V061",
                        "Environment/target collider uses a projectile-excluded " +
                        "layer: '" +
                        GetHierarchyPath(collider.transform) + "'.");
                }

                Rigidbody body = collider.attachedRigidbody;
                if (body != null && !body.isKinematic &&
                    !serviceOwned)
                {
                    context.Result.Error(
                        "P17V062",
                        "Dynamic environment Rigidbody exists outside Collision Service Bay: '" +
                        GetHierarchyPath(body.transform) + "'.");
                }

                // Gallery and collision-demo targets legitimately use the Stage 12
                // runtime MeshCollider policies. They are validated as targets/service
                // fixtures, not as static environment geometry.
                if (galleryOwned || serviceOwned ||
                    !collider.enabled || collider.isTrigger ||
                    !collider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                bool primitive =
                    collider is BoxCollider ||
                    collider is SphereCollider ||
                    collider is CapsuleCollider;
                if (!primitive)
                {
                    context.Result.Error(
                        "P17V060",
                        "Production environment collider must be primitive/compound: '" +
                        GetHierarchyPath(collider.transform) + "' uses " +
                        collider.GetType().Name + ".");
                }
                else
                {
                    context.Result.PrimitiveColliderCount++;
                    context.EnvironmentColliders.Add(collider);
                }
            }

            if (context.Result.PrimitiveColliderCount < 12)
            {
                context.Result.Error(
                    "P17V063",
                    "Polygon17 production layout needs at least 12 primitive collider parts.");
            }

            Transform environment = context.GetZone("Environment");
            Transform backdrop =
                context.GetZone("Quarry Edge & Industrial Backdrop");
            var meshes = new List<MeshFilter>();
            AddComponents(environment, meshes);
            AddComponents(backdrop, meshes);
            context.Result.EnvironmentMeshCount = meshes.Count;
            for (int index = 0; index < meshes.Count; index++)
            {
                MeshFilter filter = meshes[index];
                Mesh mesh = filter.sharedMesh;
                if (mesh == null)
                {
                    context.Result.Error(
                        "P17V064",
                        "Environment MeshFilter has no shared mesh: '" +
                        GetHierarchyPath(filter.transform) + "'.");
                    continue;
                }

                string path = AssetDatabase.GetAssetPath(mesh);
                if (path.StartsWith(
                        FactoryAssetPrefix,
                        StringComparison.Ordinal))
                {
                    context.Result.FactoryMeshCount++;
                }
                else if (path.StartsWith(
                             CityAssetPrefix,
                             StringComparison.Ordinal))
                {
                    context.Result.CityMeshCount++;
                }
                else if (path.StartsWith(
                             "Assets/ImpactLab/Art/ThirdParty/",
                             StringComparison.Ordinal) &&
                         !path.StartsWith(
                             PolyHavenAssetPrefix,
                             StringComparison.Ordinal))
                {
                    context.Result.Error(
                        "P17V065",
                        "Unapproved third-party environment mesh: '" +
                        path + "'.");
                }
            }

            if (context.Result.FactoryMeshCount == 0)
            {
                context.Result.Error(
                    "P17V066",
                    "Polygon17 environment must use the approved Factory Kit subset.");
            }

            if (context.Result.CityMeshCount == 0)
            {
                context.Result.Error(
                    "P17V067",
                    "Industrial backdrop must use the approved City Kit subset.");
            }

            Renderer[] renderers =
                context.ProductionRoot.GetComponentsInChildren<Renderer>(true);
            var sharedMaterials = new HashSet<Material>();
            for (int index = 0; index < renderers.Length; index++)
            {
                Renderer renderer = renderers[index];
                Material[] materials = renderer.sharedMaterials;
                if (materials == null || materials.Length == 0)
                {
                    context.Result.Error(
                        "P17V068",
                        "Renderer has no shared material: '" +
                        GetHierarchyPath(renderer.transform) + "'.");
                    continue;
                }

                for (int materialIndex = 0;
                     materialIndex < materials.Length;
                     materialIndex++)
                {
                    Material material = materials[materialIndex];
                    if (material == null || material.shader == null ||
                        !material.shader.isSupported)
                    {
                        context.Result.Error(
                            "P17V069",
                            "Renderer has a missing or unsupported material: '" +
                            GetHierarchyPath(renderer.transform) + "'.");
                        continue;
                    }

                    sharedMaterials.Add(material);
                }
            }

            context.Result.SharedMaterialCount = sharedMaterials.Count;
            if (sharedMaterials.Count > 32)
            {
                context.Result.Warning(
                    "P17W060",
                    "Production root uses more than 32 shared materials; audit batching.");
            }
        }

        private static void ValidateBoundariesAndFloor(
            ValidationContext context)
        {
            Transform boundaries = context.GetZone("Closed Boundaries");
            if (boundaries == null)
            {
                return;
            }

            BoxCollider[] boxes =
                boundaries.GetComponentsInChildren<BoxCollider>(true);
            Renderer[] renderers =
                boundaries.GetComponentsInChildren<Renderer>(true);
            Bounds combined = default;
            bool hasBounds = false;
            int tallWalls = 0;
            int longX = 0;
            int longZ = 0;
            for (int index = 0; index < boxes.Length; index++)
            {
                BoxCollider box = boxes[index];
                if (!box.enabled || box.isTrigger ||
                    !box.gameObject.activeInHierarchy)
                {
                    continue;
                }

                context.Result.BoundaryColliderCount++;
                Bounds bounds = box.bounds;
                if (!hasBounds)
                {
                    combined = bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(bounds);
                }

                if (bounds.size.y >= 1.5f)
                {
                    tallWalls++;
                }

                if (bounds.size.x >= bounds.size.z * 2f)
                {
                    longX++;
                }
                if (bounds.size.z >= bounds.size.x * 2f)
                {
                    longZ++;
                }
            }

            if (context.Result.BoundaryColliderCount < 4 ||
                tallWalls < 4 || longX < 2 || longZ < 2)
            {
                context.Result.Error(
                    "P17V070",
                    "Closed Boundaries need at least four tall box-collider segments " +
                    "covering both world axes.");
            }

            if (renderers.Length < 4)
            {
                context.Result.Error(
                    "P17V071",
                    "Closed collision boundaries must have visible authored geometry.");
            }

            Transform southCenter =
                FindDirectChild(boundaries, "South Boundary Center");
            BoxCollider southCenterCollider = southCenter != null
                ? southCenter.GetComponent<BoxCollider>()
                : null;
            if (context.PlayerRoot == null ||
                southCenterCollider == null ||
                !southCenterCollider.enabled ||
                southCenterCollider.isTrigger ||
                !southCenterCollider.bounds.Contains(
                    new Vector3(
                        context.PlayerRoot.position.x,
                        1f,
                        southCenterCollider.bounds.center.z)))
            {
                context.Result.Error(
                    "P17V075",
                    "The intro corridor needs a solid center-south backstop behind the player spawn.");
            }

            Transform rearWest =
                FindDirectChild(boundaries, "Rear Backstop West");
            Transform rearEast =
                FindDirectChild(boundaries, "Rear Backstop East");
            BoxCollider rearWestCollider = rearWest != null
                ? rearWest.GetComponent<BoxCollider>()
                : null;
            BoxCollider rearEastCollider = rearEast != null
                ? rearEast.GetComponent<BoxCollider>()
                : null;
            CharacterController playerController =
                context.PlayerRoot != null
                    ? context.PlayerRoot.GetComponent<CharacterController>()
                    : null;
            float playerDiameter = playerController != null
                ? playerController.radius * 2f
                : 0.64f;
            float rearGap =
                rearWestCollider != null && rearEastCollider != null
                    ? rearEastCollider.bounds.min.x -
                      rearWestCollider.bounds.max.x
                    : float.PositiveInfinity;
            if (rearWestCollider == null ||
                rearEastCollider == null ||
                !rearWestCollider.enabled ||
                !rearEastCollider.enabled ||
                rearWestCollider.isTrigger ||
                rearEastCollider.isTrigger ||
                rearGap <= 0f ||
                rearGap >= playerDiameter)
            {
                context.Result.Error(
                    "P17V076",
                    "The rear sniper slit must remain open for the projectile but narrower than the player controller.");
            }

            if (hasBounds)
            {
                if (context.PlayerRoot != null &&
                    !ContainsHorizontal(combined, context.PlayerRoot.position))
                {
                    context.Result.Error(
                        "P17V072",
                        "Player spawn lies outside authored boundary extents.");
                }

                if (context.DeployedTargetAnchor != null &&
                    !ContainsHorizontal(
                        combined,
                        context.DeployedTargetAnchor.position))
                {
                    context.Result.Error(
                        "P17V073",
                        "Material Test Bay lies outside authored boundary extents.");
                }

                context.BoundaryBounds = combined;
                context.HasBoundaryBounds = true;
            }

            if (context.PlayerRoot != null &&
                !HasFloorSupport(
                    context.PlayerRoot.position,
                    context.EnvironmentColliders,
                    0.65f))
            {
                context.Result.Error(
                    "P17V074",
                    "Player spawn has no primitive floor support within 0.65 m.");
            }
        }

        private static void ValidateFiringMarksAndSightlines(
            ValidationContext context)
        {
            Transform firing = context.GetZone("Protected Firing Position");
            if (firing == null || context.DeployedTargetAnchor == null)
            {
                return;
            }

            Transform shotgun = FindUniqueDescendant(
                firing,
                ShotgunMarkName,
                context.Result,
                "P17V080");
            Transform pistol = FindUniqueDescendant(
                firing,
                PistolMarkName,
                context.Result,
                "P17V081");
            Transform sniper = FindUniqueDescendant(
                firing,
                SniperMarkName,
                context.Result,
                "P17V082");

            ValidateMarkDistance(
                shotgun,
                context.DeployedTargetAnchor,
                12f,
                "P17V083",
                context.Result);
            ValidateMarkDistance(
                pistol,
                context.DeployedTargetAnchor,
                28f,
                "P17V084",
                context.Result);

            Transform longRangeTarget = FindUniqueInSceneByName(
                context.Scene,
                "Long Range Steel Target",
                context.Result,
                "P17V085");
            ValidateMarkDistance(
                sniper,
                longRangeTarget,
                120f,
                "P17V086",
                context.Result);

            ValidateMarkFloor(context, shotgun, "P17V087");
            ValidateMarkFloor(context, pistol, "P17V088");
            ValidateMarkFloor(context, sniper, "P17V089");

            ValidateSightline(
                context,
                shotgun,
                context.DeployedTargetAnchor,
                "shotgun");
            ValidateSightline(
                context,
                pistol,
                context.DeployedTargetAnchor,
                "pistol");
            ValidateSightline(
                context,
                sniper,
                longRangeTarget,
                "sniper");
        }

        private static void ValidateMarkFloor(
            ValidationContext context,
            Transform mark,
            string code)
        {
            if (mark != null &&
                !HasFloorSupport(
                    mark.position,
                    context.EnvironmentColliders,
                    0.45f))
            {
                context.Result.Error(
                    code,
                    "Firing mark lacks primitive floor support: '" +
                    mark.name + "'.");
            }
        }

        private static void ValidateSightline(
            ValidationContext context,
            Transform mark,
            Transform target,
            string label)
        {
            if (mark == null || target == null)
            {
                return;
            }

            Vector3 origin = mark.position + Vector3.up * 1.55f;
            Vector3 destination = target.position + Vector3.up * 1.55f;
            Vector3 delta = destination - origin;
            float distance = delta.magnitude;
            if (distance <= 0.5f)
            {
                context.Result.Error(
                    "P17V090",
                    "Degenerate " + label + " sightline.");
                return;
            }

            Ray ray = new Ray(origin, delta / distance);
            float maximumHitDistance = Mathf.Max(0f, distance - 0.35f);
            for (int index = 0;
                 index < context.EnvironmentColliders.Count;
                 index++)
            {
                Collider collider = context.EnvironmentColliders[index];
                if (collider == null || !collider.enabled ||
                    collider.isTrigger ||
                    !collider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (IsDescendantOrSelf(
                        collider.transform,
                        context.GetZone("Target Gallery")) ||
                    IsDescendantOrSelf(
                        collider.transform,
                        context.GetZone("Collision Service Bay")) ||
                    IsDescendantOrSelf(
                        collider.transform,
                        context.GetZone("Grenade Arc & Blast Cell")))
                {
                    continue;
                }

                if (collider.Raycast(
                        ray,
                        out RaycastHit hit,
                        maximumHitDistance))
                {
                    context.Result.Error(
                        "P17V091",
                        label + " muzzle sightline is blocked by '" +
                        GetHierarchyPath(collider.transform) +
                        "' at " +
                        hit.distance.ToString(
                            "F2",
                            CultureInfo.InvariantCulture) +
                        " m.");
                    return;
                }
            }

            // Gallery roots intentionally remain instantiated and active while stored.
            // They are not environment colliders, but their physical proxies must still
            // leave every muzzle lane clear. The deployed T01 is the intended endpoint
            // for shotgun/pistol, so only that one root is skipped for those two rays.
            int firstGalleryRoot =
                target == context.DeployedTargetAnchor ? 1 : 0;
            for (int targetIndex = firstGalleryRoot;
                 targetIndex < context.TargetRoots.Count;
                 targetIndex++)
            {
                Transform galleryTarget = context.TargetRoots[targetIndex];
                if (galleryTarget == null)
                {
                    continue;
                }

                Collider[] targetColliders =
                    galleryTarget.GetComponentsInChildren<Collider>(true);
                for (int colliderIndex = 0;
                     colliderIndex < targetColliders.Length;
                     colliderIndex++)
                {
                    Collider collider = targetColliders[colliderIndex];
                    if (collider == null || !collider.enabled ||
                        collider.isTrigger ||
                        !collider.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    if (collider.Raycast(
                            ray,
                            out RaycastHit hit,
                            maximumHitDistance))
                    {
                        context.Result.Error(
                            "P17V092",
                            label + " muzzle sightline is blocked by gallery " +
                            "target '" + galleryTarget.name + "' via '" +
                            GetHierarchyPath(collider.transform) + "' at " +
                            hit.distance.ToString(
                                "F2",
                                CultureInfo.InvariantCulture) +
                            " m.");
                        return;
                    }
                }
            }

            context.Result.ClearSightlineCount++;
        }

        private static void ValidateGrenadeContainment(
            ValidationContext context)
        {
            Transform cell = context.GetZone("Grenade Arc & Blast Cell");
            if (cell == null)
            {
                return;
            }

            Collider[] colliders =
                cell.GetComponentsInChildren<Collider>(true);
            int floorCount = 0;
            int rearCount = 0;
            int sideCount = 0;
            Bounds combined = default;
            bool hasBounds = false;
            for (int index = 0; index < colliders.Length; index++)
            {
                Collider collider = colliders[index];
                if (!collider.enabled || collider.isTrigger ||
                    !collider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (!(collider is BoxCollider) &&
                    !(collider is SphereCollider) &&
                    !(collider is CapsuleCollider))
                {
                    context.Result.Error(
                        "P17V100",
                        "Grenade containment may only use primitive colliders.");
                    continue;
                }

                Bounds bounds = collider.bounds;
                if (!hasBounds)
                {
                    combined = bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(bounds);
                }

                if (bounds.size.x >= 6f &&
                    bounds.size.z >= 6f &&
                    bounds.size.y <= 1.1f)
                {
                    floorCount++;
                }
                if (bounds.size.x >= 6f &&
                    bounds.size.y >= 1.5f &&
                    bounds.size.z <= 2.1f)
                {
                    rearCount++;
                }
                if (bounds.size.z >= 6f &&
                    bounds.size.y >= 1.5f &&
                    bounds.size.x <= 2.1f)
                {
                    sideCount++;
                }
            }

            if (floorCount < 1 || rearCount < 1 || sideCount < 2)
            {
                context.Result.Error(
                    "P17V101",
                    "Grenade cell needs one floor, one rear wall and two side " +
                    "primitive containment walls.");
            }

            if (hasBounds && context.HasBoundaryBounds &&
                (!ContainsHorizontal(
                     context.BoundaryBounds,
                     combined.min) ||
                 !ContainsHorizontal(
                     context.BoundaryBounds,
                     combined.max)))
            {
                context.Result.Error(
                    "P17V102",
                    "Grenade containment extends beyond the closed map boundary.");
            }
        }

        private static void ValidateCollisionServiceBay(
            ValidationContext context)
        {
            Transform service = context.GetZone("Collision Service Bay");
            if (service == null)
            {
                return;
            }

            CollisionImpactEmitter[] emitters =
                service.GetComponentsInChildren<CollisionImpactEmitter>(true);
            DeformationCollisionReceiver[] receivers =
                service.GetComponentsInChildren<DeformationCollisionReceiver>(
                    true);
            Rigidbody[] bodies =
                service.GetComponentsInChildren<Rigidbody>(true);
            if (emitters.Length != 1 || receivers.Length < 1 ||
                bodies.Length < 1)
            {
                context.Result.Error(
                    "P17V110",
                    "Collision Service Bay requires one collision emitter, a " +
                    "deformation receiver and an owned Rigidbody.");
            }

            bool hasHeavyBody = false;
            for (int index = 0; index < bodies.Length; index++)
            {
                if (bodies[index].mass >= 10f)
                {
                    hasHeavyBody = true;
                }
            }
            if (!hasHeavyBody)
            {
                context.Result.Error(
                    "P17V111",
                    "Collision Service Bay has no configurable heavy body.");
            }

            Transform firing = context.GetZone("Protected Firing Position");
            if (TryGetHierarchyBounds(service, out Bounds serviceBounds) &&
                TryGetHierarchyBounds(firing, out Bounds firingBounds) &&
                serviceBounds.Intersects(firingBounds))
            {
                context.Result.Error(
                    "P17V112",
                    "Collision Service Bay overlaps the protected firing route.");
            }
        }

        private static void ValidateLightingAndAtmosphere(
            ValidationContext context)
        {
            Transform lighting = context.GetZone("Lighting & Atmosphere");
            if (lighting == null)
            {
                return;
            }

            Light[] lights = lighting.GetComponentsInChildren<Light>(true);
            context.Result.LightCount = lights.Length;
            int directionalCount = 0;
            int shadowedCount = 0;
            int mixedDirectionalCount = 0;
            for (int index = 0; index < lights.Length; index++)
            {
                Light light = lights[index];
                if (!light.enabled || !light.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (light.type == LightType.Directional)
                {
                    directionalCount++;
                    if (light.lightmapBakeType == LightmapBakeType.Mixed)
                    {
                        mixedDirectionalCount++;
                    }
                }

                if (light.shadows != LightShadows.None)
                {
                    shadowedCount++;
                }
            }

            if (directionalCount != 1 || mixedDirectionalCount != 1)
            {
                context.Result.Error(
                    "P17V120",
                    "Lighting must contain one mixed Directional key light.");
            }
            if (shadowedCount != 1)
            {
                context.Result.Error(
                    "P17V121",
                    "Polygon17 must have exactly one shadowed production light.");
            }

            LightProbeGroup[] lightProbeGroups =
                lighting.GetComponentsInChildren<LightProbeGroup>(true);
            context.Result.LightProbeGroupCount = lightProbeGroups.Length;
            int probePositionCount = 0;
            float minimumProbeY = float.MaxValue;
            float maximumProbeY = float.MinValue;
            for (int index = 0; index < lightProbeGroups.Length; index++)
            {
                Vector3[] positions = lightProbeGroups[index].probePositions;
                probePositionCount += positions != null ? positions.Length : 0;
                if (positions == null)
                {
                    continue;
                }

                for (int probeIndex = 0;
                     probeIndex < positions.Length;
                     probeIndex++)
                {
                    float worldY = lightProbeGroups[index].transform
                        .TransformPoint(positions[probeIndex]).y;
                    minimumProbeY = Mathf.Min(minimumProbeY, worldY);
                    maximumProbeY = Mathf.Max(maximumProbeY, worldY);
                }
            }
            context.Result.LightProbePositionCount = probePositionCount;
            if (lightProbeGroups.Length < 1 ||
                probePositionCount < 12 ||
                maximumProbeY - minimumProbeY < 0.8f)
            {
                context.Result.Error(
                    "P17V122",
                    "Lighting needs a non-coplanar LightProbeGroup with at least " +
                    "12 authored positions.");
            }

            ReflectionProbe[] reflectionProbes =
                lighting.GetComponentsInChildren<ReflectionProbe>(true);
            context.Result.ReflectionProbeCount = reflectionProbes.Length;
            if (reflectionProbes.Length < 1 || reflectionProbes.Length > 2)
            {
                context.Result.Error(
                    "P17V123",
                    "Lighting must contain one or two reflection probes.");
            }
            for (int index = 0; index < reflectionProbes.Length; index++)
            {
                ReflectionProbe probe = reflectionProbes[index];
                if (probe.mode == ReflectionProbeMode.Realtime)
                {
                    context.Result.Error(
                        "P17V124",
                        "Realtime reflection probes are not allowed in Polygon17.");
                }
                if (!probe.boxProjection || probe.resolution > 256)
                {
                    context.Result.Error(
                        "P17V125",
                        "Reflection probe must use box projection at <=256 resolution.");
                }
                if ((probe.mode == ReflectionProbeMode.Baked &&
                     probe.bakedTexture == null) ||
                    (probe.mode == ReflectionProbeMode.Custom &&
                     probe.customBakedTexture == null))
                {
                    context.Result.Error(
                        "P17V126",
                        "Reflection probe has no baked/custom texture.");
                }
            }

            Volume[] volumes =
                lighting.GetComponentsInChildren<Volume>(true);
            context.Result.VolumeCount = volumes.Length;
            Volume global = null;
            for (int index = 0; index < volumes.Length; index++)
            {
                if (volumes[index].isGlobal && volumes[index].enabled &&
                    volumes[index].gameObject.activeInHierarchy)
                {
                    if (global != null)
                    {
                        context.Result.Error(
                            "P17V127",
                            "Lighting must have only one active global Volume.");
                    }
                    global = volumes[index];
                }
            }

            if (global == null || global.sharedProfile == null)
            {
                context.Result.Error(
                    "P17V128",
                    "Lighting requires one global Volume with a dedicated profile.");
            }
            else
            {
                ValidateVolumeProfile(global.sharedProfile, context.Result);
            }

            ValidateSerializedLighting(context);
        }

        private static void ValidateVolumeProfile(
            VolumeProfile profile,
            ValidationAccumulator result)
        {
            string path = AssetDatabase.GetAssetPath(profile);
            if (string.IsNullOrEmpty(path) ||
                path.EndsWith(
                    "/DefaultVolumeProfile.asset",
                    StringComparison.OrdinalIgnoreCase))
            {
                result.Error(
                    "P17V129",
                    "Polygon17 must not reuse the template DefaultVolumeProfile.");
            }

            bool tonemapping = false;
            bool colorAdjustments = false;
            for (int index = 0; index < profile.components.Count; index++)
            {
                VolumeComponent component = profile.components[index];
                if (component == null || !component.active)
                {
                    continue;
                }

                string name = component.GetType().Name;
                if (name == "Tonemapping")
                {
                    tonemapping = true;
                }
                else if (name == "ColorAdjustments")
                {
                    colorAdjustments = true;
                }
                else if (name == "MotionBlur" ||
                         name == "DepthOfField" ||
                         name == "ChromaticAberration" ||
                         name == "FilmGrain" ||
                         name == "PaniniProjection" ||
                         name == "ScreenSpaceLensFlare")
                {
                    result.Error(
                        "P17V130",
                        "Expensive/distracting post effect must remain disabled: " +
                        name + ".");
                }
            }

            if (!tonemapping || !colorAdjustments)
            {
                result.Error(
                    "P17V131",
                    "Polygon17 Volume requires Tonemapping and ColorAdjustments.");
            }
        }

        private static void ValidateSerializedLighting(
            ValidationContext context)
        {
            string absolutePath = ResolveProjectAssetPath(ScenePath);
            string yaml = File.ReadAllText(absolutePath, Encoding.UTF8);
            Match renderSettings = Regex.Match(
                yaml,
                "(?ms)^--- !u!104 .*?^RenderSettings:\\s*$" +
                "(?<body>.*?)(?=^--- !u!|\\z)");
            if (!renderSettings.Success)
            {
                context.Result.Error(
                    "P17V132",
                    "Serialized Polygon17 RenderSettings block is missing.");
                return;
            }

            string body = renderSettings.Groups["body"].Value;
            if (ReadYamlInt(body, "m_Fog", -1) != 1 ||
                ReadYamlInt(body, "m_FogMode", -1) !=
                (int)FogMode.Linear)
            {
                context.Result.Error(
                    "P17V133",
                    "Polygon17 must use enabled linear fog.");
            }

            float start = ReadYamlFloat(
                body,
                "m_LinearFogStart",
                float.NaN);
            float end = ReadYamlFloat(
                body,
                "m_LinearFogEnd",
                float.NaN);
            if (!IsFinite(start) || !IsFinite(end) ||
                start < 40f || start > 75f ||
                end < 110f || end > 180f ||
                end - start < 50f)
            {
                context.Result.Error(
                    "P17V134",
                    "Linear fog must retain a moderate 40–75 m start and " +
                    "110–180 m end range.");
            }

            Match skybox = Regex.Match(
                body,
                "(?m)^  m_SkyboxMaterial: \\{fileID: (?<file>-?\\d+), " +
                "guid: (?<guid>[0-9a-f]+),");
            if (!skybox.Success ||
                skybox.Groups["file"].Value == "0" ||
                IsZeroGuid(skybox.Groups["guid"].Value))
            {
                context.Result.Error(
                    "P17V135",
                    "Polygon17 must reference a first-party quarry skybox material.");
            }

            Match lightmapSettings = Regex.Match(
                yaml,
                "(?ms)^--- !u!157 .*?^LightmapSettings:\\s*$" +
                "(?<body>.*?)(?=^--- !u!|\\z)");
            if (lightmapSettings.Success)
            {
                Match lightingSettings = Regex.Match(
                    lightmapSettings.Groups["body"].Value,
                    "(?m)^  m_LightingSettings: \\{fileID: (?<file>-?\\d+)" +
                    "(?:, guid: (?<guid>[0-9a-f]+))?");
                if (!lightingSettings.Success ||
                    lightingSettings.Groups["file"].Value == "0")
                {
                    context.Result.Warning(
                        "P17W120",
                        "Polygon17 has no dedicated LightingSettings asset.");
                }
            }
        }

        private static void ValidateSignageAndLicenses(
            ValidationContext context)
        {
            Transform signage = context.GetZone("Signage");
            if (signage == null)
            {
                return;
            }

            TMP_Text[] texts =
                signage.GetComponentsInChildren<TMP_Text>(true);
            context.Result.SignCount = texts.Length;
            var combined = new StringBuilder();
            for (int index = 0; index < texts.Length; index++)
            {
                TMP_Text text = texts[index];
                combined.Append(' ')
                    .Append(NormalizeSignText(text.text));
                if (text.font == null)
                {
                    context.Result.Error(
                        "P17V140",
                        "Signage text has no TMP font asset: '" +
                        GetHierarchyPath(text.transform) + "'.");
                    continue;
                }

                Font source = text.font.sourceFontFile;
                string sourcePath =
                    source != null
                        ? AssetDatabase.GetAssetPath(source)
                        : string.Empty;
                if (!PathsEqual(sourcePath, RajdhaniSemiBoldPath) &&
                    text.font.name.IndexOf(
                        "Rajdhani",
                        StringComparison.OrdinalIgnoreCase) < 0)
                {
                    context.Result.Error(
                        "P17V141",
                        "Production signage must use the approved Rajdhani font: '" +
                        GetHierarchyPath(text.transform) + "'.");
                }
            }

            string allText = combined.ToString();
            for (int index = 0; index < RequiredSignTexts.Length; index++)
            {
                string required =
                    NormalizeSignText(RequiredSignTexts[index]);
                if (allText.IndexOf(
                        required,
                        StringComparison.Ordinal) < 0)
                {
                    context.Result.Error(
                        "P17V142",
                        "Missing required signage text '" +
                        RequiredSignTexts[index] + "'.");
                }
            }

            if (texts.Length < RequiredSignTexts.Length)
            {
                context.Result.Warning(
                    "P17W140",
                    "Several navigation labels share text objects; verify distant " +
                    "readability in rendered QA.");
            }

            if (AssetDatabase.LoadAssetAtPath<Font>(
                    RajdhaniSemiBoldPath) == null ||
                AssetDatabase.LoadAssetAtPath<TextAsset>(
                    RajdhaniLicensePath) == null)
            {
                context.Result.Error(
                    "P17V143",
                    "Rajdhani source font or local OFL notice is missing.");
            }
        }

        private static void ValidateReservedLayers(ValidationContext context)
        {
            int playerWeaponLayer = LayerMask.NameToLayer("PlayerWeapon");
            int replayGhostLayer = LayerMask.NameToLayer("ReplayGhost");
            if (playerWeaponLayer != 8 || replayGhostLayer != 9)
            {
                context.Result.Error(
                    "P17V150",
                    "PlayerWeapon and ReplayGhost must remain on layers 8 and 9.");
            }

            for (int index = 0;
                 index < context.TargetRoots.Count;
                 index++)
            {
                Collider[] targetColliders =
                    context.TargetRoots[index]
                        .GetComponentsInChildren<Collider>(true);
                for (int colliderIndex = 0;
                     colliderIndex < targetColliders.Length;
                     colliderIndex++)
                {
                    int layer =
                        targetColliders[colliderIndex].gameObject.layer;
                    if (layer == playerWeaponLayer ||
                        layer == replayGhostLayer)
                    {
                        context.Result.Error(
                            "P17V151",
                            "Target collider is on a projectile-excluded layer: '" +
                            GetHierarchyPath(
                                targetColliders[colliderIndex].transform) +
                            "'.");
                    }
                }
            }
        }

        private static void ValidateMarkDistance(
            Transform mark,
            Transform target,
            float expectedMeters,
            string code,
            ValidationAccumulator result)
        {
            if (mark == null || target == null)
            {
                return;
            }

            float distance = HorizontalDistance(
                mark.position,
                target.position);
            if (Mathf.Abs(distance - expectedMeters) > 1f)
            {
                result.Error(
                    code,
                    "'" + mark.name + "' is " +
                    distance.ToString("F2", CultureInfo.InvariantCulture) +
                    " m from its target instead of " +
                    expectedMeters.ToString(
                        "F0",
                        CultureInfo.InvariantCulture) +
                    " m.");
            }
        }

        private static bool HasFloorSupport(
            Vector3 point,
            List<Collider> colliders,
            float maximumGap)
        {
            for (int index = 0; index < colliders.Count; index++)
            {
                Collider collider = colliders[index];
                if (collider == null || !collider.enabled ||
                    collider.isTrigger ||
                    !collider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Bounds bounds = collider.bounds;
                if (point.x < bounds.min.x - 0.05f ||
                    point.x > bounds.max.x + 0.05f ||
                    point.z < bounds.min.z - 0.05f ||
                    point.z > bounds.max.z + 0.05f)
                {
                    continue;
                }

                float gap = point.y - bounds.max.y;
                if (gap >= -0.08f && gap <= maximumGap)
                {
                    return true;
                }
            }

            return false;
        }

        private static void RequireObjectReference(
            SerializedProperty property,
            Transform expected,
            ValidationAccumulator result,
            string code,
            string label)
        {
            Transform actual = property != null
                ? ResolveTransform(property.objectReferenceValue)
                : null;
            if (actual != expected)
            {
                result.Error(code, label + " reference is incorrect.");
            }
        }

        private static void RequireTransformArray(
            SerializedProperty property,
            Transform[] expected,
            ValidationAccumulator result,
            string code,
            string label)
        {
            if (property == null || !property.isArray ||
                property.arraySize != expected.Length)
            {
                result.Error(
                    code,
                    label + " must contain exactly " +
                    expected.Length + " references.");
                return;
            }

            for (int index = 0; index < expected.Length; index++)
            {
                Transform actual = ResolveTransform(
                    property.GetArrayElementAtIndex(index)
                        .objectReferenceValue);
                if (actual != expected[index])
                {
                    result.Error(
                        code,
                        label + "[" + index + "] reference is incorrect.");
                }
            }
        }

        private static Transform ResolveTransform(UnityEngine.Object value)
        {
            if (value is GameObject gameObject)
            {
                return gameObject.transform;
            }

            if (value is Component component)
            {
                return component.transform;
            }

            return null;
        }

        private static Component FindComponentByTypeName(
            GameObject gameObject,
            string typeName)
        {
            MonoBehaviour[] behaviours =
                gameObject.GetComponents<MonoBehaviour>();
            Component match = null;
            for (int index = 0; index < behaviours.Length; index++)
            {
                MonoBehaviour behaviour = behaviours[index];
                if (behaviour == null ||
                    behaviour.GetType().Name != typeName)
                {
                    continue;
                }

                if (match != null)
                {
                    return null;
                }
                match = behaviour;
            }

            return match;
        }

        private static Camera FindNamedComponent(
            Camera[] cameras,
            string name)
        {
            for (int index = 0; index < cameras.Length; index++)
            {
                if (cameras[index].name == name)
                {
                    return cameras[index];
                }
            }
            return null;
        }

        private static Transform FindUniqueRoot(
            Scene scene,
            string name,
            ValidationAccumulator result,
            string code)
        {
            Transform match = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                if (roots[index].name != name)
                {
                    continue;
                }

                if (match != null)
                {
                    result.Error(
                        code,
                        "Duplicate scene root '" + name + "'.");
                    return null;
                }
                match = roots[index].transform;
            }

            if (match == null)
            {
                result.Error(
                    code,
                    "Missing scene root '" + name + "'.");
            }
            return match;
        }

        private static Transform FindDirectChild(
            Transform parent,
            string name)
        {
            Transform match = null;
            for (int index = 0; index < parent.childCount; index++)
            {
                Transform child = parent.GetChild(index);
                if (child.name != name)
                {
                    continue;
                }

                if (match != null)
                {
                    return null;
                }
                match = child;
            }
            return match;
        }

        private static Transform FindUniqueDescendant(
            Transform parent,
            string name,
            ValidationAccumulator result,
            string code)
        {
            if (parent == null)
            {
                return null;
            }

            Transform match = null;
            Transform[] descendants =
                parent.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < descendants.Length; index++)
            {
                if (descendants[index] == parent ||
                    descendants[index].name != name)
                {
                    continue;
                }

                if (match != null)
                {
                    result.Error(
                        code,
                        "Duplicate required transform '" + name + "'.");
                    return null;
                }
                match = descendants[index];
            }

            if (match == null)
            {
                result.Error(
                    code,
                    "Missing required transform '" + name + "'.");
            }
            return match;
        }

        private static Transform FindUniqueInSceneByName(
            Scene scene,
            string name,
            ValidationAccumulator result,
            string code)
        {
            Transform match = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0;
                 rootIndex < roots.Length;
                 rootIndex++)
            {
                Transform[] transforms =
                    roots[rootIndex]
                        .GetComponentsInChildren<Transform>(true);
                for (int index = 0; index < transforms.Length; index++)
                {
                    if (transforms[index].name != name)
                    {
                        continue;
                    }

                    if (match != null)
                    {
                        result.Error(
                            code,
                            "Duplicate scene object '" + name + "'.");
                        return null;
                    }
                    match = transforms[index];
                }
            }

            if (match == null)
            {
                result.Error(
                    code,
                    "Missing scene object '" + name + "'.");
            }
            return match;
        }

        private static List<T> FindComponentsInScene<T>(Scene scene)
            where T : Component
        {
            var result = new List<T>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int index = 0; index < roots.Length; index++)
            {
                result.AddRange(
                    roots[index].GetComponentsInChildren<T>(true));
            }
            return result;
        }

        private static void AddComponents<T>(
            Transform root,
            List<T> destination)
            where T : Component
        {
            if (root != null)
            {
                destination.AddRange(
                    root.GetComponentsInChildren<T>(true));
            }
        }

        private static bool TryGetHierarchyBounds(
            Transform root,
            out Bounds bounds)
        {
            bounds = default;
            if (root == null)
            {
                return false;
            }

            bool hasBounds = false;
            Collider[] colliders =
                root.GetComponentsInChildren<Collider>(true);
            for (int index = 0; index < colliders.Length; index++)
            {
                if (!colliders[index].enabled ||
                    !colliders[index].gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    bounds = colliders[index].bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(colliders[index].bounds);
                }
            }
            return hasBounds;
        }

        private static bool IsDescendantOrSelf(
            Transform candidate,
            Transform root)
        {
            if (candidate == null || root == null)
            {
                return false;
            }

            Transform current = candidate;
            while (current != null)
            {
                if (current == root)
                {
                    return true;
                }
                current = current.parent;
            }
            return false;
        }

        private static bool ContainsHorizontal(
            Bounds bounds,
            Vector3 point)
        {
            return point.x >= bounds.min.x &&
                   point.x <= bounds.max.x &&
                   point.z >= bounds.min.z &&
                   point.z <= bounds.max.z;
        }

        private static bool IsIdentityTransform(Transform transform)
        {
            return transform.localPosition.sqrMagnitude < 0.000001f &&
                   Quaternion.Angle(
                       transform.localRotation,
                       Quaternion.identity) < 0.001f &&
                   (transform.localScale - Vector3.one).sqrMagnitude <
                   0.000001f;
        }

        private static float HorizontalDistance(
            Vector3 left,
            Vector3 right)
        {
            float x = left.x - right.x;
            float z = left.z - right.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        private static string GetHierarchyPath(Transform transform)
        {
            if (transform == null)
            {
                return "<null>";
            }

            var names = new List<string>();
            Transform current = transform;
            while (current != null)
            {
                names.Add(current.name);
                current = current.parent;
            }
            names.Reverse();
            return string.Join("/", names);
        }

        private static string NormalizeSignText(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            string upper = value.ToUpperInvariant();
            return Regex.Replace(upper, "\\s+", " ").Trim();
        }

        private static int ReadYamlInt(
            string yaml,
            string key,
            int fallback)
        {
            Match match = Regex.Match(
                yaml,
                "(?m)^  " + Regex.Escape(key) +
                ":\\s*(?<value>-?\\d+)\\s*$");
            return match.Success &&
                   int.TryParse(
                       match.Groups["value"].Value,
                       NumberStyles.Integer,
                       CultureInfo.InvariantCulture,
                       out int value)
                ? value
                : fallback;
        }

        private static float ReadYamlFloat(
            string yaml,
            string key,
            float fallback)
        {
            Match match = Regex.Match(
                yaml,
                "(?m)^  " + Regex.Escape(key) +
                ":\\s*(?<value>[-+0-9.eE]+)\\s*$");
            return match.Success &&
                   float.TryParse(
                       match.Groups["value"].Value,
                       NumberStyles.Float,
                       CultureInfo.InvariantCulture,
                       out float value)
                ? value
                : fallback;
        }

        private static bool IsZeroGuid(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return true;
            }

            for (int index = 0; index < value.Length; index++)
            {
                if (value[index] != '0')
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool PathsEqual(string left, string right)
        {
            return string.Equals(
                NormalizeAssetPath(left),
                NormalizeAssetPath(right),
                StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeAssetPath(string path)
        {
            return string.IsNullOrEmpty(path)
                ? string.Empty
                : path.Replace('\\', '/');
        }

        private static string ResolveProjectAssetPath(string assetPath)
        {
            string projectRoot = Directory.GetParent(
                Application.dataPath).FullName;
            string absolute = Path.GetFullPath(
                Path.Combine(
                    projectRoot,
                    assetPath.Replace('/', Path.DirectorySeparatorChar)));
            string guardedRoot = Path.GetFullPath(projectRoot)
                .TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            if (!absolute.StartsWith(
                    guardedRoot,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Resolved scene path escaped the project root.");
            }
            return absolute;
        }

        private sealed class ValidationContext
        {
            internal ValidationContext(
                Scene scene,
                ValidationAccumulator result)
            {
                Scene = scene;
                Result = result;
            }

            internal Scene Scene { get; }
            internal ValidationAccumulator Result { get; }
            internal Dictionary<string, Transform> Zones { get; } =
                new Dictionary<string, Transform>(StringComparer.Ordinal);
            internal List<Transform> TargetRoots { get; } =
                new List<Transform>(5);
            internal List<Collider> EnvironmentColliders { get; } =
                new List<Collider>(64);
            internal Transform ProductionRoot { get; set; }
            internal Transform DeployedTargetAnchor { get; set; }
            internal Transform PlayerRoot { get; set; }
            internal Bounds BoundaryBounds { get; set; }
            internal bool HasBoundaryBounds { get; set; }

            internal Transform GetZone(string name)
            {
                return Zones.TryGetValue(name, out Transform value)
                    ? value
                    : null;
            }
        }

        private sealed class ValidationAccumulator
        {
            private readonly List<string> errors = new List<string>();
            private readonly List<string> warnings = new List<string>();

            internal int ZoneCount;
            internal int LogicalTargetCount;
            internal int ActiveTargetRootCount;
            internal int PrimitiveColliderCount;
            internal int BoundaryColliderCount;
            internal int CameraCount;
            internal int AudioListenerCount;
            internal int ClearSightlineCount;
            internal int EnvironmentMeshCount;
            internal int FactoryMeshCount;
            internal int CityMeshCount;
            internal int SharedMaterialCount;
            internal int LightCount;
            internal int ReflectionProbeCount;
            internal int LightProbeGroupCount;
            internal int LightProbePositionCount;
            internal int VolumeCount;
            internal int SignCount;

            internal void Error(string code, string message)
            {
                errors.Add("[" + code + "] " + message);
            }

            internal void Warning(string code, string message)
            {
                warnings.Add("[" + code + "] " + message);
            }

            internal Polygon17ValidationReport Finish()
            {
                errors.Sort(StringComparer.Ordinal);
                warnings.Sort(StringComparer.Ordinal);
                return new Polygon17ValidationReport(
                    errors.ToArray(),
                    warnings.ToArray(),
                    new Polygon17ValidationMetrics(
                        ZoneCount,
                        LogicalTargetCount,
                        ActiveTargetRootCount,
                        PrimitiveColliderCount,
                        BoundaryColliderCount,
                        CameraCount,
                        AudioListenerCount,
                        ClearSightlineCount,
                        EnvironmentMeshCount,
                        FactoryMeshCount,
                        CityMeshCount,
                        SharedMaterialCount,
                        LightCount,
                        ReflectionProbeCount,
                        LightProbeGroupCount,
                        LightProbePositionCount,
                        VolumeCount,
                        SignCount));
            }
        }

        private struct PolygonSceneLease : IDisposable
        {
            private PolygonSceneLease(Scene scene, bool openedByValidator)
            {
                Scene = scene;
                opened = openedByValidator;
            }

            private readonly bool opened;

            internal Scene Scene { get; }

            internal static PolygonSceneLease Acquire()
            {
                for (int index = 0;
                     index < SceneManager.sceneCount;
                     index++)
                {
                    Scene loaded = SceneManager.GetSceneAt(index);
                    if (loaded.isLoaded &&
                        PathsEqual(loaded.path, ScenePath))
                    {
                        return new PolygonSceneLease(loaded, false);
                    }
                }

                Scene scene = EditorSceneManager.OpenScene(
                    ScenePath,
                    OpenSceneMode.Additive);
                return new PolygonSceneLease(scene, true);
            }

            public void Dispose()
            {
                if (opened && Scene.IsValid() && Scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(Scene, true);
                }
            }
        }
    }

    public readonly struct Polygon17ValidationMetrics
    {
        public Polygon17ValidationMetrics(
            int zoneCount,
            int logicalTargetCount,
            int activeTargetRootCount,
            int primitiveColliderCount,
            int boundaryColliderCount,
            int cameraCount,
            int audioListenerCount,
            int clearSightlineCount,
            int environmentMeshCount,
            int factoryMeshCount,
            int cityMeshCount,
            int sharedMaterialCount,
            int lightCount,
            int reflectionProbeCount,
            int lightProbeGroupCount,
            int lightProbePositionCount,
            int volumeCount,
            int signCount)
        {
            ZoneCount = zoneCount;
            LogicalTargetCount = logicalTargetCount;
            ActiveTargetRootCount = activeTargetRootCount;
            PrimitiveColliderCount = primitiveColliderCount;
            BoundaryColliderCount = boundaryColliderCount;
            CameraCount = cameraCount;
            AudioListenerCount = audioListenerCount;
            ClearSightlineCount = clearSightlineCount;
            EnvironmentMeshCount = environmentMeshCount;
            FactoryMeshCount = factoryMeshCount;
            CityMeshCount = cityMeshCount;
            SharedMaterialCount = sharedMaterialCount;
            LightCount = lightCount;
            ReflectionProbeCount = reflectionProbeCount;
            LightProbeGroupCount = lightProbeGroupCount;
            LightProbePositionCount = lightProbePositionCount;
            VolumeCount = volumeCount;
            SignCount = signCount;
        }

        public int ZoneCount { get; }
        public int LogicalTargetCount { get; }
        public int ActiveTargetRootCount { get; }
        public int PrimitiveColliderCount { get; }
        public int BoundaryColliderCount { get; }
        public int CameraCount { get; }
        public int AudioListenerCount { get; }
        public int ClearSightlineCount { get; }
        public int EnvironmentMeshCount { get; }
        public int FactoryMeshCount { get; }
        public int CityMeshCount { get; }
        public int SharedMaterialCount { get; }
        public int LightCount { get; }
        public int ReflectionProbeCount { get; }
        public int LightProbeGroupCount { get; }
        public int LightProbePositionCount { get; }
        public int VolumeCount { get; }
        public int SignCount { get; }

        internal void AppendTo(StringBuilder builder)
        {
            builder.Append("zones=").Append(ZoneCount)
                .Append("|targets=").Append(LogicalTargetCount)
                .Append('/').Append(ActiveTargetRootCount)
                .Append("|colliders=").Append(PrimitiveColliderCount)
                .Append('/').Append(BoundaryColliderCount)
                .Append("|camera=").Append(CameraCount)
                .Append('/').Append(AudioListenerCount)
                .Append("|sight=").Append(ClearSightlineCount)
                .Append("|env=").Append(EnvironmentMeshCount)
                .Append('/').Append(FactoryMeshCount)
                .Append('/').Append(CityMeshCount)
                .Append("|materials=").Append(SharedMaterialCount)
                .Append("|light=").Append(LightCount)
                .Append('/').Append(ReflectionProbeCount)
                .Append('/').Append(LightProbeGroupCount)
                .Append('/').Append(LightProbePositionCount)
                .Append("|volume=").Append(VolumeCount)
                .Append("|signs=").Append(SignCount);
        }
    }

    public sealed class Polygon17ValidationReport
    {
        internal Polygon17ValidationReport(
            string[] errors,
            string[] warnings,
            Polygon17ValidationMetrics metrics)
        {
            Errors = errors ?? Array.Empty<string>();
            Warnings = warnings ?? Array.Empty<string>();
            Metrics = metrics;

            var builder = new StringBuilder();
            Metrics.AppendTo(builder);
            for (int index = 0; index < Errors.Length; index++)
            {
                builder.Append("|E:").Append(Errors[index]);
            }
            for (int index = 0; index < Warnings.Length; index++)
            {
                builder.Append("|W:").Append(Warnings[index]);
            }
            SemanticSignature = builder.ToString();
        }

        public bool IsValid => Errors.Length == 0;
        public string[] Errors { get; }
        public string[] Warnings { get; }
        public Polygon17ValidationMetrics Metrics { get; }
        public string SemanticSignature { get; }

        public override string ToString()
        {
            var builder = new StringBuilder();
            builder.Append("[ImpactLab] Polygon17 read-only validation ")
                .Append(IsValid ? "PASSED" : "FAILED")
                .Append(" — ")
                .Append(SemanticSignature);
            return builder.ToString();
        }
    }
}
