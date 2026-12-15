using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Data.Save
{
    [Serializable]
    public sealed class PortalWardrobe
    {
        public int tokens = 190;
        public List<string> owned = new();
        public string[] equipped = new string[PortalGearCatalog.Slots.Length];
        // Keep the historical raccoon array and crew field names for existing saves.
        [Serializable]
        private sealed class CrewLoadout
        {
            public string species;
            public string hat;
            public string[] items;
        }

        [SerializeField] private List<CrewLoadout> crewHeadwear = new();

        public string HeadwearFor(string species) => LoadoutFor(species)[PortalGearCatalog.HeadSlot];

        public string[] LoadoutFor(string species)
        {
            var items = species == SaveCrewRoster.Starter ? equipped : FindCrew(species)?.items;
            return items ?? new string[PortalGearCatalog.Slots.Length];
        }

        private CrewLoadout FindCrew(string species) => crewHeadwear?.Find(entry => entry?.species == species);

        public void Normalize()
        {
            owned ??= new List<string>();
            RefundRetiredEquipment();
            var receipts = new HashSet<string>();
            owned.RemoveAll(key => !receipts.Add(key));
            Array.Resize(ref equipped, PortalGearCatalog.Slots.Length);
            crewHeadwear ??= new List<CrewLoadout>();
            var fighters = new HashSet<string> { SaveCrewRoster.Starter };
            crewHeadwear.RemoveAll(entry => entry == null || !IsPlayable(entry.species) || !fighters.Add(entry.species));

            // Older versions could assign the same purchase more than once.
            // Preserve the raccoon, then the first valid crew assignment.
            var assigned = new HashSet<string>();
            NormalizeLoadout(equipped, assigned);
            foreach (var entry in crewHeadwear)
            {
                Array.Resize(ref entry.items, PortalGearCatalog.Slots.Length);
                if (string.IsNullOrEmpty(entry.items[PortalGearCatalog.HeadSlot]))
                    entry.items[PortalGearCatalog.HeadSlot] = entry.hat;
                entry.hat = null;
                NormalizeLoadout(entry.items, assigned);
            }
            tokens = Math.Max(0, tokens);
        }

        private void NormalizeLoadout(string[] items, HashSet<string> assigned)
        {
            for (int slot = 0; slot < items.Length; slot++)
            {
                var id = items[slot];
                if (!Owns(id, slot) || !assigned.Add(PortalGearCatalog.Key(id, slot)))
                    items[slot] = "";
            }
        }

        // Retired receipts are consumed once, including profiles that still have belts or eyes.
        private void RefundRetiredEquipment()
        {
            var retired = new HashSet<string>();
            foreach (var key in owned)
            {
                if (string.IsNullOrEmpty(key) || retired.Contains(key)) continue;
                int split = key.LastIndexOf('_');
                if (split <= 0) continue;
                int tier = RetiredTier(key[..split]);
                if (tier == 0) continue;
                retired.Add(key);
                int basePrice = key[(split + 1)..] switch
                {
                    "helmet" => 90, "boots" => 55, "gloves" => 70, "weapon" => 130,
                    "shield" => 100, "belt" => 65, "eye" => 80, _ => 0
                };
                // Every pre-retirement profile received these two items for free.
                if (key is "ice_boots" or "ice_weapon") continue;
                tokens = (int)Math.Min(int.MaxValue, (long)Math.Max(0, tokens) + basePrice * (tier + 1) / 2);
            }
            owned.RemoveAll(key => string.IsNullOrEmpty(key) || retired.Contains(key));
        }

        private static int RetiredTier(string id) => id switch
        {
            "arena" or "ice" or "basalt" or "mine" or "dive" or "sapper" or "dock" or "gate" or "pilot" => 1,
            "spore" or "index" or "forge" or "port" or "holo" or "visitor" or "eva" or "bio" or "web" or "raid" or "convoy" => 2,
            "grav" or "sun" or "neural" or "ronin" or "dream" or "prism" or "reactor" or "storm" or "oracle" => 3,
            _ => 0
        };

        public bool Owns(string set, int slot) => PortalGearCatalog.IsSlot(slot)
            && PortalGearCatalog.GetSet(set) != null && owned.Contains(PortalGearCatalog.Key(set, slot));

        public bool Buy(string set, int slot, bool waiveCost = false)
        {
            var item = PortalGearCatalog.GetSet(set);
            if (item == null || !PortalGearCatalog.IsSlot(slot) || Owns(set, slot)) return false;
            int price = waiveCost ? 0 : item.Price(slot);
            if (tokens < price) return false;
            tokens -= price;
            owned.Add(PortalGearCatalog.Key(set, slot));
            return true;
        }

        public string EquippedByOther(string set, int slot, string species)
        {
            if (!PortalGearCatalog.IsSlot(slot) || string.IsNullOrEmpty(set)) return null;
            if (species != SaveCrewRoster.Starter && At(equipped, slot) == set) return SaveCrewRoster.Starter;
            return crewHeadwear?.Find(entry => entry.species != species && At(entry.items, slot) == set)?.species;
        }

        public bool CanEquip(string set, int slot, string species = SaveCrewRoster.Starter) =>
            PortalGearCatalog.IsSlot(slot) && IsPlayable(species)
            && (string.IsNullOrEmpty(set) || Owns(set, slot) && EquippedByOther(set, slot, species) == null);

        public bool Apply(string set, int slot, bool purchase, Action persist, string species = SaveCrewRoster.Starter)
        {
            if (!PortalGearCatalog.IsSlot(slot) || !IsPlayable(species)) return false;
            string previous = At(LoadoutFor(species), slot);
            int balance = tokens;
            bool buying = purchase && !Owns(set, slot) && !string.IsNullOrEmpty(set);
            if (buying && !Buy(set, slot)) return false;
            if (!Equip(set, slot, species))
            {
                RollBackPurchase();
                return false;
            }
            try { persist(); }
            catch
            {
                Assign(previous, slot, species);
                RollBackPurchase();
                throw;
            }
            return true;

            void RollBackPurchase()
            {
                if (!buying) return;
                tokens = balance;
                owned.Remove(PortalGearCatalog.Key(set, slot));
            }
        }

        private static bool IsPlayable(string species) => Array.IndexOf(Game.Core.RoundFighterRig.Playable, species) >= 0;
        private static string At(string[] items, int slot) => items != null && slot < items.Length ? items[slot] : null;

        public bool Equip(string set, int slot, string species = SaveCrewRoster.Starter)
        {
            if (!CanEquip(set, slot, species)) return false;
            Assign(set, slot, species);
            return true;
        }

        private void Assign(string set, int slot, string species)
        {
            if (species == SaveCrewRoster.Starter)
            {
                equipped[slot] = set ?? "";
                return;
            }
            crewHeadwear ??= new List<CrewLoadout>();
            var current = FindCrew(species);
            if (current == null)
            {
                if (string.IsNullOrEmpty(set)) return;
                current = new CrewLoadout { species = species, items = new string[PortalGearCatalog.Slots.Length] };
                crewHeadwear.Add(current);
            }
            current.items[slot] = set ?? "";
        }
    }

    [Serializable]
    public struct PortalStats
    {
        public int hp, armor, damage, crit, dodge;
        public PortalStats(int hp, int armor, int damage, int crit, int dodge)
        {
            this.hp = hp; this.armor = armor; this.damage = damage; this.crit = crit; this.dodge = dodge;
        }
        public static PortalStats operator +(PortalStats a, PortalStats b) =>
            new(a.hp + b.hp, a.armor + b.armor, a.damage + b.damage, a.crit + b.crit, a.dodge + b.dodge);

        public int Outgoing(float roll, bool power) =>
            Mathf.RoundToInt(damage * (roll < crit / 100f ? 1.5f : 1f) * (power ? 1.3f : 1f));
        public int Incoming(int hit, float roll) =>
            roll < dodge / 100f ? 0 : Mathf.Max(1, Mathf.RoundToInt(hit * 32f / (32f + armor)));
    }

    [Serializable]
    public sealed class PortalGearSet
    {
        public string id;
        public bool showEars;
        [Serializable] public sealed class HeadFit
        {
            public string species, bodySprite;
            public float x, y, width, height;
        }
        public HeadFit[] fits;
        public HeadFit FitFor(string species) => fits == null ? null : Array.Find(fits, fit => fit.species == species);

        public int Price(int slot) => slot switch
        {
            PortalGearCatalog.HeadSlot => 90,
            PortalGearCatalog.BootSlot => 55,
            PortalGearCatalog.GloveSlot => 70,
            PortalGearCatalog.WeaponSlot => 130,
            PortalGearCatalog.ShieldSlot => 100,
            _ => 0
        };

        public PortalStats Item(int slot) => slot switch
        {
            PortalGearCatalog.HeadSlot => new PortalStats(4, 3, 0, 0, 0),
            PortalGearCatalog.BootSlot => new PortalStats(0, 0, 0, 0, 1),
            PortalGearCatalog.GloveSlot => new PortalStats(0, 0, 0, 1, 0),
            PortalGearCatalog.WeaponSlot => new PortalStats(0, 0, 3, 0, 0),
            PortalGearCatalog.ShieldSlot => new PortalStats(0, 5, 0, 0, 0),
            _ => default
        };
    }

    [Serializable]
    public sealed class PortalGearCatalog
    {
        public const string Path = "Visuals/PortalGear/";
        // Serialized slot order also applies to profiles from earlier collections.
        public static readonly string[] Slots = { "helmet", "boots", "gloves", "weapon", "shield" };
        public const int HeadSlot = 0, BootSlot = 1, GloveSlot = 2, WeaponSlot = 3, ShieldSlot = 4;
        public static bool IsSlot(int slot) => (uint)slot < Slots.Length;
        [Serializable] public sealed class Placement
        {
            public string id;
            public int x, y, w, h;
            // Item-local pixels from the top left, at the center of the grip.
            public int hiltX, hiltY;
            // Rotation for the held prop or its glove in the resting pose.
            public float gripAngle;
            public bool inwardThumb;
            public float soleGap;
        }
        public PortalGearSet[] sets;
        public Placement[] rects;
        private static PortalGearCatalog _current;
        private readonly Dictionary<string, Placement> placements = new();
        public static PortalGearCatalog Current
        {
            get
            {
                if (_current != null) return _current;
                _current = JsonUtility.FromJson<PortalGearCatalog>(Resources.Load<TextAsset>(Path + "catalog").text);
                foreach (var rect in _current.rects) _current.placements[rect.id] = rect;
                return _current;
            }
        }
        public Placement Rect(string key) => placements[key];
        public static string Key(string set, int slot) => set + "_" + Slots[slot];
        public static string NameKey(string set, int slot) =>
            slot == HeadSlot ? "portalGear.set." + set : "portalGear.item." + Key(set, slot);
        public static PortalGearSet GetSet(string id) =>
            string.IsNullOrEmpty(id) ? null : Array.Find(Current.sets, s => s.id == id);
        public static PortalStats Resolve(string[] worn)
        {
            var stats = new PortalStats(96, 0, 15, 5, 2);
            for (int slot = 0; worn != null && slot < Math.Min(worn.Length, Slots.Length); slot++)
                if (GetSet(worn[slot]) is PortalGearSet item) stats += item.Item(slot);
            stats.crit = Mathf.Min(45, stats.crit);
            stats.dodge = Mathf.Min(32, stats.dodge);
            return stats;
        }
    }
}

