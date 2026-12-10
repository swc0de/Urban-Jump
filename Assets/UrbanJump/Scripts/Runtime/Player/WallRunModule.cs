using System;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Wall-running and head-on wall kick-offs, on colliders in the "Wallrunnable" layer.
    ///
    /// Wall-run: starts automatically when airborne, pressing forward, moving fast enough and
    /// alongside a wall at a shallow view angle. Gravity starts gentle and ramps up over the run
    /// (see MovementSettings.wallRunGravity). Jump launches you away from the wall and up.
    /// The same wall can't be re-grabbed for a short cooldown; an opposite wall can, so wall-runs chain.
    ///
    /// Wall kick: when airborne and you press jump facing a wall head-on, you get one kick-off
    /// per airtime.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public class WallRunModule : MonoBehaviour
    {
        public enum EndReason { Jumped, Timeout, LostWall, Grounded, Released, Detached, Blocked, TooSlow, Cancelled }

        public bool IsActive { get; private set; }
        /// <summary>+1 = wall on the right, -1 = wall on the left.</summary>
        public int Side { get; private set; }
        public Vector3 WallNormal { get; private set; }
        /// <summary>Direction of travel along the wall.</summary>
        public Vector3 WallTangent { get; private set; }
        /// <summary>Latest contact point on the wall at chest height.</summary>
        public Vector3 WallPoint { get; private set; }
        public float Elapsed { get; private set; }
        public float Remaining01 => IsActive ? 1f - Mathf.Clamp01(Elapsed / S.wallRunMaxDuration) : 0f;
        /// <summary>True on the physics tick in which we jumped off a wall.</summary>
        public bool JumpedThisTick { get; private set; }
        public bool KickUsed { get; private set; }

        public event Action<int> Started;
        public event Action<EndReason> Ended;
        /// <summary>Raised on a head-on wall kick, with the wall point and normal.</summary>
        public event Action<Vector3, Vector3> Kicked;

        PlayerMotor _motor;
        MovementSettings S => _motor.settings;

        Collider _wallCollider;
        float _lostTimer;
        float _startTime;
        static readonly float[] ProbeHeights = { ChestHeight, WaistHeight };
        float _noForwardTimer;

        // Same-wall cooldown bookkeeping.
        Collider _lastWall;
        Vector3 _lastWallNormal;
        float _lastWallEndTime = float.NegativeInfinity;

        const float ChestHeight = 1.15f;
        const float WaistHeight = 0.6f;

        void Awake() => _motor = GetComponent<PlayerMotor>();

        void FixedUpdate()
        {
            // Reset per-airtime flags once grounded. (Runs after the motor thanks to execution order.)
            if (_motor.IsGrounded) KickUsed = false;
        }

        // ================================================================== Wall-run

        public bool TryBegin()
        {
            JumpedThisTick = false;
            if (IsActive || _motor.IsGrounded) return false;
            if (_motor.Input.Move.y < 0.2f) return false;

            Vector3 flatVel = new Vector3(_motor.Velocity.x, 0f, _motor.Velocity.z);
            if (flatVel.magnitude < S.wallRunMinSpeed * 0.8f) return false;

            // Must be high enough off the ground (no wall-running along a wall while basically walking).
            if (Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, S.wallRunMinHeight, GameLayers.SolidMask, QueryTriggerInteraction.Ignore))
                return false;

            if (!FindSideWall(out RaycastHit hit, out int side)) return false;

            Vector3 n = Flat(hit.normal);
            Vector3 view = _motor.FlatForward;

            // Shallow-angle check: the view must be close to parallel with the wall.
            // |dot(view, n)| <= cos(minAngle) means the view is within (90 - minAngle) degrees of the wall's plane.
            if (Mathf.Abs(Vector3.Dot(view, n)) > Mathf.Cos(S.wallRunMinViewAngle * Mathf.Deg2Rad)) return false;

            Vector3 tangent = Vector3.Cross(n, Vector3.up).normalized;
            if (Vector3.Dot(tangent, view) < 0f) tangent = -tangent;

            float along = Vector3.Dot(flatVel, tangent);
            if (along < S.wallRunMinSpeed * 0.7f) return false;

            // Same-wall cooldown (opposite walls are fine, which is what makes chaining work).
            if (hit.collider == _lastWall && Vector3.Dot(n, _lastWallNormal) > 0.9f && Time.time - _lastWallEndTime < S.sameWallCooldown)
                return false;

            // ---- Begin
            IsActive = true;
            Side = side;
            WallNormal = n;
            WallTangent = tangent;
            WallPoint = hit.point;
            _wallCollider = hit.collider;
            Elapsed = 0f;
            _startTime = Time.time;
            _lostTimer = 0f;
            _noForwardTimer = 0f;
            KickUsed = false;

            Vector3 v = tangent * Mathf.Max(along, S.wallRunMinSpeed);
            v.y = Mathf.Clamp(_motor.Velocity.y, S.wallRunEntryVerticalSpeed.x, S.wallRunEntryVerticalSpeed.y);
            _motor.Velocity = v;

            Started?.Invoke(side);
            return true;
        }

        public void Tick(float dt)
        {
            JumpedThisTick = false;
            Elapsed += dt;
            var input = _motor.Input;

            // ---- Jump off (only presses made during the run, so a stray early press can't bounce you off instantly)
            if (input.LastJumpPressTime >= _startTime - 0.05f && input.ConsumeJump(S.jumpBufferTime))
            {
                JumpOff();
                return;
            }

            // ---- End conditions
            if (_motor.IsGrounded) { End(EndReason.Grounded); return; }
            if (Elapsed >= S.wallRunMaxDuration) { End(EndReason.Timeout); return; }
            if (input.CrouchPressedWithin(0.05f)) { Detach(); return; }

            // Releasing forward for a moment, or steering hard away from the wall, lets go.
            _noForwardTimer = input.Move.y > 0.1f ? 0f : _noForwardTimer + dt;
            if (_noForwardTimer > 0.12f) { End(EndReason.Released); return; }
            if (Vector3.Dot(_motor.WishDirection, WallNormal) > 0.6f) { Detach(); return; }

            // Something solid ahead along the wall.
            if (Physics.Raycast(transform.position + Vector3.up * ChestHeight, WallTangent, S.radius + 0.25f, GameLayers.SolidMask, QueryTriggerInteraction.Ignore))
            {
                End(EndReason.Blocked);
                return;
            }

            // ---- Re-acquire the wall (follows gently curved walls)
            Vector3 origin = transform.position + Vector3.up * ChestHeight;
            if (Physics.Raycast(origin, -WallNormal, out RaycastHit hit, S.radius + S.wallRunReach + 0.25f, GameLayers.WallrunMask, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.normal.y) < 0.3f && Vector3.Angle(Flat(hit.normal), WallNormal) < 40f)
            {
                _lostTimer = 0f;
                WallNormal = Flat(hit.normal);
                Vector3 t = Vector3.Cross(WallNormal, Vector3.up).normalized;
                WallTangent = Vector3.Dot(t, WallTangent) >= 0f ? t : -t;
                WallPoint = hit.point;
                _wallCollider = hit.collider;
            }
            else
            {
                _lostTimer += dt;
                if (_lostTimer > 0.08f) { End(EndReason.LostWall); return; }
            }

            // ---- Velocity: keep momentum along the wall, top up to wall-run speed, gentle ramping gravity.
            Vector3 vel = _motor.Velocity;
            float along = Vector3.Dot(new Vector3(vel.x, 0f, vel.z), WallTangent);
            if (along < S.wallRunSpeed) along = Mathf.MoveTowards(along, S.wallRunSpeed, 8f * dt);
            if (along < S.wallRunMinSpeed * 0.6f) { End(EndReason.TooSlow); return; }

            float g = S.wallRunGravity.Evaluate(Mathf.Clamp01(Elapsed / S.wallRunMaxDuration));
            float vy = Mathf.Max(vel.y - g * dt, -S.maxFallSpeed);

            const float stickSpeed = 1.5f; // small push into the wall keeps contact; the collision cancels it
            _motor.Velocity = WallTangent * along - WallNormal * stickSpeed + Vector3.up * vy;
            _motor.UpdateSprint(dt, along);
        }

        void JumpOff()
        {
            Vector3 vel = _motor.Velocity;
            float along = Mathf.Max(0f, Vector3.Dot(new Vector3(vel.x, 0f, vel.z), WallTangent));
            Vector3 horizontal = WallTangent * along + WallNormal * S.wallJumpAwaySpeed;

            // Let the view steer the launch a bit, but always push away from the wall.
            Vector3 view = _motor.FlatForward;
            if (Vector3.Dot(view, WallNormal) > -0.2f)
            {
                Vector3 toward = view * horizontal.magnitude;
                horizontal = Vector3.Lerp(horizontal, toward, S.wallJumpViewInfluence);
                float away = Vector3.Dot(horizontal, WallNormal);
                if (away < S.wallJumpAwaySpeed * 0.6f)
                    horizontal += WallNormal * (S.wallJumpAwaySpeed * 0.6f - away);
            }

            _motor.Velocity = horizontal + Vector3.up * S.wallJumpUpSpeed;
            End(EndReason.Jumped);
            JumpedThisTick = true;
            _motor.NotifyJump(JumpKind.WallRun);
        }

        void Detach()
        {
            _motor.Velocity += WallNormal * 2f;
            End(EndReason.Detached);
        }

        void End(EndReason reason)
        {
            if (!IsActive) return;
            IsActive = false;
            _lastWall = _wallCollider;
            _lastWallNormal = WallNormal;
            _lastWallEndTime = Time.time;
            Ended?.Invoke(reason);
        }

        public void Cancel()
        {
            End(EndReason.Cancelled);
            _lastWall = null;
            KickUsed = false;
        }

        // ================================================================== Wall kick

        /// <summary>Head-on kick-off: airborne + jump pressed + facing a wall. Once per airtime.</summary>
        public bool TryWallKick()
        {
            JumpedThisTick = false;
            if (KickUsed || _motor.IsGrounded || IsActive) return false;
            if (!_motor.Input.JumpBuffered(S.jumpBufferTime)) return false;
            if (_motor.CoyoteAvailable) return false; // a normal jump is still allowed; prefer it

            Vector3 view = _motor.FlatForward;
            Vector3 origin = transform.position + Vector3.up * ChestHeight;
            if (!Physics.SphereCast(origin, 0.2f, view, out RaycastHit hit, S.radius + 0.45f, GameLayers.WallrunMask | GameLayers.MantleMask, QueryTriggerInteraction.Ignore))
                return false;
            if (Mathf.Abs(hit.normal.y) > 0.3f) return false;

            Vector3 n = Flat(hit.normal);
            if (Vector3.Angle(view, -n) > S.wallKickMaxAngle) return false;

            _motor.Input.ConsumeJump(S.jumpBufferTime);
            KickUsed = true;

            Vector3 vel = _motor.Velocity;
            Vector3 tangentPart = Vector3.ProjectOnPlane(new Vector3(vel.x, 0f, vel.z), n) * 0.5f;
            _motor.Velocity = n * S.wallKickAwaySpeed + tangentPart + Vector3.up * S.wallKickUpSpeed;
            JumpedThisTick = true;
            _motor.NotifyJump(JumpKind.WallKick);
            Kicked?.Invoke(hit.point, n);
            return true;
        }

        // ================================================================== Probing

        bool FindSideWall(out RaycastHit best, out int side)
        {
            best = default;
            side = 0;
            float bestDist = float.MaxValue;
            Vector3 fwd = _motor.FlatForward;
            Vector3 right = _motor.FlatRight;
            float reach = S.radius + S.wallRunReach;

            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 r = right * s;
                Vector3 d0 = r;
                Vector3 d1 = (r + fwd * 0.7f).normalized;
                Vector3 d2 = (r - fwd * 0.35f).normalized;

                foreach (float h in ProbeHeights)
                {
                    Vector3 origin = transform.position + Vector3.up * h;
                    Probe(origin, d0, reach, s, ref best, ref bestDist, ref side);
                    Probe(origin, d1, reach * 1.15f, s, ref best, ref bestDist, ref side);
                    Probe(origin, d2, reach, s, ref best, ref bestDist, ref side);
                }
            }
            return side != 0;
        }

        static void Probe(Vector3 origin, Vector3 dir, float dist, int s, ref RaycastHit best, ref float bestDist, ref int side)
        {
            if (Physics.Raycast(origin, dir, out RaycastHit hit, dist, GameLayers.WallrunMask, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.normal.y) < 0.25f && hit.distance < bestDist)
            {
                best = hit;
                bestDist = hit.distance;
                side = s;
            }
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
