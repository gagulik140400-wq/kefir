using System;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Simulation;

namespace ImpactLab.Targets
{
    /// <summary>
    /// Bootstrap-owned fixed-capacity registry and public restore command surface. Geometry stays
    /// owned by each DeformableMesh; this service only selects targets and stamps one ordered
    /// command. RestoreAll shares a timestamp and iterates by stable target ID.
    /// </summary>
    public sealed class TargetService : IDisposable
    {
        internal const int DefaultTargetCapacity = 256;

        private readonly ISimulationClock clock;
        private readonly DeformableMesh[] targets;
        private int targetCount;
        private uint currentTargetId;
        private bool isDisposed;

        internal TargetService(
            ISimulationClock simulationClock,
            int targetCapacity = DefaultTargetCapacity)
        {
            if (simulationClock == null)
            {
                throw new ArgumentNullException(nameof(simulationClock));
            }

            if (simulationClock.IsDisposed)
            {
                throw new ObjectDisposedException(nameof(simulationClock));
            }

            if (targetCapacity < 1 || targetCapacity > 1024)
            {
                throw new ArgumentOutOfRangeException(nameof(targetCapacity));
            }

            clock = simulationClock;
            targets = new DeformableMesh[targetCapacity];
        }

        /// <summary>
        /// Raised after a restore reaches exact synchronized completion or is interrupted. The
        /// immutable payload never owns/aliases a mutable vertex array.
        /// </summary>
        public event Action<RestoreEvent> RestoreEventRecorded;

        /// <summary>
        /// Raised once for each coalesced patch that actually changed geometry. The payload is
        /// metadata-only and never aliases receiver-owned vertex buffers.
        /// </summary>
        public event Action<ImpactEffectEvent> DeformationPatchRecorded;

        /// <summary>
        /// Internal synchronous geometry channel. Unlike DeformationPatchRecorded this payload
        /// contains the exact receiver-owned before/after transaction and must be copied by the
        /// listener before the callback returns.
        /// </summary>
        internal event DeformationPatchCaptureHandler GeometryPatchRecorded;

        public int RegisteredTargetCount => targetCount;

        public int TargetCapacity => targets.Length;

        public uint CurrentTargetId => currentTargetId;

        public bool HasCurrentTarget => FindTargetIndex(currentTargetId) >= 0;

        public bool IsDisposed => isDisposed;

        /// <summary>
        /// Reports whether any currently registered target owns an unfinished restore lifecycle.
        /// The fixed-capacity registry scan does not allocate and lets timeline lifecycle commands
        /// fail closed without cancelling or otherwise changing deformation state.
        /// </summary>
        public bool HasActiveRestore
        {
            get
            {
                if (isDisposed)
                {
                    return false;
                }

                for (int index = 0; index < targetCount; index++)
                {
                    DeformableMesh target = targets[index];
                    if (target != null && target.IsRestoreActive)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool TrySetCurrentTarget(uint targetId)
        {
            if (isDisposed || targetId == 0u || FindTargetIndex(targetId) < 0)
            {
                return false;
            }

            currentTargetId = targetId;
            return true;
        }

        public bool TryGetGeometryGeneration(
            uint targetId,
            out long geometryGeneration)
        {
            int index = isDisposed ? -1 : FindTargetIndex(targetId);
            if (index < 0 || targets[index] == null)
            {
                geometryGeneration = 0L;
                return false;
            }

            geometryGeneration = targets[index].GeometryGeneration;
            return geometryGeneration >= 0L;
        }

        /// <summary>
        /// Selects the next registered target in stable-ID order, wrapping at the end. This is a
        /// fixed-capacity registry walk and does not allocate.
        /// </summary>
        public bool TrySelectNextTarget(out uint selectedTargetId)
        {
            return TrySelectRelativeTarget(1, out selectedTargetId);
        }

        /// <summary>
        /// Selects the previous registered target in stable-ID order, wrapping at the beginning.
        /// </summary>
        public bool TrySelectPreviousTarget(out uint selectedTargetId)
        {
            return TrySelectRelativeTarget(-1, out selectedTargetId);
        }

        public RestoreCommandResult RestoreCurrentTarget()
        {
            RestoreOptions options = RestoreOptions.Immediate;
            return RestoreCurrentTarget(in options);
        }

        public RestoreCommandResult RestoreCurrentTarget(in RestoreOptions options)
        {
            if (isDisposed || currentTargetId == 0u)
            {
                return Rejected(
                    RestoreCommandStatus.NoCurrentTarget,
                    RestoreCommandScope.CurrentTarget,
                    currentTargetId,
                    options.Validate());
            }

            int index = FindTargetIndex(currentTargetId);
            if (index < 0)
            {
                currentTargetId = targetCount > 0 ? targets[0].StableTargetId : 0u;
                return Rejected(
                    RestoreCommandStatus.NoCurrentTarget,
                    RestoreCommandScope.CurrentTarget,
                    currentTargetId,
                    options.Validate());
            }

            return RestoreOne(
                targets[index],
                RestoreCommandScope.CurrentTarget,
                currentTargetId,
                in options);
        }

        public RestoreCommandResult RestoreTarget(uint targetId)
        {
            RestoreOptions options = RestoreOptions.Immediate;
            return RestoreTarget(targetId, in options);
        }

        public RestoreCommandResult RestoreTarget(
            uint targetId,
            in RestoreOptions options)
        {
            int index = isDisposed ? -1 : FindTargetIndex(targetId);
            if (targetId == 0u || index < 0)
            {
                return Rejected(
                    RestoreCommandStatus.TargetNotFound,
                    RestoreCommandScope.SpecificTarget,
                    targetId,
                    options.Validate());
            }

            return RestoreOne(
                targets[index],
                RestoreCommandScope.SpecificTarget,
                targetId,
                in options);
        }

        /// <summary>
        /// Restores every registered mesh that belongs to one logical target. The caller owns and
        /// reuses <paramref name="groupTargets"/>; this service neither stores nor sorts that
        /// array. Commands are issued by the registry's stable target-ID order so every accepted
        /// member receives one shared timestamp deterministically.
        /// </summary>
        public RestoreCommandResult RestoreTargetGroup(
            uint logicalTargetId,
            DeformableMesh[] groupTargets,
            int groupTargetCount)
        {
            RestoreOptions options = RestoreOptions.Immediate;
            return RestoreTargetGroup(
                logicalTargetId,
                groupTargets,
                groupTargetCount,
                in options);
        }

        /// <summary>
        /// Restores a pre-cached logical-target group without allocating. Every supplied member
        /// must be the exact instance registered under its stable ID and IDs must be unique. A
        /// non-zero logical target ID must identify one member; zero names an aggregate group such
        /// as all five gallery slots without pretending it is a registered mesh ID.
        /// </summary>
        public RestoreCommandResult RestoreTargetGroup(
            uint logicalTargetId,
            DeformableMesh[] groupTargets,
            int groupTargetCount,
            in RestoreOptions options)
        {
            RestoreValidationError validationErrors = options.Validate();
            if (validationErrors != RestoreValidationError.None)
            {
                return Rejected(
                    RestoreCommandStatus.InvalidOptions,
                    RestoreCommandScope.TargetGroup,
                    logicalTargetId,
                    validationErrors,
                    groupTargetCount > 0 ? groupTargetCount : 0);
            }

            if (isDisposed || targetCount == 0)
            {
                return Rejected(
                    RestoreCommandStatus.RegistryEmpty,
                    RestoreCommandScope.TargetGroup,
                    logicalTargetId,
                    RestoreValidationError.None,
                    groupTargetCount > 0 ? groupTargetCount : 0);
            }

            if (!IsValidRegisteredTargetGroup(
                    logicalTargetId,
                    groupTargets,
                    groupTargetCount))
            {
                return Rejected(
                    RestoreCommandStatus.InvalidTargetGroup,
                    RestoreCommandScope.TargetGroup,
                    logicalTargetId,
                    RestoreValidationError.None,
                    groupTargetCount > 0 ? groupTargetCount : 0);
            }

            RestoreCommandStatus clockStatus = ValidateClockForCommand();
            if (clockStatus != RestoreCommandStatus.Accepted)
            {
                return Rejected(
                    clockStatus,
                    RestoreCommandScope.TargetGroup,
                    logicalTargetId,
                    RestoreValidationError.None,
                    groupTargetCount);
            }

            int eligibleCount = 0;
            for (int registryIndex = 0; registryIndex < targetCount; registryIndex++)
            {
                DeformableMesh target = targets[registryIndex];
                if (ContainsTargetReference(groupTargets, groupTargetCount, target) &&
                    target.CanAcceptRestoreCommand)
                {
                    eligibleCount++;
                }
            }

            if (eligibleCount == 0)
            {
                return Rejected(
                    RestoreCommandStatus.TargetUnavailable,
                    RestoreCommandScope.TargetGroup,
                    logicalTargetId,
                    RestoreValidationError.None,
                    groupTargetCount);
            }

            SimulationTimestamp timestamp = clock.CreateEventTimestamp();
            var command = new RestoreCommand(
                timestamp,
                RestoreCommandScope.TargetGroup,
                logicalTargetId,
                options);
            int acceptedCount = 0;
            using (DeformationProfiler.RestoreCommand.Auto())
            {
                // The fixed registry is already sorted by StableTargetId. Membership checks are
                // deliberately linear: gallery groups are small and this avoids sorting/copying
                // caller-owned arrays on a presentation command path.
                for (int registryIndex = 0; registryIndex < targetCount; registryIndex++)
                {
                    DeformableMesh target = targets[registryIndex];
                    if (ContainsTargetReference(groupTargets, groupTargetCount, target) &&
                        target.CanAcceptRestoreCommand &&
                        target.TryStartRestore(in command))
                    {
                        acceptedCount++;
                    }
                }
            }

            RestoreCommandStatus status = acceptedCount == groupTargetCount
                ? RestoreCommandStatus.Accepted
                : acceptedCount > 0
                    ? RestoreCommandStatus.PartiallyAccepted
                    : RestoreCommandStatus.TargetUnavailable;
            return new RestoreCommandResult(
                status,
                RestoreCommandScope.TargetGroup,
                logicalTargetId,
                groupTargetCount,
                acceptedCount,
                timestamp,
                RestoreValidationError.None);
        }

        public RestoreCommandResult RestoreAllTargets()
        {
            RestoreOptions options = RestoreOptions.Immediate;
            return RestoreAllTargets(in options);
        }

        public RestoreCommandResult RestoreAllTargets(in RestoreOptions options)
        {
            RestoreValidationError validationErrors = options.Validate();
            if (validationErrors != RestoreValidationError.None)
            {
                return Rejected(
                    RestoreCommandStatus.InvalidOptions,
                    RestoreCommandScope.AllTargets,
                    0u,
                    validationErrors,
                    targetCount);
            }

            if (isDisposed || targetCount == 0)
            {
                return Rejected(
                    RestoreCommandStatus.RegistryEmpty,
                    RestoreCommandScope.AllTargets,
                    0u,
                    RestoreValidationError.None);
            }

            RestoreCommandStatus clockStatus = ValidateClockForCommand();
            if (clockStatus != RestoreCommandStatus.Accepted)
            {
                return Rejected(
                    clockStatus,
                    RestoreCommandScope.AllTargets,
                    0u,
                    RestoreValidationError.None,
                    targetCount);
            }

            int eligibleCount = 0;
            for (int index = 0; index < targetCount; index++)
            {
                if (targets[index] != null && targets[index].CanAcceptRestoreCommand)
                {
                    eligibleCount++;
                }
            }

            if (eligibleCount == 0)
            {
                return Rejected(
                    RestoreCommandStatus.TargetUnavailable,
                    RestoreCommandScope.AllTargets,
                    0u,
                    RestoreValidationError.None,
                    targetCount);
            }

            SimulationTimestamp timestamp = clock.CreateEventTimestamp();
            var command = new RestoreCommand(
                timestamp,
                RestoreCommandScope.AllTargets,
                0u,
                options);
            int acceptedCount = 0;
            using (DeformationProfiler.RestoreCommand.Auto())
            {
                for (int index = 0; index < targetCount; index++)
                {
                    DeformableMesh target = targets[index];
                    if (target != null &&
                        target.CanAcceptRestoreCommand &&
                        target.TryStartRestore(in command))
                    {
                        acceptedCount++;
                    }
                }
            }

            RestoreCommandStatus status = acceptedCount == targetCount
                ? RestoreCommandStatus.Accepted
                : acceptedCount > 0
                    ? RestoreCommandStatus.PartiallyAccepted
                    : RestoreCommandStatus.TargetUnavailable;
            return new RestoreCommandResult(
                status,
                RestoreCommandScope.AllTargets,
                0u,
                targetCount,
                acceptedCount,
                timestamp,
                RestoreValidationError.None);
        }

        internal bool RegisterTarget(DeformableMesh target)
        {
            if (isDisposed || target == null || target.StableTargetId == 0u)
            {
                return false;
            }

            uint targetId = target.StableTargetId;
            int insertionIndex = 0;
            while (insertionIndex < targetCount &&
                   targets[insertionIndex].StableTargetId < targetId)
            {
                insertionIndex++;
            }

            if (insertionIndex < targetCount &&
                targets[insertionIndex].StableTargetId == targetId)
            {
                return ReferenceEquals(targets[insertionIndex], target);
            }

            if (targetCount >= targets.Length)
            {
                return false;
            }

            int moveCount = targetCount - insertionIndex;
            if (moveCount > 0)
            {
                Array.Copy(
                    targets,
                    insertionIndex,
                    targets,
                    insertionIndex + 1,
                    moveCount);
            }

            targets[insertionIndex] = target;
            targetCount++;
            target.RestoreEventCompleted += OnTargetRestoreEventCompleted;
            target.ImpactEffectEmitted += OnTargetImpactEffectEmitted;
            target.GeometryPatchCommitted += OnTargetGeometryPatchCommitted;
            if (currentTargetId == 0u)
            {
                currentTargetId = targets[0].StableTargetId;
            }

            return true;
        }

        internal bool UnregisterTarget(DeformableMesh target)
        {
            if (target == null)
            {
                return false;
            }

            for (int index = 0; index < targetCount; index++)
            {
                if (!ReferenceEquals(targets[index], target))
                {
                    continue;
                }

                target.RestoreEventCompleted -= OnTargetRestoreEventCompleted;
                target.ImpactEffectEmitted -= OnTargetImpactEffectEmitted;
                target.GeometryPatchCommitted -= OnTargetGeometryPatchCommitted;
                int moveCount = targetCount - index - 1;
                if (moveCount > 0)
                {
                    Array.Copy(targets, index + 1, targets, index, moveCount);
                }

                targets[--targetCount] = null;
                if (currentTargetId == target.StableTargetId)
                {
                    currentTargetId = targetCount > 0
                        ? targets[0].StableTargetId
                        : 0u;
                }

                return true;
            }

            return false;
        }

        public void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            for (int index = 0; index < targetCount; index++)
            {
                if (targets[index] != null)
                {
                    targets[index].RestoreEventCompleted -= OnTargetRestoreEventCompleted;
                    targets[index].ImpactEffectEmitted -= OnTargetImpactEffectEmitted;
                    targets[index].GeometryPatchCommitted -= OnTargetGeometryPatchCommitted;
                    targets[index] = null;
                }
            }

            targetCount = 0;
            currentTargetId = 0u;
            RestoreEventRecorded = null;
            DeformationPatchRecorded = null;
            GeometryPatchRecorded = null;
            isDisposed = true;
        }

        internal bool TryGetRegisteredTarget(
            uint targetId,
            out DeformableMesh target)
        {
            int index = isDisposed
                ? -1
                : FindTargetIndex(targetId);
            target = index >= 0 ? targets[index] : null;
            return target != null;
        }

        internal bool TryGetRegisteredTargetAt(
            int stableOrderIndex,
            out DeformableMesh target)
        {
            if (isDisposed ||
                stableOrderIndex < 0 ||
                stableOrderIndex >= targetCount)
            {
                target = null;
                return false;
            }

            target = targets[stableOrderIndex];
            return target != null;
        }

        private RestoreCommandResult RestoreOne(
            DeformableMesh target,
            RestoreCommandScope scope,
            uint requestedTargetId,
            in RestoreOptions options)
        {
            RestoreValidationError validationErrors = options.Validate();
            if (validationErrors != RestoreValidationError.None)
            {
                return Rejected(
                    RestoreCommandStatus.InvalidOptions,
                    scope,
                    requestedTargetId,
                    validationErrors,
                    1);
            }

            RestoreCommandStatus clockStatus = ValidateClockForCommand();
            if (clockStatus != RestoreCommandStatus.Accepted)
            {
                return Rejected(
                    clockStatus,
                    scope,
                    requestedTargetId,
                    RestoreValidationError.None,
                    1);
            }

            if (target == null || !target.CanAcceptRestoreCommand)
            {
                return Rejected(
                    RestoreCommandStatus.TargetUnavailable,
                    scope,
                    requestedTargetId,
                    RestoreValidationError.None,
                    1);
            }

            SimulationTimestamp timestamp = clock.CreateEventTimestamp();
            var command = new RestoreCommand(
                timestamp,
                scope,
                requestedTargetId,
                options);
            bool accepted;
            using (DeformationProfiler.RestoreCommand.Auto())
            {
                accepted = target.TryStartRestore(in command);
            }

            return new RestoreCommandResult(
                accepted
                    ? RestoreCommandStatus.Accepted
                    : RestoreCommandStatus.TargetUnavailable,
                scope,
                requestedTargetId,
                1,
                accepted ? 1 : 0,
                timestamp,
                RestoreValidationError.None);
        }

        private RestoreCommandStatus ValidateClockForCommand()
        {
            if (isDisposed || clock == null || clock.IsDisposed)
            {
                return RestoreCommandStatus.ClockUnavailable;
            }

            return clock.Mode == SimulationMode.LiveRecording ||
                   clock.Mode == SimulationMode.Paused
                ? RestoreCommandStatus.Accepted
                : RestoreCommandStatus.TimelineModeRejected;
        }

        private RestoreCommandResult Rejected(
            RestoreCommandStatus status,
            RestoreCommandScope scope,
            uint requestedTargetId,
            RestoreValidationError validationErrors,
            int requestedTargetCount = 0)
        {
            return new RestoreCommandResult(
                status,
                scope,
                requestedTargetId,
                requestedTargetCount,
                0,
                default,
                validationErrors);
        }

        private int FindTargetIndex(uint targetId)
        {
            if (targetId == 0u)
            {
                return -1;
            }

            int low = 0;
            int high = targetCount - 1;
            while (low <= high)
            {
                int middle = low + ((high - low) >> 1);
                uint middleId = targets[middle].StableTargetId;
                if (middleId == targetId)
                {
                    return middle;
                }

                if (middleId < targetId)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return -1;
        }

        private bool IsValidRegisteredTargetGroup(
            uint logicalTargetId,
            DeformableMesh[] groupTargets,
            int groupTargetCount)
        {
            if (groupTargets == null ||
                groupTargetCount < 1 ||
                groupTargetCount > groupTargets.Length ||
                groupTargetCount > targetCount)
            {
                return false;
            }

            bool containsLogicalTarget = logicalTargetId == 0u;
            for (int groupIndex = 0; groupIndex < groupTargetCount; groupIndex++)
            {
                DeformableMesh candidate = groupTargets[groupIndex];
                if (candidate == null || candidate.StableTargetId == 0u)
                {
                    return false;
                }

                int registryIndex = FindTargetIndex(candidate.StableTargetId);
                if (registryIndex < 0 || !ReferenceEquals(targets[registryIndex], candidate))
                {
                    return false;
                }

                for (int previousIndex = 0; previousIndex < groupIndex; previousIndex++)
                {
                    if (ReferenceEquals(groupTargets[previousIndex], candidate))
                    {
                        return false;
                    }
                }

                containsLogicalTarget |= candidate.StableTargetId == logicalTargetId;
            }

            return containsLogicalTarget;
        }

        private static bool ContainsTargetReference(
            DeformableMesh[] groupTargets,
            int groupTargetCount,
            DeformableMesh target)
        {
            for (int groupIndex = 0; groupIndex < groupTargetCount; groupIndex++)
            {
                if (ReferenceEquals(groupTargets[groupIndex], target))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TrySelectRelativeTarget(int direction, out uint selectedTargetId)
        {
            selectedTargetId = 0u;
            if (isDisposed || targetCount == 0 || (direction != -1 && direction != 1))
            {
                return false;
            }

            int currentIndex = FindTargetIndex(currentTargetId);
            if (currentIndex < 0)
            {
                currentIndex = direction > 0 ? -1 : 0;
            }

            int selectedIndex = currentIndex + direction;
            if (selectedIndex >= targetCount)
            {
                selectedIndex = 0;
            }
            else if (selectedIndex < 0)
            {
                selectedIndex = targetCount - 1;
            }

            currentTargetId = targets[selectedIndex].StableTargetId;
            selectedTargetId = currentTargetId;
            return true;
        }

        private void OnTargetRestoreEventCompleted(RestoreEvent restoreEvent)
        {
            RestoreEventRecorded?.Invoke(restoreEvent);
        }

        private void OnTargetImpactEffectEmitted(ImpactEffectEvent impactEffect)
        {
            DeformationPatchRecorded?.Invoke(impactEffect);
        }

        private void OnTargetGeometryPatchCommitted(
            in DeformationPatchCapture capture)
        {
            GeometryPatchRecorded?.Invoke(in capture);
        }
    }
}
