using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// NATURE - the hooked vine feeds the plants. While your vine is hooked to a plant or tree, every
    /// plant around the anchor grows <see cref="HookGrowthPerSecond"/> times bigger each second, and the
    /// number of plants there multiplies by the same factor each second (new lush plants sprout among
    /// them). Capped at <see cref="MaxHookSize"/> and <see cref="MaxHookPlants"/> so the world (and the
    /// Quest) survives. What grew stays when you let go.
    /// </summary>
    public partial class VerdantVine
    {
        /// <summary>Size and number multiplier per second hooked (4 = 4x bigger and 4x more every second).</summary>
        public static float HookGrowthPerSecond = 4f;
        /// <summary>Radius around the anchor (m) whose plants grow.</summary>
        public static float HookAreaRadius = 7f;
        /// <summary>Largest size multiplier (16 = two seconds of 4x).</summary>
        public static float MaxHookSize = 16f;
        /// <summary>Most plants in the hooked area (the count stops multiplying there).</summary>
        public static int MaxHookPlants = 400;
        const int MaxSproutsPerFrame = 12;

        readonly List<GrowingPlant> hooked = new List<GrowingPlant>();
        float hookTime;
        int hookStartCount, hookSprouted;
        Vector3 hookGround;
        float hookFxTimer;

        void BeginHookGrowth()
        {
            hooked.Clear();
            hookTime = 0f;
            hookSprouted = 0;
            hooked.AddRange(GrownPlants.PlantsNear(anchor, HookAreaRadius));
            foreach (var g in hooked) g.HookBase = g.Target;
            hookStartCount = Mathf.Max(3, hooked.Count);
            if (!GrownPlants.Ground(anchor, out hookGround)) hookGround = anchor;
        }

        void HookGrowthTick(float dt)
        {
            if (hooked.Count == 0 && hookStartCount == 0) return;
            hookTime += dt;
            float factor = Mathf.Pow(HookGrowthPerSecond, hookTime);
            float size = Mathf.Min(MaxHookSize, factor);

            // Bigger: everything in the area, 4x per second.
            foreach (var g in hooked)
                if (g != null) g.Target = g.HookBase * size;

            // More: the count multiplies by 4 each second; new lush plants sprout in the area at the
            // area's current size, and grow on with it.
            int wanted = Mathf.Min(MaxHookPlants, Mathf.FloorToInt(hookStartCount * factor)) - hookStartCount;
            int sprouts = 0;
            while (hookSprouted < wanted && sprouts < MaxSproutsPerFrame)
            {
                hookSprouted++;
                float a = Random.value * Mathf.PI * 2f, d = Mathf.Sqrt(Random.value) * HookAreaRadius;
                Vector3 p = hookGround + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                if (!GrownPlants.Ground(p, out p)) continue;
                var g = GrownPlants.SpawnLush(p, 1f);
                if (g == null) continue;
                g.HookBase = g.Target;
                g.Target = g.HookBase * size;
                hooked.Add(g);
                sprouts++;
            }

            hookFxTimer -= dt;
            if (hookFxTimer <= 0f)
            {
                hookFxTimer = 0.1f;
                Vector3 p = hookGround + Random.insideUnitSphere * HookAreaRadius;
                p.y = hookGround.y + Random.value * 2f * Mathf.Min(size, 6f);
                Fx.Burst(p, Info, 4 + Mathf.Min(20, sprouts * 2), 1.5f, false, 0.08f + 0.02f * Mathf.Min(size, 6f));
                if (size < MaxHookSize) Haptic(0.15f + 0.05f * Mathf.Log(size + 1f, 2f), 0.05f, false);
            }
        }

        void EndHookGrowth()
        {
            if (hooked.Count > 0 || hookSprouted > 0)
            {
                ChromeGarden.Invalidate();   // the plants changed size: Light's mirrors must be measured again
                ShadowCasters.Refresh();     // and so must Darkness's shadows
            }
            hooked.Clear();
            hookStartCount = 0;
            hookSprouted = 0;
        }
    }
}
