using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Base class for one element's way of moving.
    /// Every mode has the same two layers, matching the slides' idea of "components of movement":
    ///   1. a base stride (thumbstick) whose speed / acceleration / weight is element-specific
    ///   2. a cast (right trigger) that is the element's signature movement spell
    /// </summary>
    public abstract class ElementLocomotion
    {
        protected MagicLocomotion L;
        protected ElementInfo Info;
        /// <summary>A shape ride's top speed, times (its surface element: see ShapeElements).</summary>
        public float RideSpeedScale = 1f;
        protected MagicFX Fx => L.Fx;

        public void Setup(MagicLocomotion owner)
        {
            L = owner;
            Info = ElementDatabase.Get(Element);
            OnSetup();
        }

        public abstract MagicElement Element { get; }

        /// <summary>
        /// Runs this mode with other stats (a custom spell: its gravity, steadiness and colours), or with
        /// the element's own stats again when <paramref name="info"/> is null.
        /// </summary>
        public void UseInfo(ElementInfo info) => Info = info ?? ElementDatabase.Get(Element);

        /// <summary>False while the player must not switch away (e.g. inside a wall in shadow form).</summary>
        public virtual bool CanExit => true;

        // ---- custom spells: basic movement from one element, advanced movement from another ----------

        /// <summary>
        /// False while this mode is a spell's BASIC movement: its advanced moves (Tab / Space / Shift ones,
        /// e.g. the fire bomb or Air's flight) stay off, because those buttons belong to the other element.
        /// </summary>
        public bool AllowAdvanced = true;

        /// <summary>The advanced move's button was pressed this frame (checked while another mode runs).</summary>
        public virtual bool AdvancedStart => false;

        /// <summary>True while the advanced move is still going (the mode keeps the controls until it ends).</summary>
        public virtual bool AdvancedBusy => false;

        /// <summary>The advanced move is on Tab (both thumbsticks on Quest), so the wheel moves to Shift + Tab.</summary>
        public virtual bool AdvancedUsesTab => false;

        protected virtual void OnSetup() { }
        public virtual void Enter() { }
        public virtual void Exit() { }
        public abstract void Tick(float dt);

        /// <summary>
        /// True if this mode keeps going unchanged when the player is wrapped to the other side of the
        /// world. False (default): the mode is restarted (Exit + Enter), which cancels casts that aim at
        /// points in the world (a vine anchor, a beam target, a pillar row) that are now far away.
        /// </summary>
        public virtual bool KeepsStateOnWrap => false;

        /// <summary>Called when the player's capsule bumps into a collider while this element is active.</summary>
        public virtual void OnControllerHit(ControllerColliderHit hit) { }

        // -------- shared helpers

        /// <summary>Standard grounded movement with the element's speed, acceleration and weight.</summary>
        protected void BaseStride(float speed, float sharpness, float jump, float dt)
        {
            L.Steer(speed, L.Grounded ? sharpness : sharpness * 0.35f, dt);
            L.ApplyGravity(Info.GravityScale, dt);
            L.TryJump(jump);
        }

        protected void Haptic(float amplitude, float duration, bool right = true) => L.Input.Haptic(right, amplitude, duration);

        static readonly RaycastHit[] groundHits = new RaycastHit[16];

        /// <summary>
        /// Height of the highest ground below <paramref name="p"/> (ignoring the player), or
        /// <paramref name="fallback"/> if there is none. Does not allocate, so it is fine every frame.
        /// </summary>
        protected float ProbeGround(Vector3 p, float fallback, float distance)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.5f, Vector3.down, groundHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                if (groundHits[i].collider.transform.IsChildOf(L.transform)) continue;
                if (groundHits[i].point.y > best) best = groundHits[i].point.y;
            }
            return float.IsNegativeInfinity(best) ? fallback : best;
        }

        protected Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-5f ? v.normalized : Vector3.zero;
        }

        protected static LineRenderer WorldLine(string name, Material mat, float width, Color color)
        {
            var lr = MagicBuild.Line(name, null, mat, width, color, worldSpace: true);
            lr.gameObject.SetActive(false);
            return lr;
        }
    }
}
