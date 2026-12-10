using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Every number that shapes how the player moves, in one asset, so movement feel can be tuned
    /// in the inspector (even during Play Mode) without touching code.
    /// Create via Assets > Create > Urban Jump > Movement Settings, or let the setup menu make
    /// Assets/UrbanJump/Settings/MovementSettings.asset for you.
    /// </summary>
    [CreateAssetMenu(menuName = "Urban Jump/Movement Settings", fileName = "MovementSettings")]
    public class MovementSettings : ScriptableObject
    {
        // ------------------------------------------------------------------ Capsule
        [Header("Capsule")]
        [Tooltip("Standing capsule height (m). Feet are at the transform pivot.")]
        public float standingHeight = 1.8f;
        [Tooltip("Capsule height while sliding / crouching (m). Must fit under slide-only gaps.")]
        public float crouchHeight = 1.0f;
        [Tooltip("Capsule radius (m). Smaller = squeezes past corners more easily, but wall probes get closer to the wall.")]
        public float radius = 0.35f;
        [Tooltip("Eye height when standing (m above feet).")]
        public float standingEyeHeight = 1.62f;
        [Tooltip("Eye height when sliding / crouching (m above feet).")]
        public float crouchEyeHeight = 0.85f;
        [Tooltip("Max step the CharacterController walks up without jumping (m).")]
        public float stepOffset = 0.35f;
        [Tooltip("Steepest walkable slope (degrees). Steeper surfaces count as walls.")]
        public float slopeLimit = 50f;
        [Tooltip("How far below the feet we still count as 'on the ground' and snap down (m). Keeps you glued to slopes and stair tops.")]
        public float groundSnapDistance = 0.3f;

        // ------------------------------------------------------------------ Ground
        [Header("Ground locomotion")]
        [Tooltip("Base top speed on the ground (m/s). The game always runs; there is no walk.")]
        public float runSpeed = 9f;
        [Tooltip("Top speed reached after sustained running (m/s).")]
        public float sprintSpeed = 11f;
        [Tooltip("Seconds of uninterrupted forward running to ramp from Run Speed to Sprint Speed.")]
        public float sprintRampTime = 1.5f;
        [Tooltip("How fast sprint momentum is lost when you stop running forward (fraction of the ramp per second).")]
        public float sprintDecayRate = 2.5f;
        [Tooltip("Seconds to go from standstill to Run Speed. Lower = snappier.")]
        public float accelerationTime = 0.15f;
        [Tooltip("Seconds to stop from Run Speed with no input. Slightly longer than acceleration so stops feel weighty.")]
        public float decelerationTime = 0.22f;
        [Tooltip("How quickly speed ABOVE the current top speed bleeds off on the ground (m/s per second). Low values preserve momentum from slides, slopes and wall-runs.")]
        public float overspeedDecay = 5f;
        [Tooltip("Speed while crouch-walking (crouch held but too slow to slide) (m/s).")]
        public float crouchSpeed = 4f;

        // ------------------------------------------------------------------ Air
        [Header("Air")]
        [Tooltip("Air acceleration as a fraction of ground acceleration. 0.3 - 0.4 lets you correct mid-jump without full control.")]
        [Range(0f, 1f)] public float airControl = 0.35f;
        [Tooltip("Horizontal drag in the air (fraction of speed lost per second). Keep near 0 to preserve momentum.")]
        public float airDrag = 0.02f;
        [Tooltip("Terminal fall speed (m/s).")]
        public float maxFallSpeed = 40f;

        // ------------------------------------------------------------------ Jump
        [Header("Jump")]
        [Tooltip("Apex height of a full jump (m).")]
        public float jumpHeight = 1.4f;
        [Tooltip("Seconds from takeoff to apex for a full jump. Together with Jump Height this defines rise gravity (2h/t^2) and jump velocity (2h/t).")]
        public float timeToApex = 0.38f;
        [Tooltip("Gravity multiplier while falling. >1 makes falls snappier than rises.")]
        public float fallGravityMultiplier = 1.35f;
        [Tooltip("Gravity multiplier while still rising after jump was released early (variable jump height).")]
        public float jumpCutGravityMultiplier = 2.6f;
        [Tooltip("Grace period after leaving a ledge during which you can still jump (s).")]
        public float coyoteTime = 0.12f;
        [Tooltip("A jump pressed this long before landing still fires on landing (s).")]
        public float jumpBufferTime = 0.15f;

        // ------------------------------------------------------------------ Slide
        [Header("Slide")]
        [Tooltip("Minimum horizontal speed to start a slide (m/s). Below this, crouch is a crouch-walk.")]
        public float slideMinStartSpeed = 6f;
        [Tooltip("Instant speed added when a slide starts (m/s).")]
        public float slideStartBoost = 2f;
        [Tooltip("Seconds before another slide can grant the start boost again (stops slide-spam speed gain).")]
        public float slideBoostCooldown = 0.9f;
        [Tooltip("Speed lost per second while sliding on flat ground (m/s^2).")]
        public float slideFriction = 4.5f;
        [Tooltip("Multiplier on gravity along a downhill slope while sliding. 1 = physically plausible.")]
        public float slideSlopeAcceleration = 1.1f;
        [Tooltip("Slide ends below this speed (m/s).")]
        public float slideEndSpeed = 4f;
        [Tooltip("Hard cap on slide speed (m/s).")]
        public float slideMaxSpeed = 22f;
        [Tooltip("How much you can steer while sliding (fraction of ground acceleration).")]
        [Range(0f, 1f)] public float slideSteering = 0.12f;
        [Tooltip("Horizontal speed multiplier applied to a jump out of a slide. 1 = keep all momentum.")]
        public float slideJumpMomentum = 1.0f;
        [Tooltip("A slide lasts at least this long even if crouch is released, so a quick tap gives a full slide (s). " +
                 "Releasing crouch after this ends the slide; a slide never ends under a low ceiling.")]
        public float slideMinDuration = 0.6f;
        [Tooltip("A crouch press this long before landing (s) still starts a slide on touchdown.")]
        public float slideInputBuffer = 0.15f;

        // ------------------------------------------------------------------ Wall-run
        [Header("Wall-run")]
        [Tooltip("Minimum angle between your horizontal view direction and the wall normal to start a wall-run (deg). 60 means you must be looking fairly along the wall, not into it.")]
        public float wallRunMinViewAngle = 60f;
        [Tooltip("Max wall-run duration (s).")]
        public float wallRunMaxDuration = 1.5f;
        [Tooltip("Minimum horizontal speed along the wall to start / keep a wall-run (m/s).")]
        public float wallRunMinSpeed = 5f;
        [Tooltip("Wall-run speed floor: you are pushed up to at least this speed along the wall (m/s).")]
        public float wallRunSpeed = 10f;
        [Tooltip("Downward gravity over the wall-run's life (x = normalised time 0..1, y = m/s^2). Starts gentle, then increases.")]
        public AnimationCurve wallRunGravity = new AnimationCurve(
            new Keyframe(0f, 1.0f, 0f, 0f),
            new Keyframe(0.6f, 4.0f, 10f, 10f),
            new Keyframe(1f, 16f, 40f, 0f));
        [Tooltip("Vertical speed is clamped into this range when a wall-run starts (m/s). Positive max lets a jump into the wall carry you up a little.")]
        public Vector2 wallRunEntryVerticalSpeed = new Vector2(-0.5f, 3.0f);
        [Tooltip("Minimum height above the ground to start a wall-run (m).")]
        public float wallRunMinHeight = 0.9f;
        [Tooltip("Distance from capsule surface within which a wall can be grabbed (m).")]
        public float wallRunReach = 0.6f;
        [Tooltip("Jump off: speed away from the wall (m/s).")]
        public float wallJumpAwaySpeed = 6.5f;
        [Tooltip("Jump off: upward speed (m/s).")]
        public float wallJumpUpSpeed = 7.0f;
        [Tooltip("Jump off: how much of the jump direction follows where you look (0 = straight away from the wall, 1 = fully toward the view).")]
        [Range(0f, 1f)] public float wallJumpViewInfluence = 0.35f;
        [Tooltip("Seconds before you can wall-run on the same wall again. Opposite walls can be chained immediately.")]
        public float sameWallCooldown = 0.7f;
        [Tooltip("Camera roll away from the wall (deg).")]
        public float wallRunCameraRoll = 12f;
        [Tooltip("Time the wall-run camera roll takes to ease in/out (s).")]
        public float wallRunRollEaseTime = 0.2f;

        // ------------------------------------------------------------------ Wall kick
        [Header("Wall kick-off")]
        [Tooltip("A wall counts as head-on when the angle between your view and the wall normal is below this (deg).")]
        public float wallKickMaxAngle = 45f;
        [Tooltip("Kick-off speed back away from the wall (m/s).")]
        public float wallKickAwaySpeed = 4.5f;
        [Tooltip("Kick-off upward speed (m/s).")]
        public float wallKickUpSpeed = 8.0f;

        // ------------------------------------------------------------------ Mantle / vault
        [Header("Mantle & vault")]
        [Tooltip("Highest ledge you can mantle, measured from the feet (m). ~2.2 means a ledge just above head height when jumping.")]
        public float mantleMaxHeight = 2.2f;
        [Tooltip("Ledges lower than this (above the feet) are handled by stepping, not mantling (m).")]
        public float mantleMinHeight = 0.45f;
        [Tooltip("When grounded you can only mantle ledges up to this height (chest-high).")]
        public float mantleMaxGroundedHeight = 1.5f;
        [Tooltip("Duration of the mantle arc (s). 0.3 - 0.4 feels fast but readable.")]
        public float mantleDuration = 0.34f;
        [Tooltip("Extra height the mantle arc rises above the ledge before settling (m).")]
        public float mantleArcHeight = 0.25f;
        [Tooltip("Horizontal speed kept after a mantle, as a fraction of entry speed.")]
        [Range(0f, 1f)] public float mantleSpeedKeep = 0.55f;
        [Tooltip("Minimum exit speed after a mantle (m/s).")]
        public float mantleMinExitSpeed = 3.5f;
        [Tooltip("Obstacles up to this height (above feet) are vaulted at speed without breaking stride (m).")]
        public float vaultMaxHeight = 1.15f;
        [Tooltip("Minimum horizontal speed to vault instead of mantle (m/s).")]
        public float vaultMinSpeed = 5f;
        [Tooltip("Duration of a vault (s).")]
        public float vaultDuration = 0.24f;
        [Tooltip("Forward reach for ledge detection from the capsule surface (m).")]
        public float ledgeReach = 0.55f;
        [Tooltip("In the air, a ledge up to this far above your feet (too low to mantle) is stepped onto " +
                 "with full momentum instead of stopping you dead. Catches jumps that clip a platform's edge (m).")]
        public float ledgeAssistHeight = 0.6f;

        // ------------------------------------------------------------------ Landing
        [Header("Landing")]
        [Tooltip("Fall speed above which a landing is 'hard' (m/s).")]
        public float hardLandingSpeed = 12f;
        [Tooltip("Hard landing: horizontal speed multiplier applied on impact (unless you roll).")]
        [Range(0f, 1f)] public float hardLandingSpeedKeep = 0.55f;
        [Tooltip("Hard landing: seconds during which top speed is reduced.")]
        public float hardLandingPenaltyTime = 0.35f;
        [Tooltip("Hard landing: top speed multiplier while the penalty lasts.")]
        [Range(0f, 1f)] public float hardLandingTopSpeedScale = 0.5f;
        [Tooltip("Crouch must have been pressed within this window before (or held during) a hard landing to roll (s).")]
        public float rollInputWindow = 0.25f;

        // ------------------------------------------------------------------ Camera
        [Header("Camera")]
        [Tooltip("Horizontal field of view at rest (deg). Converted to Unity's vertical FOV using the screen aspect.")]
        public float baseHorizontalFov = 100f;
        [Tooltip("Extra horizontal FOV added at high speed (deg).")]
        public float speedFovBonus = 8f;
        [Tooltip("Speed range (m/s) mapped to 0..1 of the FOV bonus.")]
        public Vector2 speedFovRange = new Vector2(9f, 17f);
        [Tooltip("FOV spring frequency (Hz). Higher = follows speed faster.")]
        public float fovResponse = 2.2f;
        [Tooltip("Mouse sensitivity (degrees per mouse count). Raw input, no smoothing.")]
        public float mouseSensitivity = 0.08f;
        [Tooltip("Gamepad look speed (degrees per second at full stick).")]
        public float gamepadLookSpeed = 260f;
        [Tooltip("Invert vertical look.")]
        public bool invertY = false;
        [Tooltip("Head-bob vertical amplitude while running (m).")]
        public float bobAmplitude = 0.045f;
        [Tooltip("Distance covered per footstep (m). Bob and footstep cadence follow distance, not time.")]
        public float strideLength = 2.1f;
        [Tooltip("Fraction of head-bob removed at full sprint, to keep the view readable at speed.")]
        [Range(0f, 1f)] public float sprintBobReduction = 0.6f;
        [Tooltip("Camera roll when strafing at run speed (deg).")]
        public float strafeRoll = 1.5f;
        [Tooltip("Camera roll while sliding (deg).")]
        public float slideRoll = 2.5f;
        [Tooltip("Camera eye-height spring frequency (Hz) used for crouch/slide transitions.")]
        public float eyeHeightResponse = 7f;
        [Tooltip("Landing dip per m/s of impact speed (m).")]
        public float landingDipPerSpeed = 0.012f;
        [Tooltip("Maximum landing dip (m).")]
        public float landingDipMax = 0.35f;
        [Tooltip("Hard landing camera shake strength (0..1 trauma).")]
        [Range(0f, 1f)] public float hardLandingShake = 0.55f;
        [Tooltip("Max shake rotation (deg) at full trauma.")]
        public float shakeMaxAngle = 2.2f;
    }
}
