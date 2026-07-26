using System;
using ImpactLab.Projectiles;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ImpactLab.Replay
{
    /// <summary>Render-only projectile presentation. Ghosts own no collider or Rigidbody.</summary>
    public sealed class ReplayGhostPool : IDisposable
    {
        private const int ReplayGhostLayer = 9;
        private const int DefaultTrailPositionCapacity = 2048;

        private readonly GhostSlot[] slots;
        private readonly Transform root;
        private readonly Mesh sharedMesh;
        private readonly Material sharedMaterial;
        private bool disposed;

        internal ReplayGhostPool(
            Transform owner,
            int capacity)
        {
            if (capacity < 1 || capacity > 1024)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            var rootObject = new GameObject(
                "Replay Ghost Pool");
            rootObject.layer = ReplayGhostLayer;
            root = rootObject.transform;
            if (owner != null)
            {
                root.SetParent(owner, false);
            }

            sharedMesh = CreateOctahedronMesh();
            sharedMaterial = CreateGhostMaterial();
            slots = new GhostSlot[capacity];
            for (int index = 0; index < slots.Length; index++)
            {
                slots[index] = CreateSlot(index);
            }
        }

        public int Capacity => slots.Length;

        public int VisibleCount
        {
            get
            {
                int count = 0;
                for (int index = 0; index < slots.Length; index++)
                {
                    if (slots[index].Root.activeSelf)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool IsDisposed => disposed;

        internal void BeginFrame()
        {
            if (disposed)
            {
                return;
            }

            for (int index = 0; index < slots.Length; index++)
            {
                slots[index].UsedThisFrame = false;
            }
        }

        internal bool Present(
            ProjectileTrack track,
            in ProjectileTrackState state,
            Vector3[] trailPositions,
            int trailPositionCount)
        {
            if (disposed ||
                track == null ||
                !track.HasIdentity ||
                !state.IsActive)
            {
                return false;
            }

            GhostSlot slot = FindSlot(track.RuntimeProjectileId);
            if (slot == null)
            {
                slot = FindUnusedSlot();
            }

            if (slot == null)
            {
                return false;
            }

            slot.RuntimeProjectileId =
                track.RuntimeProjectileId;
            slot.UsedThisFrame = true;
            slot.Root.transform.SetPositionAndRotation(
                state.PositionMeters,
                state.Rotation);
            slot.Root.transform.localScale =
                Vector3.one * ResolveScale(track.Archetype);
            slot.SetColor(ResolveColor(track.Archetype));
            if (!slot.Root.activeSelf)
            {
                slot.Root.SetActive(true);
            }

            int count = Mathf.Clamp(
                trailPositionCount,
                0,
                trailPositions != null
                    ? trailPositions.Length
                    : 0);
            slot.Trail.positionCount = count;
            if (count > 0)
            {
                slot.Trail.SetPositions(trailPositions);
            }

            return true;
        }

        internal void EndFrame()
        {
            if (disposed)
            {
                return;
            }

            for (int index = 0; index < slots.Length; index++)
            {
                GhostSlot slot = slots[index];
                if (slot.UsedThisFrame)
                {
                    continue;
                }

                HideSlot(slot, releaseIdentity: true);
            }
        }

        internal void HideAll()
        {
            if (disposed)
            {
                return;
            }

            for (int index = 0; index < slots.Length; index++)
            {
                HideSlot(slots[index], releaseIdentity: true);
            }
        }

        internal bool TryGetGhostForTests(
            uint runtimeProjectileId,
            out GameObject ghost)
        {
            GhostSlot slot = FindSlot(runtimeProjectileId);
            ghost = slot != null ? slot.Root : null;
            return ghost != null;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            if (root != null)
            {
                DestroyObject(root.gameObject);
            }

            DestroyObject(sharedMesh);
            DestroyObject(sharedMaterial);
        }

        private GhostSlot CreateSlot(int index)
        {
            var gameObject = new GameObject(
                "Replay Ghost " + index);
            gameObject.layer = ReplayGhostLayer;
            gameObject.transform.SetParent(root, false);
            MeshFilter filter =
                gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = sharedMesh;
            MeshRenderer renderer =
                gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = sharedMaterial;
            renderer.shadowCastingMode =
                ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var trail = gameObject.AddComponent<LineRenderer>();
            trail.sharedMaterial = sharedMaterial;
            trail.useWorldSpace = true;
            trail.widthMultiplier = 0.025f;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.positionCount = 0;
            gameObject.SetActive(false);
            return new GhostSlot(
                gameObject,
                renderer,
                trail,
                new Vector3[DefaultTrailPositionCapacity]);
        }

        private GhostSlot FindSlot(uint runtimeProjectileId)
        {
            if (runtimeProjectileId == 0u)
            {
                return null;
            }

            for (int index = 0; index < slots.Length; index++)
            {
                if (slots[index].RuntimeProjectileId ==
                    runtimeProjectileId)
                {
                    return slots[index];
                }
            }

            return null;
        }

        private GhostSlot FindUnusedSlot()
        {
            for (int index = 0; index < slots.Length; index++)
            {
                if (!slots[index].UsedThisFrame &&
                    slots[index].RuntimeProjectileId == 0u)
                {
                    return slots[index];
                }
            }

            for (int index = 0; index < slots.Length; index++)
            {
                if (!slots[index].UsedThisFrame)
                {
                    HideSlot(slots[index], releaseIdentity: true);
                    return slots[index];
                }
            }

            return null;
        }

        private static void HideSlot(
            GhostSlot slot,
            bool releaseIdentity)
        {
            slot.Trail.positionCount = 0;
            slot.UsedThisFrame = false;
            if (slot.Root.activeSelf)
            {
                slot.Root.SetActive(false);
            }

            if (releaseIdentity)
            {
                slot.RuntimeProjectileId = 0u;
            }
        }

        private static float ResolveScale(
            ProjectileArchetype archetype)
        {
            switch (archetype)
            {
                case ProjectileArchetype.SniperBullet:
                    return 0.045f;
                case ProjectileArchetype.ShotgunPellet:
                    return 0.022f;
                case ProjectileArchetype.GrenadeShell:
                    return 0.16f;
                default:
                    return 0.035f;
            }
        }

        private static Color ResolveColor(
            ProjectileArchetype archetype)
        {
            switch (archetype)
            {
                case ProjectileArchetype.SniperBullet:
                    return new Color(0.35f, 0.85f, 1f, 0.9f);
                case ProjectileArchetype.ShotgunPellet:
                    return new Color(1f, 0.75f, 0.25f, 0.9f);
                case ProjectileArchetype.GrenadeShell:
                    return new Color(0.55f, 1f, 0.35f, 0.9f);
                default:
                    return new Color(1f, 0.35f, 0.25f, 0.9f);
            }
        }

        private static Mesh CreateOctahedronMesh()
        {
            var mesh = new Mesh
            {
                name = "Replay Ghost Octahedron",
                hideFlags = HideFlags.DontSave
            };
            mesh.vertices = new[]
            {
                Vector3.forward,
                Vector3.back,
                Vector3.up,
                Vector3.down,
                Vector3.left,
                Vector3.right
            };
            mesh.triangles = new[]
            {
                0, 2, 5,
                0, 5, 3,
                0, 3, 4,
                0, 4, 2,
                1, 5, 2,
                1, 3, 5,
                1, 4, 3,
                1, 2, 4
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material CreateGhostMaterial()
        {
            Shader shader =
                Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            var material = new Material(shader)
            {
                name = "Replay Ghost Material",
                hideFlags = HideFlags.DontSave,
                color = new Color(1f, 0.35f, 0.25f, 0.9f)
            };
            return material;
        }

        private static void DestroyObject(Object value)
        {
            if (value == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(value);
            }
            else
            {
                Object.DestroyImmediate(value);
            }
        }

        internal sealed class GhostSlot
        {
            internal GhostSlot(
                GameObject root,
                MeshRenderer renderer,
                LineRenderer trail,
                Vector3[] trailPositions)
            {
                Root = root;
                Renderer = renderer;
                Trail = trail;
                TrailPositions = trailPositions;
                ColorProperties = new MaterialPropertyBlock();
            }

            internal GameObject Root { get; }
            internal MeshRenderer Renderer { get; }
            internal LineRenderer Trail { get; }
            internal Vector3[] TrailPositions { get; }
            internal MaterialPropertyBlock ColorProperties { get; }
            internal uint RuntimeProjectileId { get; set; }
            internal bool UsedThisFrame { get; set; }

            internal void SetColor(Color color)
            {
                ColorProperties.Clear();
                ColorProperties.SetColor("_BaseColor", color);
                ColorProperties.SetColor("_Color", color);
                Renderer.SetPropertyBlock(ColorProperties);
                Trail.SetPropertyBlock(ColorProperties);
            }
        }
    }
}
