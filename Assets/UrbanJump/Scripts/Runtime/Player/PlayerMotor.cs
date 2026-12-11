using System;
using UnityEngine;

namespace UrbanJump
{
    public enum MoveState { Grounded, Airborne, Sliding, WallRunning, Mantling }
    public enum JumpKind { Ground, Slide, WallRun, WallKick }
    public enum LandingKind { Soft, Hard, Roll }

    /// <summary>
    /// Kinematic first-person motor built on Unity's CharacterController (used purely as a
    /// collide-and-slide capsule; all velocity, gravity and state logic lives here).
    ///
    /// Simulation runs in FixedUpdate. The camera reads <see cref="InterpolatedPosition"/> in
    /// LateUpdate, so the view is smooth at any frame rate even though physics ticks at a fixed rate.
    ///
    /// Parkour moves are split into modules on the same GameObject (<see cref="SlideModule"/>,
    /// <see cref="WallRunModule"/>, <see cref="MantleModule"/>). The motor owns velocity and
    /// asks each module, in priority order, whether it wants control this tick.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputHandler))]
    [DefaultExecutionOrder(-50)]
    public class PlayerMotor : MonoBehaviour
    {
        [Tooltip("All tunable movement values. Edit this asset to change the feel.")]
        public MovementSettings settings;

        [Tooltip("Camera rig that owns yaw/pitch. Movement is relative to its yaw.")]
        public CameraFeel cameraFeel;

        // ------------------------------------------------------------------ Public state
        public CharacterController Controller { get; private set; }
        public PlayerInputHandler Input { get; private set; }
        public SlideModule Slide { get; private set; }
        public WallRunModule WallRun { get; private set; }
        public MantleModule Mantle { get; private set; }

        /// <summary>World-space velocity (m/s). Modules read and write this directly.</summary>
        [NonSerialized] public Vector3 Velocity;

        public MoveState State { get; private set; } = MoveState.Airborne;
        public bool IsGrounded { get; private set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public Collider GroundCollider { get; private set; }
        public float LastGroundedTime { get; private set; } = float.NegativeInfinity;
        public float LastJumpTime { get; private set; } = float.NegativeInfinity;
        public bool IsCrouched { get; private set; }
        /// <summary>0..1 sprint momentum built by sustained forward running.</summary>
        public float SprintFactor { get; set; }
        /// <summary>Eye height above the feet the camera should ease toward.</summary>
        public float TargetEyeHeight => IsCrouched ? settings.crouchEyeHeight : settings.standingEyeHeight;
        public float HorizontalSpeed => new Vector3(Velocity.x, 0f, Velocity.z).magnitude;
        /// <summary>True while the coyote-time window allows a ground jump.</summary>
        public bool CoyoteAvailable => !IsGrounded && !_jumpedSinceGrounded && Time.time - LastGroundedTime <= settings.coyoteTime;
        public bool LandingPenaltyActive => Time.time < _landingPenaltyUntil;

        /// <summary>Rise gravity derived from jump height and time to apex: g = 2h / t^2.</summary>
        public float Gravity => 2f * settings.jumpHeight / (settings.timeToApex * settings.timeToApex);
        /// <summary>Takeoff speed for a full jump: v = 2h / t.</summary>
        public float JumpVelocity => 2f * settings.jumpHeight / settings.timeToApex;

        public float Yaw => cameraFeel != null ? cameraFeel.Yaw : transform.eulerAngles.y;
        public Vector3 FlatForward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
        public Vector3 FlatRight => Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;
        /// <summary>Input direction in world space (magnitude 0..1).</summary>
        public Vector3 WishDirection { get; private set; }

        /// <summary>Feet position smoothly interpolated between the last two physics steps.</summary>
        public Vector3 InterpolatedPosition
        {
            get
            {
                float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
                return Vector3.Lerp(_prevPos, _currPos, a);
            }
        }

        // ------------------------------------------------------------------ Events
        public event Action<JumpKind> Jumped;
        public event Action<float, LandingKind> Landed;
        public event Action<MoveState, MoveState> StateChanged;
        /// <summary>Raised after a respawn/restart teleport so the camera and arms can snap.</summary>
        public event Action Teleported;

        // ------------------------------------------------------------------ Internals
        Vector3 _prevPos, _currPos;
        bool _wasGrounded;
        bool _jumpedSinceGrounded;
        bool _jumpCutAllowed;
        float _airborneVerticalSpeed;
        float _landingPenaltyUntil;
        Vector3 _externalAcceleration;
        bool _frozen;
        bool _edgeClip;
        Vector3 _edgeClipNormal;

        // Last wall the capsule touched (used by wall-kick as a fallback contact).
        public Vector3 LastWallNormal { get; private set; }
        public float LastWallContactTime { get; private set; } = float.NegativeInfinity;

        void Awake()
        {
            Controller = GetComponent<CharacterController>();
            Input = GetComponent<PlayerInputHandler>();
            Slide = GetComponent<SlideModule>();
            WallRun = GetComponent<WallRunModule>();
            Mantle = GetComponent<MantleModule>();

            if (settings == null)
            {
                Debug.LogWarning("[UrbanJump] PlayerMotor has no MovementSettings assigned; using defaults.");
                settings = ScriptableObject.CreateInstance<MovementSettings>();
            }

            Controller.radius = settings.radius;
            Controller.stepOffset = settings.stepOffset;
            Controller.slopeLimit = settings.slopeLimit;
            Controller.skinWidth = 0.04f;
            Controller.minMoveDistance = 0f;
            SetCapsuleHeight(settings.standingHeight);

            _prevPos = _currPos = transform.position;
        }

        // ================================================================== Simulation

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            _prevPos = transform.position;

            if (_frozen)
            {
                _currPos = transform.position;
                return;
            }

            transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
            Vector2 move = Input.Move;
            WishDirection = FlatRight * move.x + FlatForward * move.y;

            // ---- Mantle owns the body completely while active.
            if (Mantle != null && Mantle.IsActive)
            {
                Mantle.Tick(dt);
                FinishStep();
                return;
            }

            ProbeGround();
            HandleLanding();
            UpdateCrouch();

            bool handled = false;

            // ---- Priority 1: mantle / vault onto a ledge in front of us.
            if (Mantle != null && Mantle.TryBegin())
            {
                FinishStep();
                return;
            }

            // ---- Priority 2: wall moves (only in the air).
            if (WallRun != null)
            {
                if (WallRun.IsActive)
                {
                    WallRun.Tick(dt);
                    handled = WallRun.IsActive || WallRun.JumpedThisTick;
                }
                else if (!IsGrounded)
                {
                    handled = WallRun.TryWallKick() || WallRun.TryBegin();
                }
            }

            // ---- Priority 3: ground / slide / air locomotion.
            if (!handled)
            {
                if (Slide != null && Slide.IsActive)
                    Slide.Tick(dt);
                else if (IsGrounded && Slide != null && Slide.TryBegin())
                    Slide.Tick(dt);
                else if (IsGrounded)
                    GroundMove(dt);
                else
                    AirMove(dt);

                TryGroundJump();
            }

            bool wallRunning = WallRun != null && WallRun.IsActive;
            // No gravity while grounded: ground and slide movement already follow the ground plane,
            // and the post-move snap keeps the capsule glued over crests and down steps.
            if (!wallRunning && !IsGrounded) ApplyGravity(dt);

            Velocity += _externalAcceleration * dt;
            _externalAcceleration = Vector3.zero;

            if (!IsGrounded) _airborneVerticalSpeed = Velocity.y;

            MoveCapsule(dt);
            FinishStep();
        }

        void FinishStep()
        {
            _currPos = transform.position;
            UpdateStateEnum();
        }

        // ------------------------------------------------------------------ Ground

        void ProbeGround()
        {
            _wasGrounded = IsGrounded;

            // Right after a jump we ignore the ground so the probe doesn't re-snap us.
            bool justJumped = Time.time - LastJumpTime < 0.12f;
            bool rising = Velocity.y > 1.0f && !_wasGrounded;

            IsGrounded = false;
            GroundCollider = null;
            GroundNormal = Vector3.up;
            if (justJumped || rising) return;

            float r = settings.radius * 0.9f;
            Vector3 origin = transform.position + Vector3.up * (settings.radius + 0.05f);
            float probe = (settings.radius - r) + 0.05f + Controller.skinWidth + (_wasGrounded ? settings.groundSnapDistance : 0.06f);

            if (Physics.SphereCast(origin, r, Vector3.down, out RaycastHit hit, probe, GameLayers.SolidMask, QueryTriggerInteraction.Ignore))
            {
                if (Vector3.Angle(hit.normal, Vector3.up) <= settings.slopeLimit)
                {
                    IsGrounded = true;
                    GroundNormal = hit.normal;
                    GroundCollider = hit.collider;
                }
            }

            if (IsGrounded)
            {
                LastGroundedTime = Time.time;
                _jumpedSinceGrounded = false;
            }
        }

        void HandleLanding()
        {
            if (!IsGrounded || _wasGrounded) return;

            float impact = Mathf.Max(0f, -_airborneVerticalSpeed);
            LandingKind kind = LandingKind.Soft;

            if (impact > settings.hardLandingSpeed)
            {
                bool roll = Input.CrouchHeld || Input.CrouchPressedWithin(settings.rollInputWindow);
                if (roll)
                {
                    kind = LandingKind.Roll; // momentum kept, no penalty
                }
                else
                {
                    kind = LandingKind.Hard;
                    Velocity.x *= settings.hardLandingSpeedKeep;
                    Velocity.z *= settings.hardLandingSpeedKeep;
                    _landingPenaltyUntil = Time.time + settings.hardLandingPenaltyTime;
                    SprintFactor = 0f;
                }
            }

            Velocity.y = 0f;
            _jumpCutAllowed = false;
            _airborneVerticalSpeed = 0f;
            Landed?.Invoke(impact, kind);
        }

        void GroundMove(float dt)
        {
            Vector3 horizontal = new Vector3(Velocity.x, 0f, Velocity.z);
            float top = CurrentTopSpeed();

            float accel = settings.runSpeed / Mathf.Max(0.01f, settings.accelerationTime);
            float decel = settings.runSpeed / Mathf.Max(0.01f, settings.decelerationTime);
            horizontal = GroundAccelerate(horizontal, WishDirection, top, accel, decel, settings.overspeedDecay, dt);

            UpdateSprint(dt, horizontal.magnitude);

            // Follow the ground plane so running down slopes doesn't launch us off them.
            float speed = horizontal.magnitude;
            Vector3 along = Vector3.ProjectOnPlane(horizontal, GroundNormal);
            Velocity = along.sqrMagnitude > 1e-6f ? along.normalized * speed : Vector3.zero;
        }

        void AirMove(float dt)
        {
            Vector3 horizontal = new Vector3(Velocity.x, 0f, Velocity.z);
            float prevSpeed = horizontal.magnitude;
            float top = settings.runSpeed + (settings.sprintSpeed - settings.runSpeed) * SprintFactor;
            float airAccel = settings.runSpeed / Mathf.Max(0.01f, settings.accelerationTime) * settings.airControl;

            if (WishDirection.sqrMagnitude > 1e-4f)
            {
                // Quake-style: only add speed along the wish direction up to the top speed, never
                // strip existing momentum. Then cap total speed at max(previous, top) so strafing
                // steers the velocity rather than adding free speed.
                Vector3 wishDir = WishDirection.normalized;
                float target = top * Mathf.Clamp01(WishDirection.magnitude);
                float current = Vector3.Dot(horizontal, wishDir);
                float add = target - current;
                if (add > 0f) horizontal += wishDir * Mathf.Min(add, airAccel * dt);

                float cap = Mathf.Max(prevSpeed, top);
                if (horizontal.magnitude > cap) horizontal = horizontal.normalized * cap;
            }

            horizontal *= Mathf.Max(0f, 1f - settings.airDrag * dt);
            Velocity.x = horizontal.x;
            Velocity.z = horizontal.z;
        }

        /// <summary>
        /// Ground acceleration that keeps momentum: speed above the current top speed decays
        /// slowly (<paramref name="overspeedDecay"/>) instead of being clamped, so slides, slopes
        /// and wall-run exits carry into the run.
        /// </summary>
        public static Vector3 GroundAccelerate(Vector3 v, Vector3 wish, float top, float accel, float decel, float overspeedDecay, float dt)
        {
            if (wish.sqrMagnitude < 1e-4f)
                return Vector3.MoveTowards(v, Vector3.zero, decel * dt);

            Vector3 wishDir = wish.normalized;
            float targetSpeed = top * Mathf.Clamp01(wish.magnitude);
            float speed = v.magnitude;

            if (speed > targetSpeed)
            {
                float keep = Mathf.Max(targetSpeed, speed - overspeedDecay * dt);
                return Vector3.MoveTowards(v, wishDir * keep, accel * dt);
            }
            return Vector3.MoveTowards(v, wishDir * targetSpeed, accel * dt);
        }

        float CurrentTopSpeed()
        {
            float top = IsCrouched
                ? settings.crouchSpeed
                : Mathf.Lerp(settings.runSpeed, settings.sprintSpeed, Mathf.SmoothStep(0f, 1f, SprintFactor));
            if (LandingPenaltyActive) top *= settings.hardLandingTopSpeedScale;
            return top;
        }

        /// <summary>Builds sprint momentum while running forward near top speed; bleeds it otherwise.</summary>
        public void UpdateSprint(float dt, float horizontalSpeed)
        {
            bool runningForward = Input.Move.y > 0.6f && horizontalSpeed > settings.runSpeed * 0.85f && !IsCrouched;
            if (runningForward) SprintFactor += dt / Mathf.Max(0.01f, settings.sprintRampTime);
            else SprintFactor -= dt * settings.sprintDecayRate;
            SprintFactor = Mathf.Clamp01(SprintFactor);
        }

        // ------------------------------------------------------------------ Jump & gravity

        void TryGroundJump()
        {
            if (!Input.JumpBuffered(settings.jumpBufferTime)) return;
            bool canJump = (IsGrounded || CoyoteAvailable) && !_jumpedSinceGrounded;
            if (!canJump) return;

            Input.ConsumeJump(settings.jumpBufferTime);

            JumpKind kind = JumpKind.Ground;
            if (Slide != null && Slide.IsActive)
            {
                kind = JumpKind.Slide;
                Slide.End(SlideModule.EndReason.Jumped);
                Velocity.x *= settings.slideJumpMomentum;
                Velocity.z *= settings.slideJumpMomentum;
            }

            Velocity.y = JumpVelocity;
            _jumpCutAllowed = true;
            MarkJumped();
            Jumped?.Invoke(kind);
        }

        /// <summary>Called by any module that launches the player, so ground probing pauses briefly.</summary>
        public void MarkJumped()
        {
            IsGrounded = false;
            _jumpedSinceGrounded = true;
            LastJumpTime = Time.time;
        }

        /// <summary>Lets modules raise the Jumped event (wall jumps, kicks).</summary>
        public void NotifyJump(JumpKind kind)
        {
            _jumpCutAllowed = false;
            MarkJumped();
            Jumped?.Invoke(kind);
        }

        void ApplyGravity(float dt)
        {
            float g = Gravity;
            if (Velocity.y < 0f) g *= settings.fallGravityMultiplier;
            else if (_jumpCutAllowed && !Input.JumpHeld) g *= settings.jumpCutGravityMultiplier;

            Velocity.y = Mathf.Max(Velocity.y - g * dt, -settings.maxFallSpeed);
        }

        // ------------------------------------------------------------------ Crouch / capsule

        void UpdateCrouch()
        {
            bool slideActive = Slide != null && Slide.IsActive;
            bool want = slideActive || (Input.CrouchHeld && IsGrounded);
            if (!want && IsCrouched && !CanStandUp()) want = true;

            if (want != IsCrouched)
            {
                IsCrouched = want;
                SetCapsuleHeight(want ? settings.crouchHeight : settings.standingHeight);
            }
        }

        public void ForceCrouch(bool crouched)
        {
            IsCrouched = crouched;
            SetCapsuleHeight(crouched ? settings.crouchHeight : settings.standingHeight);
        }

        void SetCapsuleHeight(float h)
        {
            Controller.height = h;
            Controller.center = new Vector3(0f, h * 0.5f, 0f);
        }

        public bool CanStandUp() => CapsuleFits(transform.position, settings.standingHeight);

        /// <summary>True if a capsule of <paramref name="height"/> with feet at <paramref name="feet"/> overlaps nothing solid.</summary>
        public bool CapsuleFits(Vector3 feet, float height)
        {
            float r = settings.radius * 0.95f;
            Vector3 bottom = feet + Vector3.up * (settings.radius + 0.05f);
            Vector3 top = feet + Vector3.up * Mathf.Max(settings.radius + 0.05f, height - settings.radius);
            return !Physics.CheckCapsule(bottom, top, r, GameLayers.SolidMask, QueryTriggerInteraction.Ignore);
        }

        // ------------------------------------------------------------------ Moving the capsule

        void MoveCapsule(float dt)
        {
            bool snap = IsGrounded && Time.time - LastJumpTime > 0.12f;
            Vector3 preVelocity = Velocity;

            _edgeClip = false;
            CollisionFlags flags = Controller.Move(Velocity * dt);
            if ((flags & CollisionFlags.Above) != 0 && Velocity.y > 0f) Velocity.y = 0f;

            bool airborne = State == MoveState.Airborne && !IsGrounded;
            bool assisted = false;
            if (((flags & CollisionFlags.Sides) != 0 || _edgeClip) && airborne)
                assisted = TryLedgeAssist(preVelocity, _edgeClip);
            if (_edgeClip && !assisted)
            {
                // Not something we can step onto after all: behave like any other wall.
                float into = Vector3.Dot(Velocity, _edgeClipNormal);
                if (into < 0f) Velocity -= _edgeClipNormal * into;
                if (Mathf.Abs(_edgeClipNormal.y) < 0.3f)
                {
                    LastWallNormal = _edgeClipNormal;
                    LastWallContactTime = Time.time;
                }
            }

            if (snap) SnapToGround();
        }

        /// <summary>
        /// Airborne and blocked by something whose top is just above the feet (too low for a
        /// mantle): step up onto it and keep the momentum. Without this, a jump that clips the
        /// near edge of the next platform stops dead in mid-air - an "invisible wall", because the
        /// feet are out of view.
        /// </summary>
        bool TryLedgeAssist(Vector3 preVelocity, bool edgeClip)
        {
            Vector3 flat = new Vector3(preVelocity.x, 0f, preVelocity.z);
            if (flat.sqrMagnitude < 4f || preVelocity.y > 6f) return false;
            Vector3 dir = flat.normalized;

            Vector3 feet = transform.position;
            float h = settings.ledgeAssistHeight;
            const float probeR = 0.15f;
            Vector3 origin = feet + dir * (settings.radius + 0.3f) + Vector3.up * (h + probeR + 0.05f);
            if (!Physics.SphereCast(origin, probeR, Vector3.down, out RaycastHit top, h + 0.4f, GameLayers.SolidMask, QueryTriggerInteraction.Ignore))
                return false;
            if (top.normal.y < 0.7f) return false;                 // not something you can stand on

            float rise = top.point.y - feet.y;
            if (rise > h) return false;
            if (rise <= 0.02f)
            {
                // The rounded bottom of the capsule is already level with the edge and rolling
                // over it: keep the speed and let the capsule ride up onto the top.
                if (!edgeClip || _edgeClipNormal.y < 0.2f) return false;
                Velocity = new Vector3(flat.x, preVelocity.y, flat.z);
                return true;
            }

            Vector3 target = feet + Vector3.up * (rise + 0.03f);
            if (!CapsuleFits(target + dir * 0.1f, Controller.height)) return false;

            Controller.Move(Vector3.up * (rise + 0.03f));
            Controller.Move(dir * 0.1f);
            Velocity = new Vector3(flat.x, Mathf.Max(0f, preVelocity.y), flat.z);
            return true;
        }

        void SnapToGround()
        {
            float r = settings.radius * 0.9f;
            Vector3 origin = transform.position + Vector3.up * (settings.radius + 0.05f);
            float probe = (settings.radius - r) + 0.05f + settings.groundSnapDistance;
            if (Physics.SphereCast(origin, r, Vector3.down, out RaycastHit hit, probe, GameLayers.SolidMask, QueryTriggerInteraction.Ignore)
                && Vector3.Angle(hit.normal, Vector3.up) <= settings.slopeLimit)
            {
                float drop = hit.distance - ((settings.radius - r) + 0.05f) - Controller.skinWidth * 0.5f;
                if (drop > 0.001f) Controller.Move(Vector3.down * drop);
            }
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Walls and steep slopes: remove the part of our velocity that goes into the surface,
            // so we slide along it instead of 'sticking' with a stale velocity.
            if (hit.normal.y < 0.7f)
            {
                // Feet clipping the top edge of a platform in mid-air. The contact normal points up
                // and back at an angle, so cancelling velocity "into" it would stop the run dead in
                // mid-air (an invisible wall, because the feet are out of view). Leave the velocity
                // alone and let MoveCapsule step up onto the platform (or treat it as a wall after all).
                if (State == MoveState.Airborne && !IsGrounded && hit.normal.y > -0.05f
                    && hit.point.y - transform.position.y < settings.ledgeAssistHeight + 0.05f)
                {
                    _edgeClip = true;
                    _edgeClipNormal = hit.normal;
                    return;
                }

                float into = Vector3.Dot(Velocity, hit.normal);
                if (into < 0f) Velocity -= hit.normal * into;

                if (Mathf.Abs(hit.normal.y) < 0.3f)
                {
                    LastWallNormal = hit.normal;
                    LastWallContactTime = Time.time;
                }
            }
        }

        // ------------------------------------------------------------------ External API

        /// <summary>Adds an acceleration for this physics step (used by the fan's airflow).</summary>
        public void AddAcceleration(Vector3 a) => _externalAcceleration += a;

        /// <summary>
        /// Instantly moves the player (restart / respawn). Clears velocity, module state and
        /// input buffers and snaps the camera, so a restart takes a single frame.
        /// </summary>
        public void Teleport(Vector3 feetPosition, float yaw)
        {
            if (Mantle != null) Mantle.Cancel();
            if (WallRun != null) WallRun.Cancel();
            if (Slide != null) Slide.Cancel();

            Controller.enabled = false;
            transform.SetPositionAndRotation(feetPosition, Quaternion.Euler(0f, yaw, 0f));
            Controller.enabled = true;

            Velocity = Vector3.zero;
            SprintFactor = 0f;
            _externalAcceleration = Vector3.zero;
            _landingPenaltyUntil = 0f;
            _jumpCutAllowed = false;
            _airborneVerticalSpeed = 0f;
            IsGrounded = false;
            _wasGrounded = false;
            LastGroundedTime = Time.time; // allows an immediate coyote jump at spawn
            ForceCrouch(false);
            Input.ClearBuffers();

            _prevPos = _currPos = feetPosition;
            if (cameraFeel != null) cameraFeel.SetLook(yaw, 0f);
            UpdateStateEnum();
            Teleported?.Invoke();
        }

        /// <summary>Freezes simulation (e.g. after crossing the finish line).</summary>
        public void SetFrozen(bool frozen)
        {
            _frozen = frozen;
            if (frozen) Velocity = Vector3.zero;
        }

        /// <summary>Used by the mantle module, which moves the body along a scripted arc.</summary>
        public void SetPositionDirect(Vector3 feetPosition)
        {
            transform.position = feetPosition;
        }

        void UpdateStateEnum()
        {
            MoveState s;
            if (Mantle != null && Mantle.IsActive) s = MoveState.Mantling;
            else if (WallRun != null && WallRun.IsActive) s = MoveState.WallRunning;
            else if (Slide != null && Slide.IsActive) s = MoveState.Sliding;
            else if (IsGrounded) s = MoveState.Grounded;
            else s = MoveState.Airborne;

            if (s != State)
            {
                MoveState old = State;
                State = s;
                StateChanged?.Invoke(old, s);
            }
        }
    }
}
