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
        protected MagicFX Fx => L.Fx;

        public void Setup(MagicLocomotion owner)
        {
            L = owner;
            Info = ElementDatabase.Get(Element);
            OnSetup();
        }

        public abstract MagicElement Element { get; }

        /// <summary>False while the player must not switch away (e.g. inside a wall in shadow form).</summary>
        public virtual bool CanExit => true;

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
