using Game.Core;
using Game.Data.Save;
using UnityEngine;

namespace Game.Gameplay.Battle.Visuals
{
    public static class PortalEquipmentVisuals
    {
        public static bool HasAccessories(string[] worn)
        {
            for (int slot = PortalGearCatalog.BootSlot; worn != null && slot < worn.Length; slot++)
                if (!string.IsNullOrEmpty(worn[slot])) return true;
            return false;
        }

        public static void Apply(RoundFighterRig rig, string[] worn)
        {
            if (!HasAccessories(worn)) return;
            var (boots, boot) = Load(PortalGearCatalog.BootSlot);
            var (gloves, glove) = Load(PortalGearCatalog.GloveSlot);
            var (artifact, weapon) = Load(PortalGearCatalog.WeaponSlot);
            var (shield, armor) = Load(PortalGearCatalog.ShieldSlot);
            Vector2? grip = glove is { hiltX: > 0, hiltY: > 0 }
                ? new Vector2((float)glove.hiltX / glove.w - .5f, .5f - (float)glove.hiltY / glove.h)
                : null;
            var handOffset = rig.SetIdleWearables(boots, gloves, artifact, glove?.gripAngle ?? 0f,
                glove?.inwardThumb ?? false, boot?.soleGap ?? 0f, grip);
            if (artifact)
                rig.SetIdleHandItem(true, artifact, new Vector2(weapon.w, weapon.h),
                    new Vector2((float)weapon.hiltX / weapon.w, 1f - (float)weapon.hiltY / weapon.h),
                    handOffset, weapon.gripAngle);
            if (shield)
                rig.SetIdleHandItem(false, shield, new Vector2(armor.w, armor.h), Vector2.one * .5f,
                    Vector2.right * armor.w * .31f);

            (Sprite sprite, PortalGearCatalog.Placement box) Load(int slot)
            {
                if (slot >= worn.Length || PortalGearCatalog.GetSet(worn[slot]) == null) return default;
                var key = PortalGearCatalog.Key(worn[slot], slot);
                return (Resources.Load<Sprite>(PortalGearCatalog.Path + key), PortalGearCatalog.Current.Rect(key));
            }
        }
    }
}
