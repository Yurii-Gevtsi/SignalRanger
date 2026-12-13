using System;
using System.Collections.Generic;
using Game.Data.Progression;
using Game.Data.Save;

namespace Game.Progression
{
    /// <summary>
    /// Picks which weapon a "chip" (blueprint) reward applies to, wherever it is
    /// granted from - daily login, quests, loot chests. Per the economy design the
    /// target is random among weapons the player has unlocked and hasn't fully
    /// modernized yet (rank &lt; 10); a maxed-out weapon has nothing left to spend
    /// blueprints on, so it is never selected.
    /// </summary>
    public static class WeaponBlueprintRewardSelector
    {
        public static bool TrySelectEligibleWeaponId(SaveData saveData, Random random, out string weaponId)
        {
            weaponId = string.Empty;
            var candidates = new List<string>(EligibleWeaponIds(saveData));
            if (candidates.Count == 0)
            {
                return false;
            }

            random ??= new Random();
            weaponId = candidates[random.Next(candidates.Count)];
            return true;
        }

        internal static bool HasEligibleWeapon(SaveData saveData)
        {
            using var candidates = EligibleWeaponIds(saveData).GetEnumerator();
            return candidates.MoveNext();
        }

        private static IEnumerable<string> EligibleWeaponIds(SaveData saveData)
        {
            var inventory = saveData?.inventory;
            if (inventory?.unlockedWeaponIds == null)
            {
                yield break;
            }

            foreach (var id in inventory.unlockedWeaponIds)
            {
                if (!WeaponProgressionCatalog.TryGet(id, out _))
                {
                    continue;
                }

                var progress = inventory.weaponProgress?.Find(item => item != null && item.weaponId == id);
                if ((progress?.rank ?? 1) < 10)
                {
                    yield return id;
                }
            }
        }
    }
}
