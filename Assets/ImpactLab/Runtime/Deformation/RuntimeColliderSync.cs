using System;
using System.Diagnostics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ImpactLab.Deformation
{
    [Flags]
    internal enum RuntimeColliderSyncFailure
    {
        None = 0,
        MissingMeshCollider = 1 << 0,
        MissingSourceMesh = 1 << 1,
        SourceMeshNotReadable = 1 << 2,
        NonKinematicRigidbody = 1 << 3,
        RuntimeCloneFailed = 1 << 4
    }

    /// <summary>
    /// Owns a collision-only Mesh clone. The visual runtime Mesh is never assigned to a
    /// MeshCollider, so visual SetVertices calls cannot trigger a cook outside policy control.
    /// </summary>
    internal sealed class RuntimeColliderSync
    {
        private readonly MeshCollider meshCollider;
        private readonly Mesh originalSharedMesh;
        private Mesh runtimeColliderMesh;
        private bool isDisposed;
        private long recookCount;
        private double lastSyncTimeSeconds = -1d;
        private double throttleReferenceTimeSeconds;
        private long lastSyncStopwatchTicks;

        private RuntimeColliderSync(
            MeshCollider configuredCollider,
            Mesh configuredRuntimeColliderMesh)
        {
            meshCollider = configuredCollider;
            originalSharedMesh = configuredCollider.sharedMesh;
            runtimeColliderMesh = configuredRuntimeColliderMesh;
            meshCollider.sharedMesh = runtimeColliderMesh;
            // The initial assignment establishes the undeformed collision snapshot, but is not a
            // deformation recook. Keep diagnostics at "Never" while still debouncing the first
            // deformation update against initialization time.
            throttleReferenceTimeSeconds = Time.realtimeSinceStartupAsDouble;
        }

        internal MeshCollider MeshCollider => meshCollider;
        internal Mesh RuntimeColliderMesh => runtimeColliderMesh;
        internal long RecookCount => recookCount;
        internal double LastSyncTimeSeconds => lastSyncTimeSeconds;
        internal double ThrottleReferenceTimeSeconds => throttleReferenceTimeSeconds;
        internal long LastSyncStopwatchTicks => lastSyncStopwatchTicks;
        internal bool IsDisposed => isDisposed;

        internal static bool TryCreate(
            MeshCollider configuredCollider,
            Mesh sourceMesh,
            int ownerInstanceId,
            out RuntimeColliderSync sync,
            out RuntimeColliderSyncFailure failure)
        {
            failure = RuntimeColliderSyncFailure.None;
            if (configuredCollider == null)
                failure |= RuntimeColliderSyncFailure.MissingMeshCollider;
            if (sourceMesh == null)
                failure |= RuntimeColliderSyncFailure.MissingSourceMesh;
            else if (!sourceMesh.isReadable)
                failure |= RuntimeColliderSyncFailure.SourceMeshNotReadable;

            if (configuredCollider != null)
            {
                Rigidbody attachedBody = configuredCollider.attachedRigidbody != null
                    ? configuredCollider.attachedRigidbody
                    : configuredCollider.GetComponentInParent<Rigidbody>(true);
                if (attachedBody != null && !attachedBody.isKinematic)
                {
                    // Deformable targets are static. In particular, a concave changing collider
                    // must never be attached to a non-kinematic Rigidbody.
                    failure |= RuntimeColliderSyncFailure.NonKinematicRigidbody;
                }
            }

            if (failure != RuntimeColliderSyncFailure.None)
            {
                sync = null;
                return false;
            }

            Mesh runtimeMesh = Object.Instantiate(sourceMesh);
            if (runtimeMesh == null)
            {
                sync = null;
                failure = RuntimeColliderSyncFailure.RuntimeCloneFailed;
                return false;
            }

            runtimeMesh.name = sourceMesh.name + " [Runtime Collider " + ownerInstanceId + "]";
            runtimeMesh.hideFlags = HideFlags.DontSave;
            runtimeMesh.MarkDynamic();

            try
            {
                sync = new RuntimeColliderSync(configuredCollider, runtimeMesh);
                return true;
            }
            catch
            {
                DestroyRuntimeMesh(runtimeMesh);
                sync = null;
                failure = RuntimeColliderSyncFailure.RuntimeCloneFailed;
                return false;
            }
        }

        internal bool Synchronize(RuntimeMeshData runtimeData, double unscaledTimeSeconds)
        {
            if (isDisposed || runtimeData == null || runtimeData.IsDisposed)
            {
                return false;
            }

            if (meshCollider == null || runtimeColliderMesh == null)
            {
                throw new InvalidOperationException("Runtime collider ownership was lost before synchronization.");
            }

            Rigidbody attachedBody = meshCollider.attachedRigidbody != null
                ? meshCollider.attachedRigidbody
                : meshCollider.GetComponentInParent<Rigidbody>(true);
            if (attachedBody != null && !attachedBody.isKinematic)
            {
                throw new InvalidOperationException(
                    "A runtime-updated MeshCollider cannot synchronize while attached to a non-kinematic Rigidbody.");
            }

            long startedAt = Stopwatch.GetTimestamp();
            using (DeformationProfiler.ColliderSync.Auto())
            {
                // Detach before mutating the collision snapshot. Otherwise Unity may observe the
                // vertex write and cook immediately, bypassing throttle/debounce instrumentation.
                bool synchronized = false;
                try
                {
                    meshCollider.sharedMesh = null;
                    runtimeData.UploadColliderSnapshot(runtimeColliderMesh);
                    meshCollider.sharedMesh = runtimeColliderMesh;
                    synchronized = true;
                }
                finally
                {
                    // A rejected snapshot must not turn a recoverable dirty state into a target
                    // with no collision at all. Reattach the last owned snapshot before bubbling
                    // the original exception to the batcher/Console.
                    if (!synchronized &&
                        meshCollider != null &&
                        runtimeColliderMesh != null &&
                        meshCollider.sharedMesh == null)
                    {
                        meshCollider.sharedMesh = runtimeColliderMesh;
                    }
                }
            }

            lastSyncStopwatchTicks = Stopwatch.GetTimestamp() - startedAt;
            lastSyncTimeSeconds = unscaledTimeSeconds;
            throttleReferenceTimeSeconds = unscaledTimeSeconds;
            recookCount++;
            return true;
        }

        internal void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            isDisposed = true;
            if (meshCollider != null &&
                (meshCollider.sharedMesh == runtimeColliderMesh || meshCollider.sharedMesh == null))
            {
                meshCollider.sharedMesh = originalSharedMesh;
            }

            if (runtimeColliderMesh != null)
            {
                DestroyRuntimeMesh(runtimeColliderMesh);
                runtimeColliderMesh = null;
            }
        }

        private static void DestroyRuntimeMesh(Mesh mesh)
        {
            if (mesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(mesh);
            }
            else
            {
                Object.DestroyImmediate(mesh);
            }
        }
    }
}
