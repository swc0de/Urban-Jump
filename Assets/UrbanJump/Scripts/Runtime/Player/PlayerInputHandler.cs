using UnityEngine;
using UnityEngine.InputSystem;

namespace UrbanJump
{
    /// <summary>
    /// Reads keyboard/mouse and gamepad through the new Input System. Actions are built in code
    /// (no .inputactions asset or generated class needed), so bindings live in one readable place.
    ///
    /// Discrete presses are time-stamped in Update and consumed by the motor in FixedUpdate,
    /// so a tap is never lost between physics steps.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputHandler : MonoBehaviour
    {
        InputActionMap _map;
        InputAction _move, _lookMouse, _lookStick, _jump, _crouch, _restart, _debug, _quality, _bright, _ghost, _escape;

        /// <summary>Movement stick / WASD, x = strafe, y = forward. Magnitude clamped to 1.</summary>
        public Vector2 Move { get; private set; }
        /// <summary>Mouse delta this frame in counts (raw, unsmoothed).</summary>
        public Vector2 LookMouseDelta { get; private set; }
        /// <summary>Right stick, -1..1.</summary>
        public Vector2 LookStick { get; private set; }
        public bool JumpHeld { get; private set; }
        public bool CrouchHeld { get; private set; }

        /// <summary>Time.time of the most recent jump press (or -inf).</summary>
        public float LastJumpPressTime { get; private set; } = float.NegativeInfinity;
        /// <summary>Time.time of the most recent crouch press (or -inf).</summary>
        public float LastCrouchPressTime { get; private set; } = float.NegativeInfinity;

        public bool RestartPressedThisFrame { get; private set; }
        public bool DebugPressedThisFrame { get; private set; }
        public bool QualityPressedThisFrame { get; private set; }
        public bool GhostPressedThisFrame { get; private set; }
        public bool BrightPressedThisFrame { get; private set; }

        /// <summary>True on any frame with gameplay input. Used to start the speedrun timer.</summary>
        public bool AnyGameplayInput { get; private set; }

        void Awake()
        {
            _map = new InputActionMap("Player");

            _move = _map.AddAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");

            _lookMouse = _map.AddAction("LookMouse", InputActionType.Value, "<Mouse>/delta");
            _lookStick = _map.AddAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick");

            _jump = _map.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            _jump.AddBinding("<Gamepad>/buttonSouth");
            _jump.AddBinding("<Gamepad>/rightShoulder");

            _crouch = _map.AddAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
            _crouch.AddBinding("<Keyboard>/c");
            _crouch.AddBinding("<Gamepad>/buttonEast");
            _crouch.AddBinding("<Gamepad>/leftShoulder");
            _crouch.AddBinding("<Gamepad>/rightStickPress");

            _restart = _map.AddAction("Restart", InputActionType.Button, "<Keyboard>/r");
            _restart.AddBinding("<Gamepad>/select");

            _debug = _map.AddAction("DebugOverlay", InputActionType.Button, "<Keyboard>/f1");
            _quality = _map.AddAction("QualityToggle", InputActionType.Button, "<Keyboard>/f2");
            _ghost = _map.AddAction("GhostToggle", InputActionType.Button, "<Keyboard>/g");
            _bright = _map.AddAction("TestLightingToggle", InputActionType.Button, "<Keyboard>/f3");
            _escape = _map.AddAction("ReleaseCursor", InputActionType.Button, "<Keyboard>/escape");
        }

        void OnEnable() => _map?.Enable();
        void OnDisable() => _map?.Disable();
        void OnDestroy() => _map?.Dispose();

        void Update()
        {
            Move = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
            LookStick = _lookStick.ReadValue<Vector2>();

            // Mouse delta is ignored while the cursor is free (e.g. after Escape) so clicking back in doesn't spin the view.
            LookMouseDelta = Cursor.lockState == CursorLockMode.Locked ? _lookMouse.ReadValue<Vector2>() : Vector2.zero;

            JumpHeld = _jump.IsPressed();
            CrouchHeld = _crouch.IsPressed();
            if (_jump.WasPressedThisFrame()) LastJumpPressTime = Time.time;
            if (_crouch.WasPressedThisFrame()) LastCrouchPressTime = Time.time;

            RestartPressedThisFrame = _restart.WasPressedThisFrame();
            DebugPressedThisFrame = _debug.WasPressedThisFrame();
            QualityPressedThisFrame = _quality.WasPressedThisFrame();
            GhostPressedThisFrame = _ghost.WasPressedThisFrame();
            BrightPressedThisFrame = _bright.WasPressedThisFrame();

            AnyGameplayInput = Move.sqrMagnitude > 0.01f || _jump.WasPressedThisFrame() || _crouch.WasPressedThisFrame();

            // Cursor handling: Escape frees the cursor, any click re-captures it.
            if (_escape.WasPressedThisFrame())
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                LockCursor();
            }
        }

        public static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>Consumes a buffered jump if it was pressed within <paramref name="window"/> seconds.</summary>
        public bool ConsumeJump(float window)
        {
            if (Time.time - LastJumpPressTime <= window)
            {
                LastJumpPressTime = float.NegativeInfinity;
                return true;
            }
            return false;
        }

        public bool JumpBuffered(float window) => Time.time - LastJumpPressTime <= window;

        public bool CrouchPressedWithin(float window) => Time.time - LastCrouchPressTime <= window;

        /// <summary>Forget buffered presses (used on restart / respawn).</summary>
        public void ClearBuffers()
        {
            LastJumpPressTime = float.NegativeInfinity;
            LastCrouchPressTime = float.NegativeInfinity;
        }
    }
}
