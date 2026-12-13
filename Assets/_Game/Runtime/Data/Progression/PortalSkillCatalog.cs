using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Game.Data.Progression
{
    public static class PortalSkillCatalog
    {
        [Serializable] private sealed class Manifest { public int[] rarities; }
        public const int Count = 100;
        // 0 common, 1 rare, 2 unique, 3 epic, 4 legendary.
        public const int Tiers = 5;
        private static readonly Sprite[] Art = new Sprite[Count + 1];
        private static int[] _rarities;

        public static string Code(this PortalSkill skill) => ((int)skill).ToString("D3", CultureInfo.InvariantCulture);
        public static string NameKey(this PortalSkill skill) => "portalSkill." + skill.Code() + ".name";
        public static string DescriptionKey(this PortalSkill skill) => "portalSkill." + skill.Code() + ".desc";
        public static int Rarity(this PortalSkill skill)
        {
            _rarities ??= JsonUtility.FromJson<Manifest>(Resources.Load<TextAsset>("PortalSkills/catalog").text).rarities;
            return _rarities[(int)skill - 1];
        }
        // Drop groups used by draw guarantees: 0 common, 1 rare/unique, 2 epic/legendary.
        public static int GroupOf(int rarity) => rarity <= 0 ? 0 : rarity <= 2 ? 1 : 2;
        public static int DropGroup(this PortalSkill skill) => GroupOf(skill.Rarity());
        public static Sprite Illustration(this PortalSkill skill)
        {
            int index = (int)skill;
            if (!Art[index]) Art[index] = Resources.Load<Sprite>("PortalSkills/" + skill.Code());
            return Art[index];
        }
    }
}
