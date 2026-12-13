using Game.Core;
using Game.Data.Save;
using UnityEngine;

namespace Game.Gameplay.Battle.Visuals
{
    public static class PortalHeadwearVisuals
    {
        public static PortalGearSet EquippedSet(string[] worn) => worn != null && worn.Length > PortalGearCatalog.HeadSlot
            ? PortalGearCatalog.GetSet(worn[PortalGearCatalog.HeadSlot]) : null;

        public static (RoundFighterRig.Part Helmet, Sprite Body) Resolve(PortalGearSet item, string species)
        {
            var fit = item?.FitFor(species);
            if (fit == null) return default;

            var sprite = Resources.Load<Sprite>(PortalGearCatalog.Path + PortalGearCatalog.Key(item.id, PortalGearCatalog.HeadSlot));
            if (!sprite) return default;

            Sprite body = null;
            if (!item.showEars)
                body = string.IsNullOrEmpty(fit.bodySprite)
                    ? Resources.Load<Sprite>(RoundFighterRig.Art + species + "/body_earless")
                    : Resources.Load<Sprite>(PortalGearCatalog.Path + fit.bodySprite);

            return (new RoundFighterRig.Part
            {
                id = "helmet",
                artwork = sprite,
                x = fit.x + fit.width * .5f,
                y = fit.y + fit.height * .5f,
                width = fit.width,
                height = fit.height,
                pivot = new[] { .5f, .5f }
            }, body);
        }
    }
}
