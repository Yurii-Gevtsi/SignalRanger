using UnityEngine;

namespace Game.Gameplay.Battle.Weapons
{
    /// <summary>Physical placement scale, independent of camera zoom and launch power.</summary>
    public static class TitaniumBarrierRules
    {
        public const string WeaponId = "weapon.titanium-barrier";
        public const string SizeFeatureId = "size-unlock";
        public const float MinimumScale = 0.25f;
        public const float BaseWidth = 1.10f;
        public const float Thickness = .54f;
        public static Vector2 Size(float lengthScale) => new Vector2(BaseWidth * lengthScale, Thickness);

        public static float MaximumScale(bool sizeUnlocked, int radiusPurchases)
        {
            return sizeUnlocked ? 1.1f + Mathf.Clamp(radiusPurchases, 0, 4) * 0.1f : 1f;
        }

        public static float ClampScale(float requested, bool sizeUnlocked, int radiusPurchases)
        {
            return float.IsNaN(requested) || float.IsInfinity(requested)
                ? 1f : Mathf.Clamp(requested, MinimumScale, MaximumScale(sizeUnlocked, radiusPurchases));
        }

    }
}
