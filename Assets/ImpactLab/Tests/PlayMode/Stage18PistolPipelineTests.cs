using System.Collections;
using System.IO;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Player;
using ImpactLab.Projectiles;
using ImpactLab.Simulation;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SimulationMode = ImpactLab.Simulation.SimulationMode;

namespace ImpactLab.Tests.PlayMode
{
    public sealed class Stage18PistolPipelineTests
    {
        [UnityTest]
        public IEnumerator OneClickTraversesTheCompletePistolPipeline()
        {
            yield return SceneManager.LoadSceneAsync(
                "Bootstrap",
                LoadSceneMode.Single);
            BootstrapSceneLoader automaticLoader =
                Object.FindFirstObjectByType<BootstrapSceneLoader>();
            if (automaticLoader != null)
            {
                automaticLoader.enabled = false;
            }
            Assert.That(ServiceBootstrap.Instance, Is.Not.Null);
            yield return SceneManager.LoadSceneAsync(
                "Polygon17",
                LoadSceneMode.Single);
            yield return null;

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Polygon17"));
            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            Assert.That(bootstrap, Is.Not.Null);
            Assert.That(bootstrap.ProjectilePool, Is.Not.Null);

            WeaponController controller =
                Object.FindFirstObjectByType<WeaponController>(
                    FindObjectsInactive.Include);
            Assert.That(controller, Is.Not.Null);
            PlayerInputRouter router =
                controller.GetComponent<PlayerInputRouter>();
            Assert.That(router, Is.Not.Null);
            router.enabled = false;
            WeaponInventory inventory = controller.Inventory;
            WeaponFeedbackPool feedback =
                controller.GetComponent<WeaponFeedbackPool>();
            Assert.That(feedback, Is.Not.Null);
            Assert.That(feedback.IsInitialized, Is.True);

            int equipFrames = 0;
            while (inventory.CurrentState != WeaponState.Idle &&
                   equipFrames++ < 120)
            {
                yield return null;
            }
            Assert.That(inventory.CurrentState, Is.EqualTo(WeaponState.Idle));

            GameObject range =
                GameObject.Find("Stage18 Pistol Calibration Range");
            Assert.That(range, Is.Not.Null);
            Transform centerTarget = null;
            for (int index = 0; index < range.transform.childCount; index++)
            {
                Transform child = range.transform.GetChild(index);
                if (child.name.StartsWith("Pistol Calibration 3"))
                {
                    centerTarget = child;
                    break;
                }
            }
            Assert.That(centerTarget, Is.Not.Null);
            DeformableMesh deformable =
                centerTarget.GetComponentInChildren<DeformableMesh>(true);
            Assert.That(deformable, Is.Not.Null);
            Assert.That(deformable.IsInitialized, Is.True);
            Renderer targetRenderer =
                deformable.GetComponent<Renderer>();
            Assert.That(targetRenderer, Is.Not.Null);

            Camera camera = controller.CameraRig.WorldCamera;
            Vector3 desiredTargetCenter =
                camera.transform.position + camera.transform.forward * 6f;
            centerTarget.position +=
                desiredTargetCenter - targetRenderer.bounds.center;
            Physics.SyncTransforms();
            Vector3 targetPoint = targetRenderer.bounds.center;

            int effectCount = 0;
            ImpactEffectEvent effectEvent = default;
            deformable.ImpactEffectEmitted += value =>
            {
                effectEvent = value;
                effectCount++;
            };
            AmmoSnapshot ammoBefore = inventory.CurrentAmmunition;
            long recoilBefore =
                inventory.WeaponViewmodel.FirePresentationCount;
            long flashBefore = feedback.EmittedMuzzleCount;
            long shellBefore = feedback.EmittedShellCount;
            ProjectilePoolDiagnostics poolBefore =
                bootstrap.ProjectilePool.Diagnostics;

            WeaponFireResult result = default;
            controller.FireCompleted += value => result = value;
            Assert.That(controller.TryFire(), Is.True);
            Assert.That(result.Accepted, Is.True);
            Assert.That(result.SpawnedProjectileCount, Is.EqualTo(1));
            Assert.That(
                inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(ammoBefore.MagazineRounds - 1));
            Assert.That(
                inventory.WeaponViewmodel.FirePresentationCount,
                Is.EqualTo(recoilBefore + 1));
            Assert.That(feedback.EmittedMuzzleCount, Is.EqualTo(flashBefore + 1));
            Assert.That(feedback.EmittedShellCount, Is.EqualTo(shellBefore + 1));
            Assert.That(
                bootstrap.ProjectilePool.Diagnostics.SpawnCount,
                Is.EqualTo(poolBefore.SpawnCount + 1u));

            ProjectileHandle projectileHandle = result.FirstProjectile;
            Assert.That(
                bootstrap.ProjectilePool.TryGetSample(
                    in projectileHandle,
                    out ProjectileSample initial),
                Is.True);
            Vector3 muzzle = result.Request.MuzzlePositionMeters;
            Assert.That(
                Vector3.Distance(initial.Current.PositionMeters, muzzle),
                Is.LessThan(0.0001f));
            Assert.That(
                bootstrap.ProjectilePool.TryGetVisual(
                    in projectileHandle,
                    out BallisticProjectile visual),
                Is.True);
            TrailRenderer trail = visual.GetComponent<TrailRenderer>();
            Assert.That(trail, Is.Not.Null);
            Assert.That(trail.emitting, Is.True);

            bool observedIntermediatePosition = false;
            float intermediateTravelled = 0f;
            for (int frame = 0; frame < 10; frame++)
            {
                yield return null;
                if (!bootstrap.ProjectilePool.TryGetSample(
                        in projectileHandle,
                        out ProjectileSample intermediate))
                {
                    break;
                }

                intermediateTravelled = Vector3.Distance(
                    intermediate.Current.PositionMeters,
                    muzzle);
                if (intermediateTravelled > 0.01f)
                {
                    observedIntermediatePosition = true;
                    break;
                }
            }
            Assert.That(observedIntermediatePosition, Is.True);
            Assert.That(
                intermediateTravelled,
                Is.LessThan(Vector3.Distance(muzzle, targetPoint)));

            int impactFrames = 0;
            while (effectCount == 0 && impactFrames++ < 180)
            {
                yield return null;
            }

            ProjectilePoolDiagnostics impactDiagnostics =
                bootstrap.ProjectilePool.Diagnostics;
            Assert.That(
                effectCount,
                Is.EqualTo(1),
                "pool impacts=" + impactDiagnostics.ImpactCount +
                " invalid=" + impactDiagnostics.InvalidImpactCount +
                " active=" + impactDiagnostics.ActiveCount +
                " queued=" + deformable.PendingRequestCount +
                " processed=" +
                deformable.CurrentDeformationStatistics.ProcessedRequestCount);
            Assert.That(effectEvent.IsValid, Is.True);
            Assert.That(effectEvent.TargetId, Is.EqualTo(deformable.StableTargetId));
            Assert.That(
                effectEvent.SourceId,
                Is.EqualTo(projectileHandle.ProjectileId));
            Assert.That(effectEvent.Kind, Is.EqualTo(ImpactKind.Bullet));
            Assert.That(
                deformable.LastBatchResult.Status,
                Is.EqualTo(DeformationResultStatus.Applied));
            Assert.That(
                deformable.CurrentDeformationStatistics.AffectedVertexCount,
                Is.GreaterThan(0));
            Assert.That(deformable.IsColliderDirty, Is.True);
            CaptureVisualEvidence(camera);

            WeaponDefinition pistolDefinition = inventory.CurrentDefinition;
            controller.TickForTests(
                bootstrap.SimulationClock.SimulationTimeSeconds +
                pistolDefinition.ShotIntervalSeconds +
                0.01d,
                0.01f);
            Assert.That(
                inventory.CurrentState,
                Is.EqualTo(WeaponState.Idle),
                "mode=" + bootstrap.SimulationClock.Mode +
                " ammo=" + inventory.CurrentAmmunition.MagazineRounds +
                "/" + inventory.CurrentAmmunition.ReserveRounds);
            Assert.That(
                controller.TryReload(),
                Is.True,
                "mode=" + bootstrap.SimulationClock.Mode +
                " state=" + inventory.CurrentState +
                " ammo=" + inventory.CurrentAmmunition.MagazineRounds +
                "/" + inventory.CurrentAmmunition.ReserveRounds);
            Assert.That(inventory.CurrentState, Is.EqualTo(WeaponState.Reloading));
            controller.TickForTests(
                bootstrap.SimulationClock.SimulationTimeSeconds +
                pistolDefinition.ReloadDurationSeconds +
                0.01d,
                0.01f);
            Assert.That(inventory.CurrentState, Is.EqualTo(WeaponState.Idle));
            Assert.That(
                inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(inventory.CurrentAmmunition.MagazineCapacity));

            // All projectile and feedback instances have already been warmed and exercised.
            // Measure only the synchronous accepted-fire transaction before any assertion/logging.
            System.GC.Collect();
            long allocatedBeforeFire =
                System.GC.GetAllocatedBytesForCurrentThread();
            bool allocationProbeAccepted = controller.TryFire();
            long allocatedAfterFire =
                System.GC.GetAllocatedBytesForCurrentThread();
            Assert.That(allocationProbeAccepted, Is.True);
            Assert.That(
                allocatedAfterFire - allocatedBeforeFire,
                Is.Zero,
                "Accepted warmed Pistol fire allocated managed memory.");

            Assert.That(
                bootstrap.SimulationClock.SetMode(SimulationMode.Playback),
                Is.True);
            ProjectilePoolDiagnostics lockedBefore =
                bootstrap.ProjectilePool.Diagnostics;
            AmmoSnapshot lockedAmmo = inventory.CurrentAmmunition;
            Assert.That(controller.TryFire(), Is.False);
            Assert.That(
                inventory.CurrentAmmunition.MagazineRounds,
                Is.EqualTo(lockedAmmo.MagazineRounds));
            Assert.That(
                bootstrap.ProjectilePool.Diagnostics.SpawnCount,
                Is.EqualTo(lockedBefore.SpawnCount));
            LogAssert.NoUnexpectedReceived();
        }

        private static void CaptureVisualEvidence(Camera camera)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outputPath = Path.GetFullPath(
                Path.Combine(
                    projectRoot,
                    "work",
                    "stage18",
                    "visual",
                    "pistol_impact_polygon17.png"));
            Assert.That(
                outputPath.StartsWith(
                    projectRoot + Path.DirectorySeparatorChar,
                    System.StringComparison.OrdinalIgnoreCase),
                Is.True);
            Assert.That(Directory.Exists(Path.GetDirectoryName(outputPath)), Is.True);

            var renderTexture = new RenderTexture(1280, 720, 24);
            var texture = new Texture2D(
                1280,
                720,
                TextureFormat.RGB24,
                mipChain: false);
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            try
            {
                camera.targetTexture = renderTexture;
                camera.Render();
                RenderTexture.active = renderTexture;
                texture.ReadPixels(new Rect(0f, 0f, 1280f, 720f), 0, 0);
                texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                File.WriteAllBytes(outputPath, texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                renderTexture.Release();
                Object.Destroy(renderTexture);
                Object.Destroy(texture);
            }
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ServiceBootstrap bootstrap = ServiceBootstrap.Instance;
            if (bootstrap != null)
            {
                Object.Destroy(bootstrap.gameObject);
            }

            yield return null;
        }
    }
}
