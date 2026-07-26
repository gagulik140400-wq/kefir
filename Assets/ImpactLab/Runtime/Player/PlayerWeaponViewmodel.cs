using ImpactLab.Weapons;
using UnityEngine;

namespace ImpactLab.Player
{
    [AddComponentMenu("Impact Lab/Player/Weapon Viewmodel")]
    [DisallowMultipleComponent]
    public sealed class PlayerWeaponViewmodel : MonoBehaviour
    {
        public const int RequiredSlotCount = 4;

        [SerializeField]
        [Tooltip("Render-only root moved for hip, aim, recoil and reload presentation.")]
        private Transform motionRoot;

        [SerializeField]
        [Tooltip("Exactly four render-only weapon roots, ordered as slots 1 through 4.")]
        private GameObject[] weaponSlots = new GameObject[RequiredSlotCount];

        [SerializeField]
        [Tooltip("Default floating weapon position relative to the eye pivot, in metres.")]
        private Vector3 hipLocalPosition = new Vector3(0.18f, -0.14f, 0.42f);

        [SerializeField]
        [Tooltip("Aimed floating weapon position relative to the eye pivot, in metres.")]
        private Vector3 aimLocalPosition = new Vector3(0.01f, -0.11f, 0.32f);

        [SerializeField]
        [Tooltip("Resting viewmodel rotation in degrees.")]
        private Vector3 restLocalEulerDegrees = new Vector3(1.5f, -2.5f, 0f);

        [SerializeField]
        [Tooltip("Seconds required to transition fully between hip and aim positions.")]
        [Range(0.03f, 1f)]
        private float aimTransitionSeconds = 0.14f;

        [SerializeField]
        [Tooltip("Backward presentation recoil per accepted Fire command, in metres.")]
        [Range(0f, 0.15f)]
        private float recoilDistanceMeters = 0.035f;

        [SerializeField]
        [Tooltip("Rate at which presentation recoil returns to rest, in metres per second.")]
        [Range(0.05f, 2f)]
        private float recoilReturnMetersPerSecond = 0.55f;

        [SerializeField]
        [Tooltip("Duration of the non-ballistic reload presentation, in seconds.")]
        [Range(0.1f, 3f)]
        private float reloadPresentationSeconds = 0.7f;

        private int selectedSlotIndex;
        private float aimBlend;
        private float recoilOffsetMeters;
        private float reloadRemainingSeconds;
        private float recoilPitchOffsetDegrees;
        private Vector2 swayInput;
        private Vector2 smoothedSway;
        private WeaponState operationState = WeaponState.Unequipped;
        private float operationProgress;
        private float activeRecoilDistanceMeters;
        private float activeRecoilPitchDegrees = 4f;
        private float activeRecoilReturnMetersPerSecond;
        private float activeSwayDistanceMeters = 0.009f;
        private float activeSwayRotationDegrees = 1.8f;
        private float activeSwayResponsePerSecond = 12f;
        private bool activeUsesProceduralBolt;
        private float activeBoltTravelMeters;
        private float activeBoltLiftDegrees;
        private bool activeUsesProceduralPump;
        private float activePumpTravelMeters;
        private readonly Transform[] proceduralBoltHandles =
            new Transform[RequiredSlotCount];
        private readonly Vector3[] boltRestLocalPositions =
            new Vector3[RequiredSlotCount];
        private readonly Quaternion[] boltRestLocalRotations =
            new Quaternion[RequiredSlotCount];
        private readonly Transform[] proceduralPumpHandles =
            new Transform[RequiredSlotCount];
        private readonly Vector3[] pumpRestLocalPositions =
            new Vector3[RequiredSlotCount];
        private readonly Quaternion[] pumpRestLocalRotations =
            new Quaternion[RequiredSlotCount];
        private bool proceduralMechanismHandlesCached;
        private bool aiming;
        private bool scopeOccluded;
        private bool initialized;
        private long firePresentationCount;
        private long reloadPresentationCount;

        public Transform MotionRoot => motionRoot;

        public int SelectedSlotIndex => selectedSlotIndex;

        public int SelectedSlotNumber => selectedSlotIndex + 1;

        public bool IsAiming => aiming;

        public float AimBlend => aimBlend;

        public bool IsScopeOccluded => scopeOccluded;

        public Transform CurrentProceduralBoltHandle =>
            selectedSlotIndex >= 0 &&
            selectedSlotIndex < proceduralBoltHandles.Length
                ? proceduralBoltHandles[selectedSlotIndex]
                : null;

        public Transform CurrentProceduralPumpHandle =>
            selectedSlotIndex >= 0 &&
            selectedSlotIndex < proceduralPumpHandles.Length
                ? proceduralPumpHandles[selectedSlotIndex]
                : null;

        public long FirePresentationCount => firePresentationCount;

        public long ReloadPresentationCount => reloadPresentationCount;

        public GameObject GetSlotRoot(int zeroBasedIndex)
        {
            return zeroBasedIndex >= 0 &&
                   weaponSlots != null &&
                   zeroBasedIndex < weaponSlots.Length
                ? weaponSlots[zeroBasedIndex]
                : null;
        }

        private void Awake()
        {
            initialized = ValidateReferences();
            if (!initialized)
            {
                enabled = false;
                return;
            }

            CacheProceduralMechanismHandles();
            SetSelectedSlot(0);
            activeRecoilDistanceMeters = recoilDistanceMeters;
            activeRecoilReturnMetersPerSecond = recoilReturnMetersPerSecond;
            ApplyPresentation();
        }

        public bool SetSelectedSlot(int zeroBasedIndex)
        {
            if (!ValidateReferences() ||
                zeroBasedIndex < 0 ||
                zeroBasedIndex >= RequiredSlotCount)
            {
                return false;
            }

            EnsureProceduralMechanismHandlesCached();
            ResetProceduralBolt(selectedSlotIndex);
            ResetProceduralPump(selectedSlotIndex);
            selectedSlotIndex = zeroBasedIndex;
            for (int index = 0; index < weaponSlots.Length; index++)
            {
                bool shouldBeActive = index == selectedSlotIndex;
                if (weaponSlots[index].activeSelf != shouldBeActive)
                {
                    weaponSlots[index].SetActive(shouldBeActive);
                }
            }

            return true;
        }

        public bool SelectNextSlot()
        {
            return SetSelectedSlot((selectedSlotIndex + 1) % RequiredSlotCount);
        }

        public bool SelectPreviousSlot()
        {
            return SetSelectedSlot(
                (selectedSlotIndex + RequiredSlotCount - 1) % RequiredSlotCount);
        }

        public void SetAiming(bool value)
        {
            aiming = value;
        }

        public void SetScopeOccluded(bool value)
        {
            scopeOccluded = value;
            if (motionRoot != null &&
                motionRoot.gameObject.activeSelf == value)
            {
                motionRoot.gameObject.SetActive(!value);
            }
        }

        public void ApplyDefinition(WeaponDefinition definition)
        {
            if (definition == null)
            {
                return;
            }

            activeRecoilDistanceMeters = definition.RecoilDistanceMeters;
            activeRecoilPitchDegrees = definition.RecoilPitchDegrees;
            activeRecoilReturnMetersPerSecond =
                definition.RecoilReturnMetersPerSecond;
            activeSwayDistanceMeters = definition.SwayDistanceMeters;
            activeSwayRotationDegrees = definition.SwayRotationDegrees;
            activeSwayResponsePerSecond = definition.SwayResponsePerSecond;
            aimTransitionSeconds = definition.AimTransitionSeconds;
            activeUsesProceduralBolt = definition.UsesProceduralBolt;
            activeBoltTravelMeters = definition.BoltTravelMeters;
            activeBoltLiftDegrees = definition.BoltLiftDegrees;
            activeUsesProceduralPump = definition.UsesProceduralPump;
            activePumpTravelMeters = definition.PumpTravelMeters;
        }

        public void SetSwayInput(Vector2 lookInput)
        {
            if (float.IsNaN(lookInput.x) ||
                float.IsNaN(lookInput.y) ||
                float.IsInfinity(lookInput.x) ||
                float.IsInfinity(lookInput.y))
            {
                swayInput = Vector2.zero;
                return;
            }

            swayInput = Vector2.ClampMagnitude(lookInput * 0.025f, 1f);
        }

        public void SetOperationState(WeaponState state, float normalizedProgress)
        {
            operationState = state;
            operationProgress = Mathf.Clamp01(normalizedProgress);
        }

        public void NotifyFire()
        {
            if (!ValidateReferences())
            {
                return;
            }

            recoilOffsetMeters = Mathf.Min(
                activeRecoilDistanceMeters * 2f,
                recoilOffsetMeters + activeRecoilDistanceMeters);
            recoilPitchOffsetDegrees = Mathf.Min(
                activeRecoilPitchDegrees * 2f,
                recoilPitchOffsetDegrees + activeRecoilPitchDegrees);
            firePresentationCount++;
        }

        public void NotifyReload()
        {
            if (!ValidateReferences())
            {
                return;
            }

            reloadRemainingSeconds = reloadPresentationSeconds;
            reloadPresentationCount++;
        }

        public void NotifyReloadInterrupted()
        {
            reloadRemainingSeconds = 0f;
        }

        public void TickPresentation(float unscaledDeltaTimeSeconds)
        {
            if (!ValidateReferences() ||
                float.IsNaN(unscaledDeltaTimeSeconds) ||
                float.IsInfinity(unscaledDeltaTimeSeconds) ||
                unscaledDeltaTimeSeconds <= 0f)
            {
                return;
            }

            float aimRate = 1f / Mathf.Max(0.001f, aimTransitionSeconds);
            aimBlend = Mathf.MoveTowards(
                aimBlend,
                aiming ? 1f : 0f,
                aimRate * unscaledDeltaTimeSeconds);
            recoilOffsetMeters = Mathf.MoveTowards(
                recoilOffsetMeters,
                0f,
                activeRecoilReturnMetersPerSecond * unscaledDeltaTimeSeconds);
            recoilPitchOffsetDegrees = Mathf.MoveTowards(
                recoilPitchOffsetDegrees,
                0f,
                activeRecoilPitchDegrees *
                activeRecoilReturnMetersPerSecond *
                6f *
                unscaledDeltaTimeSeconds);
            smoothedSway = Vector2.Lerp(
                smoothedSway,
                swayInput,
                1f - Mathf.Exp(
                    -activeSwayResponsePerSecond * unscaledDeltaTimeSeconds));
            reloadRemainingSeconds = Mathf.Max(
                0f,
                reloadRemainingSeconds - unscaledDeltaTimeSeconds);
            ApplyPresentation();
        }

        private bool ValidateReferences()
        {
            if (initialized)
            {
                return true;
            }

            if (motionRoot == null ||
                weaponSlots == null ||
                weaponSlots.Length != RequiredSlotCount)
            {
                Debug.LogError(
                    "[ImpactLab] PlayerWeaponViewmodel requires a motion root and exactly four slots.",
                    this);
                return false;
            }

            for (int index = 0; index < weaponSlots.Length; index++)
            {
                if (weaponSlots[index] == null)
                {
                    Debug.LogError(
                        $"[ImpactLab] PlayerWeaponViewmodel slot {index + 1} is unassigned.",
                        this);
                    return false;
                }
            }

            initialized = true;
            return true;
        }

        private void ApplyPresentation()
        {
            Vector3 position = Vector3.Lerp(
                hipLocalPosition,
                aimLocalPosition,
                aimBlend);
            position.z -= recoilOffsetMeters;
            position.x -= smoothedSway.x * activeSwayDistanceMeters;
            position.y -= smoothedSway.y * activeSwayDistanceMeters;

            float reloadProgress =
                operationState == WeaponState.Reloading
                    ? operationProgress
                    : reloadPresentationSeconds > 0f
                        ? 1f - reloadRemainingSeconds / reloadPresentationSeconds
                        : 1f;
            float reloadArc =
                operationState == WeaponState.Reloading ||
                reloadRemainingSeconds > 0f
                    ? Mathf.Sin(Mathf.Clamp01(reloadProgress) * Mathf.PI)
                    : 0f;
            position.y -= reloadArc * 0.08f;

            Vector3 euler = restLocalEulerDegrees;
            euler.x -= recoilPitchOffsetDegrees;
            euler.x -= smoothedSway.y * activeSwayRotationDegrees;
            euler.y += smoothedSway.x * activeSwayRotationDegrees;
            euler.z += reloadArc * 12f;

            if (operationState == WeaponState.Equipping)
            {
                float inverseEquipProgress = 1f - operationProgress;
                position.y -= inverseEquipProgress * 0.16f;
                position.z -= inverseEquipProgress * 0.07f;
                euler.z += inverseEquipProgress * 18f;
            }

            motionRoot.localPosition = position;
            motionRoot.localRotation = Quaternion.Euler(euler);
            ApplyProceduralBolt();
            ApplyProceduralPump();
        }

        private void CacheProceduralMechanismHandles()
        {
            for (int index = 0; index < RequiredSlotCount; index++)
            {
                Transform handle = WeaponDefinition.FindNamedDescendant(
                    weaponSlots[index].transform,
                    "ProceduralBoltHandle");
                if (handle == null)
                {
                    handle = WeaponDefinition.FindNamedDescendant(
                        weaponSlots[index].transform,
                        "ProceduralGrenadeBreechHandle");
                }

                proceduralBoltHandles[index] = handle;
                if (handle != null)
                {
                    boltRestLocalPositions[index] = handle.localPosition;
                    boltRestLocalRotations[index] = handle.localRotation;
                }

                Transform pumpHandle = WeaponDefinition.FindNamedDescendant(
                    weaponSlots[index].transform,
                    "ProceduralPumpHandle");
                proceduralPumpHandles[index] = pumpHandle;
                if (pumpHandle == null)
                {
                    continue;
                }

                pumpRestLocalPositions[index] = pumpHandle.localPosition;
                pumpRestLocalRotations[index] = pumpHandle.localRotation;
            }

            proceduralMechanismHandlesCached = true;
        }

        private void EnsureProceduralMechanismHandlesCached()
        {
            if (!proceduralMechanismHandlesCached)
            {
                CacheProceduralMechanismHandles();
            }
        }

        private void ApplyProceduralBolt()
        {
            Transform handle = CurrentProceduralBoltHandle;
            if (handle == null || !activeUsesProceduralBolt)
            {
                ResetProceduralBolt(selectedSlotIndex);
                return;
            }

            float lift01 = 0f;
            float pull01 = 0f;
            if (operationState == WeaponState.Cooldown)
            {
                float progress = operationProgress;
                if (progress < 0.12f)
                {
                    lift01 = 0f;
                }
                else if (progress < 0.26f)
                {
                    lift01 = Smooth01(Mathf.InverseLerp(0.12f, 0.26f, progress));
                }
                else if (progress < 0.46f)
                {
                    lift01 = 1f;
                    pull01 = Smooth01(Mathf.InverseLerp(0.26f, 0.46f, progress));
                }
                else if (progress < 0.68f)
                {
                    lift01 = 1f;
                    pull01 = 1f - Smooth01(
                        Mathf.InverseLerp(0.46f, 0.68f, progress));
                }
                else if (progress < 0.82f)
                {
                    lift01 = 1f - Smooth01(
                        Mathf.InverseLerp(0.68f, 0.82f, progress));
                }
            }
            else if (operationState == WeaponState.Reloading)
            {
                float progress = operationProgress;
                if (progress < 0.15f)
                {
                    lift01 = Smooth01(progress / 0.15f);
                }
                else if (progress < 0.28f)
                {
                    lift01 = 1f;
                    pull01 = Smooth01(Mathf.InverseLerp(0.15f, 0.28f, progress));
                }
                else if (progress < 0.78f)
                {
                    lift01 = 1f;
                    pull01 = 1f;
                }
                else if (progress < 0.9f)
                {
                    lift01 = 1f;
                    pull01 = 1f - Smooth01(
                        Mathf.InverseLerp(0.78f, 0.9f, progress));
                }
                else
                {
                    lift01 = 1f - Smooth01(
                        Mathf.InverseLerp(0.9f, 1f, progress));
                }
            }

            Vector3 restPosition = boltRestLocalPositions[selectedSlotIndex];
            Quaternion restRotation = boltRestLocalRotations[selectedSlotIndex];
            handle.localPosition =
                restPosition + Vector3.back * (activeBoltTravelMeters * pull01);
            handle.localRotation =
                restRotation *
                Quaternion.AngleAxis(activeBoltLiftDegrees * lift01, Vector3.forward);
        }

        private void ApplyProceduralPump()
        {
            Transform handle = CurrentProceduralPumpHandle;
            if (handle == null || !activeUsesProceduralPump)
            {
                ResetProceduralPump(selectedSlotIndex);
                return;
            }

            float pull01 = 0f;
            if (operationState == WeaponState.Cooldown)
            {
                float progress = operationProgress;
                if (progress < 0.16f)
                {
                    pull01 = 0f;
                }
                else if (progress < 0.46f)
                {
                    pull01 = Smooth01(
                        Mathf.InverseLerp(0.16f, 0.46f, progress));
                }
                else if (progress < 0.58f)
                {
                    pull01 = 1f;
                }
                else if (progress < 0.84f)
                {
                    pull01 = 1f - Smooth01(
                        Mathf.InverseLerp(0.58f, 0.84f, progress));
                }
            }

            Vector3 restPosition = pumpRestLocalPositions[selectedSlotIndex];
            handle.localPosition =
                restPosition + Vector3.back * (activePumpTravelMeters * pull01);
            handle.localRotation = pumpRestLocalRotations[selectedSlotIndex];
        }

        private void ResetProceduralBolt(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= proceduralBoltHandles.Length)
            {
                return;
            }

            Transform handle = proceduralBoltHandles[slotIndex];
            if (handle == null)
            {
                return;
            }

            handle.localPosition = boltRestLocalPositions[slotIndex];
            handle.localRotation = boltRestLocalRotations[slotIndex];
        }

        private void ResetProceduralPump(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= proceduralPumpHandles.Length)
            {
                return;
            }

            Transform handle = proceduralPumpHandles[slotIndex];
            if (handle == null)
            {
                return;
            }

            handle.localPosition = pumpRestLocalPositions[slotIndex];
            handle.localRotation = pumpRestLocalRotations[slotIndex];
        }

        private static float Smooth01(float value)
        {
            value = Mathf.Clamp01(value);
            return value * value * (3f - 2f * value);
        }

        private void OnDisable()
        {
            SetScopeOccluded(false);
            for (int index = 0; index < proceduralBoltHandles.Length; index++)
            {
                ResetProceduralBolt(index);
                ResetProceduralPump(index);
            }
        }

        private void OnValidate()
        {
            aimTransitionSeconds = Mathf.Clamp(aimTransitionSeconds, 0.03f, 1f);
            recoilDistanceMeters = Mathf.Clamp(recoilDistanceMeters, 0f, 0.15f);
            recoilReturnMetersPerSecond = Mathf.Clamp(
                recoilReturnMetersPerSecond,
                0.05f,
                2f);
            reloadPresentationSeconds = Mathf.Clamp(
                reloadPresentationSeconds,
                0.1f,
                3f);
        }
    }
}
