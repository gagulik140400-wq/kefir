using System.Collections.Generic;
using System.IO;
using ImpactLab.Deformation;
using ImpactLab.Impacts;
using ImpactLab.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ImpactLab.Tests.EditMode
{
    public sealed class Stage18PistolSystemTests
    {
        private const string DefinitionPath =
            "Assets/ImpactLab/Data/Weapons/WD_Pistol.asset";
        private const string PlayerPrefabPath =
            "Assets/ImpactLab/Prefabs/Player/Player_FirstPerson.prefab";

        [Test]
        public void AuthoringIsIdempotentAndValidatesActualSceneContent()
        {
            Assert.DoesNotThrow(
                ImpactLab.Editor.ImpactLabStage18PistolSetup.RunForTests);
            Assert.DoesNotThrow(
                ImpactLab.Editor.ImpactLabStage18PistolSetup.RunForTests);
            Assert.DoesNotThrow(
                ImpactLab.Editor.ImpactLabStage18PistolSetup.ValidateForTests);
        }

        [Test]
        public void PistolDefinitionIsACompleteSingleProjectileReferenceWeapon()
        {
            WeaponDefinition definition =
                AssetDatabase.LoadAssetAtPath<WeaponDefinition>(DefinitionPath);
            Assert.That(definition, Is.Not.Null);
            Assert.That(definition.StableId, Is.EqualTo(1701u));
            Assert.That(definition.FireMode, Is.EqualTo(WeaponFireMode.SemiAutomatic));
            Assert.That(definition.PelletsPerShot, Is.EqualTo(1));
            Assert.That(definition.MagazineCapacity, Is.EqualTo(12));
            Assert.That(definition.ReserveRounds, Is.EqualTo(60));
            Assert.That(definition.MuzzleVelocityMetersPerSecond, Is.EqualTo(260f));
            Assert.That(definition.ProjectileMassKilograms, Is.EqualTo(0.009f));
            Assert.That(definition.SpreadHalfAngleDegrees, Is.EqualTo(0.08f));
            Assert.That(definition.MuzzleVfxPrefab, Is.Not.Null);
            Assert.That(definition.ShellEjectionPrefab, Is.Not.Null);
            Assert.That(definition.FireAudioClip, Is.Not.Null);
            Assert.That(definition.ReloadAudioClip, Is.Not.Null);
            Assert.That(definition.TryValidate(out string error), Is.True, error);
        }

        [Test]
        public void IdenticalPistolImpactProducesFiveDistinctProfileShapes()
        {
            WeaponDefinition definition =
                AssetDatabase.LoadAssetAtPath<WeaponDefinition>(DefinitionPath);
            double kineticEnergy =
                0.5d *
                definition.ProjectileMassKilograms *
                definition.MuzzleVelocityMetersPerSecond *
                definition.MuzzleVelocityMetersPerSecond;
            float deformationEnergy =
                (float)(kineticEnergy * definition.DeformationEnergyMultiplier);
            Assert.That(
                ImpactData.TryCreateEnergy(
                    ImpactKind.Bullet,
                    Vector3.zero,
                    Vector3.back,
                    Vector3.forward,
                    Vector3.forward *
                    definition.MuzzleVelocityMetersPerSecond,
                    deformationEnergy,
                    definition.RequestedImpactRadiusMeters *
                    definition.DeformationRadiusMultiplier,
                    1d,
                    180018u,
                    1701u,
                    out ImpactData impact,
                    out ImpactValidationError errors),
                Is.True,
                errors.ToString());

            string[] guids = AssetDatabase.FindAssets(
                "t:DeformationProfile",
                new[] { "Assets/ImpactLab/Data/DeformationProfiles" });
            Assert.That(guids, Has.Length.EqualTo(5));
            var signatures = new HashSet<string>();
            float minimumRadius = float.MaxValue;
            float maximumRadius = 0f;
            float minimumDepth = float.MaxValue;
            float maximumDepth = 0f;
            for (int index = 0; index < guids.Length; index++)
            {
                DeformationProfile profile =
                    AssetDatabase.LoadAssetAtPath<DeformationProfile>(
                        AssetDatabase.GUIDToAssetPath(guids[index]));
                Assert.That(
                    ImpactResponseCalculator.TryCalculate(
                        in impact,
                        profile,
                        out ImpactResponse response,
                        out ImpactResponseDiagnostics diagnostics),
                    Is.True,
                    diagnostics.Failure.ToString());
                Assert.That(response.RadiusMeters, Is.InRange(0.025f, 0.18f));
                Assert.That(response.DepthMeters, Is.InRange(0.002f, 0.09f));
                minimumRadius = Mathf.Min(minimumRadius, response.RadiusMeters);
                maximumRadius = Mathf.Max(maximumRadius, response.RadiusMeters);
                minimumDepth = Mathf.Min(minimumDepth, response.DepthMeters);
                maximumDepth = Mathf.Max(maximumDepth, response.DepthMeters);
                signatures.Add(
                    response.RadiusMeters.ToString("F5") + ":" +
                    response.DepthMeters.ToString("F5") + ":" +
                    (int)response.FalloffMode + ":" +
                    response.AnisotropyAmount.ToString("F3"));
            }

            Assert.That(signatures, Has.Count.EqualTo(5));
            Assert.That(maximumRadius - minimumRadius, Is.GreaterThan(0.05f));
            Assert.That(maximumDepth - minimumDepth, Is.GreaterThan(0.04f));
        }

        [Test]
        public void PlayerPrefabUsesActualModelMaterialsSocketsAndPool()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                WeaponInventory inventory = root.GetComponent<WeaponInventory>();
                Assert.That(inventory, Is.Not.Null);
                GameObject pistol =
                    inventory.WeaponViewmodel.GetSlotRoot(0);
                Assert.That(pistol, Is.Not.Null);
                Assert.That(
                    WeaponDefinition.FindNamedDescendant(
                        pistol.transform,
                        "Muzzle"),
                    Is.Not.Null);
                Assert.That(
                    WeaponDefinition.FindNamedDescendant(
                        pistol.transform,
                        "AimReference"),
                    Is.Not.Null);
                Assert.That(
                    WeaponDefinition.FindNamedDescendant(
                        pistol.transform,
                        "MuzzleFlashAnchor"),
                    Is.Not.Null);
                Assert.That(
                    WeaponDefinition.FindNamedDescendant(
                        pistol.transform,
                        "ShellEject"),
                    Is.Not.Null);
                Assert.That(
                    pistol.GetComponentsInChildren<Renderer>(true),
                    Is.Not.Empty);
                Assert.That(root.GetComponent<WeaponFeedbackPool>(), Is.Not.Null);
                Assert.That(
                    root.GetComponentsInChildren<AudioListener>(true),
                    Has.Length.EqualTo(1));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void WarmFireAndTickPathsContainNoInstantiateOrDestroy()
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
            string firePath = ExtractMethod(
                source,
                "private void HandleFireCompleted",
                "private void HandleStateChanged");
            string tickPath = ExtractMethod(
                source,
                "private void TickVisuals",
                "private double ResolveNowSeconds");
            Assert.That(firePath, Does.Not.Contain("Instantiate("));
            Assert.That(firePath, Does.Not.Contain("Destroy("));
            Assert.That(tickPath, Does.Not.Contain("Instantiate("));
            Assert.That(tickPath, Does.Not.Contain("Destroy("));
            Assert.That(firePath, Does.Not.Contain("new List"));
            Assert.That(tickPath, Does.Not.Contain("new List"));
        }

        private static string ExtractMethod(
            string source,
            string startToken,
            string endToken)
        {
            int start = source.IndexOf(
                startToken,
                System.StringComparison.Ordinal);
            int end = source.IndexOf(
                endToken,
                start,
                System.StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0));
            Assert.That(end, Is.GreaterThan(start));
            return source.Substring(start, end - start);
        }
    }
}
