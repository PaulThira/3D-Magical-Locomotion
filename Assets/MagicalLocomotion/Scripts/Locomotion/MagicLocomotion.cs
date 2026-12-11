using System;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Owns the active element and runs its movement mode. Each element is a self-contained
    /// <see cref="ElementLocomotion"/> strategy, so a future composite spell can simply blend or
    /// chain several of them.
    /// </summary>
    public class MagicLocomotion : MonoBehaviour
    {
        public const float Gravity = 9.81f;
        public const float KillHeight = -40f;

        public PlayerRig Rig { get; private set; }
        public MagicInput Input { get; private set; }
        public MagicFX Fx { get; private set; }
        public MagicWheel Wheel { get; private set; }
        public MagicStaff Staff { get; private set; }

        public MagicElement Current { get; private set; }
        public ElementInfo CurrentInfo => spellInfo ?? ElementDatabase.Get(Current);
        /// <summary>Raised when the element or the custom spell changes (Current is the spell's core element).</summary>
        public event Action<MagicElement> ElementChanged;

        /// <summary>The custom spell in use (its core element's movement with the spell's stats), or null.</summary>
        public CustomSpell ActiveSpell { get; private set; }
        /// <summary>How the shared stride is changed by the active spell (see Steer).</summary>
        public SpellModifiers Mods { get; private set; }
        ElementInfo spellInfo;

        /// <summary>
        /// True while a panel (the Spell Creator) has the controls: you stand still, no element or spell
        /// runs and the wheel stays shut. Freezing stops the current cast; unfreezing restarts the mode.
        /// </summary>
        public bool Frozen { get; private set; }

        /// <summary>False while the current mode must not be stopped (e.g. inside a wall in shadow form).</summary>
        public bool CanFreeze => active != null && active.CanExit;

        public void SetFrozen(bool frozen)
        {
            if (frozen == Frozen || active == null) return;
            if (frozen) EndSpecial();
            Frozen = frozen;
            Input.UiMode = frozen;
            if (frozen)
            {
                if (Wheel.IsOpen) Wheel.Close();
                Input.CancelWheel();
                active.Exit();
                Velocity = Vector3.zero;
            }
            else
            {
                active.Enter();
            }
        }

        /// <summary>World-space velocity shared by all modes, so momentum carries over when switching.</summary>
        [NonSerialized] public Vector3 Velocity;

        public bool Grounded { get; private set; }
        public CollisionFlags LastFlags { get; private set; }
        public CharacterController Controller => Rig.Controller;

        ElementLocomotion[] modes;
        ElementLocomotion active;
        Vector3 spawnPoint;
        Vector3 safePoint;
        float safeTimer;
        float deniedCooldown;

        public void Init(PlayerRig rig, MagicInput input, MagicFX fx, MagicWheel wheel, MagicStaff staff, MagicElement start)
        {
            Rig = rig; Input = input; Fx = fx; Wheel = wheel; Staff = staff;
            spawnPoint = safePoint = rig.Feet;

            modes = new ElementLocomotion[ElementDatabase.Count];
            modes[(int)MagicElement.Electricity] = new LightningBlink();
            modes[(int)MagicElement.Fire] = new BlazeDash();
            modes[(int)MagicElement.Light] = new RadiantBeam();
            modes[(int)MagicElement.Earth] = new StoneLeap();
            modes[(int)MagicElement.Nature] = new VerdantVine();
            modes[(int)MagicElement.Water] = new TidalGlide();
            modes[(int)MagicElement.Darkness] = new ShadowPhase();
            modes[(int)MagicElement.Air] = new ZephyrFlight();
            foreach (var m in modes) m.Setup(this);
            blastRide = new BlastRide();
            blastRide.Setup(this);
            vehicleRide = new VehicleRide();
            vehicleRide.Setup(this);

            Current = start;
            active = modes[(int)start];
            active.Enter();
            Staff.SetElement(CurrentInfo);
            Fx.SetElement(CurrentInfo);
            Wheel.SetCurrent((int)start);
        }

        void Update()
        {
            if (active == null) return;
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            deniedCooldown -= dt;

            if (Controller.enabled) Rig.SyncCollider();
            if (Frozen)
            {
                Velocity = Vector3.zero;
                Fx.SetMotion(0f, true);
                return;
            }
            HandleElementSelection(dt);
            if (Frozen) return; // the Spell Creator just opened: the mode has stopped

            if (special != null)
            {
                if (!special.Tick(dt)) EndSpecial();
            }
            else
            {
                UpdateSpellOwner(dt);
                active.Tick(dt);
            }

            float horizontal = new Vector3(Velocity.x, 0f, Velocity.z).magnitude;
            Fx.SetMotion(horizontal + Mathf.Abs(Velocity.y) * 0.3f, Grounded);
            TrackSafePoint(dt);

            if (Rig.Feet.y < KillHeight) Respawn();
        }

        // CharacterController.Move reports every collider it touches here (same GameObject as the controller).
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (special != null) special.OnControllerHit(hit);
            else active?.OnControllerHit(hit);
        }

        // ------------------------------------------------------------------ element selection

        float creatorPending;

        void HandleElementSelection(float dt)
        {
            // Single elements: right grip + trigger is the advanced move on Quest (the grip has no other job then).
            // Two-element spells too: grip + trigger plays the ADVANCED element's move (the grip's own job in
            // them, an ability, is only while riding the shape, when a special has the controls).
            bool twoElements = ActiveSpell != null && !ActiveSpell.IsQuad && advancedMode != null;
            Input.GripTriggerIsAdvanced = special == null && (ActiveSpell == null || twoElements);
            MagicElement adv = twoElements ? advancedMode.Element : Current;
            Input.GripTriggerMove = GripMoveFor(adv);
            // Six-element spells read their own buttons (see MagicInput.HexPressed), except during a special.
            Input.HexaMode = ActiveSpell != null && ActiveSpell.IsHexa && special == null;

            // Shift + Tab + Space: the spell's special move. It wins over Shift + Tab (the wheel, closed
            // again if it just opened) and Shift + Space (the Spell Creator, which waits a moment for Tab).
            if (Input.SpecialPressed)
            {
                creatorPending = 0f;
                if (Wheel.IsOpen) { Wheel.Close(); Input.CancelWheel(); }
                StartSpecial();
                return;
            }
            if (special != null) return; // the special move has the controls until it ends

            // V (right stick click): ride the spell's 3D shape with all its elements merged, in any spell
            // that has one. A four-element spell without a shape plays its special on V instead.
            if (ActiveSpell != null && !Wheel.IsOpen && Input.SpecialKeyPressed)
            {
                if (ActiveSpell.HasShapeRide) { StartShapeRide(); return; }
                if (ActiveSpell.IsQuad) { StartSpecial(); return; }
            }
            // A six-element spell: elements 3 and 4's advanced moves, or 5 and 6 together.
            if (ActiveSpell != null && ActiveSpell.IsHexa && !Wheel.IsOpen && Input.HexPressed >= 3)
            {
                if (Input.HexPressed == 5) StartTogether();
                else StartSlotMove(Input.HexPressed - 1);
                return;
            }
            // A four-element spell's fixed buttons: Z / X / C for elements 2 / 3 / 4
            // (Quest: left trigger / right grip / left stick click).
            if (ActiveSpell != null && ActiveSpell.IsQuad && !Wheel.IsOpen && Input.SlotPressed >= 1)
            {
                StartSlotMove(Input.SlotPressed);
                return;
            }

            if (Input.WheelOpened) Wheel.Open((int)Current, SpellBook.IndexOf(ActiveSpell));

            // Trigger (click) on the wheel's centre figure: open the Spell Creator, wherever you are.
            if (Wheel.IsOpen && Wheel.CentreHovered && Input.WheelClickPressed)
            {
                Wheel.Close();
                Input.CancelWheel();
                if (!SpellCreator.Get().Open(this)) DenySwitch();
                return;
            }
            // Shift + Space (B + A on Quest): open the Spell Creator, unless that chord is a move right now.
            // It waits a moment first: if Tab joins in, it is the special move instead. Meanwhile the modes
            // do not see Space, so nothing jumps or takes off.
            if (creatorPending > 0f)
            {
                Input.SuppressJump();
                if (Input.SpecialTabHeld || !Input.ModifierHeld) creatorPending = 0f;
                else if ((creatorPending -= dt) <= 0f)
                {
                    creatorPending = 0f;
                    if (!SpellCreator.Get().Open(this)) DenySwitch();
                    return;
                }
            }
            else if (!Wheel.IsOpen && Input.ModifierHeld && Input.JumpPressed && !Input.SpecialTabHeld && !ShiftSpaceIsAMove())
            {
                creatorPending = 0.15f;
                Input.SuppressJump();
            }

            if (Input.WheelClosed && Wheel.IsOpen)
            {
                bool spellPage = Wheel.SpellPage;
                int chosen = Wheel.Close();
                if (chosen >= 0)
                {
                    if (spellPage) { var spell = SpellBook.Get(chosen); if (spell != null) EquipSpell(spell); }
                    else SetElement((MagicElement)chosen);
                }
            }
            if (Input.Cycle != 0)
            {
                // With the wheel open: X / Q shows the elements, Y / E your spell book (the tabs above the wheel).
                if (Wheel.IsOpen) Wheel.SetPage(Input.Cycle > 0);
                else SetElement((MagicElement)ElementDatabase.Mod((int)Current + Input.Cycle, ElementDatabase.Count));
            }
            if (Input.DirectSelect >= 0) SetElement((MagicElement)Input.DirectSelect);
        }

        /// <summary>
        /// The keys grip + trigger stands in for on Quest, so every element's advanced move is on the same buttons.
        /// </summary>
        MagicInput.GripMove GripMoveFor(MagicElement e)
        {
            switch (e)
            {
                case MagicElement.Nature:
                case MagicElement.Air:
                    return MagicInput.GripMove.Space;
                case MagicElement.Light: // prism dash on the ground outside chrome; nuclear light in the air
                    return Grounded && NuclearZone.At(Rig.Feet) == null ? MagicInput.GripMove.Space : MagicInput.GripMove.Tab;
                case MagicElement.Earth: // meteor dive, in the air only
                    return Grounded ? MagicInput.GripMove.Tab : MagicInput.GripMove.ShiftSpace;
                case MagicElement.Darkness: // moon teleport, at night only
                    return SunCycle.MoonUp ? MagicInput.GripMove.MoonAim : MagicInput.GripMove.Tab;
                default:
                    return MagicInput.GripMove.Tab;
            }
        }

        /// <summary>
        /// Shift + Space is also Earth's meteor dive (in the air) and Darkness' moon teleport (at night):
        /// then it stays that move and does not open the Spell Creator.
        /// </summary>
        bool ShiftSpaceIsAMove()
        {
            bool Has<T>() where T : ElementLocomotion
                => (active is T && active.AllowAdvanced) || (advancedMode is T && advancedMode.AllowAdvanced);
            if (Has<StoneLeap>() && !Grounded) return true;
            if (Has<ShadowPhase>() && SunCycle.MoonUp) return true;
            return false;
        }

        bool DenySwitch()
        {
            if (active.CanExit) return false;
            if (deniedCooldown <= 0f)
            {
                deniedCooldown = 0.4f;
                Input.Haptic(false, 0.6f, 0.15f);
                Fx.Flash(new Color(0.2f, 0f, 0.25f), 0.35f);
            }
            Wheel.SetCurrent((int)Current);
            return true;
        }

        public void SetElement(MagicElement element)
        {
            if (element == Current && ActiveSpell == null) return;
            if (DenySwitch()) return;
            Switch(element, null);
        }

        /// <summary>
        /// Uses a custom spell: the first element's basic movement and the second element's advanced
        /// movement, run with the spell's stats and colours.
        /// </summary>
        public bool EquipSpell(CustomSpell spell)
        {
            if (spell == null || spell == ActiveSpell) return false;
            if (DenySwitch()) return false;
            Switch(spell.Core, spell);
            return true;
        }

        void Switch(MagicElement element, CustomSpell spell)
        {
            EndSpecial();
            active.Exit();
            // Undo the previous spell's setup of its two modes.
            if (basicMode != null) { basicMode.UseInfo(null); basicMode.AllowAdvanced = true; }
            if (advancedMode != null) { advancedMode.UseInfo(null); advancedMode.AllowAdvanced = true; }
            active.UseInfo(null);
            basicMode = advancedMode = null;
            advancedOwns = secondOwns = false;
            castMasked = false;

            Current = element;
            ActiveSpell = spell;
            spellInfo = null;
            Mods = default;
            if (spell != null)
            {
                // A spell runs two modes: the first element's for its basic movement (the trigger cast,
                // its own advanced moves switched off) and the second element's for its advanced moves.
                // A 3D shape (sphere, capsule, tube, disc, cube) or else a BLAST shape is ridden with V
                // (right stick click), all the spell's elements merged: see ShapeRideSpecial.
                var sketch = spell.Sketch;
                if (sketch != null && sketch.HasVehicle) vehicleRide.Configure(spell, sketch);
                else if (sketch != null && sketch.HasBlast) blastRide.Configure(spell, sketch);
                basicMode = modes[(int)spell.A];
                advancedMode = modes[(int)spell.B];
                spellInfo = spell.BuildInfo(spell.A);
                basicMode.UseInfo(spellInfo);
                advancedMode.UseInfo(spell.BuildInfo(spell.B));
                basicMode.AllowAdvanced = false;
                // A four-element spell plays every advanced move from its fixed buttons instead.
                advancedMode.AllowAdvanced = !spell.IsQuad;
                Mods = spell.ModifiersFor(spell.A);
            }
            active = basicMode ?? modes[(int)element];
            active.Enter();
            if (advancedMode != null) Input.TabIsFireBomb = TabForAdvanced;

            Wheel.SetCurrent((int)element);
            Wheel.SetCurrentSpell(SpellBook.IndexOf(spell));
            Staff.SetElement(CurrentInfo);
            Fx.SetElement(CurrentInfo);
            Input.Haptic(false, 0.5f, 0.08f);
            Input.Haptic(true, 0.3f, 0.06f);
            ElementChanged?.Invoke(element);
        }

        // ------------------------------------------------------------------ spells: special move

        ComboSpecial special;

        /// <summary>The combo's special move while it runs (Shift + Tab + Space), else null.</summary>
        public ComboSpecial Special => special;

        void StartSpecial()
        {
            if (ActiveSpell == null)
            {
                // A single element has no special move: a little fizzle.
                Fx.Burst(AimOrigin, CurrentInfo, 12, 1f);
                Input.Haptic(true, 0.2f, 0.06f);
                return;
            }
            if (special != null || DenySwitch()) return;

            active.Exit();
            secondOwns = false;
            castMasked = true; // the trigger stays quiet during the special
            special = ComboSpecials.Create(ActiveSpell);
            special.Begin(this, ActiveSpell);
        }

        /// <summary>A four-element spell's fixed button: element 2, 3 or 4's advanced move (slot 1, 2, 3).</summary>
        void StartSlotMove(int slot)
        {
            if (special != null || DenySwitch()) return;
            var s = ActiveSpell;
            MagicElement e = slot == 1 ? s.B : slot == 2 ? s.C.Value : s.D.Value;
            active.Exit();
            secondOwns = false;
            castMasked = true;
            special = ComboSpecials.SingleMove(e);
            special.Begin(this, s);
        }

        /// <summary>A six-element spell's 5th and 6th elements: both advanced moves at the same time.</summary>
        void StartTogether()
        {
            if (special != null || DenySwitch()) return;
            var s = ActiveSpell;
            active.Exit();
            secondOwns = advancedOwns = false;
            castMasked = true;
            special = ComboSpecials.Together(s.E.Value, s.F.Value);
            special.Begin(this, s);
        }

        /// <summary>V: the spell's 3D shape (or BLAST shape), ridden with all its elements merged.</summary>
        void StartShapeRide()
        {
            if (special != null || DenySwitch()) return;
            var s = ActiveSpell;
            ElementLocomotion ride = s.Sketch.HasVehicle ? (ElementLocomotion)vehicleRide : blastRide;
            active.Exit();
            secondOwns = false;
            castMasked = true; // the trigger's basic move waits until the ride is over
            special = new ShapeRideSpecial(ride);
            special.Begin(this, s);
        }

        /// <summary>V (right stick click) held: what the shape rides use in place of the trigger.</summary>
        public bool ShapeHeld => Input.SpecialKeyHeld && !Wheel.IsOpen;

        /// <summary>Tab belongs to the advanced element's move (so the wheel is Shift + Tab), never in a four-element spell.</summary>
        bool TabForAdvanced => advancedMode != null && advancedMode.AllowAdvanced && advancedMode.AdvancedUsesTab;

        void EndSpecial()
        {
            if (special == null) return;
            special.End();
            special = null;

            // Back to the spell's own setup, the basic movement in charge.
            basicMode.UseInfo(ActiveSpell.BuildInfo(ActiveSpell.A));
            basicMode.AllowAdvanced = false;
            advancedMode.UseInfo(ActiveSpell.BuildInfo(ActiveSpell.B));
            advancedMode.AllowAdvanced = !ActiveSpell.IsQuad;
            if (ActiveSpell.IsQuad)
                foreach (var e in ActiveSpell.IsHexa
                    ? new[] { ActiveSpell.C.Value, ActiveSpell.D.Value, ActiveSpell.E.Value, ActiveSpell.F.Value }
                    : new[] { ActiveSpell.C.Value, ActiveSpell.D.Value })
                {
                    // Elements 3 and 4 only ran during the special or their button: back to their own setup.
                    modes[(int)e].UseInfo(null);
                    modes[(int)e].AllowAdvanced = true;
                }
            advancedOwns = secondOwns = false;
            castMasked = false;
            active = basicMode;
            Mods = ActiveSpell.ModifiersFor(active.Element);
            active.Enter();
            Input.TabIsFireBomb = TabForAdvanced;
        }

        /// <summary>The mode that plays an element (a special runs the modes of both its elements).</summary>
        public ElementLocomotion ModeOf(MagicElement e) => modes[(int)e];

        /// <summary>The stride while a special runs one of its parts.</summary>
        public void SetSpecialMods(SpellModifiers mods) => Mods = mods;

        // ------------------------------------------------------------------ spells: basic + advanced

        ElementLocomotion basicMode, advancedMode;
        BlastRide blastRide;
        VehicleRide vehicleRide;
        bool advancedOwns;
        bool castMasked;
        float ownTime;

        /// <summary>True while a spell's advanced movement (its second element) has the controls.</summary>
        public bool AdvancedActive => advancedOwns;

        /// <summary>
        /// The basic mode runs until the advanced element's button is pressed (Tab, Space, Shift ...): then
        /// the advanced mode takes over, with the trigger off, until its move is done, and hands back.
        /// </summary>
        void UpdateSpellOwner(float dt)
        {
            if (advancedMode == null) return;
            if (ActiveSpell.IsQuad)
            {
                // No hand-over by the element's own button: Z / X / C play the advanced moves. Tab is the
                // wheel (a basic mode's Enter may have claimed it for its own Tab move).
                Input.TabIsFireBomb = false;
                if (ActiveSpell.IsHexa) UpdateSecondBasic(dt);
                return;
            }
            ownTime += dt;
            if (!advancedOwns)
            {
                Input.TabIsFireBomb = TabForAdvanced; // Tab belongs to the advanced element
                if (advancedMode.AdvancedStart && basicMode.CanExit) HandOver(true);
            }
            else if (ownTime > 0.3f && !advancedMode.AdvancedBusy && advancedMode.CanExit)
            {
                HandOver(false);
            }
        }

        /// <summary>True while a six-element spell's 2nd element plays its basic move (left trigger / Z).</summary>
        bool secondOwns;
        float secondIdle;

        /// <summary>
        /// A six-element spell's 2nd element is a second BASIC move: the left trigger (Z) hands the movement to its
        /// mode, which reads that button as its trigger; once it is let go and the move can stop, back to the 1st.
        /// </summary>
        void UpdateSecondBasic(float dt)
        {
            ownTime += dt;
            if (!secondOwns)
            {
                if (Input.SecondCastPressed && basicMode.CanExit) SwapBasic(true);
                return;
            }
            secondIdle = Input.SecondCastHeld ? 0f : secondIdle + dt;
            if (secondIdle > 0.6f && advancedMode.CanExit) SwapBasic(false);
        }

        void SwapBasic(bool toSecond)
        {
            active.Exit();
            secondOwns = toSecond;
            secondIdle = 0f;
            active = toSecond ? advancedMode : basicMode;
            Mods = ActiveSpell.ModifiersFor(active.Element);
            active.Enter();
            ownTime = 0f;
            if (toSecond) Fx.Burst(Rig.BodyCenter, ElementDatabase.Get(advancedMode.Element), 20, 1.2f);
        }

        void HandOver(bool toAdvanced)
        {
            active.Exit();
            advancedOwns = toAdvanced;
            castMasked = toAdvanced;
            active = toAdvanced ? advancedMode : basicMode;
            Mods = ActiveSpell.ModifiersFor(active.Element);
            active.Enter();
            Input.TabIsFireBomb = TabForAdvanced;
            ownTime = 0f;
            if (toAdvanced)
            {
                Staff.Pulse(0.6f);
                Fx.Burst(Rig.BodyCenter, ElementDatabase.Get(advancedMode.Element), 30, 1.5f);
            }
        }

        // ------------------------------------------------------------------ helpers for modes

        /// <summary>Move input in the horizontal plane, relative to where the user looks.</summary>
        public Vector3 MoveDirFlat()
        {
            Vector2 m = Input.Move;
            Vector3 fwd = Vector3.ProjectOnPlane(Rig.Head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.ProjectOnPlane(Rig.Head.up, Vector3.up);
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            return Vector3.ClampMagnitude(right * m.x + fwd * m.y, 1f);
        }

        /// <summary>Move input in 3D: forward follows the gaze, including looking up or down.</summary>
        public Vector3 MoveDir3D()
        {
            Vector2 m = Input.Move;
            Vector3 dir = Rig.Head.right * m.x + Rig.Head.forward * m.y + Vector3.up * Input.Vertical;
            return Vector3.ClampMagnitude(dir, 1f);
        }

        public Vector3 AimOrigin => Staff.Tip.position;
        public Vector3 AimDir => Rig.RightAim.forward;

        // The trigger is off while a spell's advanced element has the controls (its basic cast belongs to the other one).
        // While a six-element spell's 2nd element has the movement, its basic move listens to the left trigger (Z).
        public bool CastHeld => secondOwns ? Input.SecondCastHeld && !Wheel.IsOpen : Input.CastHeld && !Wheel.IsOpen && !castMasked;
        public bool CastPressed => secondOwns ? Input.SecondCastPressed && !Wheel.IsOpen : Input.CastPressed && !Wheel.IsOpen && !castMasked;
        public bool CastReleased => secondOwns ? Input.SecondCastReleased : Input.CastReleased && !castMasked;

        public bool AimRaycast(float maxDistance, out RaycastHit hit)
        {
            return Physics.Raycast(AimOrigin, AimDir, out hit, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Accelerates the horizontal velocity toward the stick direction.</summary>
        public void Steer(float speed, float sharpness, float dt)
        {
            Vector3 move = MoveDirFlat();
            Vector3 target = move * speed;
            var mods = Mods;
            if (mods.Active)
            {
                // A custom spell reshapes the stride: its speed, how fast it gets going (acceleration),
                // how fast it stops (friction) and how well it steers in the air.
                target *= mods.Speed;
                sharpness *= !Grounded ? mods.AirControl : move.sqrMagnitude > 0.01f ? mods.Acceleration : mods.Friction;
                if (mods.Wobble > 0.01f && target.sqrMagnitude > 0.25f)
                {
                    // Unsteady spells sway from side to side.
                    float n = (Mathf.PerlinNoise(Time.time * 1.7f, 3.3f) - 0.5f) * 2f;
                    target += Vector3.Cross(Vector3.up, target.normalized) * n * mods.Wobble * 0.6f * target.magnitude;
                }
            }
            Vector3 h = new Vector3(Velocity.x, 0f, Velocity.z);
            h = Vector3.Lerp(h, target, MagicBuild.ExpLerp(sharpness, dt));
            Velocity.x = h.x;
            Velocity.z = h.z;
        }

        public void ApplyGravity(float scale, float dt, float terminal = -30f)
        {
            Velocity.y = Mathf.Max(Velocity.y - Gravity * scale * dt, terminal);
        }

        public void TryJump(float speed)
        {
            if (Input.JumpPressed && Grounded && !Wheel.IsOpen)
            {
                Velocity.y = speed;
                Grounded = false;
            }
        }

        /// <summary>Moves the capsule by velocity * dt, resolving collisions.</summary>
        public void Integrate(float dt)
        {
            Displace(Velocity * dt);
        }

        public void Displace(Vector3 delta)
        {
            if (!Controller.enabled)
            {
                transform.position += delta;
                Grounded = false;
                return;
            }

            LastFlags = Controller.Move(delta);
            Grounded = (LastFlags & CollisionFlags.Below) != 0;
            if (Grounded && Velocity.y < 0f) Velocity.y = -2f;            // stay glued to slopes
            if ((LastFlags & CollisionFlags.Above) != 0 && Velocity.y > 0f) Velocity.y = 0f;
        }

        /// <summary>For modes that move with the controller off and find the floor themselves.</summary>
        public void MarkGrounded() => Grounded = true;

        /// <summary>
        /// Moves the player across the world edge to the opposite side, keeping velocity (and flight).
        /// Modes that aim at points in the world are restarted, see <see cref="ElementLocomotion.KeepsStateOnWrap"/>.
        /// </summary>
        public void WrapTo(Vector3 feet)
        {
            bool restart = special == null && !active.KeepsStateOnWrap; // a special move keeps going
            Vector3 v = Velocity;
            if (restart) active.Exit();
            Teleport(feet);
            Velocity = v;
            if (restart) active.Enter();
            Fx.Burst(Rig.BodyCenter, CurrentInfo, 40, 2f);
        }

        /// <summary>
        /// Travels to another place (a realm gate): restarts the mode so casts aimed at the old place end,
        /// stops all motion, turns to face <paramref name="yaw"/> and makes the place the respawn point.
        /// </summary>
        public void TravelTo(Vector3 feet, float yaw)
        {
            EndSpecial(); // a running special move is cut short
            active.Exit();
            Velocity = Vector3.zero;
            Rig.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Teleport(feet);
            safePoint = feet;
            active.Enter();
            Fx.Flash(CurrentInfo.GlowColor, 0.7f);
            Fx.Burst(Rig.Feet + Vector3.up, CurrentInfo, 80, 3f, ring: true);
            Input.Haptic(false, 0.7f, 0.2f);
            Input.Haptic(true, 0.7f, 0.2f);
        }

        public void Teleport(Vector3 feet)
        {
            Rig.TeleportFeetTo(feet);
            Physics.SyncTransforms();
        }

        public bool BodyOverlapsWorld()
        {
            float r = Controller.radius * 0.9f;
            Vector3 c = Rig.BodyCenter;
            float half = Mathf.Max(0f, Controller.height * 0.5f - r);
            int mask = Physics.DefaultRaycastLayers;
            return Physics.CheckCapsule(c + Vector3.up * half, c - Vector3.up * half, r, mask, QueryTriggerInteraction.Ignore);
        }

        void TrackSafePoint(float dt)
        {
            safeTimer -= dt;
            if (Grounded && Controller.enabled && safeTimer <= 0f)
            {
                safeTimer = 0.5f;
                // Only remember spots with solid ground well under the whole capsule.
                Vector3 c = Rig.BodyCenter;
                bool solid = true;
                for (int i = 0; i < 4 && solid; i++)
                {
                    float a = i * Mathf.PI * 0.5f;
                    Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.6f;
                    solid = Physics.Raycast(c + o, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                }
                if (solid) safePoint = Rig.Feet;
            }
        }

        public void Respawn()
        {
            EndSpecial(); // a running special move is cut short
            active.Exit();
            Velocity = Vector3.zero;
            Teleport(safePoint.y > KillHeight + 5f ? safePoint + Vector3.up * 0.2f : spawnPoint);
            active.Enter();
            Fx.Flash(CurrentInfo.GlowColor, 0.8f);
            Fx.Burst(Rig.Feet + Vector3.up, CurrentInfo, 80, 3f);
        }
    }
}
