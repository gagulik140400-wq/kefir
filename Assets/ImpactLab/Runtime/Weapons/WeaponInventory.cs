using System;
using ImpactLab.Player;
using UnityEngine;

namespace ImpactLab.Weapons
{
    [AddComponentMenu("Impact Lab/Weapons/Weapon Inventory")]
    [DefaultExecutionOrder(-95)]
    [DisallowMultipleComponent]
    public sealed class WeaponInventory : MonoBehaviour
    {
        public const int RequiredWeaponCount = PlayerWeaponViewmodel.RequiredSlotCount;
        private const int MaximumAdvanceTransitionsPerTick = 256;

        [SerializeField]
        [Tooltip("Exactly four data-driven definitions ordered as keyboard slots 1 through 4.")]
        private WeaponDefinition[] weaponDefinitions =
            new WeaponDefinition[RequiredWeaponCount];

        [SerializeField]
        [Tooltip("Existing render-only four-slot presentation. Inventory toggles these instances; it never instantiates a weapon while firing.")]
        private PlayerWeaponViewmodel weaponViewmodel;

        private RuntimeSlot[] runtimeSlots;
        private int selectedSlotIndex = -1;
        private bool initialized;

        public event Action<WeaponSelectionEvent> SelectionChanged;
        public event Action<WeaponAmmoEvent> AmmoChanged;
        public event Action<WeaponStateEvent> StateChanged;

        public bool IsInitialized => initialized;
        public int SelectedSlotIndex => selectedSlotIndex;
        public int SelectedSlotNumber => selectedSlotIndex + 1;
        public PlayerWeaponViewmodel WeaponViewmodel => weaponViewmodel;
        public WeaponDefinition CurrentDefinition =>
            IsValidRuntimeSlot(selectedSlotIndex)
                ? runtimeSlots[selectedSlotIndex].Definition
                : null;
        public AmmoSnapshot CurrentAmmunition =>
            IsValidRuntimeSlot(selectedSlotIndex)
                ? runtimeSlots[selectedSlotIndex].Ammunition.Snapshot
                : default;
        public WeaponState CurrentState =>
            IsValidRuntimeSlot(selectedSlotIndex)
                ? runtimeSlots[selectedSlotIndex].StateMachine.State
                : WeaponState.Unequipped;
        public Transform CurrentMuzzle =>
            IsValidRuntimeSlot(selectedSlotIndex)
                ? runtimeSlots[selectedSlotIndex].Muzzle
                : null;
        public Transform CurrentAimReference =>
            IsValidRuntimeSlot(selectedSlotIndex)
                ? runtimeSlots[selectedSlotIndex].AimReference
                : null;
        public Transform CurrentMuzzleFlashAnchor =>
            IsValidRuntimeSlot(selectedSlotIndex)
                ? runtimeSlots[selectedSlotIndex].MuzzleFlashAnchor
                : null;
        public Transform CurrentShellEject =>
            IsValidRuntimeSlot(selectedSlotIndex)
                ? runtimeSlots[selectedSlotIndex].ShellEject
                : null;

        public bool Initialize(double nowSeconds)
        {
            if (initialized)
            {
                return true;
            }

            if (!IsFiniteTime(nowSeconds) ||
                weaponViewmodel == null ||
                weaponDefinitions == null ||
                weaponDefinitions.Length != RequiredWeaponCount)
            {
                Debug.LogError(
                    "[ImpactLab] WeaponInventory requires a viewmodel and exactly four definitions.",
                    this);
                return false;
            }

            runtimeSlots = new RuntimeSlot[RequiredWeaponCount];
            for (int index = 0; index < RequiredWeaponCount; index++)
            {
                WeaponDefinition definition = weaponDefinitions[index];
                string error = definition == null
                    ? "Definition is null."
                    : null;
                if (definition == null || !definition.TryValidate(out error))
                {
                    Debug.LogError(
                        "[ImpactLab] Invalid weapon definition in slot " +
                        (index + 1) + ": " + error,
                        this);
                    runtimeSlots = null;
                    return false;
                }

                for (int previous = 0; previous < index; previous++)
                {
                    if (weaponDefinitions[previous].StableId == definition.StableId)
                    {
                        Debug.LogError(
                            "[ImpactLab] Weapon stable IDs must be unique: " +
                            definition.StableId + ".",
                            this);
                        runtimeSlots = null;
                        return false;
                    }
                }

                GameObject slotRoot = weaponViewmodel.GetSlotRoot(index);
                if (slotRoot == null ||
                    !string.Equals(
                        slotRoot.name,
                        definition.ViewmodelPrefab.name,
                        StringComparison.Ordinal))
                {
                    Debug.LogError(
                        "[ImpactLab] Weapon slot " + (index + 1) +
                        " does not match its definition viewmodel prefab.",
                        this);
                    runtimeSlots = null;
                    return false;
                }

                Transform muzzle =
                    WeaponDefinition.FindNamedDescendant(slotRoot.transform, "Muzzle");
                Transform aimReference =
                    WeaponDefinition.FindNamedDescendant(
                        slotRoot.transform,
                        "AimReference");
                Transform muzzleFlashAnchor =
                    WeaponDefinition.FindNamedDescendant(
                        slotRoot.transform,
                        "MuzzleFlashAnchor");
                Transform shellEject =
                    WeaponDefinition.FindNamedDescendant(
                        slotRoot.transform,
                        "ShellEject");
                if (muzzle == null || aimReference == null)
                {
                    Debug.LogError(
                        "[ImpactLab] Weapon slot " + (index + 1) +
                        " is missing Muzzle or AimReference.",
                        this);
                    runtimeSlots = null;
                    return false;
                }

                if ((definition.MuzzleVfxPrefab != null &&
                     muzzleFlashAnchor == null) ||
                    (definition.ShellEjectionPrefab != null &&
                     shellEject == null))
                {
                    Debug.LogError(
                        "[ImpactLab] Weapon slot " + (index + 1) +
                        " is missing a configured feedback socket.",
                        this);
                    runtimeSlots = null;
                    return false;
                }

                runtimeSlots[index] = new RuntimeSlot(
                    definition,
                    new AmmoState(
                        definition.MagazineCapacity,
                        definition.MagazineCapacity,
                        definition.ReserveRounds),
                    new WeaponStateMachine(),
                    muzzle,
                    aimReference,
                    muzzleFlashAnchor,
                    shellEject);
            }

            selectedSlotIndex = 0;
            if (!weaponViewmodel.SetSelectedSlot(selectedSlotIndex))
            {
                runtimeSlots = null;
                selectedSlotIndex = -1;
                return false;
            }

            weaponViewmodel.ApplyDefinition(runtimeSlots[0].Definition);
            initialized = true;
            if (runtimeSlots[0].StateMachine.TryBeginEquip(
                    nowSeconds,
                    runtimeSlots[0].Definition.EquipDurationSeconds,
                    out WeaponStateTransition equipTransition))
            {
                PublishState(0, in equipTransition);
            }

            return true;
        }

        public WeaponDefinition GetDefinition(int zeroBasedIndex)
        {
            return IsValidRuntimeSlot(zeroBasedIndex)
                ? runtimeSlots[zeroBasedIndex].Definition
                : null;
        }

        public WeaponDefinition GetConfiguredDefinition(int zeroBasedIndex)
        {
            return weaponDefinitions != null &&
                   zeroBasedIndex >= 0 &&
                   zeroBasedIndex < weaponDefinitions.Length
                ? weaponDefinitions[zeroBasedIndex]
                : null;
        }

        public AmmoSnapshot GetAmmunition(int zeroBasedIndex)
        {
            return IsValidRuntimeSlot(zeroBasedIndex)
                ? runtimeSlots[zeroBasedIndex].Ammunition.Snapshot
                : default;
        }

        public WeaponState GetState(int zeroBasedIndex)
        {
            return IsValidRuntimeSlot(zeroBasedIndex)
                ? runtimeSlots[zeroBasedIndex].StateMachine.State
                : WeaponState.Unequipped;
        }

        public float GetCurrentStateProgress(double nowSeconds)
        {
            return IsValidRuntimeSlot(selectedSlotIndex)
                ? runtimeSlots[selectedSlotIndex]
                    .StateMachine
                    .GetNormalizedProgress(nowSeconds)
                : 0f;
        }

        public bool TrySelectSlot(int zeroBasedIndex, double nowSeconds)
        {
            if (!initialized ||
                !IsFiniteTime(nowSeconds) ||
                !IsValidRuntimeSlot(zeroBasedIndex))
            {
                return false;
            }

            if (zeroBasedIndex == selectedSlotIndex)
            {
                return true;
            }

            int previousIndex = selectedSlotIndex;
            ref RuntimeSlot previous = ref runtimeSlots[previousIndex];
            if (previous.StateMachine.Unequip(
                    nowSeconds,
                    out WeaponStateTransition unequipTransition))
            {
                PublishState(previousIndex, in unequipTransition);
            }

            selectedSlotIndex = zeroBasedIndex;
            if (!weaponViewmodel.SetSelectedSlot(selectedSlotIndex))
            {
                selectedSlotIndex = previousIndex;
                return false;
            }

            ref RuntimeSlot current = ref runtimeSlots[selectedSlotIndex];
            weaponViewmodel.ApplyDefinition(current.Definition);
            if (!current.StateMachine.TryBeginEquip(
                    nowSeconds,
                    current.Definition.EquipDurationSeconds,
                    out WeaponStateTransition equipTransition))
            {
                return false;
            }

            PublishState(selectedSlotIndex, in equipTransition);
            SelectionChanged?.Invoke(new WeaponSelectionEvent(
                previousIndex,
                selectedSlotIndex,
                current.Definition.StableId,
                current.Definition.DisplayName));
            return true;
        }

        public bool SelectNext(double nowSeconds)
        {
            if (!initialized)
            {
                return false;
            }

            return TrySelectSlot(
                (selectedSlotIndex + 1) % RequiredWeaponCount,
                nowSeconds);
        }

        public bool SelectPrevious(double nowSeconds)
        {
            if (!initialized)
            {
                return false;
            }

            return TrySelectSlot(
                (selectedSlotIndex + RequiredWeaponCount - 1) %
                RequiredWeaponCount,
                nowSeconds);
        }

        public bool TryBeginFire(
            double nowSeconds,
            out WeaponStateTransition transition)
        {
            transition = default;
            if (!IsValidRuntimeSlot(selectedSlotIndex))
            {
                return false;
            }

            ref RuntimeSlot slot = ref runtimeSlots[selectedSlotIndex];
            if (slot.StateMachine.State == WeaponState.Reloading)
            {
                if (slot.Definition.ReloadMode != WeaponReloadMode.PerShell ||
                    !slot.Ammunition.CanFire ||
                    !slot.StateMachine.TryInterruptReload(
                        nowSeconds,
                        out WeaponStateTransition interruptTransition))
                {
                    return false;
                }

                PublishState(selectedSlotIndex, in interruptTransition);
            }

            if (!slot.Ammunition.CanFire ||
                !slot.StateMachine.TryBeginFire(
                    nowSeconds,
                    slot.Definition.ShotIntervalSeconds,
                    out transition))
            {
                return false;
            }

            return true;
        }

        public bool CommitFire(
            double nowSeconds,
            in WeaponStateTransition beginTransition,
            out WeaponStateTransition commitTransition)
        {
            commitTransition = default;
            if (!beginTransition.IsValid ||
                !IsValidRuntimeSlot(selectedSlotIndex))
            {
                return false;
            }

            int fireSlotIndex = selectedSlotIndex;
            ref RuntimeSlot slot = ref runtimeSlots[fireSlotIndex];
            if (!slot.Ammunition.TryConsumeRound() ||
                !slot.StateMachine.CompleteFire(
                    nowSeconds,
                    out commitTransition))
            {
                return false;
            }

            PublishState(fireSlotIndex, in beginTransition);
            PublishAmmo(fireSlotIndex);
            PublishState(fireSlotIndex, in commitTransition);
            return true;
        }

        public bool CompleteFailedFire(
            double nowSeconds,
            in WeaponStateTransition beginTransition)
        {
            if (!beginTransition.IsValid ||
                !IsValidRuntimeSlot(selectedSlotIndex))
            {
                return false;
            }

            int fireSlotIndex = selectedSlotIndex;
            ref RuntimeSlot slot = ref runtimeSlots[fireSlotIndex];
            if (!slot.StateMachine.CompleteFire(
                    nowSeconds,
                    out WeaponStateTransition commitTransition))
            {
                return false;
            }

            PublishState(fireSlotIndex, in beginTransition);
            PublishState(fireSlotIndex, in commitTransition);
            return true;
        }

        public bool TryBeginReload(double nowSeconds)
        {
            if (!IsValidRuntimeSlot(selectedSlotIndex))
            {
                return false;
            }

            ref RuntimeSlot slot = ref runtimeSlots[selectedSlotIndex];
            if (!slot.Ammunition.CanReload ||
                !slot.StateMachine.TryBeginReload(
                    nowSeconds,
                    slot.Definition.ReloadDurationSeconds,
                    out WeaponStateTransition transition))
            {
                return false;
            }

            PublishState(selectedSlotIndex, in transition);
            weaponViewmodel.NotifyReload();
            return true;
        }

        public bool AdvanceCurrent(double nowSeconds)
        {
            if (!IsValidRuntimeSlot(selectedSlotIndex))
            {
                return false;
            }

            ref RuntimeSlot slot = ref runtimeSlots[selectedSlotIndex];
            bool advanced = false;
            for (int transitionIndex = 0;
                 transitionIndex < MaximumAdvanceTransitionsPerTick;
                 transitionIndex++)
            {
                if (!slot.StateMachine.TryAdvance(
                        nowSeconds,
                        out WeaponStateTransition transition,
                        out bool reloadCompleted))
                {
                    break;
                }

                advanced = true;
                if (reloadCompleted)
                {
                    if (slot.Definition.ReloadMode == WeaponReloadMode.PerShell)
                    {
                        slot.Ammunition.CompleteReload(1);
                    }
                    else
                    {
                        slot.Ammunition.CompleteReload();
                    }

                    PublishAmmo(selectedSlotIndex);
                }

                PublishState(selectedSlotIndex, in transition);
                if (!reloadCompleted ||
                    slot.Definition.ReloadMode != WeaponReloadMode.PerShell ||
                    !slot.Ammunition.CanReload ||
                    !slot.StateMachine.TryBeginReload(
                        transition.AtSimulationSeconds,
                        slot.Definition.ReloadDurationSeconds,
                        out WeaponStateTransition continuation))
                {
                    break;
                }

                PublishState(selectedSlotIndex, in continuation);
                // Past cycles are caught up without replaying presentation/audio in one frame.
                // Only the cycle that remains active at nowSeconds gets a fresh reload arc.
                if (slot.StateMachine.StateDeadlineSeconds > nowSeconds)
                {
                    weaponViewmodel.NotifyReload();
                }
            }

            return advanced;
        }

        internal void ConfigureForTests(
            WeaponDefinition[] definitions,
            PlayerWeaponViewmodel viewmodel)
        {
            weaponDefinitions = definitions;
            weaponViewmodel = viewmodel;
            runtimeSlots = null;
            selectedSlotIndex = -1;
            initialized = false;
        }

        private bool IsValidRuntimeSlot(int index)
        {
            return initialized &&
                   runtimeSlots != null &&
                   index >= 0 &&
                   index < runtimeSlots.Length;
        }

        private void PublishAmmo(int slotIndex)
        {
            ref RuntimeSlot slot = ref runtimeSlots[slotIndex];
            AmmoSnapshot snapshot = slot.Ammunition.Snapshot;
            AmmoChanged?.Invoke(new WeaponAmmoEvent(
                slotIndex,
                slot.Definition.StableId,
                in snapshot));
        }

        private void PublishState(
            int slotIndex,
            in WeaponStateTransition transition)
        {
            if (transition.Previous == WeaponState.Reloading &&
                transition.Cause == WeaponTransitionCause.ReloadInterrupted)
            {
                weaponViewmodel.NotifyReloadInterrupted();
            }

            ref RuntimeSlot slot = ref runtimeSlots[slotIndex];
            StateChanged?.Invoke(new WeaponStateEvent(
                slotIndex,
                slot.Definition.StableId,
                in transition));
        }

        private static bool IsFiniteTime(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0d;
        }

        private struct RuntimeSlot
        {
            public RuntimeSlot(
                WeaponDefinition definition,
                AmmoState ammunition,
                WeaponStateMachine stateMachine,
                Transform muzzle,
                Transform aimReference,
                Transform muzzleFlashAnchor,
                Transform shellEject)
            {
                Definition = definition;
                Ammunition = ammunition;
                StateMachine = stateMachine;
                Muzzle = muzzle;
                AimReference = aimReference;
                MuzzleFlashAnchor = muzzleFlashAnchor;
                ShellEject = shellEject;
            }

            public WeaponDefinition Definition;
            public AmmoState Ammunition;
            public WeaponStateMachine StateMachine;
            public Transform Muzzle;
            public Transform AimReference;
            public Transform MuzzleFlashAnchor;
            public Transform ShellEject;
        }
    }
}
