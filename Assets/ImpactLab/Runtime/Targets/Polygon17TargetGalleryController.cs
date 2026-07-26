using System;
using ImpactLab.Deformation;
using UnityEngine;

namespace ImpactLab.Targets
{
    /// <summary>
    /// Immutable value emitted after the five-slot Polygon17 gallery changes its deployed target.
    /// The primary target ID is the representative DeformableMesh selected in TargetService;
    /// multi-shell targets retain all of their instance-owned runtime meshes.
    /// </summary>
    public readonly struct TargetGallerySelection
    {
        internal TargetGallerySelection(
            int previousSlotIndex,
            int selectedSlotIndex,
            uint selectedPrimaryTargetId)
        {
            PreviousSlotIndex = previousSlotIndex;
            SelectedSlotIndex = selectedSlotIndex;
            SelectedPrimaryTargetId = selectedPrimaryTargetId;
        }

        public int PreviousSlotIndex { get; }

        public int SelectedSlotIndex { get; }

        public uint SelectedPrimaryTargetId { get; }
    }

    /// <summary>
    /// Authoritative, allocation-free-on-read snapshot for one persistent logical gallery slot.
    /// ChangedVertexCount is an exact comparison against each runtime mesh's original positions;
    /// it is intentionally not the cumulative affected-vertex profiler counter.
    /// </summary>
    public readonly struct TargetGallerySlotMetrics
    {
        internal TargetGallerySlotMetrics(
            int slotIndex,
            uint primaryTargetId,
            string displayName,
            string materialProfileName,
            bool hasMixedMaterialProfiles,
            ColliderUpdatePolicy colliderPolicy,
            bool hasMixedColliderPolicies,
            int deformableCount,
            int totalVertexCount,
            int changedVertexCount)
        {
            SlotIndex = slotIndex;
            PrimaryTargetId = primaryTargetId;
            DisplayName = displayName;
            MaterialProfileName = materialProfileName;
            HasMixedMaterialProfiles = hasMixedMaterialProfiles;
            ColliderPolicy = colliderPolicy;
            HasMixedColliderPolicies = hasMixedColliderPolicies;
            DeformableCount = deformableCount;
            TotalVertexCount = totalVertexCount;
            ChangedVertexCount = changedVertexCount;
        }

        public int SlotIndex { get; }
        public uint PrimaryTargetId { get; }
        public string DisplayName { get; }
        public string MaterialProfileName { get; }
        public bool HasMixedMaterialProfiles { get; }
        public ColliderUpdatePolicy ColliderPolicy { get; }
        public bool HasMixedColliderPolicies { get; }
        public int DeformableCount { get; }
        public int TotalVertexCount { get; }
        public int ChangedVertexCount { get; }
        public float ChangedVertexPercent => TotalVertexCount > 0
            ? ChangedVertexCount * 100f / TotalVertexCount
            : 0f;
    }

    /// <summary>
    /// Scene-owned five-slot presentation controller for Polygon17. Selection only changes the
    /// world pose of already-instantiated target roots. It never toggles a target GameObject,
    /// creates or destroys one, or replaces a runtime Mesh, so accumulated deformation survives
    /// every slot change.
    /// </summary>
    [AddComponentMenu("Impact Lab/Targets/Polygon17 Target Gallery Controller")]
    [DefaultExecutionOrder(-250)]
    [DisallowMultipleComponent]
    public sealed class Polygon17TargetGalleryController : MonoBehaviour
    {
        public const int RequiredLogicalTargetCount = 5;

        private const float UnitScaleTolerance = 0.001f;
        private const string NotInitializedDiagnostic = "NOT INITIALIZED";
        private const string ReadyDiagnostic = "READY";
        private const string TargetServiceUnavailableDiagnostic =
            "READY // TARGET SERVICE UNAVAILABLE";
        private const string TargetServicePendingDiagnostic =
            "READY // TARGET SERVICE PRIMARY ID PENDING";
        private const string MixedValueLabel = "MIXED";
        private const string SelectionBlockedDiagnostic =
            "SELECTION BLOCKED // PLAYER CLEARANCE";
        private static readonly int BaseColorProperty =
            Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");
        private static readonly string[] SlotDisplayNames =
        {
            "WOODEN GATE",
            "BASALT BOULDER",
            "CORRUGATED STEEL DOOR",
            "CONCRETE JERSEY BARRIER",
            "SOFT SANDBAG WALL"
        };

        [Header("Gallery Anchors")]
        [SerializeField]
        [Tooltip("World-space socket used by the currently selected target in the central Material Test Bay.")]
        private Transform deployedTargetAnchor;

        [SerializeField]
        [Tooltip("Exactly five world-space storage sockets, ordered T01 Wood through T05 Soft.")]
        private Transform[] storageAnchors =
            new Transform[RequiredLogicalTargetCount];

        [Header("Logical Targets")]
        [SerializeField]
        [Tooltip("Exactly five already-instantiated target roots. Roots remain active while stored and deployed.")]
        private Transform[] targetRoots =
            new Transform[RequiredLogicalTargetCount];

        [SerializeField]
        [Tooltip("Representative DeformableMesh stable IDs for T01 through T05. T05 may contain additional shell IDs.")]
        private uint[] primaryTargetIds =
            new uint[RequiredLogicalTargetCount];

        [SerializeField]
        [Range(0, RequiredLogicalTargetCount - 1)]
        [Tooltip("Logical slot deployed when the scene starts. Zero is T01 Wood.")]
        private int initialSelectedSlot;

        [Header("Selection Safety and Highlight")]
        [SerializeField]
        [Tooltip("Optional player collider used to reject a gallery pose transaction that would place any target inside the player.")]
        private Collider selectionSafetyCollider;

        [SerializeField]
        [Range(0f, 2f)]
        [Tooltip("Extra clearance around the player collider used by selection safety, in metres.")]
        private float selectionSafetyMarginMeters = 0.25f;

        [SerializeField]
        [ColorUsage(showAlpha: false, hdr: false)]
        [Tooltip("MaterialPropertyBlock tint blended onto every renderer of the selected target. Shared materials are never modified.")]
        private Color selectedHighlightColor = new Color(0.12f, 0.86f, 1f, 1f);

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Strength of the selected target MaterialPropertyBlock tint.")]
        private float selectedHighlightStrength = 0.42f;

        [Header("Runtime Diagnostics (read-only during Play)")]
        [SerializeField]
        [Tooltip("True after all five roots, anchors and representative IDs pass validation.")]
        private bool configurationValid;

        [SerializeField]
        [Tooltip("Currently deployed logical slot index, or -1 before initialization.")]
        private int selectedSlotIndex = -1;

        [SerializeField]
        [Tooltip("Representative stable target ID synchronized with TargetService.")]
        private uint selectedPrimaryTargetId;

        [SerializeField]
        [Tooltip("Successful runtime selection changes since initialization.")]
        private long selectionCount;

        [SerializeField]
        [Tooltip("True when TargetService currently points at the selected logical target's representative mesh.")]
        private bool targetServiceSynchronized;

        [SerializeField]
        [Tooltip("Latest configuration or TargetService synchronization status.")]
        private string diagnosticStatus = NotInitializedDiagnostic;

        private DeformableMesh[][] slotDeformables;
        private DeformableMesh[] allGalleryDeformables;
        private Renderer[][] slotRenderers;
        private Collider[][] slotColliders;
        private Color[][] slotRendererBaseColors;
        private MaterialPropertyBlock[][] slotRendererPropertyBlocks;
        private Bounds[] slotLocalSafetyBounds;
        private bool[] slotHasLocalSafetyBounds;
        private TargetGallerySlotMetrics[] slotMetricsCache;
        private long[][] slotMetricGenerations;
        private bool[] slotMetricsValid;
        private bool initialized;
        private bool initializationFailureLogged;
        private bool lastSelectionBlockedForSafety;

        public event Action<TargetGallerySelection> SelectionChanged;

        public int LogicalTargetCount =>
            targetRoots != null ? targetRoots.Length : 0;

        public Transform DeployedTargetAnchor => deployedTargetAnchor;

        public int StorageAnchorCount =>
            storageAnchors != null ? storageAnchors.Length : 0;

        public int SelectedSlotIndex => selectedSlotIndex;

        public uint SelectedPrimaryTargetId => selectedPrimaryTargetId;

        public Transform SelectedTargetRoot =>
            IsValidSlotIndex(selectedSlotIndex)
                ? targetRoots[selectedSlotIndex]
                : null;

        public long SelectionCount => selectionCount;

        public bool ConfigurationValid => configurationValid;

        public bool TargetServiceSynchronized => targetServiceSynchronized;

        public string DiagnosticStatus => diagnosticStatus;

        public Collider SelectionSafetyCollider => selectionSafetyCollider;

        public bool LastSelectionBlockedForSafety => lastSelectionBlockedForSafety;

        private void Awake()
        {
            TryInitialize(out _);
        }

        private void OnEnable()
        {
            if (!initialized)
            {
                TryInitialize(out _);
            }
        }

        private void Start()
        {
            if (!initialized && !TryInitialize(out string error))
            {
                ReportInitializationFailureWhenSceneIsLoaded(error);
            }
        }

        private void LateUpdate()
        {
            if (!initialized)
            {
                if (!TryInitialize(out string error))
                {
                    ReportInitializationFailureWhenSceneIsLoaded(error);
                    return;
                }
            }

            if (initialized && !targetServiceSynchronized)
            {
                TrySynchronizeTargetService(ResolveTargetService());
            }
        }

        private void ReportInitializationFailureWhenSceneIsLoaded(
            string error)
        {
            if (initializationFailureLogged)
            {
                return;
            }

            var ownerScene = gameObject.scene;
            if (ownerScene.IsValid() && !ownerScene.isLoaded)
            {
                return;
            }

            initializationFailureLogged = true;
            Debug.LogError(
                "[ImpactLab] Polygon17 target gallery initialization failed: " +
                error,
                this);
        }

        private void OnValidate()
        {
            initialSelectedSlot = Mathf.Clamp(
                initialSelectedSlot,
                0,
                RequiredLogicalTargetCount - 1);
            selectionSafetyMarginMeters = Mathf.Clamp(
                selectionSafetyMarginMeters,
                0f,
                2f);
            selectedHighlightStrength = Mathf.Clamp01(selectedHighlightStrength);
            configurationValid = TryValidateConfiguration(out string error);
            if (!Application.isPlaying)
            {
                diagnosticStatus = configurationValid
                    ? ReadyDiagnostic
                    : error;
            }
        }

        public Transform GetTargetRoot(int slotIndex)
        {
            return IsValidSlotIndex(slotIndex) ? targetRoots[slotIndex] : null;
        }

        public Transform GetStorageAnchor(int slotIndex)
        {
            return storageAnchors != null &&
                   slotIndex >= 0 &&
                   slotIndex < storageAnchors.Length
                ? storageAnchors[slotIndex]
                : null;
        }

        public uint GetPrimaryTargetId(int slotIndex)
        {
            return primaryTargetIds != null &&
                   slotIndex >= 0 &&
                   slotIndex < primaryTargetIds.Length
                ? primaryTargetIds[slotIndex]
                : 0u;
        }

        public int GetDeformableCount(int slotIndex)
        {
            EnsureDeformableCache();
            return slotDeformables != null &&
                   slotIndex >= 0 &&
                   slotIndex < slotDeformables.Length &&
                   slotDeformables[slotIndex] != null
                ? slotDeformables[slotIndex].Length
                : 0;
        }

        public DeformableMesh GetDeformable(int slotIndex, int deformableIndex)
        {
            EnsureDeformableCache();
            if (slotDeformables == null ||
                slotIndex < 0 ||
                slotIndex >= slotDeformables.Length)
            {
                return null;
            }

            DeformableMesh[] deformables = slotDeformables[slotIndex];
            return deformables != null &&
                   deformableIndex >= 0 &&
                   deformableIndex < deformables.Length
                ? deformables[deformableIndex]
                : null;
        }

        public string GetDisplayName(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < SlotDisplayNames.Length
                ? SlotDisplayNames[slotIndex]
                : string.Empty;
        }

        public bool TryGetSlotMetrics(
            int slotIndex,
            out TargetGallerySlotMetrics metrics)
        {
            metrics = default;
            EnsureDeformableCache();
            if (!IsValidSlotIndex(slotIndex) ||
                slotDeformables == null ||
                slotDeformables[slotIndex] == null)
            {
                return false;
            }

            DeformableMesh[] deformables = slotDeformables[slotIndex];
            if (IsMetricsCacheCurrent(slotIndex, deformables))
            {
                metrics = slotMetricsCache[slotIndex];
                return true;
            }

            int totalVertexCount = 0;
            int changedVertexCount = 0;
            string profileName = string.Empty;
            bool mixedProfiles = false;
            ColliderUpdatePolicy colliderPolicy = ColliderUpdatePolicy.StaticProxy;
            bool hasColliderPolicy = false;
            bool mixedColliderPolicies = false;

            for (int deformableIndex = 0;
                 deformableIndex < deformables.Length;
                 deformableIndex++)
            {
                DeformableMesh deformable = deformables[deformableIndex];
                if (deformable == null)
                {
                    continue;
                }

                string currentProfileName = deformable.DeformationProfile != null
                    ? deformable.DeformationProfile.name
                    : "UNASSIGNED";
                if (profileName.Length == 0)
                {
                    profileName = currentProfileName;
                }
                else if (!string.Equals(
                             profileName,
                             currentProfileName,
                             StringComparison.Ordinal))
                {
                    mixedProfiles = true;
                }

                ColliderUpdatePolicy currentPolicy = deformable.ColliderPolicy;
                if (!hasColliderPolicy)
                {
                    colliderPolicy = currentPolicy;
                    hasColliderPolicy = true;
                }
                else if (colliderPolicy != currentPolicy)
                {
                    mixedColliderPolicies = true;
                }

                IRuntimeMeshDataView runtimeData = deformable.RuntimeData;
                if (runtimeData == null)
                {
                    continue;
                }

                int vertexCount = runtimeData.VertexCount;
                totalVertexCount += vertexCount;
                for (int vertexIndex = 0;
                     vertexIndex < vertexCount;
                     vertexIndex++)
                {
                    Vector3 original = runtimeData.OriginalVertices[vertexIndex];
                    Vector3 current = runtimeData.CurrentVertices[vertexIndex];
                    if (current.x != original.x ||
                        current.y != original.y ||
                        current.z != original.z)
                    {
                        changedVertexCount++;
                    }
                }
            }

            metrics = new TargetGallerySlotMetrics(
                slotIndex,
                primaryTargetIds[slotIndex],
                SlotDisplayNames[slotIndex],
                mixedProfiles ? MixedValueLabel : profileName,
                mixedProfiles,
                colliderPolicy,
                mixedColliderPolicies,
                deformables.Length,
                totalVertexCount,
                changedVertexCount);
            slotMetricsCache[slotIndex] = metrics;
            slotMetricsValid[slotIndex] = true;
            long[] generations = slotMetricGenerations[slotIndex];
            for (int deformableIndex = 0;
                 deformableIndex < deformables.Length;
                 deformableIndex++)
            {
                generations[deformableIndex] = ResolveMetricGeneration(
                    deformables[deformableIndex]);
            }

            return true;
        }

        public RestoreCommandResult RestoreSelectedTarget(
            in RestoreOptions options)
        {
            TargetService targetService = ResolveTargetService();
            EnsureDeformableCache();
            if (targetService == null ||
                targetService.IsDisposed ||
                !IsValidSlotIndex(selectedSlotIndex) ||
                slotDeformables == null)
            {
                return new RestoreCommandResult(
                    targetService == null || targetService.IsDisposed
                        ? RestoreCommandStatus.ClockUnavailable
                        : RestoreCommandStatus.InvalidTargetGroup,
                    RestoreCommandScope.TargetGroup,
                    selectedPrimaryTargetId,
                    0,
                    0,
                    default,
                    options.Validate());
            }

            DeformableMesh[] selected = slotDeformables[selectedSlotIndex];
            return targetService.RestoreTargetGroup(
                selectedPrimaryTargetId,
                selected,
                selected != null ? selected.Length : 0,
                in options);
        }

        public RestoreCommandResult RestoreAllGalleryTargets(
            in RestoreOptions options)
        {
            TargetService targetService = ResolveTargetService();
            EnsureDeformableCache();
            if (targetService == null || targetService.IsDisposed)
            {
                return new RestoreCommandResult(
                    RestoreCommandStatus.ClockUnavailable,
                    RestoreCommandScope.TargetGroup,
                    0u,
                    allGalleryDeformables != null
                        ? allGalleryDeformables.Length
                        : 0,
                    0,
                    default,
                    options.Validate());
            }

            return targetService.RestoreTargetGroup(
                0u,
                allGalleryDeformables,
                allGalleryDeformables != null
                    ? allGalleryDeformables.Length
                    : 0,
                in options);
        }

        public bool IsAnySelectedRestoreActive()
        {
            return IsAnyRestoreActiveInSlot(selectedSlotIndex);
        }

        public bool IsAnyGalleryRestoreActive()
        {
            EnsureDeformableCache();
            if (allGalleryDeformables == null)
            {
                return false;
            }

            for (int index = 0; index < allGalleryDeformables.Length; index++)
            {
                DeformableMesh deformable = allGalleryDeformables[index];
                if (deformable != null && deformable.IsRestoreActive)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Pure scene-reference validation. It does not move, enable, disable, create, destroy or
        /// otherwise edit a target or scene object.
        /// </summary>
        public bool TryValidateConfiguration(out string error)
        {
            if (deployedTargetAnchor == null)
            {
                error = "Deployed target anchor is missing.";
                return false;
            }

            if (storageAnchors == null ||
                storageAnchors.Length != RequiredLogicalTargetCount)
            {
                error = "Exactly five storage anchors are required.";
                return false;
            }

            if (targetRoots == null ||
                targetRoots.Length != RequiredLogicalTargetCount)
            {
                error = "Exactly five target roots are required.";
                return false;
            }

            if (primaryTargetIds == null ||
                primaryTargetIds.Length != RequiredLogicalTargetCount)
            {
                error = "Exactly five primary target IDs are required.";
                return false;
            }

            if (initialSelectedSlot < 0 ||
                initialSelectedSlot >= RequiredLogicalTargetCount)
            {
                error = "Initial selected slot is outside the five-slot range.";
                return false;
            }

            SceneReference sceneReference = new SceneReference(gameObject);
            if (!sceneReference.IsValid)
            {
                error = "Gallery must belong to a valid loaded scene.";
                return false;
            }

            if (!sceneReference.Contains(deployedTargetAnchor))
            {
                error = "Deployed target anchor belongs to another scene.";
                return false;
            }

            for (int slotIndex = 0;
                 slotIndex < RequiredLogicalTargetCount;
                 slotIndex++)
            {
                Transform storageAnchor = storageAnchors[slotIndex];
                Transform targetRoot = targetRoots[slotIndex];
                uint primaryTargetId = primaryTargetIds[slotIndex];
                if (storageAnchor == null)
                {
                    error = "Storage anchor " + slotIndex + " is missing.";
                    return false;
                }

                if (targetRoot == null)
                {
                    error = "Target root " + slotIndex + " is missing.";
                    return false;
                }

                if (primaryTargetId == 0u)
                {
                    error = "Primary target ID " + slotIndex + " must be non-zero.";
                    return false;
                }

                if (!sceneReference.Contains(storageAnchor) ||
                    !sceneReference.Contains(targetRoot))
                {
                    error = "Slot " + slotIndex + " contains a cross-scene reference.";
                    return false;
                }

                if (storageAnchor == deployedTargetAnchor)
                {
                    error = "Storage anchor " + slotIndex +
                            " duplicates the deployed anchor.";
                    return false;
                }

                if (!targetRoot.gameObject.activeSelf ||
                    !targetRoot.gameObject.activeInHierarchy)
                {
                    error = "Target root " + slotIndex +
                            " must remain active while stored.";
                    return false;
                }

                if (!HasUnitWorldScale(targetRoot))
                {
                    error = "Target root " + slotIndex +
                            " must retain unit world scale.";
                    return false;
                }

                for (int previousIndex = 0;
                     previousIndex < slotIndex;
                     previousIndex++)
                {
                    if (storageAnchors[previousIndex] == storageAnchor)
                    {
                        error = "Storage anchor " + slotIndex +
                                " is duplicated.";
                        return false;
                    }

                    if (targetRoots[previousIndex] == targetRoot)
                    {
                        error = "Target root " + slotIndex + " is duplicated.";
                        return false;
                    }

                    if (primaryTargetIds[previousIndex] == primaryTargetId)
                    {
                        error = "Primary target ID " + primaryTargetId +
                                " is duplicated.";
                        return false;
                    }
                }
            }

            EnsureDeformableCache(forceRefresh: true);
            EnsurePresentationCache(forceRefresh: true);
            for (int slotIndex = 0;
                 slotIndex < RequiredLogicalTargetCount;
                 slotIndex++)
            {
                DeformableMesh[] deformables = slotDeformables[slotIndex];
                if (deformables == null || deformables.Length == 0)
                {
                    error = "Target root " + slotIndex +
                            " contains no DeformableMesh.";
                    return false;
                }

                bool foundPrimary = false;
                for (int deformableIndex = 0;
                     deformableIndex < deformables.Length;
                     deformableIndex++)
                {
                    DeformableMesh deformable = deformables[deformableIndex];
                    if (deformable != null &&
                        deformable.StableTargetId == primaryTargetIds[slotIndex])
                    {
                        foundPrimary = true;
                        break;
                    }
                }

                if (!foundPrimary)
                {
                    error = "Target root " + slotIndex +
                            " does not contain primary ID " +
                            primaryTargetIds[slotIndex] + ".";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        public bool TrySelectNext(out uint selectedTargetId)
        {
            return TrySelectRelative(1, out selectedTargetId);
        }

        public bool TrySelectPrevious(out uint selectedTargetId)
        {
            return TrySelectRelative(-1, out selectedTargetId);
        }

        public bool TrySelectSlot(int slotIndex)
        {
            return TrySelectSlot(slotIndex, out _);
        }

        public bool TrySelectSlot(int slotIndex, out uint selectedTargetId)
        {
            selectedTargetId = 0u;
            if ((!initialized && !TryInitialize(out _)) ||
                !IsValidSlotIndex(slotIndex) ||
                !AreRuntimeReferencesUsable())
            {
                return false;
            }

            int previousSlotIndex = selectedSlotIndex;
            lastSelectionBlockedForSafety = false;
            if (previousSlotIndex != slotIndex &&
                WouldSelectionViolateSafety(slotIndex))
            {
                lastSelectionBlockedForSafety = true;
                diagnosticStatus = SelectionBlockedDiagnostic;
                return false;
            }

            ApplyTargetPoses(slotIndex);
            selectedSlotIndex = slotIndex;
            selectedPrimaryTargetId = primaryTargetIds[slotIndex];
            selectedTargetId = selectedPrimaryTargetId;
            if (previousSlotIndex != selectedSlotIndex)
            {
                selectionCount++;
            }

            targetServiceSynchronized =
                TrySynchronizeTargetService(ResolveTargetService());
            ApplySelectionHighlight(selectedSlotIndex);
            SelectionChanged?.Invoke(
                new TargetGallerySelection(
                    previousSlotIndex,
                    selectedSlotIndex,
                    selectedPrimaryTargetId));
            return true;
        }

        private bool TryInitialize(out string error)
        {
            if (initialized)
            {
                error = string.Empty;
                return true;
            }

            configurationValid = TryValidateConfiguration(out error);
            if (!configurationValid)
            {
                diagnosticStatus = error;
                return false;
            }

            selectedSlotIndex = initialSelectedSlot;
            selectedPrimaryTargetId = primaryTargetIds[selectedSlotIndex];
            selectionCount = 0L;
            ApplyTargetPoses(selectedSlotIndex);
            ApplySelectionHighlight(selectedSlotIndex);
            initialized = true;
            targetServiceSynchronized =
                TrySynchronizeTargetService(ResolveTargetService());
            if (!targetServiceSynchronized &&
                diagnosticStatus == ReadyDiagnostic)
            {
                diagnosticStatus = TargetServiceUnavailableDiagnostic;
            }

            error = string.Empty;
            return true;
        }

        private bool TrySelectRelative(
            int direction,
            out uint selectedTargetId)
        {
            selectedTargetId = 0u;
            if (direction != -1 && direction != 1)
            {
                return false;
            }

            if (!initialized && !TryInitialize(out _))
            {
                return false;
            }

            int selected = selectedSlotIndex + direction;
            if (selected >= RequiredLogicalTargetCount)
            {
                selected = 0;
            }
            else if (selected < 0)
            {
                selected = RequiredLogicalTargetCount - 1;
            }

            return TrySelectSlot(selected, out selectedTargetId);
        }

        private void ApplyTargetPoses(int deployedSlotIndex)
        {
            for (int slotIndex = 0;
                 slotIndex < RequiredLogicalTargetCount;
                 slotIndex++)
            {
                Transform destination = slotIndex == deployedSlotIndex
                    ? deployedTargetAnchor
                    : storageAnchors[slotIndex];
                targetRoots[slotIndex].SetPositionAndRotation(
                    destination.position,
                    destination.rotation);
            }

            // Static target colliders are moved only on an explicit selection command. Sync once
            // after the complete five-root pose transaction so the next swept projectile query
            // observes one coherent gallery state.
            Physics.SyncTransforms();
        }

        private bool AreRuntimeReferencesUsable()
        {
            if (deployedTargetAnchor == null ||
                storageAnchors == null ||
                storageAnchors.Length != RequiredLogicalTargetCount ||
                targetRoots == null ||
                targetRoots.Length != RequiredLogicalTargetCount ||
                primaryTargetIds == null ||
                primaryTargetIds.Length != RequiredLogicalTargetCount)
            {
                diagnosticStatus = "GALLERY REFERENCES LOST";
                targetServiceSynchronized = false;
                return false;
            }

            for (int slotIndex = 0;
                 slotIndex < RequiredLogicalTargetCount;
                 slotIndex++)
            {
                if (storageAnchors[slotIndex] == null ||
                    targetRoots[slotIndex] == null ||
                    !targetRoots[slotIndex].gameObject.activeInHierarchy)
                {
                    diagnosticStatus =
                        "TARGET ROOT/ANCHOR LOST OR INACTIVE AT SLOT " +
                        slotIndex;
                    targetServiceSynchronized = false;
                    return false;
                }
            }

            return true;
        }

        private bool TrySynchronizeTargetService(TargetService targetService)
        {
            if (!initialized || selectedPrimaryTargetId == 0u)
            {
                targetServiceSynchronized = false;
                return false;
            }

            if (targetService == null || targetService.IsDisposed)
            {
                targetServiceSynchronized = false;
                diagnosticStatus = TargetServiceUnavailableDiagnostic;
                return false;
            }

            bool synchronized =
                targetService.TrySetCurrentTarget(selectedPrimaryTargetId);
            targetServiceSynchronized = synchronized;
            diagnosticStatus = synchronized
                ? ReadyDiagnostic
                : TargetServicePendingDiagnostic;
            return synchronized;
        }

        internal bool TrySynchronizeTargetServiceForTests(
            TargetService targetService)
        {
            return TrySynchronizeTargetService(targetService);
        }

        private TargetService ResolveTargetService()
        {
            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            return bootstrap != null ? bootstrap.TargetService : null;
        }

        private void EnsureDeformableCache(bool forceRefresh = false)
        {
            if (targetRoots == null ||
                targetRoots.Length != RequiredLogicalTargetCount)
            {
                slotDeformables = null;
                slotMetricsCache = null;
                slotMetricGenerations = null;
                slotMetricsValid = null;
                return;
            }

            bool cacheStructureChanged = forceRefresh;
            if (slotDeformables == null ||
                slotDeformables.Length != RequiredLogicalTargetCount)
            {
                slotDeformables =
                    new DeformableMesh[RequiredLogicalTargetCount][];
                cacheStructureChanged = true;
            }

            for (int slotIndex = 0;
                 slotIndex < RequiredLogicalTargetCount;
                 slotIndex++)
            {
                Transform targetRoot = targetRoots[slotIndex];
                if (targetRoot == null)
                {
                    slotDeformables[slotIndex] = null;
                    continue;
                }

                DeformableMesh[] cached = slotDeformables[slotIndex];
                if (forceRefresh || cached == null || cached.Length == 0)
                {
                    slotDeformables[slotIndex] =
                        targetRoot.GetComponentsInChildren<DeformableMesh>(
                            includeInactive: true);
                    cacheStructureChanged = true;
                }
            }

            if (slotMetricsCache == null ||
                slotMetricsCache.Length != RequiredLogicalTargetCount ||
                slotMetricGenerations == null ||
                slotMetricGenerations.Length != RequiredLogicalTargetCount ||
                slotMetricsValid == null ||
                slotMetricsValid.Length != RequiredLogicalTargetCount)
            {
                slotMetricsCache =
                    new TargetGallerySlotMetrics[RequiredLogicalTargetCount];
                slotMetricGenerations =
                    new long[RequiredLogicalTargetCount][];
                slotMetricsValid = new bool[RequiredLogicalTargetCount];
                cacheStructureChanged = true;
            }

            for (int slotIndex = 0;
                 slotIndex < RequiredLogicalTargetCount;
                 slotIndex++)
            {
                int deformableCount = slotDeformables[slotIndex] != null
                    ? slotDeformables[slotIndex].Length
                    : 0;
                if (slotMetricGenerations[slotIndex] == null ||
                    slotMetricGenerations[slotIndex].Length != deformableCount)
                {
                    slotMetricGenerations[slotIndex] =
                        new long[deformableCount];
                    slotMetricsValid[slotIndex] = false;
                }
                else if (cacheStructureChanged)
                {
                    slotMetricsValid[slotIndex] = false;
                }
            }

            int totalDeformableCount = 0;
            for (int slotIndex = 0;
                 slotIndex < RequiredLogicalTargetCount;
                 slotIndex++)
            {
                DeformableMesh[] deformables = slotDeformables[slotIndex];
                totalDeformableCount += deformables != null
                    ? deformables.Length
                    : 0;
            }

            if (forceRefresh ||
                allGalleryDeformables == null ||
                allGalleryDeformables.Length != totalDeformableCount)
            {
                allGalleryDeformables =
                    new DeformableMesh[totalDeformableCount];
                int destinationIndex = 0;
                for (int slotIndex = 0;
                     slotIndex < RequiredLogicalTargetCount;
                     slotIndex++)
                {
                    DeformableMesh[] deformables = slotDeformables[slotIndex];
                    if (deformables == null)
                    {
                        continue;
                    }

                    for (int deformableIndex = 0;
                         deformableIndex < deformables.Length;
                         deformableIndex++)
                    {
                        allGalleryDeformables[destinationIndex++] =
                            deformables[deformableIndex];
                    }
                }
            }
        }

        private bool IsAnyRestoreActiveInSlot(int slotIndex)
        {
            EnsureDeformableCache();
            if (!IsValidSlotIndex(slotIndex) ||
                slotDeformables == null ||
                slotDeformables[slotIndex] == null)
            {
                return false;
            }

            DeformableMesh[] deformables = slotDeformables[slotIndex];
            for (int index = 0; index < deformables.Length; index++)
            {
                if (deformables[index] != null &&
                    deformables[index].IsRestoreActive)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsMetricsCacheCurrent(
            int slotIndex,
            DeformableMesh[] deformables)
        {
            if (slotMetricsValid == null ||
                slotMetricGenerations == null ||
                !slotMetricsValid[slotIndex] ||
                slotMetricGenerations[slotIndex] == null ||
                slotMetricGenerations[slotIndex].Length != deformables.Length)
            {
                return false;
            }

            long[] generations = slotMetricGenerations[slotIndex];
            for (int index = 0; index < deformables.Length; index++)
            {
                if (generations[index] !=
                    ResolveMetricGeneration(deformables[index]))
                {
                    return false;
                }
            }

            return true;
        }

        private static long ResolveMetricGeneration(DeformableMesh deformable)
        {
            return deformable != null && deformable.IsInitialized
                ? deformable.GeometryGeneration
                : long.MinValue;
        }

        private void EnsurePresentationCache(bool forceRefresh = false)
        {
            if (targetRoots == null ||
                targetRoots.Length != RequiredLogicalTargetCount)
            {
                slotRenderers = null;
                slotColliders = null;
                slotRendererBaseColors = null;
                slotRendererPropertyBlocks = null;
                slotLocalSafetyBounds = null;
                slotHasLocalSafetyBounds = null;
                return;
            }

            if (forceRefresh ||
                slotRenderers == null ||
                slotRenderers.Length != RequiredLogicalTargetCount)
            {
                slotRenderers = new Renderer[RequiredLogicalTargetCount][];
                slotColliders = new Collider[RequiredLogicalTargetCount][];
                slotRendererBaseColors =
                    new Color[RequiredLogicalTargetCount][];
                slotRendererPropertyBlocks =
                    new MaterialPropertyBlock[RequiredLogicalTargetCount][];
                slotLocalSafetyBounds =
                    new Bounds[RequiredLogicalTargetCount];
                slotHasLocalSafetyBounds =
                    new bool[RequiredLogicalTargetCount];
            }

            for (int slotIndex = 0;
                 slotIndex < RequiredLogicalTargetCount;
                 slotIndex++)
            {
                Transform targetRoot = targetRoots[slotIndex];
                if (targetRoot == null)
                {
                    continue;
                }

                if (forceRefresh || slotRenderers[slotIndex] == null)
                {
                    Renderer[] renderers =
                        targetRoot.GetComponentsInChildren<Renderer>(
                            includeInactive: true);
                    slotRenderers[slotIndex] = renderers;
                    slotColliders[slotIndex] =
                        targetRoot.GetComponentsInChildren<Collider>(
                            includeInactive: true);
                    slotRendererBaseColors[slotIndex] =
                        new Color[renderers.Length];
                    slotRendererPropertyBlocks[slotIndex] =
                        new MaterialPropertyBlock[renderers.Length];
                    for (int rendererIndex = 0;
                         rendererIndex < renderers.Length;
                         rendererIndex++)
                    {
                        Renderer renderer = renderers[rendererIndex];
                        slotRendererBaseColors[slotIndex][rendererIndex] =
                            ResolveRendererBaseColor(renderer);
                        slotRendererPropertyBlocks[slotIndex][rendererIndex] =
                            new MaterialPropertyBlock();
                    }

                    slotHasLocalSafetyBounds[slotIndex] =
                        TryBuildLocalSafetyBounds(
                            targetRoot,
                            slotColliders[slotIndex],
                            out slotLocalSafetyBounds[slotIndex]);
                }
            }
        }

        private void ApplySelectionHighlight(int selectedSlot)
        {
            EnsurePresentationCache();
            if (slotRenderers == null)
            {
                return;
            }

            for (int slotIndex = 0;
                 slotIndex < RequiredLogicalTargetCount;
                 slotIndex++)
            {
                Renderer[] renderers = slotRenderers[slotIndex];
                if (renderers == null)
                {
                    continue;
                }

                bool selected = slotIndex == selectedSlot;
                for (int rendererIndex = 0;
                     rendererIndex < renderers.Length;
                     rendererIndex++)
                {
                    Renderer renderer = renderers[rendererIndex];
                    if (renderer == null)
                    {
                        continue;
                    }

                    MaterialPropertyBlock block =
                        slotRendererPropertyBlocks[slotIndex][rendererIndex];
                    renderer.GetPropertyBlock(block);
                    Color baseColor =
                        slotRendererBaseColors[slotIndex][rendererIndex];
                    Color appliedColor = selected
                        ? Color.Lerp(
                            baseColor,
                            selectedHighlightColor,
                            selectedHighlightStrength)
                        : baseColor;
                    block.SetColor(BaseColorProperty, appliedColor);
                    block.SetColor(ColorProperty, appliedColor);
                    renderer.SetPropertyBlock(block);
                }
            }
        }

        private bool WouldSelectionViolateSafety(int deployedSlot)
        {
            if (selectionSafetyCollider == null ||
                !selectionSafetyCollider.enabled ||
                !selectionSafetyCollider.gameObject.activeInHierarchy)
            {
                return false;
            }

            EnsurePresentationCache();
            Bounds playerBounds = selectionSafetyCollider.bounds;
            playerBounds.Expand(selectionSafetyMarginMeters * 2f);
            for (int slotIndex = 0;
                 slotIndex < RequiredLogicalTargetCount;
                 slotIndex++)
            {
                if (slotHasLocalSafetyBounds == null ||
                    !slotHasLocalSafetyBounds[slotIndex])
                {
                    continue;
                }

                Transform destination = slotIndex == deployedSlot
                    ? deployedTargetAnchor
                    : storageAnchors[slotIndex];
                Bounds localSafetyBounds = slotLocalSafetyBounds[slotIndex];
                if (slotColliders != null &&
                    slotColliders[slotIndex] != null &&
                    TryBuildLocalSafetyBounds(
                        targetRoots[slotIndex],
                        slotColliders[slotIndex],
                        out Bounds refreshedBounds))
                {
                    localSafetyBounds = refreshedBounds;
                    slotLocalSafetyBounds[slotIndex] = refreshedBounds;
                }

                Bounds futureBounds = TransformBounds(
                    localSafetyBounds,
                    Matrix4x4.TRS(
                        destination.position,
                        destination.rotation,
                        Vector3.one));
                if (futureBounds.Intersects(playerBounds))
                {
                    return true;
                }
            }

            return false;
        }

        private static Color ResolveRendererBaseColor(Renderer renderer)
        {
            if (renderer == null)
            {
                return Color.white;
            }

            Material material = renderer.sharedMaterial;
            if (material == null)
            {
                return Color.white;
            }

            if (material.HasProperty(BaseColorProperty))
            {
                return material.GetColor(BaseColorProperty);
            }

            return material.HasProperty(ColorProperty)
                ? material.GetColor(ColorProperty)
                : Color.white;
        }

        private static bool TryBuildLocalSafetyBounds(
            Transform root,
            Collider[] colliders,
            out Bounds localBounds)
        {
            localBounds = default;
            if (root == null || colliders == null)
            {
                return false;
            }

            bool hasBounds = false;
            for (int colliderIndex = 0;
                 colliderIndex < colliders.Length;
                 colliderIndex++)
            {
                Collider collider = colliders[colliderIndex];
                if (collider == null || !collider.enabled)
                {
                    continue;
                }

                Bounds worldBounds = collider.bounds;
                EncapsulateWorldBoundsInLocal(
                    root,
                    worldBounds,
                    ref localBounds,
                    ref hasBounds);
            }

            return hasBounds;
        }

        private static void EncapsulateWorldBoundsInLocal(
            Transform root,
            Bounds worldBounds,
            ref Bounds localBounds,
            ref bool hasBounds)
        {
            Vector3 center = worldBounds.center;
            Vector3 extents = worldBounds.extents;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = center + Vector3.Scale(
                            extents,
                            new Vector3(x, y, z));
                        Vector3 localPoint = root.InverseTransformPoint(corner);
                        if (!hasBounds)
                        {
                            localBounds = new Bounds(localPoint, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(localPoint);
                        }
                    }
                }
            }
        }

        private static Bounds TransformBounds(
            Bounds localBounds,
            Matrix4x4 localToWorld)
        {
            Vector3 localCenter = localBounds.center;
            Vector3 localExtents = localBounds.extents;
            Vector3 worldCenter = localToWorld.MultiplyPoint3x4(localCenter);
            Vector3 axisX = localToWorld.MultiplyVector(
                new Vector3(localExtents.x, 0f, 0f));
            Vector3 axisY = localToWorld.MultiplyVector(
                new Vector3(0f, localExtents.y, 0f));
            Vector3 axisZ = localToWorld.MultiplyVector(
                new Vector3(0f, 0f, localExtents.z));
            Vector3 worldExtents = new Vector3(
                Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
                Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
                Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z));
            return new Bounds(worldCenter, worldExtents * 2f);
        }

        private bool IsValidSlotIndex(int slotIndex)
        {
            return targetRoots != null &&
                   slotIndex >= 0 &&
                   slotIndex < targetRoots.Length &&
                   slotIndex < RequiredLogicalTargetCount;
        }

        private static bool HasUnitWorldScale(Transform target)
        {
            Vector3 scale = target.lossyScale;
            return IsApproximatelyOne(scale.x) &&
                   IsApproximatelyOne(scale.y) &&
                   IsApproximatelyOne(scale.z);
        }

        private static bool IsApproximatelyOne(float value)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value) &&
                   Mathf.Abs(value - 1f) <= UnitScaleTolerance;
        }

        private readonly struct SceneReference
        {
            private readonly UnityEngine.SceneManagement.Scene scene;

            public SceneReference(GameObject owner)
            {
                scene = owner != null
                    ? owner.scene
                    : default;
            }

            public bool IsValid => scene.IsValid() && scene.isLoaded;

            public bool Contains(Transform candidate)
            {
                return candidate != null &&
                       candidate.gameObject.scene == scene;
            }
        }
    }
}
