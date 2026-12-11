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
    ///   Left grip (tap) ........ toggle: the wheel stays open, tap again to confirm
    ///   Left X / Y ............. previous / next element without opening the wheel
    ///   Right thumbstick ....... snap turn
    ///   Right trigger .......... cast the element's movement spell
    ///   Right A ................ jump
    ///
    /// Keyboard + mouse fallback (no headset):
    ///   WASD move, mouse look, Space jump, Left mouse cast,
    ///   hold Tab = wheel (move mouse to pick), or tap Tab to keep it open and tap again to confirm,
    ///   1-8 pick directly, Q / E cycle,
    ///   Air flight: hold Space to climb, hold Left Ctrl / F to sink (B on Quest), Esc releases the cursor.
    ///   Arrow keys / Space (A on Quest) are also boost keys (Earth: charge faster while charging).
    ///   Water: Shift + arrows resize the wave (B + right stick on Quest).
    ///   Fire: Tab sets off the fire bomb (both thumbsticks clicked on Quest), so in Fire the wheel
    ///   opens with Shift + Tab (hold or tap as usual; while it is open plain Tab works too).
    ///   Water: the same button (Tab / both thumbsticks) toggles the river form; the wheel is on Shift + Tab too.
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
        /// <summary>Jump button held: Space on desktop, A on Quest (Air: climb while flying).</summary>
        public bool JumpHeld { get; private set; }
        /// <summary>Descend button held: Left Ctrl or F on desktop, B on Quest (Air: sink while flying).</summary>
        public bool DescendHeld { get; private set; }

        /// <summary>
        /// Boost keys held: arrow keys or Space on desktop, A on Quest. Used by Earth to charge faster.
        /// </summary>
        public bool BoostHeld { get; private set; }

        /// <summary>
        /// Fire bomb button, true on the frame it is pressed: Tab on desktop (only while TabIsFireBomb is set),
        /// both thumbsticks clicked in at once on Quest.
        /// </summary>
        public bool FireBombPressed { get; private set; }
        /// <summary>Fire bomb button held (Fire charges the bomb while it is held).</summary>
        public bool FireBombHeld { get; private set; }
        /// <summary>Fire bomb button released this frame (Fire sets the bomb off).</summary>
        public bool FireBombReleased { get; private set; }
        bool bombTabHolding;
        bool bombChord;

        /// <summary>
        /// Set by the Fire mode (fire bomb) and the Water mode (river form toggle): plain Tab presses the
        /// FireBomb* button (the mode's special power) and the wheel moves to Shift + Tab
        /// (plain Tab still works while the wheel is open, to confirm a tapped-open wheel).
        /// </summary>
        public bool TabIsFireBomb { get; set; }

        /// <summary>
        /// Set by a mode while it uses the boost keys (Earth while charging): the arrow keys stop moving
        /// you (WASD still does) and Space / A stop jumping, so they only boost.
        /// </summary>
        public bool BoostKeysMode { get; set; }

        /// <summary>Resize modifier held: Shift on desktop, B on Quest (Water: resize the wave).</summary>
        public bool ModifierHeld { get; private set; }
        /// <summary>
        /// Resize direction while the modifier is held: arrow keys on desktop (x = right - left,
        /// y = up - down), right thumbstick on Quest. Zero when the modifier is not held.
        /// </summary>
        public Vector2 ResizeAxis { get; private set; }
        /// <summary>Set by a mode that resizes with modifier + arrows (Water): while the modifier is held the arrows (right stick on Quest) stop walking (turning) and only resize.</summary>
        public bool ResizeKeysMode { get; set; }

        /// <summary>
        /// Riding speed control while carried on a river (Water): +1 faster, -1 slower. Desktop: Up arrow or
        /// U = faster, Down arrow or D = slower. Quest: left stick up / down.
        /// </summary>
        public float RiverSpeedAxis { get; private set; }

        /// <summary>Set by the wheel: an element is currently hovered.</summary>
        public bool WheelHasChoice { get; set; }

        /// <summary>
        /// Set while a panel (the Spell Creator) has the controls: the left stick (desktop: the mouse) moves
        /// <see cref="UiPointer"/> instead of walking or looking, and the magic wheel does not open.
        /// </summary>
        public bool UiMode { get; set; }
        /// <summary>Panel pointer while <see cref="UiMode"/> is on, |v| &lt;= 1 (like the wheel pointer).</summary>
        public Vector2 UiPointer { get; private set; }
        /// <summary>Back / close, true on the frame it is pressed: B on Quest, Esc, Backspace or Left Ctrl on desktop.</summary>
        public bool BackPressed { get; private set; }
        Vector2 uiVirtual;
        bool uiWasOn;

        /// <summary>
        /// Trigger (left click) pressed this frame, also while the wheel is open (where it does not cast):
        /// the wheel uses it to open the Spell Creator from its centre.
        /// </summary>
        public bool WheelClickPressed { get; private set; }
        bool triggerPrev;

        /// <summary>
        /// The combo special move: Shift + Tab + Space held together on desktop, B + A + left thumbstick
        /// click on Quest. True on the frame the last of the three goes down.
        /// </summary>
        public bool SpecialPressed { get; private set; }
        /// <summary>Tab (left thumbstick click on Quest) held: the third key of the special chord.</summary>
        public bool SpecialTabHeld { get; private set; }
        bool specialPrev;

        /// <summary>
        /// Four-element spells have one fixed button per element. On the frame it is pressed: 1, 2 or 3 for the
        /// advanced move of element 2, 3 or 4 (desktop Z / X / C; Quest left trigger / right grip / left
        /// thumbstick click), else -1.
        /// </summary>
        public int SlotPressed { get; private set; } = -1;
        /// <summary>Four-element spells: the fixed special button (desktop V, Quest right thumbstick click).</summary>
        public bool SpecialKeyPressed { get; private set; }
        /// <summary>V (right stick click) held down: rides a spell's 3D shape while held.</summary>
        public bool SpecialKeyHeld { get; private set; }
        bool leftTriggerLatched, rightGripLatched;

        /// <summary>
        /// Set each frame by MagicLocomotion while a single element is in use (no spell). On Quest, squeezing the
        /// right grip and then pulling the right trigger plays that element's advanced move (what Tab does on
        /// desktop) instead of its simple move; clicking both sticks still works too.
        /// </summary>
        public bool GripTriggerIsAdvanced { get; set; }
        /// <summary>Which desktop keys grip + trigger stands in for: the advanced move's own buttons.</summary>
        public enum GripMove
        {
            Tab,         // Fire bomb, storm ride, river form, nuclear light
            Space,       // Nature's plant growth, Light's prism dash on the ground, Air's flight (hold = climb)
            ShiftSpace,  // Earth's meteor dive in the air
            MoonAim,     // Darkness at night: hold = aim (Shift), let go = teleport (Space)
        }
        /// <summary>Set with <see cref="GripTriggerIsAdvanced"/>: what grip + trigger presses for the element.</summary>
        public GripMove GripTriggerMove { get; set; }
        /// <summary>Grip + trigger is being held as the advanced move right now (Quest).</summary>
        public bool GripAdvancedHeld => gripTriggerLatched && rightGripLatched;

        /// <summary>The 2nd element's basic move starts on <paramref name="down"/> and lasts while <paramref name="held"/>.</summary>
        void SetSecondCast(bool down, bool held)
        {
            bool was = secondLatched;
            if (down) secondLatched = true;
            if (!held) secondLatched = false;
            SecondCastHeld = secondLatched;
            SecondCastPressed = secondLatched && !was;
            SecondCastReleased = was && !secondLatched;
        }

        // ------------------------------------------------------------------ six-element spells
        /// <summary>Set by MagicLocomotion while a six-element spell is active: its own buttons below.</summary>
        public bool HexaMode { get; set; }
        /// <summary>
        /// A six-element spell's button this frame: 3 or 4 (that element's advanced move: R grip + R trigger,
        /// R grip + L trigger; desktop X, C) or 5 (elements 5 and 6 together: left stick click; desktop G), else -1.
        /// </summary>
        public int HexPressed { get; private set; } = -1;
        /// <summary>The 2nd element's basic move (left trigger alone; desktop Z), read like the trigger.</summary>
        public bool SecondCastHeld { get; private set; }
        public bool SecondCastPressed { get; private set; }
        public bool SecondCastReleased { get; private set; }
        bool secondLatched;
        bool gripTriggerLatched;
        GripMove gripKind;

        /// <summary>Left grip squeezed this frame (Quest), also while a panel is open: the Spell Creator picks with it.</summary>
        public bool LeftGripPressed { get; private set; }
        bool leftGripPrev;

        /// <summary>The right thumbstick as it is, also in a panel (Quest only; zero on desktop).</summary>
        public Vector2 RawRightStick => XRActive && xrTurn != null ? xrTurn.ReadValue<Vector2>() : Vector2.zero;

        /// <summary>
        /// For this frame, replaces the move buttons (Space, Shift, Tab) with scripted presses: a combo special
        /// plays an element's advanced move by pressing its buttons for the player. A null move keeps the stick.
        /// </summary>
        public void Script(bool jumpPressed, bool jumpHeld, bool modifier, bool bombPressed, bool bombHeld, bool bombReleased, Vector2? move = null)
        {
            JumpPressed = jumpPressed;
            JumpHeld = jumpHeld;
            ModifierHeld = modifier;
            FireBombPressed = bombPressed;
            FireBombHeld = bombHeld;
            FireBombReleased = bombReleased;
            if (move.HasValue) Move = move.Value;
        }

        /// <summary>Hides Space / A from the modes for this frame (Shift + Space may still become the special chord).</summary>
        public void SuppressJump()
        {
            JumpPressed = false;
            JumpHeld = false;
        }

        /// <summary>Shuts the wheel button's state: a tapped-open wheel closes, a held button is ignored until released.</summary>
        public void CancelWheel()
        {
            wheelToggled = false;
            wheelPressConsumed = true;
            WheelHasChoice = false;
        }

        [Tooltip("A wheel press shorter than this (seconds) with no element chosen toggles the wheel open instead of closing it on release.")]
        public float wheelTapTime = 0.3f;

        InputAction xrMove, xrTurn, xrGrip, xrTrigger, xrPrev, xrNext, xrJump, xrDescend, xrStickL, xrStickR, xrTriggerL, xrGripR;
        bool bombChordPrev;
        bool turnLatched;
        bool gripLatched;
        bool triggerLatched;
        bool swallowClick;
        Vector2 virtualPointer;

        // Wheel button: hold (release confirms) or tap (stays open, next press confirms).
        bool wheelRawPrev;
        bool wheelToggled;
        bool wheelPressConsumed;
        float wheelPressStart;

        void Awake()
        {
            xrMove = new InputAction("Move", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}", expectedControlType: "Vector2");
            xrTurn = new InputAction("Turn", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}", expectedControlType: "Vector2");
            xrGrip = new InputAction("Wheel", InputActionType.Value, "<XRController>{LeftHand}/{Grip}", expectedControlType: "Axis");
            xrTrigger = new InputAction("Cast", InputActionType.Value, "<XRController>{RightHand}/{Trigger}", expectedControlType: "Axis");
            xrPrev = new InputAction("Prev", InputActionType.Button, "<XRController>{LeftHand}/{PrimaryButton}");
            xrNext = new InputAction("Next", InputActionType.Button, "<XRController>{LeftHand}/{SecondaryButton}");
            xrJump = new InputAction("Jump", InputActionType.Button, "<XRController>{RightHand}/{PrimaryButton}");
            xrDescend = new InputAction("Descend", InputActionType.Button, "<XRController>{RightHand}/{SecondaryButton}");
            xrStickL = new InputAction("BombL", InputActionType.Button, "<XRController>{LeftHand}/{Primary2DAxisClick}");
            xrStickR = new InputAction("BombR", InputActionType.Button, "<XRController>{RightHand}/{Primary2DAxisClick}");
            xrTriggerL = new InputAction("Slot2", InputActionType.Value, "<XRController>{LeftHand}/{Trigger}", expectedControlType: "Axis");
            xrGripR = new InputAction("Slot3", InputActionType.Value, "<XRController>{RightHand}/{Grip}", expectedControlType: "Axis");
        }

        void OnEnable()
        {
            xrMove.Enable(); xrTurn.Enable(); xrGrip.Enable(); xrTrigger.Enable();
            xrPrev.Enable(); xrNext.Enable(); xrJump.Enable(); xrDescend.Enable(); xrStickL.Enable(); xrStickR.Enable();
            xrTriggerL.Enable(); xrGripR.Enable();
        }

        void OnDisable()
        {
            xrMove.Disable(); xrTurn.Disable(); xrGrip.Disable(); xrTrigger.Disable();
            xrPrev.Disable(); xrNext.Disable(); xrJump.Disable(); xrDescend.Disable(); xrStickL.Disable(); xrStickR.Disable();
            xrTriggerL.Disable(); xrGripR.Disable();
        }

        void OnDestroy()
        {
            xrMove.Dispose(); xrTurn.Dispose(); xrGrip.Dispose(); xrTrigger.Dispose();
            xrPrev.Dispose(); xrNext.Dispose(); xrJump.Dispose(); xrDescend.Dispose(); xrStickL.Dispose(); xrStickR.Dispose();
            xrTriggerL.Dispose(); xrGripR.Dispose();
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
            JumpHeld = false;
            DescendHeld = false;
            bombChord = false;
            SlotPressed = -1;
            SpecialKeyPressed = false;
            SpecialKeyHeld = false;
            LeftGripPressed = false;
            HexPressed = -1;

            if (XRActive) ReadXR();
            else ReadDesktop();
            BackPressed = XRActive ? xrDescend.WasPressedThisFrame()
                : Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame
                    || Keyboard.current.backspaceKey.wasPressedThisFrame || Keyboard.current.leftCtrlKey.wasPressedThisFrame);

            if (UiMode)
            {
                if (!uiWasOn) uiVirtual = Vector2.zero;
                if (XRActive) uiVirtual = Move;
                else uiVirtual = Vector2.ClampMagnitude(uiVirtual + LookDelta * 0.1f, 1f);
                UiPointer = uiVirtual;
                Move = Vector2.zero;
                LookDelta = Vector2.zero;
                SnapTurn = 0f;
                WheelHeld = false;
                wheelToggled = false;        // the wheel button does nothing while a panel is open
                wheelPressConsumed = true;
                bombChord = false;
                DirectSelect = -1;
                SlotPressed = -1;
                SpecialKeyPressed = false;
                SpecialKeyHeld = false;
            }
            uiWasOn = UiMode;

            // Special move chord: Shift + Tab + Space (B + A + left stick click on Quest), all held at once.
            var kbd = Keyboard.current;
            SpecialTabHeld = XRActive ? xrStickL.IsPressed() : kbd != null && kbd.tabKey.isPressed;
            bool chord = !UiMode && (XRActive
                ? xrDescend.IsPressed() && xrJump.IsPressed() && xrStickL.IsPressed()
                : kbd != null && (kbd.leftShiftKey.isPressed || kbd.rightShiftKey.isPressed) && kbd.tabKey.isPressed && kbd.spaceKey.isPressed);
            SpecialPressed = chord && !specialPrev;
            specialPrev = chord;
            if (chord)
            {
                // The chord is the special move only: no jump, no bomb or river toggle from its keys.
                JumpPressed = false;
                JumpHeld = false;
                bombChord = false;
                SlotPressed = -1;            // the left stick click finishing the chord is not element 4's button
                SpecialKeyPressed = false;
                SpecialKeyHeld = false;
            }

            WheelOpened = WheelHeld && !wasWheel;
            WheelClosed = !WheelHeld && wasWheel;
            CastPressed = CastHeld && !wasCast;
            CastReleased = !CastHeld && wasCast;
            FireBombHeld = bombChord;
            FireBombPressed = bombChord && !bombChordPrev && !WheelHeld;
            FireBombReleased = !bombChord && bombChordPrev;
            bombChordPrev = bombChord;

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
            RiverSpeedAxis = Move.y;

            Vector2 turn = xrTurn.ReadValue<Vector2>();
            ModifierHeld = xrDescend.IsPressed();
            ResizeAxis = ModifierHeld ? Deadzone(turn) : Vector2.zero;
            if (ResizeKeysMode && ModifierHeld) { turn = Vector2.zero; turnLatched = true; } // the stick resizes, it does not turn
            if (!turnLatched && Mathf.Abs(turn.x) > 0.7f) { SnapTurn = Mathf.Sign(turn.x); turnLatched = true; }
            else if (Mathf.Abs(turn.x) < 0.3f) turnLatched = false;

            // Hysteresis so a half-squeezed grip does not flicker the wheel.
            float grip = xrGrip.ReadValue<float>();
            if (!gripLatched && grip > 0.6f) gripLatched = true;
            else if (gripLatched && grip < 0.35f) gripLatched = false;
            LeftGripPressed = gripLatched && !leftGripPrev;
            leftGripPrev = gripLatched;
            WheelHeld = WheelFromButton(gripLatched);

            float trig = xrTrigger.ReadValue<float>();
            if (!triggerLatched && trig > 0.55f) triggerLatched = true;
            else if (triggerLatched && trig < 0.3f) triggerLatched = false;
            CastHeld = triggerLatched && !WheelHeld;
            bool triggerDown = triggerLatched && !triggerPrev;
            WheelClickPressed = triggerDown;
            triggerPrev = triggerLatched;

            if (xrPrev.WasPressedThisFrame()) Cycle = -1;
            if (xrNext.WasPressedThisFrame()) Cycle = +1;
            BoostHeld = xrJump.IsPressed();
            JumpPressed = !BoostKeysMode && xrJump.WasPressedThisFrame();
            JumpHeld = !BoostKeysMode && xrJump.IsPressed();
            DescendHeld = xrDescend.IsPressed();
            bombChord = xrStickL.IsPressed() && xrStickR.IsPressed();

            // Four-element spells' fixed buttons (hysteresis on the analogue ones).
            float lt = xrTriggerL.ReadValue<float>(), rg = xrGripR.ReadValue<float>();
            bool ltWas = leftTriggerLatched, rgWas = rightGripLatched;
            if (!leftTriggerLatched && lt > 0.6f) leftTriggerLatched = true;
            else if (leftTriggerLatched && lt < 0.35f) leftTriggerLatched = false;
            if (!rightGripLatched && rg > 0.6f) rightGripLatched = true;
            else if (rightGripLatched && rg < 0.35f) rightGripLatched = false;
            if (leftTriggerLatched && !ltWas) SlotPressed = 1;
            else if (rightGripLatched && !rgWas) SlotPressed = 2;
            else if (xrStickL.WasPressedThisFrame()) SlotPressed = 3;
            SpecialKeyPressed = xrStickR.WasPressedThisFrame() && !xrStickL.IsPressed(); // not the both-sticks chord
            SpecialKeyHeld = xrStickR.IsPressed() && !xrStickL.IsPressed(); // both sticks = the bomb chord

            // Six-element spells: the right grip is the modifier. L trigger alone = the 2nd element's basic move,
            // R grip + R trigger = element 3, R grip + L trigger = element 4, left stick click = 5 and 6 together.
            if (HexaMode && !UiMode && !WheelHeld)
            {
                SlotPressed = -1; // not the four-element buttons
                bool ltDown = leftTriggerLatched && !ltWas;
                if (triggerDown && rightGripLatched) { HexPressed = 3; CastHeld = false; }
                else if (ltDown && rightGripLatched) HexPressed = 4;
                else if (xrStickL.WasPressedThisFrame() && !xrStickR.IsPressed()) HexPressed = 5;
                SetSecondCast(ltDown && !rightGripLatched, leftTriggerLatched);
            }
            else SetSecondCast(false, false);

            // Single elements: right grip + right trigger is the advanced move. The grip must be squeezed when the
            // trigger goes down, so a simple move already under way is not cut short; it lasts while both are held.
            if (GripTriggerIsAdvanced && !UiMode && !WheelHeld)
            {
                bool wasLatched = gripTriggerLatched;
                if (triggerDown && rightGripLatched) { gripTriggerLatched = true; gripKind = GripTriggerMove; }
                if (!triggerLatched) gripTriggerLatched = false;
                if (gripTriggerLatched)
                {
                    CastHeld = false; // the trigger is not the simple move this time
                    bool held = rightGripLatched;
                    switch (gripKind)
                    {
                        case GripMove.Tab:
                            bombChord = bombChord || held;
                            break;
                        case GripMove.Space:
                        case GripMove.ShiftSpace:
                            if (!held) break;
                            if (gripKind == GripMove.ShiftSpace) ModifierHeld = true;
                            JumpHeld = true;
                            if (triggerDown) JumpPressed = true;
                            break;
                        case GripMove.MoonAim:
                            if (held) ModifierHeld = true; // aiming
                            break;
                    }
                }
                else if (wasLatched && gripKind == GripMove.MoonAim && rightGripLatched)
                {
                    ModifierHeld = true; // let go of the trigger: teleport where you aimed
                    JumpPressed = true;
                }
            }
            else gripTriggerLatched = false;
        }

        void ReadDesktop()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            WheelClickPressed = false;
            if (kb == null || mouse == null) { Move = Vector2.zero; RiverSpeedAxis = 0f; CastHeld = false; BoostHeld = false; WheelHeld = WheelFromButton(false); return; }

            bool up = kb.upArrowKey.isPressed, down = kb.downArrowKey.isPressed;
            bool right = kb.rightArrowKey.isPressed, left = kb.leftArrowKey.isPressed;
            RiverSpeedAxis = (up || kb.uKey.isPressed ? 1f : 0f) - (down || kb.dKey.isPressed ? 1f : 0f);
            BoostHeld = up || down || right || left || kb.spaceKey.isPressed;
            if (BoostKeysMode) up = down = right = left = false; // arrows only boost, they do not walk
            ModifierHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            ResizeAxis = ModifierHeld ? new Vector2((right ? 1f : 0f) - (left ? 1f : 0f), (up ? 1f : 0f) - (down ? 1f : 0f)) : Vector2.zero;
            if (ResizeKeysMode && ModifierHeld) up = down = right = left = false; // Shift + arrows only resize

            Vector2 m = Vector2.zero;
            if (kb.wKey.isPressed || up) m.y += 1;
            if (kb.sKey.isPressed || down) m.y -= 1;
            if (kb.dKey.isPressed || right) m.x += 1;
            if (kb.aKey.isPressed || left) m.x -= 1;
            Move = Vector2.ClampMagnitude(m, 1f);

            if (kb.rKey.isPressed) Vertical += 1;
            if (kb.fKey.isPressed) Vertical -= 1;

            // Cursor lock: click to capture, Esc to release.
            if (kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !UiMode) // a panel uses the free cursor
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                swallowClick = true; // the click that captures the cursor should not cast
            }
            if (!mouse.leftButton.isPressed) swallowClick = false;
            bool locked = Cursor.lockState == CursorLockMode.Locked;

            bool wheelWasOpen = WheelHeld;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            // Fire: a plain Tab press (wheel closed) starts holding the bomb until Tab is released.
            if (TabIsFireBomb && !shift && !wheelWasOpen && kb.tabKey.wasPressedThisFrame) bombTabHolding = true;
            if (!kb.tabKey.isPressed || !TabIsFireBomb) bombTabHolding = false;
            bool tabForWheel = kb.tabKey.isPressed && !bombTabHolding && (!TabIsFireBomb || shift || wheelWasOpen);
            bombChord = bombTabHolding;
            WheelHeld = WheelFromButton(tabForWheel);
            Vector2 delta = mouse.delta.ReadValue();
            if (WheelHeld)
            {
                if (!wheelWasOpen) virtualPointer = Vector2.zero;
                virtualPointer = Vector2.ClampMagnitude(virtualPointer + delta * 0.012f, 1f);
                WheelPointer = virtualPointer;
            }
            else if (locked)
            {
                LookDelta = delta * 0.12f;
            }

            CastHeld = locked && !swallowClick && mouse.leftButton.isPressed && !WheelHeld;
            WheelClickPressed = locked && !swallowClick && mouse.leftButton.wasPressedThisFrame;
            JumpPressed = !BoostKeysMode && kb.spaceKey.wasPressedThisFrame;
            JumpHeld = !BoostKeysMode && kb.spaceKey.isPressed;
            DescendHeld = kb.leftCtrlKey.isPressed || kb.fKey.isPressed;

            if (kb.qKey.wasPressedThisFrame) Cycle = -1;
            if (kb.eKey.wasPressedThisFrame) Cycle = +1;

            // Six-element spells: Z (hold) = the 2nd element's basic move, X / C = elements 3 / 4, G = 5 and 6.
            if (HexaMode)
            {
                if (kb.xKey.wasPressedThisFrame) HexPressed = 3;
                else if (kb.cKey.wasPressedThisFrame) HexPressed = 4;
                else if (kb.gKey.wasPressedThisFrame) HexPressed = 5;
                SetSecondCast(kb.zKey.wasPressedThisFrame, kb.zKey.isPressed);
            }
            else SetSecondCast(false, false);
            // Four-element spells' fixed buttons.
            if (HexaMode) { }
            else if (kb.zKey.wasPressedThisFrame) SlotPressed = 1;
            else if (kb.xKey.wasPressedThisFrame) SlotPressed = 2;
            else if (kb.cKey.wasPressedThisFrame) SlotPressed = 3;
            SpecialKeyPressed = kb.vKey.wasPressedThisFrame;
            SpecialKeyHeld = kb.vKey.isPressed;

            Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8 };
            for (int i = 0; i < keys.Length; i++)
                if (kb[keys[i]].wasPressedThisFrame) DirectSelect = i;
        }

        /// <summary>
        /// Turns the raw wheel button (grip / Tab) into "wheel open". Holding works as before: the wheel
        /// is open while held and the release confirms. A short tap with no element chosen leaves the
        /// wheel open (toggle); the next press then confirms and closes it.
        /// </summary>
        bool WheelFromButton(bool raw)
        {
            bool down = raw && !wheelRawPrev;
            bool up = !raw && wheelRawPrev;
            wheelRawPrev = raw;

            if (down)
            {
                if (wheelToggled)
                {
                    // Second press of a toggled wheel: confirm and ignore the rest of this press.
                    wheelToggled = false;
                    wheelPressConsumed = true;
                }
                else
                {
                    wheelPressConsumed = false;
                    wheelPressStart = Time.unscaledTime;
                }
            }

            if (up && !wheelPressConsumed && !WheelHasChoice && Time.unscaledTime - wheelPressStart < wheelTapTime)
                wheelToggled = true;

            return wheelToggled || (raw && !wheelPressConsumed);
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
