using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using InputDevice = UnityEngine.XR.InputDevice;

namespace MagicalLocomotion
{
    /// <summary>
    /// One place that turns hardware into "magic intents".
    ///
    /// Meta Quest Touch controllers (via OpenXR / Input System usages):
    ///   Left thumbstick ........ move (or choose an element while the wheel is open)
    ///   Left grip (hold) ....... open the magic wheel, release to confirm
    ///   Left X / Y ............. previous / next element without opening the wheel
    ///   Right thumbstick ....... snap turn
    ///   Right trigger .......... cast the element's movement spell
    ///   Right A ................ jump
    ///
    /// Keyboard + mouse fallback (no headset):
    ///   WASD move, mouse look, Space jump, Left mouse cast,
    ///   hold Tab = wheel (move mouse to pick), 1-8 pick directly, Q / E cycle,
    ///   R/F fly up/down in shadow form, Esc releases the cursor.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class MagicInput : MonoBehaviour
    {
        public bool XRActive { get; set; }

        // ---- per-frame state -------------------------------------------------
        public Vector2 Move { get; private set; }
        public Vector2 LookDelta { get; private set; }      // desktop only (degrees)
        public float SnapTurn { get; private set; }         // -1, 0, +1 on the frame of the flick
        public float Vertical { get; private set; }         // desktop R/F

        public bool WheelHeld { get; private set; }
        public bool WheelOpened { get; private set; }
        public bool WheelClosed { get; private set; }
        public Vector2 WheelPointer { get; private set; }   // stick or virtual mouse pointer, |v| <= 1
        public int DirectSelect { get; private set; } = -1; // desktop number keys
        public int Cycle { get; private set; }              // -1 / +1 when X / Y (Q / E) pressed

        public bool CastHeld { get; private set; }
        public bool CastPressed { get; private set; }
        public bool CastReleased { get; private set; }
        public bool JumpPressed { get; private set; }

        InputAction xrMove, xrTurn, xrGrip, xrTrigger, xrPrev, xrNext, xrJump;
        bool turnLatched;
        bool gripLatched;
        bool triggerLatched;
        bool swallowClick;
        Vector2 virtualPointer;

        void Awake()
        {
            xrMove = new InputAction("Move", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}", expectedControlType: "Vector2");
            xrTurn = new InputAction("Turn", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}", expectedControlType: "Vector2");
            xrGrip = new InputAction("Wheel", InputActionType.Value, "<XRController>{LeftHand}/{Grip}", expectedControlType: "Axis");
            xrTrigger = new InputAction("Cast", InputActionType.Value, "<XRController>{RightHand}/{Trigger}", expectedControlType: "Axis");
            xrPrev = new InputAction("Prev", InputActionType.Button, "<XRController>{LeftHand}/{PrimaryButton}");
            xrNext = new InputAction("Next", InputActionType.Button, "<XRController>{LeftHand}/{SecondaryButton}");
            xrJump = new InputAction("Jump", InputActionType.Button, "<XRController>{RightHand}/{PrimaryButton}");
        }

        void OnEnable()
        {
            xrMove.Enable(); xrTurn.Enable(); xrGrip.Enable(); xrTrigger.Enable();
            xrPrev.Enable(); xrNext.Enable(); xrJump.Enable();
        }

        void OnDisable()
        {
            xrMove.Disable(); xrTurn.Disable(); xrGrip.Disable(); xrTrigger.Disable();
            xrPrev.Disable(); xrNext.Disable(); xrJump.Disable();
        }

        void OnDestroy()
        {
            xrMove.Dispose(); xrTurn.Dispose(); xrGrip.Dispose(); xrTrigger.Dispose();
            xrPrev.Dispose(); xrNext.Dispose(); xrJump.Dispose();
        }

        void Update()
        {
            bool wasWheel = WheelHeld;
            bool wasCast = CastHeld;
            DirectSelect = -1;
            Cycle = 0;
            SnapTurn = 0;
            LookDelta = Vector2.zero;
            Vertical = 0;
            JumpPressed = false;

            if (XRActive) ReadXR();
            else ReadDesktop();

            WheelOpened = WheelHeld && !wasWheel;
            WheelClosed = !WheelHeld && wasWheel;
            CastPressed = CastHeld && !wasCast;
            CastReleased = !CastHeld && wasCast;

            // The left stick is shared: while the wheel is open it chooses, it does not walk.
            if (WheelHeld)
            {
                if (XRActive) WheelPointer = Move;
                Move = Vector2.zero;
            }
        }

        void ReadXR()
        {
            Move = Deadzone(xrMove.ReadValue<Vector2>());

            Vector2 turn = xrTurn.ReadValue<Vector2>();
            if (!turnLatched && Mathf.Abs(turn.x) > 0.7f) { SnapTurn = Mathf.Sign(turn.x); turnLatched = true; }
            else if (Mathf.Abs(turn.x) < 0.3f) turnLatched = false;

            // Hysteresis so a half-squeezed grip does not flicker the wheel.
            float grip = xrGrip.ReadValue<float>();
            if (!gripLatched && grip > 0.6f) gripLatched = true;
            else if (gripLatched && grip < 0.35f) gripLatched = false;
            WheelHeld = gripLatched;

            float trig = xrTrigger.ReadValue<float>();
            if (!triggerLatched && trig > 0.55f) triggerLatched = true;
            else if (triggerLatched && trig < 0.3f) triggerLatched = false;
            CastHeld = triggerLatched && !WheelHeld;

            if (xrPrev.WasPressedThisFrame()) Cycle = -1;
            if (xrNext.WasPressedThisFrame()) Cycle = +1;
            JumpPressed = xrJump.WasPressedThisFrame();
        }

        void ReadDesktop()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) { Move = Vector2.zero; CastHeld = false; WheelHeld = false; return; }

            Vector2 m = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) m.y += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) m.y -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) m.x += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) m.x -= 1;
            Move = Vector2.ClampMagnitude(m, 1f);

            if (kb.rKey.isPressed) Vertical += 1;
            if (kb.fKey.isPressed) Vertical -= 1;

            // Cursor lock: click to capture, Esc to release.
            if (kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                swallowClick = true; // the click that captures the cursor should not cast
            }
            if (!mouse.leftButton.isPressed) swallowClick = false;
            bool locked = Cursor.lockState == CursorLockMode.Locked;

            WheelHeld = kb.tabKey.isPressed;
            Vector2 delta = mouse.delta.ReadValue();
            if (WheelHeld)
            {
                if (kb.tabKey.wasPressedThisFrame) virtualPointer = Vector2.zero;
                virtualPointer = Vector2.ClampMagnitude(virtualPointer + delta * 0.012f, 1f);
                WheelPointer = virtualPointer;
            }
            else if (locked)
            {
                LookDelta = delta * 0.12f;
            }

            CastHeld = locked && !swallowClick && mouse.leftButton.isPressed && !WheelHeld;
            JumpPressed = kb.spaceKey.wasPressedThisFrame;

            if (kb.qKey.wasPressedThisFrame) Cycle = -1;
            if (kb.eKey.wasPressedThisFrame) Cycle = +1;

            Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8 };
            for (int i = 0; i < keys.Length; i++)
                if (kb[keys[i]].wasPressedThisFrame) DirectSelect = i;
        }

        static Vector2 Deadzone(Vector2 v)
        {
            float mag = v.magnitude;
            if (mag < 0.15f) return Vector2.zero;
            return v.normalized * Mathf.InverseLerp(0.15f, 1f, Mathf.Min(mag, 1f));
        }

        // ---- haptics ----------------------------------------------------------
        public void Haptic(bool rightHand, float amplitude, float duration)
        {
            if (!XRActive) return;
            InputDevice device = InputDevices.GetDeviceAtXRNode(rightHand ? XRNode.RightHand : XRNode.LeftHand);
            if (device.isValid && device.TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
        }
    }
}
