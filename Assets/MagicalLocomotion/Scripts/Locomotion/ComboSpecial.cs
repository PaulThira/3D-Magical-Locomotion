using System;
using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// A custom spell's SPECIAL movement, started with Shift + Tab + Space (B + A + left thumbstick click on
    /// Quest). While it runs it owns the movement: the spell's modes are stopped and restarted when it ends.
    /// The default for every combo is <see cref="MergedSpecial"/>; a combo can get a move of its own by
    /// subclassing this and registering it in <see cref="ComboSpecials"/>.
    /// </summary>
    public abstract class ComboSpecial
    {
        protected MagicLocomotion L;
        protected CustomSpell Spell;
        protected MagicFX Fx => L.Fx;
        protected float Time0;
        protected float Age => Time.time - Time0;

        public void Begin(MagicLocomotion owner, CustomSpell spell)
        {
            L = owner;
            Spell = spell;
            Time0 = Time.time;
            OnBegin();
        }

        protected abstract void OnBegin();
        /// <summary>Moves the player for one frame. Return false when the move is over.</summary>
        public abstract bool Tick(float dt);
        /// <summary>Clean up (also called when the move is cut short: respawn, a gate, the creator).</summary>
        public virtual void End() { }
        /// <summary>Collisions while the special owns the movement.</summary>
        public virtual void OnControllerHit(ControllerColliderHit hit) { }

        protected void Haptic(float amplitude, float duration)
        {
            L.Input.Haptic(true, amplitude, duration);
            L.Input.Haptic(false, amplitude, duration);
        }
    }

    /// <summary>Which special move each combo has: <see cref="MergedSpecial"/> unless one is registered.</summary>
    public static class ComboSpecials
    {
        static readonly Dictionary<int, Func<ComboSpecial>> Moves = new Dictionary<int, Func<ComboSpecial>>
        {
            // A combo's own move replaces the merged one, e.g.:
            // { Key(MagicElement.Water, MagicElement.Fire), () => new SteamJet() },
        };

        static int Key(MagicElement a, MagicElement b)
        {
            int x = (int)a, y = (int)b;
            return x < y ? x * 16 + y : y * 16 + x;
        }

        public static ComboSpecial Create(CustomSpell spell)
            => !spell.IsQuad && Moves.TryGetValue(Key(spell.A, spell.B), out var make) ? make() : new MergedSpecial();

        /// <summary>
        /// One element's advanced move on its own, with its buttons pressed for you: a four-element spell's
        /// fixed button (Z / X / C) for element 2, 3 or 4.
        /// </summary>
        public static ComboSpecial SingleMove(MagicElement element) => new MergedSpecial(element);

        /// <summary>Two elements' advanced moves at the same time: a six-element spell's 5th and 6th.</summary>
        public static ComboSpecial Together(MagicElement a, MagicElement b) => new TogetherSpecial(a, b);

        /// <summary>E.g. "Fire Bomb into River Form".</summary>
        public static string NameFor(CustomSpell spell) => spell.Sketch != null && spell.Sketch.HasPath
            ? "Drawn Path into " + ElementMoves.Advanced(spell.SpecialSecond)
            : ElementMoves.Advanced(spell.SpecialFirst) + " into " + ElementMoves.Advanced(spell.SpecialSecond);
    }

    /// <summary>
    /// The special move: the advanced moves of BOTH elements merged, one after the other.
    ///   1. The first element's advanced move (its shape: Fire Bomb, Flight, River Form ...), in the
    ///      second element's colour.
    ///   2. As soon as that is done, the second element's advanced move as the finisher.
    /// Both run with both elements' movement components added together (<see cref="CustomSpell.SpecialStats"/>).
    ///
    /// Each move is played by its own element mode, with the special pressing that move's buttons for you
    /// (the stick still steers). Darkness' moon teleport works by day during a special.
    /// </summary>
    public class MergedSpecial : ComboSpecial
    {
        ElementLocomotion mode;
        MagicElement element;
        int part;          // 0: the first element's advanced move, 1: the second's
        float partStart;
        float PartAge => Time.time - partStart;
        int partFrame;     // frames since the part started

        // Set: just this element's advanced move, with the spell's normal stats and colours (no path, no merge).
        readonly MagicElement? single;

        public MergedSpecial() { }
        public MergedSpecial(MagicElement move) { single = move; }

        bool IsSingle => single.HasValue;
        int LastPart => IsSingle ? 0 : 1;
        MagicElement PartElement(int i) => IsSingle ? single.Value : i == 0 ? Spell.SpecialFirst : Spell.SpecialSecond;
        ElementInfo PartInfo(MagicElement e) => IsSingle ? Spell.BuildInfo(e) : Spell.SpecialInfo(e);
        SpellModifiers PartMods(MagicElement e) => IsSingle ? Spell.ModifiersFor(e) : Spell.SpecialModifiersFor(e);

        protected override void OnBegin()
        {
            if (IsSingle)
            {
                Fx.Burst(L.Rig.BodyCenter, ElementDatabase.Get(single.Value), 30, 1.5f);
                L.Staff.Pulse(0.6f);
                Haptic(0.5f, 0.08f);
                StartPart(0);
                return;
            }
            var colour = ElementDatabase.Get(Spell.SpecialSecond);
            Fx.Burst(L.Rig.BodyCenter, ElementDatabase.Get(Spell.SpecialFirst), 40, 2f, ring: true);
            Fx.Burst(L.Rig.BodyCenter, colour, 60, 2.5f, ring: true);
            Fx.Flash(colour.GlowColor, 0.3f);
            L.Staff.Pulse();
            Haptic(0.7f, 0.15f);
            StartPart(0);
        }

        void StartPart(int index)
        {
            part = index;
            partStart = Time.time;
            partFrame = 0;
            element = PartElement(index);

            // A drawn path replaces the first part: you fly the line you drew.
            if (index == 0 && !IsSingle && StartPath()) return;

            mode = L.ModeOf(element);
            mode.UseInfo(PartInfo(element));
            mode.AllowAdvanced = true;
            if (mode is ShadowPhase shadow) shadow.ForceMoon = true;
            L.SetSpecialMods(PartMods(element));
            mode.Enter();
            running = true;
            if (index == 1)
            {
                Fx.Burst(L.Rig.BodyCenter, PartInfo(element), 50, 2.5f, ring: true);
                L.Staff.Pulse(0.6f);
                Haptic(0.6f, 0.1f);
            }
        }

        void StopPart()
        {
            if (running) mode.Exit();
            running = false;
            followingPath = false;
            if (mode is ShadowPhase shadow) shadow.ForceMoon = false;
        }

        public override bool Tick(float dt)
        {
            if (followingPath)
            {
                bool over = PathTick(dt);
                partFrame++;
                if (!over) return true;
                StopPart();
                StartPart(1);
                return true;
            }

            if (part == 0 && partFrame == 0 && element == MagicElement.Earth && L.Grounded)
            {
                // The meteor dive needs the air: a stone hop first.
                L.Velocity.y = 12f;
                L.Teleport(L.Rig.Feet + Vector3.up * 0.15f);
            }

            PressButtons(element, PartAge);
            mode.Tick(dt);
            partFrame++;

            // The part is over when its move is done (or has run long enough).
            bool done = (PartAge > 0.45f && !mode.AdvancedBusy) || PartAge > MaxTime(element);
            if (!done) return true;
            StopPart();
            if (part < LastPart) { StartPart(part + 1); return true; }
            if (!IsSingle) Fx.Burst(L.Rig.Feet + Vector3.up * 0.2f, PartInfo(element), 60, 3f, ring: true);
            return false;
        }

        public override void End() => StopPart(); // also when cut short (respawn, a gate, the creator)

        public override void OnControllerHit(ControllerColliderHit hit)
        {
            if (running) mode.OnControllerHit(hit);
        }

        // ------------------------------------------------------------------ the drawn path

        bool running;            // a mode was entered for this part
        bool followingPath;
        readonly List<Vector3> path = new List<Vector3>();
        readonly List<float> pathDist = new List<float>();
        float travelled, pathSpeed, stuckTime;
        ElementInfo pathInfo;
        Vector3 pathShift, lastFeet;

        /// <summary>The ground (terrain or anything solid) under a point, or the point's own height if there is none.</summary>
        static float GroundY(Vector3 p)
        {
            var terrain = Terrain.activeTerrain;
            if (terrain != null) return terrain.SampleHeight(p) + terrain.transform.position.y;
            return Physics.Raycast(new Vector3(p.x, p.y + 300f, p.z), Vector3.down, out RaycastHit hit, 600f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.point.y : p.y;
        }

        /// <summary>
        /// Lays the spell's drawn path into the world: it starts at your feet, its +Z is where you look,
        /// one path unit is <see cref="SpellSketch.PathWorldScale"/> metres across and <see cref="SpellSketch.PathHeightScale"/> up, times the sketch's map scale.
        /// The height is above the ground under each point (at least 1.5 m), so a long path follows the hills.
        /// </summary>
        bool StartPath()
        {
            var sketch = Spell.Sketch;
            if (sketch == null || !sketch.HasPath) return false;
            var pts = sketch.PathPoints();
            Vector3 fwd = Vector3.ProjectOnPlane(L.Rig.Head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = L.transform.forward;
            Quaternion yaw = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            Vector3 start = L.Rig.Feet;
            float startLift = Mathf.Max(0f, start.y - GroundY(start));
            path.Clear();
            pathDist.Clear();
            float total = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 d = pts[i] - pts[0];
                Vector3 w = start + yaw * new Vector3(d.x * sketch.PathMetres, 0f, d.z * sketch.PathMetres);
                w.y = GroundY(w) + Mathf.Max(i == 0 ? 0f : 1.5f, startLift + d.y * sketch.PathHeightMetres);
                if (i > 0) total += (w - path[i - 1]).magnitude;
                path.Add(w);
                pathDist.Add(total);
            }
            if (total < 0.5f) return false;

            followingPath = true;
            running = false;
            travelled = 0f;
            stuckTime = 0f;
            // Long paths go faster: the flight takes about 14 s at most, however far you drew it.
            pathSpeed = Mathf.Max(12f + 6f * Spell.SpecialStats.Speed, total / 14f);
            pathShift = Vector3.zero;
            lastFeet = L.Rig.Feet;
            pathInfo = Spell.SpecialInfo(Spell.SpecialFirst); // the first element's shape, the second's colour
            L.SetSpecialMods(Spell.SpecialModifiersFor(Spell.SpecialFirst));
            Fx.Streak(start + Vector3.up, path[Mathf.Min(path.Count - 1, 3)] + Vector3.up, pathInfo, 20, 0.15f);
            return true;
        }

        Vector3 PathAt(float d, out Vector3 tangent)
        {
            int i = 1;
            while (i < path.Count - 1 && pathDist[i] < d) i++;
            float seg = Mathf.Max(0.0001f, pathDist[i] - pathDist[i - 1]);
            float t = Mathf.Clamp01((d - pathDist[i - 1]) / seg);
            tangent = (path[i] - path[i - 1]).normalized;
            return Vector3.Lerp(path[i - 1], path[i], t);
        }

        /// <summary>Flies along the path. True when it is over (the end, or the ground or a wall in the way).</summary>
        bool PathTick(float dt)
        {
            float total = pathDist[pathDist.Count - 1];
            travelled = Mathf.Min(total, travelled + pathSpeed * dt);
            // The world wraps at its edges: when that moves you across the map, the path moves with you.
            Vector3 jump = L.Rig.Feet - lastFeet;
            if (jump.sqrMagnitude > 50f * 50f) pathShift += jump;
            Vector3 target = PathAt(travelled, out Vector3 tangent) + pathShift;
            L.Velocity = Vector3.ClampMagnitude((target - L.Rig.Feet) / Mathf.Max(dt, 0.001f), pathSpeed * 2.5f);
            L.Integrate(dt);
            lastFeet = L.Rig.Feet;

            Vector3 body = L.Rig.BodyCenter;
            Fx.Streak(body, body - tangent * 1.2f, pathInfo, 3, 0.12f);
            if (partFrame % 6 == 0) Haptic(0.12f, 0.03f);

            stuckTime = (L.Rig.Feet - target).magnitude > Mathf.Max(2.5f, pathSpeed * 0.15f) ? stuckTime + dt : 0f;
            bool end = travelled >= total || stuckTime > 0.35f;
            if (end) L.Velocity = tangent * pathSpeed * 0.5f;
            return end;
        }

        static float MaxTime(MagicElement e)
        {
            switch (e)
            {
                case MagicElement.Electricity: return 5f;   // up into the clouds, a strike back down
                case MagicElement.Water: return 3.5f;       // river form, then take shape again
                case MagicElement.Air: return 4f;           // fly until you land, or this long
                case MagicElement.Fire: return 3.5f;        // charge, blast, fall
                case MagicElement.Earth: return 3.5f;       // dive and land
                default: return 2.5f;                       // prism dash, plant growth, moon teleport
            }
        }

        /// <summary>Presses the buttons of an element's advanced move, as the player would, by time.</summary>
        void PressButtons(MagicElement e, float t)
        {
            var input = L.Input;
            bool first = partFrame == 0;
            bool at(float s) => t >= s && t - Time.deltaTime < s;
            switch (e)
            {
                case MagicElement.Electricity: // Tab: up into the clouds; Tab again: strike down
                    input.Script(false, false, false, first || at(2.2f), false, false);
                    break;
                case MagicElement.Fire:        // hold Tab to charge the bomb, release to blast
                    input.Script(false, false, false, first, t < 0.6f, at(0.6f));
                    break;
                case MagicElement.Light:       // hold Space to aim the prism, release to dash
                    input.Script(first, t < 0.5f, false, false, false, false);
                    break;
                case MagicElement.Earth:       // Shift + Space in the air: meteor dive
                    input.Script(false, t > 0.12f, t > 0.12f, false, false, false);
                    break;
                case MagicElement.Nature:      // a direction + Space: plant growth
                    input.Script(first, first, false, false, false, false,
                        input.Move.sqrMagnitude < 0.04f ? Vector2.up : (Vector2?)null);
                    break;
                case MagicElement.Water:       // Tab: river form; Tab again: take shape
                    input.Script(false, false, false, first || at(2.4f), false, false);
                    break;
                case MagicElement.Darkness:    // hold Shift to aim, Space to go
                    input.Script(at(0.3f), at(0.3f), t < 0.35f, false, false, false);
                    break;
                case MagicElement.Air:         // Space: take off
                    input.Script(first, first, false, false, false, false);
                    break;
            }
        }

    }
}

namespace MagicalLocomotion
{
    /// <summary>
    /// A six-element spell's 5th and 6th elements, triggered together: both advanced moves start at once and run
    /// side by side, each with its buttons pressed for it in turn every frame. Over when both are done.
    /// </summary>
    public class TogetherSpecial : ComboSpecial
    {
        readonly MergedSpecial first, second;
        bool firstOn, secondOn;

        public TogetherSpecial(MagicElement a, MagicElement b)
        {
            first = new MergedSpecial(a);
            second = new MergedSpecial(b);
        }

        protected override void OnBegin()
        {
            first.Begin(L, Spell);
            second.Begin(L, Spell);
            firstOn = secondOn = true;
            Fx.Flash(Spell.GlowColor, 0.25f);
            Haptic(0.7f, 0.12f);
        }

        public override bool Tick(float dt)
        {
            // Each move reads the buttons it was given, so they take turns: press for one, run it, then the other.
            if (firstOn && !first.Tick(dt)) { first.End(); firstOn = false; }
            if (secondOn && !second.Tick(dt)) { second.End(); secondOn = false; }
            return firstOn || secondOn;
        }

        public override void End()
        {
            if (firstOn) first.End();
            if (secondOn) second.End();
            firstOn = secondOn = false;
        }

        public override void OnControllerHit(ControllerColliderHit hit)
        {
            if (firstOn) first.OnControllerHit(hit);
            if (secondOn) second.OnControllerHit(hit);
        }
    }
}
