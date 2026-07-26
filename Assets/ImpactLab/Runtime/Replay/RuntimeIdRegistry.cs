using System;
using ImpactLab.Projectiles;

namespace ImpactLab.Replay
{
    /// <summary>
    /// Separate authored-ID namespaces. The same numeric value may legitimately identify a
    /// target, weapon and source without any of those domains claiming the other two.
    /// </summary>
    public enum RuntimeAuthoredIdDomain
    {
        Target = 1,
        Weapon = 2,
        Source = 3
    }

    /// <summary>
    /// Capacity-based memory counters. Values describe managed array payload capacity and do not
    /// pretend to include runtime-specific object headers or allocator bookkeeping.
    /// </summary>
    public readonly struct RuntimeIdRegistryMemoryCounters
    {
        internal RuntimeIdRegistryMemoryCounters(
            int projectileCount,
            int projectileCapacity,
            int projectileBucketCapacity,
            int targetCount,
            int targetCapacity,
            int weaponCount,
            int weaponCapacity,
            int sourceCount,
            int sourceCapacity,
            long estimatedUsedPayloadBytes,
            long estimatedCapacityPayloadBytes)
        {
            ProjectileCount = projectileCount;
            ProjectileCapacity = projectileCapacity;
            ProjectileBucketCapacity = projectileBucketCapacity;
            TargetCount = targetCount;
            TargetCapacity = targetCapacity;
            WeaponCount = weaponCount;
            WeaponCapacity = weaponCapacity;
            SourceCount = sourceCount;
            SourceCapacity = sourceCapacity;
            EstimatedUsedPayloadBytes = estimatedUsedPayloadBytes;
            EstimatedCapacityPayloadBytes = estimatedCapacityPayloadBytes;
        }

        public int ProjectileCount { get; }

        public int ProjectileCapacity { get; }

        public int ProjectileBucketCapacity { get; }

        public int TargetCount { get; }

        public int TargetCapacity { get; }

        public int WeaponCount { get; }

        public int WeaponCapacity { get; }

        public int SourceCount { get; }

        public int SourceCapacity { get; }

        public long EstimatedUsedPayloadBytes { get; }

        public long EstimatedCapacityPayloadBytes { get; }
    }

    public readonly struct RuntimeIdRegistryDiagnostics
    {
        internal RuntimeIdRegistryDiagnostics(
            ulong sessionGeneration,
            ulong newProjectileRegistrationCount,
            ulong newAuthoredRegistrationCount,
            ulong idempotentRegistrationCount,
            ulong rejectedRegistrationCount,
            ulong storageGrowthCount)
        {
            SessionGeneration = sessionGeneration;
            NewProjectileRegistrationCount = newProjectileRegistrationCount;
            NewAuthoredRegistrationCount = newAuthoredRegistrationCount;
            IdempotentRegistrationCount = idempotentRegistrationCount;
            RejectedRegistrationCount = rejectedRegistrationCount;
            StorageGrowthCount = storageGrowthCount;
        }

        public ulong SessionGeneration { get; }

        public ulong NewProjectileRegistrationCount { get; }

        public ulong NewAuthoredRegistrationCount { get; }

        public ulong IdempotentRegistrationCount { get; }

        public ulong RejectedRegistrationCount { get; }

        public ulong StorageGrowthCount { get; }
    }

    /// <summary>
    /// Session-local stable identity registry. Projectile IDs are assigned monotonically in
    /// deterministic registration order. Authored IDs remain unchanged and are stored in separate
    /// domains. Unity instance IDs are neither accepted nor persisted.
    /// </summary>
    public sealed class RuntimeIdRegistry
    {
        public const int DefaultInitialProjectileCapacity = 128;
        public const int DefaultMaximumProjectileCount = 4096;
        public const int DefaultInitialAuthoredCapacity = 32;
        public const int DefaultMaximumAuthoredCountPerDomain = 1024;

        private const int MaximumSupportedCapacity = 1048576;
        private const int EstimatedProjectileEntryBytes = 64;
        private const int EstimatedBucketEntryBytes = 4;
        private const int EstimatedAuthoredIdBytes = 4;

        private readonly int maximumProjectileCount;
        private readonly int maximumAuthoredCountPerDomain;

        private ProjectileEntry[] projectileEntries;
        private int[] projectileBuckets;
        private int[] activationBuckets;
        private uint[] targetIds;
        private uint[] weaponIds;
        private uint[] sourceIds;

        private int projectileCount;
        private int targetCount;
        private int weaponCount;
        private int sourceCount;
        private uint nextRuntimeProjectileId = 1u;
        private ulong sessionGeneration = 1UL;

        private ulong newProjectileRegistrationCount;
        private ulong newAuthoredRegistrationCount;
        private ulong idempotentRegistrationCount;
        private ulong rejectedRegistrationCount;
        private ulong storageGrowthCount;

        public RuntimeIdRegistry(
            int initialProjectileCapacity = DefaultInitialProjectileCapacity,
            int maximumProjectileCount = DefaultMaximumProjectileCount,
            int initialAuthoredCapacity = DefaultInitialAuthoredCapacity,
            int maximumAuthoredCountPerDomain =
                DefaultMaximumAuthoredCountPerDomain)
        {
            ValidateCapacity(
                initialProjectileCapacity,
                maximumProjectileCount,
                nameof(initialProjectileCapacity),
                nameof(maximumProjectileCount));
            ValidateCapacity(
                initialAuthoredCapacity,
                maximumAuthoredCountPerDomain,
                nameof(initialAuthoredCapacity),
                nameof(maximumAuthoredCountPerDomain));

            this.maximumProjectileCount = maximumProjectileCount;
            this.maximumAuthoredCountPerDomain = maximumAuthoredCountPerDomain;

            projectileEntries = new ProjectileEntry[initialProjectileCapacity];
            int bucketCapacity =
                GetBucketCapacityForEntryCapacity(initialProjectileCapacity);
            projectileBuckets = new int[bucketCapacity];
            activationBuckets = new int[bucketCapacity];
            targetIds = new uint[initialAuthoredCapacity];
            weaponIds = new uint[initialAuthoredCapacity];
            sourceIds = new uint[initialAuthoredCapacity];
        }

        public ulong SessionGeneration => sessionGeneration;

        public int ProjectileCount => projectileCount;

        public int TargetCount => targetCount;

        public int WeaponCount => weaponCount;

        public int SourceCount => sourceCount;

        public int MaximumProjectileCount => maximumProjectileCount;

        public int MaximumAuthoredCountPerDomain =>
            maximumAuthoredCountPerDomain;

        public RuntimeIdRegistryDiagnostics Diagnostics =>
            new RuntimeIdRegistryDiagnostics(
                sessionGeneration,
                newProjectileRegistrationCount,
                newAuthoredRegistrationCount,
                idempotentRegistrationCount,
                rejectedRegistrationCount,
                storageGrowthCount);

        public RuntimeIdRegistryMemoryCounters MemoryCounters
        {
            get
            {
                long usedProjectileBytes =
                    (long)projectileCount *
                    (EstimatedProjectileEntryBytes +
                     (EstimatedBucketEntryBytes * 2));
                long usedAuthoredBytes =
                    (long)(targetCount + weaponCount + sourceCount) *
                    EstimatedAuthoredIdBytes;
                long capacityProjectileBytes =
                    ((long)projectileEntries.Length *
                     EstimatedProjectileEntryBytes) +
                    ((long)(projectileBuckets.Length +
                            activationBuckets.Length) *
                     EstimatedBucketEntryBytes);
                long capacityAuthoredBytes =
                    (long)(targetIds.Length + weaponIds.Length +
                           sourceIds.Length) *
                    EstimatedAuthoredIdBytes;

                return new RuntimeIdRegistryMemoryCounters(
                    projectileCount,
                    projectileEntries.Length,
                    projectileBuckets.Length,
                    targetCount,
                    targetIds.Length,
                    weaponCount,
                    weaponIds.Length,
                    sourceCount,
                    sourceIds.Length,
                    usedProjectileBytes + usedAuthoredBytes,
                    capacityProjectileBytes + capacityAuthoredBytes);
            }
        }

        public bool TryGetOrRegisterProjectile(
            in ProjectileHandle handle,
            in ProjectileReplayIdentity replayIdentity,
            out uint runtimeProjectileId)
        {
            return TryGetOrRegisterProjectile(
                in handle,
                in replayIdentity,
                out runtimeProjectileId,
                out _);
        }

        public bool TryGetOrRegisterProjectile(
            in ProjectileHandle handle,
            in ProjectileReplayIdentity replayIdentity,
            out uint runtimeProjectileId,
            out bool wasRegistered)
        {
            runtimeProjectileId = 0u;
            wasRegistered = false;

            var key = new ProjectileKey(in handle, in replayIdentity);
            if (!key.IsValid)
            {
                IncrementSaturating(ref rejectedRegistrationCount);
                return false;
            }

            int existingIndex = FindProjectileEntryIndex(in key);
            if (existingIndex >= 0)
            {
                runtimeProjectileId =
                    projectileEntries[existingIndex].RuntimeProjectileId;
                IncrementSaturating(ref idempotentRegistrationCount);
                return true;
            }

            // ActivationId is also ImpactData.SourceId. A second composite claiming the same
            // activation would make source-to-projectile resolution ambiguous, so fail closed.
            if (FindActivationEntryIndex(handle.ActivationId) >= 0 ||
                projectileCount >= maximumProjectileCount ||
                nextRuntimeProjectileId == 0u)
            {
                IncrementSaturating(ref rejectedRegistrationCount);
                return false;
            }

            if (!EnsureProjectileCapacity(projectileCount + 1))
            {
                IncrementSaturating(ref rejectedRegistrationCount);
                return false;
            }

            runtimeProjectileId = nextRuntimeProjectileId;
            if (nextRuntimeProjectileId == uint.MaxValue)
            {
                // The current registration is valid; block the impossible next one with zero.
                nextRuntimeProjectileId = 0u;
            }
            else
            {
                nextRuntimeProjectileId++;
            }

            int entryIndex = projectileCount;
            projectileEntries[entryIndex] =
                new ProjectileEntry(in key, runtimeProjectileId);
            projectileCount++;
            InsertProjectileBucket(entryIndex);
            InsertActivationBucket(entryIndex);

            wasRegistered = true;
            IncrementSaturating(ref newProjectileRegistrationCount);
            return true;
        }

        public bool TryRegisterProjectile(
            in ProjectileHandle handle,
            in ProjectileReplayIdentity replayIdentity,
            out uint runtimeProjectileId)
        {
            return TryGetOrRegisterProjectile(
                in handle,
                in replayIdentity,
                out runtimeProjectileId);
        }

        public bool TryResolveProjectile(
            in ProjectileHandle handle,
            in ProjectileReplayIdentity replayIdentity,
            out uint runtimeProjectileId)
        {
            runtimeProjectileId = 0u;
            var key = new ProjectileKey(in handle, in replayIdentity);
            if (!key.IsValid)
            {
                return false;
            }

            int entryIndex = FindProjectileEntryIndex(in key);
            if (entryIndex < 0)
            {
                return false;
            }

            runtimeProjectileId =
                projectileEntries[entryIndex].RuntimeProjectileId;
            return true;
        }

        public bool TryResolveProjectile(
            in ProjectileHandle handle,
            out uint runtimeProjectileId)
        {
            runtimeProjectileId = 0u;
            if (!handle.IsValid)
            {
                return false;
            }

            int entryIndex = FindActivationEntryIndex(handle.ActivationId);
            if (entryIndex < 0 ||
                !projectileEntries[entryIndex].Key.HandleEquals(in handle))
            {
                return false;
            }

            runtimeProjectileId =
                projectileEntries[entryIndex].RuntimeProjectileId;
            return true;
        }

        /// <summary>
        /// ActivationId is the projectile SourceId used by ImpactData.
        /// </summary>
        public bool TryResolveProjectileByActivationId(
            uint activationId,
            out uint runtimeProjectileId)
        {
            runtimeProjectileId = 0u;
            int entryIndex = FindActivationEntryIndex(activationId);
            if (entryIndex < 0)
            {
                return false;
            }

            runtimeProjectileId =
                projectileEntries[entryIndex].RuntimeProjectileId;
            return true;
        }

        public bool TryResolveProjectileBySourceId(
            uint sourceId,
            out uint runtimeProjectileId)
        {
            return TryResolveProjectileByActivationId(
                sourceId,
                out runtimeProjectileId);
        }

        public bool TryGetProjectileIdentity(
            uint runtimeProjectileId,
            out ProjectileHandle handle,
            out ProjectileReplayIdentity replayIdentity)
        {
            handle = default;
            replayIdentity = default;
            if (runtimeProjectileId == 0u ||
                runtimeProjectileId > (uint)projectileCount)
            {
                return false;
            }

            int entryIndex = (int)(runtimeProjectileId - 1u);
            ProjectileEntry entry = projectileEntries[entryIndex];
            if (entry.RuntimeProjectileId != runtimeProjectileId)
            {
                return false;
            }

            handle = entry.Key.Handle;
            replayIdentity = entry.Key.ReplayIdentity;
            return true;
        }

        public bool TryRegisterAuthoredId(
            RuntimeAuthoredIdDomain domain,
            uint stableId,
            out uint registeredId)
        {
            return TryRegisterAuthoredId(
                domain,
                stableId,
                out registeredId,
                out _);
        }

        public bool TryRegisterAuthoredId(
            RuntimeAuthoredIdDomain domain,
            uint stableId,
            out uint registeredId,
            out bool wasRegistered)
        {
            registeredId = 0u;
            wasRegistered = false;
            if (stableId == 0u)
            {
                IncrementSaturating(ref rejectedRegistrationCount);
                return false;
            }

            bool succeeded;
            switch (domain)
            {
                case RuntimeAuthoredIdDomain.Target:
                    succeeded = TryRegisterInDomain(
                        ref targetIds,
                        ref targetCount,
                        stableId,
                        out wasRegistered);
                    break;
                case RuntimeAuthoredIdDomain.Weapon:
                    succeeded = TryRegisterInDomain(
                        ref weaponIds,
                        ref weaponCount,
                        stableId,
                        out wasRegistered);
                    break;
                case RuntimeAuthoredIdDomain.Source:
                    succeeded = TryRegisterInDomain(
                        ref sourceIds,
                        ref sourceCount,
                        stableId,
                        out wasRegistered);
                    break;
                default:
                    succeeded = false;
                    break;
            }

            if (!succeeded)
            {
                IncrementSaturating(ref rejectedRegistrationCount);
                return false;
            }

            registeredId = stableId;
            if (wasRegistered)
            {
                IncrementSaturating(ref newAuthoredRegistrationCount);
            }
            else
            {
                IncrementSaturating(ref idempotentRegistrationCount);
            }

            return true;
        }

        public bool TryResolveAuthoredId(
            RuntimeAuthoredIdDomain domain,
            uint stableId,
            out uint registeredId)
        {
            registeredId = 0u;
            if (stableId == 0u || !ContainsAuthoredId(domain, stableId))
            {
                return false;
            }

            registeredId = stableId;
            return true;
        }

        public bool TryRegisterTargetId(
            uint stableTargetId,
            out uint registeredTargetId)
        {
            return TryRegisterAuthoredId(
                RuntimeAuthoredIdDomain.Target,
                stableTargetId,
                out registeredTargetId);
        }

        public bool TryRegisterWeaponId(
            uint stableWeaponId,
            out uint registeredWeaponId)
        {
            return TryRegisterAuthoredId(
                RuntimeAuthoredIdDomain.Weapon,
                stableWeaponId,
                out registeredWeaponId);
        }

        public bool TryRegisterSourceId(
            uint stableSourceId,
            out uint registeredSourceId)
        {
            return TryRegisterAuthoredId(
                RuntimeAuthoredIdDomain.Source,
                stableSourceId,
                out registeredSourceId);
        }

        public bool ContainsAuthoredId(
            RuntimeAuthoredIdDomain domain,
            uint stableId)
        {
            if (stableId == 0u)
            {
                return false;
            }

            switch (domain)
            {
                case RuntimeAuthoredIdDomain.Target:
                    return ContainsId(targetIds, targetCount, stableId);
                case RuntimeAuthoredIdDomain.Weapon:
                    return ContainsId(weaponIds, weaponCount, stableId);
                case RuntimeAuthoredIdDomain.Source:
                    return ContainsId(sourceIds, sourceCount, stableId);
                default:
                    return false;
            }
        }

        public bool ContainsTargetId(uint stableTargetId)
        {
            return ContainsAuthoredId(
                RuntimeAuthoredIdDomain.Target,
                stableTargetId);
        }

        public bool ContainsWeaponId(uint stableWeaponId)
        {
            return ContainsAuthoredId(
                RuntimeAuthoredIdDomain.Weapon,
                stableWeaponId);
        }

        public bool ContainsSourceId(uint stableSourceId)
        {
            return ContainsAuthoredId(
                RuntimeAuthoredIdDomain.Source,
                stableSourceId);
        }

        /// <summary>
        /// Starts a fresh registry generation. Allocated arrays are deliberately retained.
        /// SessionGeneration disambiguates runtime IDs that may be assigned again after clear.
        /// </summary>
        public void Clear()
        {
            if (sessionGeneration == ulong.MaxValue)
            {
                throw new OverflowException(
                    "Runtime ID registry session generation exhausted UInt64 range.");
            }

            if (projectileCount > 0)
            {
                Array.Clear(projectileEntries, 0, projectileCount);
            }

            Array.Clear(projectileBuckets, 0, projectileBuckets.Length);
            Array.Clear(activationBuckets, 0, activationBuckets.Length);
            if (targetCount > 0)
            {
                Array.Clear(targetIds, 0, targetCount);
            }

            if (weaponCount > 0)
            {
                Array.Clear(weaponIds, 0, weaponCount);
            }

            if (sourceCount > 0)
            {
                Array.Clear(sourceIds, 0, sourceCount);
            }

            projectileCount = 0;
            targetCount = 0;
            weaponCount = 0;
            sourceCount = 0;
            nextRuntimeProjectileId = 1u;
            sessionGeneration++;

            newProjectileRegistrationCount = 0UL;
            newAuthoredRegistrationCount = 0UL;
            idempotentRegistrationCount = 0UL;
            rejectedRegistrationCount = 0UL;
            storageGrowthCount = 0UL;
        }

        public void ResetForNewSession()
        {
            Clear();
        }

        private int FindProjectileEntryIndex(in ProjectileKey key)
        {
            int mask = projectileBuckets.Length - 1;
            int bucketIndex = (int)(key.Hash & (uint)mask);
            for (int probe = 0; probe < projectileBuckets.Length; probe++)
            {
                int encodedEntryIndex = projectileBuckets[bucketIndex];
                if (encodedEntryIndex == 0)
                {
                    return -1;
                }

                int entryIndex = encodedEntryIndex - 1;
                if (projectileEntries[entryIndex].Key.Equals(in key))
                {
                    return entryIndex;
                }

                bucketIndex = (bucketIndex + 1) & mask;
            }

            return -1;
        }

        private int FindActivationEntryIndex(uint activationId)
        {
            if (activationId == 0u)
            {
                return -1;
            }

            int mask = activationBuckets.Length - 1;
            int bucketIndex =
                (int)(HashActivationId(activationId) & (uint)mask);
            for (int probe = 0; probe < activationBuckets.Length; probe++)
            {
                int encodedEntryIndex = activationBuckets[bucketIndex];
                if (encodedEntryIndex == 0)
                {
                    return -1;
                }

                int entryIndex = encodedEntryIndex - 1;
                if (projectileEntries[entryIndex].Key.ActivationId ==
                    activationId)
                {
                    return entryIndex;
                }

                bucketIndex = (bucketIndex + 1) & mask;
            }

            return -1;
        }

        private bool EnsureProjectileCapacity(int requiredCount)
        {
            if (requiredCount <= projectileEntries.Length &&
                requiredCount * 2 <= projectileBuckets.Length)
            {
                return true;
            }

            if (requiredCount > maximumProjectileCount)
            {
                return false;
            }

            int nextEntryCapacity = projectileEntries.Length;
            while (nextEntryCapacity < requiredCount)
            {
                int doubled = nextEntryCapacity <= maximumProjectileCount / 2
                    ? nextEntryCapacity * 2
                    : maximumProjectileCount;
                if (doubled <= nextEntryCapacity)
                {
                    return false;
                }

                nextEntryCapacity = doubled;
            }

            bool grew = false;
            if (nextEntryCapacity != projectileEntries.Length)
            {
                var nextEntries = new ProjectileEntry[nextEntryCapacity];
                Array.Copy(
                    projectileEntries,
                    nextEntries,
                    projectileCount);
                projectileEntries = nextEntries;
                grew = true;
            }

            int requiredBucketCapacity =
                GetBucketCapacityForEntryCapacity(nextEntryCapacity);
            if (requiredBucketCapacity > projectileBuckets.Length)
            {
                projectileBuckets = new int[requiredBucketCapacity];
                activationBuckets = new int[requiredBucketCapacity];
                RebuildProjectileBuckets();
                grew = true;
            }

            if (grew)
            {
                IncrementSaturating(ref storageGrowthCount);
            }

            return true;
        }

        private void RebuildProjectileBuckets()
        {
            Array.Clear(projectileBuckets, 0, projectileBuckets.Length);
            Array.Clear(activationBuckets, 0, activationBuckets.Length);
            for (int entryIndex = 0;
                 entryIndex < projectileCount;
                 entryIndex++)
            {
                InsertProjectileBucket(entryIndex);
                InsertActivationBucket(entryIndex);
            }
        }

        private void InsertProjectileBucket(int entryIndex)
        {
            int mask = projectileBuckets.Length - 1;
            int bucketIndex =
                (int)(projectileEntries[entryIndex].Key.Hash & (uint)mask);
            while (projectileBuckets[bucketIndex] != 0)
            {
                bucketIndex = (bucketIndex + 1) & mask;
            }

            projectileBuckets[bucketIndex] = entryIndex + 1;
        }

        private void InsertActivationBucket(int entryIndex)
        {
            int mask = activationBuckets.Length - 1;
            int bucketIndex = (int)(
                HashActivationId(
                    projectileEntries[entryIndex].Key.ActivationId) &
                (uint)mask);
            while (activationBuckets[bucketIndex] != 0)
            {
                bucketIndex = (bucketIndex + 1) & mask;
            }

            activationBuckets[bucketIndex] = entryIndex + 1;
        }

        private bool TryRegisterInDomain(
            ref uint[] ids,
            ref int count,
            uint stableId,
            out bool wasRegistered)
        {
            wasRegistered = false;
            if (ContainsId(ids, count, stableId))
            {
                return true;
            }

            if (count >= maximumAuthoredCountPerDomain)
            {
                return false;
            }

            if (count >= ids.Length)
            {
                int nextCapacity =
                    ids.Length <= maximumAuthoredCountPerDomain / 2
                        ? ids.Length * 2
                        : maximumAuthoredCountPerDomain;
                if (nextCapacity <= ids.Length)
                {
                    return false;
                }

                var nextIds = new uint[nextCapacity];
                Array.Copy(ids, nextIds, count);
                ids = nextIds;
                IncrementSaturating(ref storageGrowthCount);
            }

            ids[count++] = stableId;
            wasRegistered = true;
            return true;
        }

        private static bool ContainsId(
            uint[] ids,
            int count,
            uint stableId)
        {
            for (int index = 0; index < count; index++)
            {
                if (ids[index] == stableId)
                {
                    return true;
                }
            }

            return false;
        }

        private static int GetBucketCapacityForEntryCapacity(
            int entryCapacity)
        {
            int requiredCapacity = entryCapacity * 2;
            int capacity = 2;
            while (capacity < requiredCapacity)
            {
                capacity <<= 1;
            }

            return capacity;
        }

        private static uint HashActivationId(uint activationId)
        {
            uint hash = 2166136261u;
            MixHash(ref hash, activationId);
            return hash;
        }

        private static void MixHash(ref uint hash, uint value)
        {
            // FNV-1a over four explicit little-endian bytes is independent of runtime
            // GetHashCode implementations and therefore stable across supported backends.
            hash ^= value & 0xFFu;
            hash *= 16777619u;
            hash ^= (value >> 8) & 0xFFu;
            hash *= 16777619u;
            hash ^= (value >> 16) & 0xFFu;
            hash *= 16777619u;
            hash ^= (value >> 24) & 0xFFu;
            hash *= 16777619u;
        }

        private static void ValidateCapacity(
            int initialCapacity,
            int maximumCapacity,
            string initialParameterName,
            string maximumParameterName)
        {
            if (maximumCapacity < 1 ||
                maximumCapacity > MaximumSupportedCapacity)
            {
                throw new ArgumentOutOfRangeException(
                    maximumParameterName,
                    maximumCapacity,
                    $"Capacity must be within [1, {MaximumSupportedCapacity}].");
            }

            if (initialCapacity < 1 ||
                initialCapacity > maximumCapacity)
            {
                throw new ArgumentOutOfRangeException(
                    initialParameterName,
                    initialCapacity,
                    "Initial capacity must be positive and cannot exceed the maximum.");
            }
        }

        private static void IncrementSaturating(ref ulong counter)
        {
            if (counter < ulong.MaxValue)
            {
                counter++;
            }
        }

        private readonly struct ProjectileEntry
        {
            public ProjectileEntry(
                in ProjectileKey key,
                uint runtimeProjectileId)
            {
                Key = key;
                RuntimeProjectileId = runtimeProjectileId;
            }

            public ProjectileKey Key { get; }

            public uint RuntimeProjectileId { get; }
        }

        private readonly struct ProjectileKey
        {
            public ProjectileKey(
                in ProjectileHandle handle,
                in ProjectileReplayIdentity replayIdentity)
            {
                Handle = handle;
                ReplayIdentity = replayIdentity;

                uint hash = 2166136261u;
                MixHash(ref hash, handle.ProjectileId);
                MixHash(ref hash, unchecked((uint)handle.PoolSlotId));
                MixHash(ref hash, handle.ActivationId);
                MixHash(ref hash, handle.ActivationSequence);
                MixHash(ref hash, replayIdentity.WeaponId);
                MixHash(ref hash, unchecked((uint)replayIdentity.ShotSequence));
                MixHash(
                    ref hash,
                    unchecked((uint)(replayIdentity.ShotSequence >> 32)));
                MixHash(ref hash, unchecked((uint)replayIdentity.PelletIndex));
                MixHash(ref hash, replayIdentity.PelletSeed);
                Hash = hash;
            }

            public ProjectileHandle Handle { get; }

            public ProjectileReplayIdentity ReplayIdentity { get; }

            public uint ActivationId => Handle.ActivationId;

            public uint Hash { get; }

            public bool IsValid
            {
                get
                {
                    if (!Handle.IsValid)
                    {
                        return false;
                    }

                    ProjectileReplayIdentity identity = ReplayIdentity;
                    return ReplayIdentity.IsValid ||
                           IsDefaultReplayIdentity(in identity);
                }
            }

            public bool Equals(in ProjectileKey other)
            {
                ProjectileHandle otherHandle = other.Handle;
                return HandleEquals(in otherHandle) &&
                       ReplayIdentity.WeaponId ==
                       other.ReplayIdentity.WeaponId &&
                       ReplayIdentity.ShotSequence ==
                       other.ReplayIdentity.ShotSequence &&
                       ReplayIdentity.PelletIndex ==
                       other.ReplayIdentity.PelletIndex &&
                       ReplayIdentity.PelletSeed ==
                       other.ReplayIdentity.PelletSeed;
            }

            public bool HandleEquals(in ProjectileHandle other)
            {
                return Handle.ProjectileId == other.ProjectileId &&
                       Handle.PoolSlotId == other.PoolSlotId &&
                       Handle.ActivationId == other.ActivationId &&
                       Handle.ActivationSequence ==
                       other.ActivationSequence;
            }

            private static bool IsDefaultReplayIdentity(
                in ProjectileReplayIdentity identity)
            {
                return identity.WeaponId == 0u &&
                       identity.ShotSequence == 0UL &&
                       identity.PelletIndex == 0 &&
                       identity.PelletSeed == 0u;
            }
        }
    }
}
