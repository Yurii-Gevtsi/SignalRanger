using System;
using System.Linq;
using Game.Data.Save;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Progression
{
    public sealed class PortalGearTests
    {
        [Test]
        public void CatalogContainsAllSeventyFiveApprovedItems()
        {
            var sets = PortalGearCatalog.Current.sets;
            var expected = "centurion pharaoh trickster stovepipe samurai pirate astronaut caesar crusader wizard cowboy ninja thunder infernal druid".Split(' ');
            Assert.That(sets.Select(s => s.id), Is.EquivalentTo(expected));
            foreach (var set in sets)
                for (int slot = 0; slot < PortalGearCatalog.Slots.Length; slot++)
                {
                    string key = PortalGearCatalog.Key(set.id, slot);
                    Assert.That(Resources.Load<Sprite>(PortalGearCatalog.Path + key), Is.Not.Null, key);
                    Assert.That(PortalGearCatalog.Current.Rect(key).w, Is.Positive, key);
                    Assert.That(set.Price(slot), Is.Positive, key);
                }
        }

        [Test]
        public void PurchaseAndWearRoundTripWithoutRepeatingStarterGrants()
        {
            var old = SaveDataSerializer.FromJson("{\"schemaVersion\":9,\"inventory\":{\"selectedSpecies\":\"dragon\"}}");
            Assert.That(old.inventory.selectedSpecies, Is.EqualTo("dragon"));
            var wardrobe = old.inventory.portalGear;
            Assert.That(wardrobe.tokens, Is.EqualTo(190));
            Assert.That(wardrobe.Equip("centurion", 0), Is.False);
            Assert.That(wardrobe.Buy("storm", 4), Is.False);
            Assert.That(wardrobe.Buy("centurion", 0), Is.True);
            Assert.That(wardrobe.Buy("centurion", 0), Is.False);
            Assert.That(wardrobe.Equip("centurion", 0), Is.True);
            var restored = SaveDataSerializer.FromJson(SaveDataSerializer.ToJson(old)).inventory.portalGear;
            Assert.That(restored.tokens, Is.EqualTo(100));
            Assert.That(restored.equipped[0], Is.EqualTo("centurion"));
            Assert.That(restored.equipped[3], Is.Null.Or.Empty);
            Assert.That(restored.Equip("", 0), Is.True);
            Assert.That(restored.Owns("centurion", 0), Is.True);
        }

        [Test]
        public void FailedWriteCanRetryWithoutChargingTwice()
        {
            var wardrobe = new PortalWardrobe();
            Assert.Throws<System.IO.IOException>(() => wardrobe.Apply("centurion", 0, true,
                () => throw new System.IO.IOException()));
            Assert.That(wardrobe.tokens, Is.EqualTo(190));
            Assert.That(wardrobe.Owns("centurion", 0), Is.False);
            Assert.That(wardrobe.equipped[0], Is.Null.Or.Empty);
            Assert.That(wardrobe.Apply("centurion", 0, true, () => { }), Is.True);
            Assert.That(wardrobe.Apply("centurion", 0, true, () => { }), Is.True);
            Assert.That(wardrobe.tokens, Is.EqualTo(100));
        }

        [Test]
        public void CrewHeadwearIsIndependentAndRollsBackOnFailedWrite()
        {
            var data = SaveData.CreateNew();
            var wardrobe = data.inventory.portalGear;
            Assert.That(wardrobe.Apply("centurion", 0, true, () => { }), Is.True);
            Assert.That(wardrobe.HeadwearFor("golem"), Is.Null.Or.Empty);
            Assert.Throws<System.IO.IOException>(() => wardrobe.Apply("pirate", 0, true,
                () => throw new System.IO.IOException(), "golem"));
            Assert.That(wardrobe.Owns("pirate", 0), Is.False);
            Assert.That(wardrobe.tokens, Is.EqualTo(100));
            Assert.That(wardrobe.Apply("pirate", 0, true, () => { }, "golem"), Is.True);
            Assert.That(wardrobe.Equip("pirate", 0, "dragon"), Is.False);
            Assert.That(wardrobe.Equip("", 0, "golem"), Is.True);
            Assert.That(wardrobe.Equip("pirate", 0, "dragon"), Is.True);
            var saved = SaveDataSerializer.FromJson(SaveDataSerializer.ToJson(data)).inventory.portalGear;
            Assert.That(saved.HeadwearFor("raccoon"), Is.EqualTo("centurion"));
            Assert.That(saved.HeadwearFor("golem"), Is.Null.Or.Empty);
            Assert.That(saved.HeadwearFor("dragon"), Is.EqualTo("pirate"));
            Assert.That(saved.Equip("centurion", 0, "invalid"), Is.False);
            Assert.That(saved.tokens, Is.EqualTo(10));
        }

        [Test]
        public void MixedEquipmentContributesItsSlotSpecificStats()
        {
            var baseStats = PortalGearCatalog.Resolve(new string[5]);
            var hat = PortalGearCatalog.GetSet("samurai");
            var stats = PortalGearCatalog.Resolve(new[] { "samurai", "ice", "samurai", "pharaoh", "druid" });
            Assert.That(stats, Is.EqualTo(baseStats + hat.Item(0) + hat.Item(2) + hat.Item(3) + hat.Item(4)));
            Assert.That(stats.Incoming(30, 1), Is.LessThan(baseStats.Incoming(30, 1)));
            Assert.That(stats.Outgoing(1, false), Is.GreaterThan(baseStats.damage));
        }

        [Test]
        public void RetiredPurchasesRefundOnceWithoutPayingForFreeStarterItems()
        {
            var wardrobe = new PortalWardrobe { tokens = 10, owned = new()
                { "ice_weapon", "ice_boots", "arena_helmet", "arena_helmet", "storm_gloves", "prism_shield", "samurai_helmet" },
                equipped = new[] { "samurai", "ice", "storm", "ice", "prism" } };
            wardrobe.Normalize();
            wardrobe.Normalize();
            Assert.That(wardrobe.tokens, Is.EqualTo(10 + 90 + 140 + 200));
            Assert.That(wardrobe.owned, Is.EquivalentTo(new[] { "samurai_helmet" }));
            Assert.That(wardrobe.equipped, Is.EqualTo(new[] { "samurai", "", "", "", "" }));
        }

        [Test]
        public void EachSlotEnforcesOneWearerAndSupportsTransferWithWriteRollback()
        {
            var save = SaveData.CreateNew();
            var wardrobe = save.inventory.portalGear;
            wardrobe.tokens = 3000;
            for (int slot = 0; slot < PortalGearCatalog.Slots.Length; slot++)
            {
                Assert.That(wardrobe.Buy("pharaoh", slot), Is.True);
                Assert.That(wardrobe.Buy("pharaoh", slot), Is.False);
                Assert.That(wardrobe.Equip("pharaoh", slot, "golem"), Is.True);
                Assert.That(wardrobe.Equip("pharaoh", slot, "raccoon"), Is.False);
                Assert.That(wardrobe.EquippedByOther("pharaoh", slot, "raccoon"), Is.EqualTo("golem"));
                Assert.Throws<System.IO.IOException>(() => wardrobe.Apply("", slot, false,
                    () => throw new System.IO.IOException(), "golem"));
                Assert.That(wardrobe.LoadoutFor("golem")[slot], Is.EqualTo("pharaoh"));
                Assert.That(wardrobe.Equip("", slot, "golem"), Is.True);
                Assert.That(wardrobe.Equip("pharaoh", slot, "raccoon"), Is.True);
            }
            var restored = SaveDataSerializer.FromJson(SaveDataSerializer.ToJson(save)).inventory.portalGear;
            Assert.That(restored.LoadoutFor("raccoon"), Is.All.EqualTo("pharaoh"));
            Assert.That(restored.LoadoutFor("golem"), Is.All.Null.Or.Empty);
            Assert.That(restored.owned.Count, Is.EqualTo(5));
        }

        [Test]
        public void LegacyDuplicateHeadwearKeepsRaccoonAndMigratesIndependentCrewHat()
        {
            const string json = "{\"schemaVersion\":11,\"inventory\":{\"portalGear\":{"
                + "\"owned\":[\"pharaoh_helmet\",\"ninja_helmet\"],\"equipped\":[\"pharaoh\"],"
                + "\"crewHeadwear\":[{\"species\":\"golem\",\"hat\":\"pharaoh\"},{\"species\":\"dragon\",\"hat\":\"ninja\"}]}}}";
            var wardrobe = SaveDataSerializer.FromJson(json).inventory.portalGear;
            Assert.That(wardrobe.HeadwearFor("raccoon"), Is.EqualTo("pharaoh"));
            Assert.That(wardrobe.HeadwearFor("golem"), Is.Null.Or.Empty);
            Assert.That(wardrobe.HeadwearFor("dragon"), Is.EqualTo("ninja"));
            Assert.That(wardrobe.owned.Count, Is.EqualTo(2));
        }

        [Test]
        public void LegacyEyePurchasesRefundOnce()
        {
            const string legacy = "{\"schemaVersion\":10,\"inventory\":{\"portalGear\":{\"tokens\":10,"
                + "\"owned\":[\"ice_boots\",\"ice_weapon\",\"ice_eye\",\"ice_eye\",\"prism_eye\"],"
                + "\"equipped\":[\"\",\"\",\"ice\",\"\",\"ice\",\"\",\"ice\"]}}}";
            var data = SaveDataSerializer.FromJson(legacy);
            var wardrobe = data.inventory.portalGear;
            Assert.That(wardrobe.tokens, Is.EqualTo(250));
            Assert.That(wardrobe.owned, Is.Empty);
            Assert.That(wardrobe.equipped, Is.EqualTo(new[] { "", "", "", "", "" }));
            Assert.That(SaveDataSerializer.FromJson(SaveDataSerializer.ToJson(data)).inventory.portalGear.tokens,
                Is.EqualTo(250));
        }

        [Test]
        public void LegacyBeltsRefundOnce()
        {
            const string legacy = "{\"schemaVersion\":10,\"inventory\":{\"portalGear\":{\"tokens\":10,"
                + "\"owned\":[\"ice_boots\",\"ice_weapon\",\"arena_belt\",\"prism_belt\",\"arena_belt\"],"
                + "\"equipped\":[\"\",\"arena\",\"ice\",\"\",\"ice\",\"\"]}}}";
            var data = SaveDataSerializer.FromJson(legacy);
            Assert.That(data.inventory.portalGear.tokens, Is.EqualTo(205));
            Assert.That(data.inventory.portalGear.equipped, Is.EqualTo(new[] { "", "", "", "", "" }));
            Assert.That(data.inventory.portalGear.owned, Is.Empty);
            Assert.That(SaveDataSerializer.FromJson(SaveDataSerializer.ToJson(data)).inventory.portalGear.tokens,
                Is.EqualTo(205));
        }
    }
}

