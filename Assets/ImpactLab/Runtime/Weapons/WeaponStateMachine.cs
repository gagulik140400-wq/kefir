using System;

namespace ImpactLab.Weapons
{
    /// <summary>
    /// Pure clock-driven weapon state machine. No transition depends on Animator or render frames.
    /// </summary>
    public sealed class WeaponStateMachine
    {
        private double stateStartedAtSeconds;
        private double stateDeadlineSeconds;
        private double cooldownDeadlineSeconds;

        public WeaponState State { get; private set; } = WeaponState.Unequipped;
        public double StateStartedAtSeconds => stateStartedAtSeconds;
        public double StateDeadlineSeconds => stateDeadlineSeconds;

        public bool TryBeginEquip(
            double nowSeconds,
            double durationSeconds,
            out WeaponStateTransition transition)
        {
            if (State != WeaponState.Unequipped ||
                !IsValidTime(nowSeconds) ||
                !IsValidDuration(durationSeconds))
            {
                transition = default;
                return false;
            }

            return ChangeState(
                WeaponState.Equipping,
                WeaponTransitionCause.EquipRequested,
                nowSeconds,
                nowSeconds + durationSeconds,
                out transition);
        }

        public bool TryBeginFire(
            double nowSeconds,
            double shotIntervalSeconds,
            out WeaponStateTransition transition)
        {
            if (State != WeaponState.Idle ||
                !IsValidTime(nowSeconds) ||
                !IsValidDuration(shotIntervalSeconds))
            {
                transition = default;
                return false;
            }

            cooldownDeadlineSeconds = nowSeconds + shotIntervalSeconds;
            return ChangeState(
                WeaponState.Firing,
                WeaponTransitionCause.FireStarted,
                nowSeconds,
                nowSeconds,
                out transition);
        }

        public bool CompleteFire(
            double nowSeconds,
            out WeaponStateTransition transition)
        {
            if (State != WeaponState.Firing || !IsValidTime(nowSeconds))
            {
                transition = default;
                return false;
            }

            return ChangeState(
                WeaponState.Cooldown,
                WeaponTransitionCause.FireCommitted,
                nowSeconds,
                cooldownDeadlineSeconds,
                out transition);
        }

        public bool TryBeginReload(
            double nowSeconds,
            double durationSeconds,
            out WeaponStateTransition transition)
        {
            if (State != WeaponState.Idle ||
                !IsValidTime(nowSeconds) ||
                !IsValidDuration(durationSeconds))
            {
                transition = default;
                return false;
            }

            return ChangeState(
                WeaponState.Reloading,
                WeaponTransitionCause.ReloadStarted,
                nowSeconds,
                nowSeconds + durationSeconds,
                out transition);
        }

        public bool TryInterruptReload(
            double nowSeconds,
            out WeaponStateTransition transition)
        {
            if (State != WeaponState.Reloading || !IsValidTime(nowSeconds))
            {
                transition = default;
                return false;
            }

            return ChangeState(
                WeaponState.Idle,
                WeaponTransitionCause.ReloadInterrupted,
                nowSeconds,
                nowSeconds,
                out transition);
        }

        public bool TryAdvance(
            double nowSeconds,
            out WeaponStateTransition transition,
            out bool reloadCompleted)
        {
            transition = default;
            reloadCompleted = false;
            if (!IsValidTime(nowSeconds))
            {
                return false;
            }

            switch (State)
            {
                case WeaponState.Equipping when nowSeconds >= stateDeadlineSeconds:
                    return ChangeState(
                        WeaponState.Idle,
                        WeaponTransitionCause.EquipCompleted,
                        stateDeadlineSeconds,
                        stateDeadlineSeconds,
                        out transition);
                case WeaponState.Cooldown when nowSeconds >= stateDeadlineSeconds:
                    return ChangeState(
                        WeaponState.Idle,
                        WeaponTransitionCause.CooldownCompleted,
                        stateDeadlineSeconds,
                        stateDeadlineSeconds,
                        out transition);
                case WeaponState.Reloading when nowSeconds >= stateDeadlineSeconds:
                    reloadCompleted = true;
                    return ChangeState(
                        WeaponState.Idle,
                        WeaponTransitionCause.ReloadCompleted,
                        stateDeadlineSeconds,
                        stateDeadlineSeconds,
                        out transition);
                default:
                    return false;
            }
        }

        public bool Unequip(
            double nowSeconds,
            out WeaponStateTransition transition)
        {
            if (State == WeaponState.Unequipped || !IsValidTime(nowSeconds))
            {
                transition = default;
                return false;
            }

            cooldownDeadlineSeconds = 0d;
            return ChangeState(
                WeaponState.Unequipped,
                WeaponTransitionCause.Unequipped,
                nowSeconds,
                nowSeconds,
                out transition);
        }

        public float GetNormalizedProgress(double nowSeconds)
        {
            if (!IsValidTime(nowSeconds))
            {
                return 0f;
            }

            double duration = stateDeadlineSeconds - stateStartedAtSeconds;
            if (duration <= 0d)
            {
                return State == WeaponState.Firing ? 0f : 1f;
            }

            return (float)Math.Max(
                0d,
                Math.Min(1d, (nowSeconds - stateStartedAtSeconds) / duration));
        }

        private bool ChangeState(
            WeaponState next,
            WeaponTransitionCause cause,
            double nowSeconds,
            double deadlineSeconds,
            out WeaponStateTransition transition)
        {
            WeaponState previous = State;
            State = next;
            stateStartedAtSeconds = nowSeconds;
            stateDeadlineSeconds = deadlineSeconds;
            transition = new WeaponStateTransition(
                previous,
                next,
                cause,
                nowSeconds);
            return true;
        }

        private static bool IsValidDuration(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0d;
        }

        private static bool IsValidTime(double value)
        {
            return IsValidDuration(value);
        }
    }
}
