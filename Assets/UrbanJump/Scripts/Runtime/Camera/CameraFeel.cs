using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// First-person camera: raw mouse look plus spring-driven feel layers.
    ///
    /// Hierarchy (built by the setup tool):
    ///   CameraRig (this)           - follows the motor's interpolated feet position, carries yaw
    ///     └ Pitch                  - pitch only
    ///        └ Effects             - roll, bob, landing dip, shake, mantle nod (all springs)
    ///           └ Main Camera      - FOV
    ///              └ FPArms
    ///
    /// Look is applied every frame with no smoothing. Every other effect is a damped spring, so
    /// nothing snaps. The rig is NOT parented to the player, so physics-rate jitter never reaches the view.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CameraFeel : MonoBehaviour
    {
        public PlayerMotor motor;
        public Transform pitchPivot;
        public Transform effectsPivot;
        public Camera cam;

        [Header("Spring tuning")]
        [Tooltip("Damping ratio for roll (1 = no overshoot).")]
        public float rollDamping = 1f;
        [Tooltip("Frequency (Hz) of the vertical offset spring used by landing dips.")]
        public float dipFrequency = 4.5f;
        [Tooltip("Damping of the landing dip spring. <1 gives a little rebound.")]
        public float dipDamping = 0.6f;
        [Tooltip("Shake decay per second (trauma units).")]
        public float shakeDecay = 2.2f;
        [Tooltip("Shake noise frequency.")]
        public float shakeFrequency = 22f;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        MovementSettings S => motor.settings;

        SpringFloat _roll, _fov, _eye, _dip, _pitchKick, _bobWeight;
        float _bobPhase;

        /// <summary>Raised on each footfall (the bottom of the head-bob), for footstep sounds.</summary>
        public event System.Action Footstep;
        float _trauma;
        Vector3 _lastFeet;
        float _rollImpulseT = 1f;

        public float CurrentHorizontalFov => _fov.Value;

        void Start()
        {
            if (motor == null) motor = FindFirstObjectByType<PlayerMotor>();
            motor.Landed += OnLanded;
            motor.Jumped += OnJumped;
            motor.Teleported += Snap;
            if (motor.Mantle != null) motor.Mantle.Started += OnMantle;
            if (motor.WallRun != null) motor.WallRun.Kicked += (p, n) => AddTrauma(0.12f);

            Yaw = motor.transform.eulerAngles.y;
            Snap();
            PlayerInputHandler.LockCursor();
        }

        public void SetLook(float yaw, float pitch)
        {
            Yaw = yaw;
            Pitch = pitch;
        }

        /// <summary>Resets every spring to rest at the player's current position.</summary>
        public void Snap()
        {
            _roll.Reset(0f);
            _fov.Reset(S.baseHorizontalFov);
            _eye.Reset(motor.TargetEyeHeight);
            _dip.Reset(0f);
            _pitchKick.Reset(0f);
            _bobWeight.Reset(0f);
            _trauma = 0f;
            _lastFeet = motor.transform.position;
            ApplyTransforms(motor.transform.position, Vector3.zero, 0f, 0f, Vector3.zero);
        }

        void Update()
        {
            // ---- Raw look (no smoothing, no acceleration).
            var input = motor.Input;
            Vector2 mouse = input.LookMouseDelta * S.mouseSensitivity;
            Vector2 stick = input.LookStick * (S.gamepadLookSpeed * Time.deltaTime);
            Vector2 delta = mouse + stick;
            Yaw = Mathf.Repeat(Yaw + delta.x, 360f);
            Pitch = Mathf.Clamp(Pitch + (S.invertY ? delta.y : -delta.y), -89f, 89f);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            Vector3 feet = motor.InterpolatedPosition;
            Vector3 vel = motor.Velocity;
            Vector3 flatVel = new Vector3(vel.x, 0f, vel.z);
            float speed = flatVel.magnitude;
            MoveState state = motor.State;

            // ---- FOV widens with speed (horizontal FOV, converted for Unity's vertical-FOV camera).
            float speed01 = Mathf.InverseLerp(S.speedFovRange.x, S.speedFovRange.y, speed);
            float targetFov = S.baseHorizontalFov + S.speedFovBonus * speed01;
            _fov.Step(targetFov, S.fovResponse, 1f, dt);
            if (cam != null)
                cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(Mathf.Clamp(_fov.Value, 30f, 150f), Mathf.Max(0.1f, cam.aspect));

            // ---- Eye height (crouch / slide transitions).
            _eye.Step(motor.TargetEyeHeight, S.eyeHeightResponse, 1f, dt);

            // ---- Roll: wall-run (away from wall), strafe lean, slide lean.
            float targetRoll = 0f;
            Quaternion yawRot = Quaternion.Euler(0f, Yaw, 0f);
            Vector3 localVel = Quaternion.Inverse(yawRot) * flatVel;
            if (state == MoveState.WallRunning && motor.WallRun != null)
            {
                // Positive Z roll tilts the head left, i.e. away from a wall on the right.
                targetRoll = S.wallRunCameraRoll * motor.WallRun.Side;
            }
            else if (state == MoveState.Sliding)
            {
                // Lean slightly toward the left hand, which drags along the ground.
                float intensity = motor.Slide != null ? motor.Slide.Intensity : 0.5f;
                targetRoll = S.slideRoll * (0.4f + 0.6f * intensity);
            }
            else if (state == MoveState.Grounded)
            {
                targetRoll = -Mathf.Clamp(localVel.x / Mathf.Max(0.1f, S.runSpeed), -1f, 1f) * S.strafeRoll;
            }
            // Convert the 'ease over N seconds' setting into a spring frequency (critically damped settles in ~ 0.75 / f).
            float rollFreq = 0.75f / Mathf.Max(0.02f, S.wallRunRollEaseTime);
            _roll.Step(targetRoll, rollFreq, rollDamping, dt);

            // ---- Head bob driven by distance travelled (footstep cadence), reduced at sprint.
            bool bobbing = state == MoveState.Grounded && speed > 0.5f;
            float sprintReduce = 1f - S.sprintBobReduction * motor.SprintFactor;
            float bobTarget = bobbing ? Mathf.Clamp01(speed / S.runSpeed) * sprintReduce : 0f;
            _bobWeight.Step(bobTarget, 3f, 1f, dt);
            Vector3 moved = feet - _lastFeet;
            moved.y = 0f;
            _lastFeet = feet;
            if (bobbing)
            {
                // A footfall is the bottom of each bob (|sin| = 1): phase crossing pi/2 + k*pi.
                int before = Mathf.FloorToInt((_bobPhase - Mathf.PI * 0.5f) / Mathf.PI);
                _bobPhase += moved.magnitude / Mathf.Max(0.2f, S.strideLength) * Mathf.PI;
                int after = Mathf.FloorToInt((_bobPhase - Mathf.PI * 0.5f) / Mathf.PI);
                if (after != before) Footstep?.Invoke();
            }
            Vector3 bob = new Vector3(
                Mathf.Cos(_bobPhase) * S.bobAmplitude * 0.6f,
                -Mathf.Abs(Mathf.Sin(_bobPhase)) * S.bobAmplitude,
                0f) * _bobWeight.Value;

            // ---- Landing dip & mantle nod: springs at rest at 0, kicked by impulses from events.
            _dip.Step(0f, dipFrequency, dipDamping, dt);
            _pitchKick.Step(0f, 3.5f, 0.75f, dt);

            // ---- Shake (trauma^2 * noise).
            _trauma = Mathf.Max(0f, _trauma - shakeDecay * dt);
            float shake = _trauma * _trauma;
            float tt = Time.time * shakeFrequency;
            Vector3 shakeEuler = new Vector3(
                (Mathf.PerlinNoise(tt, 0.1f) - 0.5f) * 2f,
                (Mathf.PerlinNoise(0.3f, tt) - 0.5f) * 2f,
                (Mathf.PerlinNoise(tt, 0.7f) - 0.5f) * 2f) * (S.shakeMaxAngle * shake);

            // Roll impulse used by the landing roll (a quick forward nod).
            _rollImpulseT = Mathf.Min(1f, _rollImpulseT + dt / 0.45f);
            float rollNod = _rollImpulseT < 1f ? Mathf.Sin(_rollImpulseT * Mathf.PI) * 35f : 0f;

            Vector3 offset = new Vector3(bob.x, bob.y + _dip.Value, 0f);
            ApplyTransforms(feet, offset, _roll.Value, _pitchKick.Value + rollNod, shakeEuler);
        }

        void ApplyTransforms(Vector3 feet, Vector3 localOffset, float roll, float pitchOffset, Vector3 shakeEuler)
        {
            transform.SetPositionAndRotation(feet + Vector3.up * _eye.Value, Quaternion.Euler(0f, Yaw, 0f));
            if (pitchPivot != null) pitchPivot.localRotation = Quaternion.Euler(Pitch, 0f, 0f);
            if (effectsPivot != null)
            {
                effectsPivot.localPosition = localOffset;
                effectsPivot.localRotation = Quaternion.Euler(pitchOffset + shakeEuler.x, shakeEuler.y, roll + shakeEuler.z);
            }
        }

        // ------------------------------------------------------------------ Event reactions

        void OnLanded(float impact, LandingKind kind)
        {
            float dip = Mathf.Min(S.landingDipMax, impact * S.landingDipPerSpeed);
            if (kind == LandingKind.Hard)
            {
                dip = S.landingDipMax;
                AddTrauma(S.hardLandingShake);
            }
            else if (kind == LandingKind.Roll)
            {
                dip *= 0.6f;
                _rollImpulseT = 0f;
            }
            // Impulse into the spring's velocity: the camera dips then eases back, never snaps.
            _dip.Velocity -= dip * 1.8f * 2f * Mathf.PI * dipFrequency; // ~1.8x compensates for the spring's damping so the peak ≈ dip
        }

        void OnJumped(JumpKind kind)
        {
            _dip.Velocity += 0.25f;
            if (kind == JumpKind.WallRun) _pitchKick.Velocity -= 60f;
        }

        void OnMantle(bool vault)
        {
            // A small nod down toward the hands, then back up as we come over the top.
            _pitchKick.Velocity += vault ? 150f : 350f; // deg/s impulse ≈ 3° / 8° peak nod
            _dip.Velocity -= vault ? 0.2f : 0.5f;
        }

        public void AddTrauma(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);
    }
}
