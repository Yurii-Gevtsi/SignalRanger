using System.Collections.Generic;
using Game.Core;
using Game.Data.Save;
using Game.Gameplay.Battle.Visuals;
using UnityEngine;

namespace Game.App.Dungeon
{
    internal static class PortalGearArt
    {
        private static readonly Dictionary<string, Sprite> Sprites = new();
        public static Sprite Icon(string id)
        {
            if (!Sprites.TryGetValue(id, out var sprite))
                Sprites[id] = sprite = Resources.Load<Sprite>(PortalGearCatalog.Path + id);
            return sprite;
        }

        public static RoundFighterRig BuildFittingModel(Transform parent, string species, string[] worn)
        {
            var (helmet, body) = PortalHeadwearVisuals.Resolve(PortalHeadwearVisuals.EquippedSet(worn), species);
            var rig = RoundFighterRig.Create(parent, species, 1f, headwear: helmet, helmetedBody: body);
            PortalEquipmentVisuals.Apply(rig, worn);
            return rig;
        }

        public static RoundFighterRig Build(Transform parent, string[] worn, float height, string species = SaveCrewRoster.Starter)
        {
            var parts = new List<RoundFighterRig.Part>();
            const float scale = 385f / 452f;
            void Add(string node, string key, Rect? rect = null, Vector2? position = null,
                Vector2? localPivot = null, float angle = 0f)
            {
                if (string.IsNullOrEmpty(key)) return;
                var p = PortalGearCatalog.Current.Rect(key);
                var box = rect ?? new Rect(p.x, p.y, p.w, p.h);
                var pivot = localPivot ?? Vector2.one * .5f;
                var anchor = position ?? box.center;
                parts.Add(new RoundFighterRig.Part
                {
                    id = node,
                    artwork = Icon(key),
                    x = 250 + (anchor.x - 393) * scale,
                    y = 410 + (anchor.y - 514) * scale,
                    width = box.width * scale,
                    height = box.height * scale,
                    angle = angle,
                    pivot = new[] { pivot.x, pivot.y }
                });
            }
            var headwear = PortalHeadwearVisuals.EquippedSet(worn);
            var (helmet, body) = PortalHeadwearVisuals.Resolve(headwear, species);
            var blade = PortalGearCatalog.Current.Rect("plasma_weapon");
            var handle = new Vector2(blade.x + blade.hiltX, blade.y + blade.hiltY);
            bool starter = species == SaveCrewRoster.Starter;
            var idle = RoundFighterRig.ReadIdleParts(species);
            foreach (var part in idle)
                if (part.id != "idle_near") parts.Add(part);
            RoundFighterRig.Part grip = null;
            if (starter)
            {
                if (helmet == null)
                {
                    var restingBody = System.Array.Find(idle, part => part.id == "body_skin");
                    restingBody.artwork = Icon(headwear != null && !headwear.showEars ? "body_helmeted" : "body");
                    if (headwear != null) Add("helmet", PortalGearCatalog.Key(headwear.id, PortalGearCatalog.HeadSlot));
                }
            }
            else
            {
                var hand = System.Array.Find(idle, p => p.id == "idle_near");
                // The authored free hand is also the resting wrist of the sword arm.
                handle = new Vector2(393 + (hand.x - 250) / scale, 514 + (hand.y - 410) / scale);
                grip = RoundFighterRig.ReadWeaponHand(species);
                grip.id = "sword_near";
                grip.x = hand.x;
                grip.y = hand.y;
            }

            Add("weapon", "plasma_weapon", position: handle,
                localPivot: new Vector2((float)blade.hiltX / blade.w, (float)blade.hiltY / blade.h));
            if (starter)
                Add("sword_near", "grip", position: handle, localPivot: new Vector2(.5f, .47f),
                    angle: PortalGearCatalog.Current.Rect("grip").gripAngle);
            else parts.Add(grip);
            return RoundFighterRig.Create(parent, starter ? "raccoon_dungeon" : species, height, sword: true,
                swordParts: parts.ToArray(), headwear: helmet, helmetedBody: body);
        }
    }
}

