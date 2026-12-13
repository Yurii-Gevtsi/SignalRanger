using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Data.Progression;
using UnityEngine;

namespace Game.App
{
    internal sealed class FestiveRewardOffer
    {
        internal const string ConfigKey = "festive_reward_offer";
        private const string Source = "rewards.festive";
        private const DateTimeStyles UtcStyles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;

        internal enum Kind { Credits, Crystals, SupplyChest, SuperChest, Experience }
        internal readonly struct Reward
        {
            internal Reward(Kind kind, int amount)
            {
                Kind = kind;
                Amount = amount;
            }

            internal Kind Kind { get; }
            internal int Amount { get; }
        }

        [Serializable]
        private sealed class Definition
        {
            public string id;
            public string startsUtc;
            public string endsUtc;
            public Item[] rewards;
        }

        [Serializable]
        private sealed class Item
        {
            public string kind;
            public int amount;
        }

        private readonly string _id;
        private readonly DateTime _startsUtc;
        private readonly DateTime _endsUtc;
        internal IReadOnlyList<Reward> Rewards { get; }

        private FestiveRewardOffer(string id, DateTime startsUtc, DateTime endsUtc, Reward[] rewards)
        {
            _id = id;
            _startsUtc = startsUtc;
            _endsUtc = endsUtc;
            Rewards = rewards;
        }

        internal static FestiveRewardOffer Pending()
        {
            var json = AppServices.RemoteConfig?.GetString(ConfigKey, string.Empty);
            if (string.IsNullOrWhiteSpace(json))
                return null;

            Definition definition;
            try { definition = JsonUtility.FromJson<Definition>(json); }
            catch (ArgumentException) { return null; }

            if (definition == null || string.IsNullOrWhiteSpace(definition.id) || definition.id.Length > 100
                || definition.rewards == null || definition.rewards.Length == 0
                || !DateTime.TryParse(definition.startsUtc, CultureInfo.InvariantCulture, UtcStyles, out var starts)
                || !DateTime.TryParse(definition.endsUtc, CultureInfo.InvariantCulture, UtcStyles, out var ends)
                || starts >= ends)
                return null;

            var rewards = new Reward[definition.rewards.Length];
            var kinds = new HashSet<Kind>();
            for (int i = 0; i < rewards.Length; i++)
            {
                var item = definition.rewards[i];
                var kind = item?.kind switch
                {
                    "credits" => Kind.Credits,
                    "crystals" => Kind.Crystals,
                    "supplyChest" => Kind.SupplyChest,
                    "superChest" => Kind.SuperChest,
                    "experience" => Kind.Experience,
                    _ => (Kind?)null
                };
                if (!kind.HasValue || item.amount <= 0 || !kinds.Add(kind.Value))
                    return null;
                rewards[i] = new Reward(kind.Value, item.amount);
            }

            var offer = new FestiveRewardOffer(definition.id.Trim(), starts, ends, rewards);
            return offer.IsAvailable() ? offer : null;
        }

        private bool IsAvailable()
        {
            var now = AppServices.ServerTime?.UtcNow ?? DateTime.UtcNow;
            var save = AppServices.SaveService?.Current;
            return save != null && now >= _startsUtc && now < _endsUtc
                && !save.activity.claimedFestiveRewardIds.Contains(_id);
        }

        internal bool TryClaim()
        {
            if (!IsAvailable() || AppServices.Economy == null)
                return false;

            var saveService = AppServices.SaveService;
            var save = saveService.Current;
            int credits = Amount(Kind.Credits);
            int crystals = Amount(Kind.Crystals);
            int experience = Amount(Kind.Experience);
            int supplyChests = Amount(Kind.SupplyChest);
            int superChests = Amount(Kind.SuperChest);
            if ((long)save.economy.softCurrency + credits > int.MaxValue
                || (long)save.economy.premiumCurrency + crystals > int.MaxValue
                || (long)save.profile.commanderExperience + experience > int.MaxValue
                || (long)save.inventory.supplyChests + supplyChests > int.MaxValue
                || (long)save.inventory.superChests + superChests > int.MaxValue)
                return false;

            var transactionId = Source + "." + _id;
            save.activity.claimedFestiveRewardIds.Add(_id);
            save.inventory.supplyChests += supplyChests;
            save.inventory.superChests += superChests;
            if (credits > 0 || experience > 0)
                AppServices.Economy.Grant(new ProgressionReward(credits, experience, 0), Source, _id, transactionId + ".progression");
            if (crystals > 0)
                AppServices.Economy.GrantPremium(crystals, Source, _id, transactionId + ".crystals");
            saveService.Save(save);
            return true;
        }

        private int Amount(Kind kind)
        {
            foreach (var reward in Rewards)
                if (reward.Kind == kind) return reward.Amount;
            return 0;
        }
    }
}
