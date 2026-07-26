using System;
using System.IO;
using ImpactLab.Projectiles;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage24WeaponPresentationTests
    {
        private static readonly string[] DefinitionPaths =
        {
            "Assets/ImpactLab/Data/Weapons/WD_Pistol.asset",
            "Assets/ImpactLab/Data/Weapons/WD_Shotgun.asset",
            "Assets/ImpactLab/Data/Weapons/WD_SniperRifle.asset",
            "Assets/ImpactLab/Data/Weapons/WD_GrenadeLauncher.asset"
        };

        private static readonly string[] ProjectilePaths =
        {
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_PistolBullet.prefab",
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_ShotgunPellet.prefab",
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_SniperBullet.prefab",
            "Assets/ImpactLab/Content/Projectiles/Prefabs/PV_GrenadeShell.prefab"
        };

        [Test]
        public void FourDefinitionsOwnDistinctMuzzlesAndTracerSignatures()
        {
            var muzzleFamilies = new GameObject[DefinitionPaths.Length];
            var tracerMaterials = new Material[DefinitionPaths.Length];
            var tracerTimes = new float[DefinitionPaths.Length];

            for (int index = 0; index < DefinitionPaths.Length; index++)
            {
                WeaponDefinition definition =
                    AssetDatabase.LoadAssetAtPath<WeaponDefinition>(DefinitionPaths[index]);
                Assert.That(definition, Is.Not.Null, DefinitionPaths[index]);
                Assert.That(definition.MuzzleVfxPrefab, Is.Not.Null, definition.name);
                Assert.That(definition.ShellEjectionPrefab, Is.Not.Null, definition.name);
                Assert.That(definition.FireAudioClip, Is.Not.Null, definition.name);
                Assert.That(definition.ReloadAudioClip, Is.Not.Null, definition.name);
                Assert.That(
                    definition.MuzzleVfxPrefab.GetComponentInChildren<ParticleSystem>(true),
                    Is.Not.Null,
                    definition.name + " muzzle has no ParticleSystem.");

                muzzleFamilies[index] = definition.MuzzleVfxPrefab;
                for (int previous = 0; previous < index; previous++)
                {
                    Assert.That(
                        muzzleFamilies[index],
                        Is.Not.SameAs(muzzleFamilies[previous]),
                        "Every weapon must own a distinct Stage 24 muzzle family.");
                }

                GameObject projectile =
                    AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePaths[index]);
                Assert.That(projectile, Is.Not.Null, ProjectilePaths[index]);
                Assert.That(
                    definition.ProjectilePrefab,
                    Is.SameAs(projectile),
                    definition.name + " projectile mapping changed.");
                Assert.That(
                    projectile.GetComponent<BallisticProjectile>(),
                    Is.Not.Null,
                    ProjectilePaths[index]);

                TrailRenderer trail = projectile.GetComponent<TrailRenderer>();
                Assert.That(trail, Is.Not.Null, ProjectilePaths[index]);
                Assert.That(trail.autodestruct, Is.False, ProjectilePaths[index]);
                Assert.That(trail.emitting, Is.False, ProjectilePaths[index]);
                Assert.That(trail.sharedMaterial, Is.Not.Null, ProjectilePaths[index]);
                Assert.That(trail.time, Is.GreaterThan(0f), ProjectilePaths[index]);
                tracerMaterials[index] = trail.sharedMaterial;
                tracerTimes[index] = trail.time;

                for (int previous = 0; previous < index; previous++)
                {
                    bool distinctMaterial =
                        tracerMaterials[index] != tracerMaterials[previous];
                    bool distinctLifetime =
                        !Mathf.Approximately(tracerTimes[index], tracerTimes[previous]);
                    Assert.That(
                        distinctMaterial || distinctLifetime,
                        Is.True,
                        ProjectilePaths[index] +
                        " duplicates an earlier tracer signature.");
                }
            }

            GameObject grenade =
                AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePaths[3]);
            Transform smoke = WeaponDefinition.FindNamedDescendant(
                grenade.transform,
                "Stage24_GrenadeSmokeTrail");
            Assert.That(smoke, Is.Not.Null, "Grenade smoke child is missing.");
            ParticleSystem smokeParticles = smoke.GetComponent<ParticleSystem>();
            Assert.That(smokeParticles, Is.Not.Null);
            Assert.That(smokeParticles.main.stopAction, Is.EqualTo(ParticleSystemStopAction.None));
        }

        [Test]
        public void WarmedWeaponFeedbackHotPathsContainNoDynamicLifetimeOperations()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string path = Path.Combine(
                projectRoot,
                "Assets",
                "ImpactLab",
                "Runtime",
                "Weapons",
                "WeaponFeedbackPool.cs");
            string source = File.ReadAllText(path);

            Assert.That(source, Does.Not.Contain("PlayOneShot"));
            Assert.That(source, Does.Not.Contain("System.Linq"));
            Assert.That(source, Does.Contain("audioVoiceBasePitches"));
            Assert.That(source, Does.Contain("AudioRestPitches"));

            AssertHotPath(source, "private void HandleFireCompleted", "private void HandleStateChanged");
            AssertHotPath(source, "private void HandleStateChanged", "private void HandleExplosionOccurred");
            AssertHotPath(source, "private void HandleExplosionOccurred", "private void EmitMuzzle");
            AssertHotPath(source, "private void EmitMuzzle", "private void PlayPooledAudio");
            AssertHotPath(source, "private void PlayPooledAudio", "private void TickVisuals");
            AssertHotPath(source, "private void TickVisuals", "private double ResolveNowSeconds");
            AssertHotPath(source, "private static void PrepareVisualForEmit", "private static void ReturnVisual");
            AssertHotPath(source, "private static void ReturnVisual", "private static void ResetVisualFamilies");

            string warmup = Extract(
                source,
                "private void WarmVisualFamilies",
                "private static VisualFamilyPool FindVisualFamily");
            Assert.That(warmup, Does.Contain("Instantiate("));
        }

        private static void AssertHotPath(
            string source,
            string startToken,
            string endToken)
        {
            string method = Extract(source, startToken, endToken);
            Assert.That(method, Does.Not.Contain("Instantiate("), startToken);
            Assert.That(method, Does.Not.Contain("Destroy("), startToken);
            Assert.That(method, Does.Not.Contain("new GameObject("), startToken);
            Assert.That(method, Does.Not.Contain("new List"), startToken);
            Assert.That(method, Does.Not.Contain("GetComponentsInChildren"), startToken);
            Assert.That(method, Does.Not.Contain("PlayOneShot"), startToken);
        }

        private static string Extract(
            string source,
            string startToken,
            string endToken)
        {
            int start = source.IndexOf(startToken, StringComparison.Ordinal);
            int end = source.IndexOf(endToken, start, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), startToken);
            Assert.That(end, Is.GreaterThan(start), endToken);
            return source.Substring(start, end - start);
        }
    }
}
