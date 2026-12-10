using System;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Crouch while running to slide. Momentum is kept, friction slowly bleeds speed on flat
    /// ground, and gravity along a downhill slope speeds you up. Jumping out of a slide keeps the
    /// horizontal momentum (handled by <see cref="PlayerMotor"/>'s jump).
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public class SlideModule : MonoBehaviour
    {
        public enum EndReason { TooSlow, Released, LeftGround, Jumped, Cancelled }

        public bool IsActive { get; private set; }
        public float ActiveTime => IsActive ? Time.time - _startTime : 0f;
        /// <summary>Normalised slide speed (0..1) for the arm drag / camera effects.</summary>
        public float Intensity { get; private set; }

        public event Action Started;
        public event Action<EndReason> Ended;

        PlayerMotor _motor;
        MovementSettings S => _motor.settings;
        float _startTime;
        float _lastBoostTime = float.NegativeInfinity;
        bool _requireRelease;

        void Awake() => _motor = GetComponent<PlayerMotor>();

        /// <summary>Called by the motor while grounded and not in another move.</summary>
        public bool TryBegin()
        {
            var input = _motor.Input;
            bool held = input.CrouchHeld;
            if (!held) _requireRelease = false;
            // A tap just before landing counts too (buffered like jump).
            if (!held && !input.CrouchPressedWithin(S.slideInputBuffer)) return false;
            if (_requireRelease || !_motor.IsGrounded) return false;

            Vector3 flat = new Vector3(_motor.Velocity.x, 0f, _motor.Velocity.z);
            if (flat.magnitude < S.slideMinStartSpeed) return false;

            IsActive = true;
            _startTime = Time.time;
            _motor.ForceCrouch(true);

            // Start boost, rate-limited so tapping crouch can't farm speed.
            if (Time.time - _lastBoostTime > S.slideBoostCooldown)
            {
                _lastBoostTime = Time.time;
                flat += flat.normalized * S.slideStartBoost;
                _motor.Velocity.x = flat.x;
                _motor.Velocity.z = flat.z;
            }

            Started?.Invoke();
            return true;
        }

        public void Tick(float dt)
        {
            if (!_motor.IsGrounded)
            {
                // Slid off an edge: become airborne with full momentum.
                End(EndReason.LeftGround);
                return;
            }

            Vector3 n = _motor.GroundNormal;
            Vector3 v = Vector3.ProjectOnPlane(_motor.Velocity, n);

            // Gravity along the slope (zero on flat ground, positive downhill, negative uphill).
            Vector3 slopeGravity = Vector3.ProjectOnPlane(Vector3.down * _motor.Gravity, n) * S.slideSlopeAcceleration;
            v += slopeGravity * dt;

            // Friction only ever removes speed.
            float speed = Mathf.Max(0f, v.magnitude - S.slideFriction * dt);
            Vector3 dir = v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.ProjectOnPlane(_motor.FlatForward, n).normalized;

            // Limited steering toward the input direction.
            Vector3 wish = Vector3.ProjectOnPlane(_motor.WishDirection, n);
            if (wish.sqrMagnitude > 1e-4f)
            {
                float steerRate = S.runSpeed / Mathf.Max(0.01f, S.accelerationTime) * S.slideSteering;
                Vector3 steered = Vector3.MoveTowards(dir * speed, wish.normalized * speed, steerRate * dt);
                if (steered.sqrMagnitude > 1e-6f) dir = steered.normalized;
            }

            speed = Mathf.Min(speed, S.slideMaxSpeed);
            _motor.Velocity = dir * speed;
            Intensity = Mathf.InverseLerp(S.slideEndSpeed, S.sprintSpeed + 4f, speed);

            if (speed < S.slideEndSpeed)
            {
                End(EndReason.TooSlow);
                _requireRelease = true; // keep crouch-walking instead of re-triggering
            }
            else if (!_motor.Input.CrouchHeld && Time.time - _startTime >= S.slideMinDuration && _motor.CanStandUp())
            {
                End(EndReason.Released);
            }
        }

        public void End(EndReason reason)
        {
            if (!IsActive) return;
            IsActive = false;
            Intensity = 0f;
            Ended?.Invoke(reason);
        }

        public void Cancel()
        {
            End(EndReason.Cancelled);
            _requireRelease = false;
        }
    }
}
