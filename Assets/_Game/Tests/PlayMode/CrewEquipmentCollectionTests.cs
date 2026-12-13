using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.Core;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class CrewEquipmentCollectionTests
    {
        private static readonly (string species, string[] worn)[] Outfits =
        {
            ("raccoon", new[] { "pharaoh", "ninja", "crusader", "pharaoh", "thunder" }),
            ("golem", new[] { "ninja", "druid", "druid", "thunder", "infernal" }),
            ("robot", new[] { "astronaut", "astronaut", "astronaut", "astronaut", "astronaut" }),
            ("alien", new[] { "centurion", "", "", "", "" }),
            ("dragon", new[] { "thunder", "", "", "", "" }),
        };

        [UnityTest]
        public IEnumerator ShopFiltersAndSingleOwnerAcrossMixedCrewEquipment()
        {
            AppServices.Initialize();
            var originalSave = AppServices.SaveService;
            var originalEconomy = AppServices.Economy;
            var originalSpecies = GameSessionContext.SelectedDroidId;
            bool originalMaxLevel = CommanderProgressionTable.ForceMaxLevel;
            var file = Path.Combine(Application.temporaryCachePath, "equipment-collection-" + Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(file);
            fixture.LoadOrCreate();
            var data = fixture.Current;
            var wardrobe = data.inventory.portalGear;
            const int startingTokens = 4000;
            wardrobe.tokens = startingTokens;
            data.profile.introCompleted = true;
            foreach (var (species, _) in Outfits)
                if (!data.inventory.crew.hired.Contains(species)) data.inventory.crew.hired.Add(species);
            fixture.Save(data);
            try
            {
                Service(nameof(AppServices.SaveService), fixture);
                Service(nameof(AppServices.Economy), new EconomyService(data));
                GameSessionContext.SelectDroid("raccoon");
                CommanderProgressionTable.ForceMaxLevel = false;
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (var name in new[] { "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(name)) { Click(name); yield return null; }

                Click("Profile Settings");
                yield return null;
                Click(AppServices.Localization.Translate("ui.adminMode") + " Toggle");
                yield return null;
                Assert.That(AppServices.IsAdminModeEnabled, Is.True);
                Capture("admin", "Settings Canvas");
                Click("Close Settings");
                yield return null;

                Click("Shop Button");
                yield return null;
                Click("Shop Door Dungeon");
                Click("Shop Tab Equipment");
                Click("Equipment Type -1");
                yield return null;
                var sets = PortalGearCatalog.Current.sets;
                var slots = Enumerable.Range(0, PortalGearCatalog.Slots.Length).ToArray();
                CollectionAssert.AreEquivalent(sets.SelectMany(set => slots, (set, slot) => PortalGearCatalog.Key(set.id, slot)),
                    Cards("Catalog Cards", "Shop Item "));
                Capture("shop-all", "Shop Canvas");
                foreach (var slot in slots)
                {
                    Click("Equipment Type " + slot);
                    yield return null;
                    CollectionAssert.AreEquivalent(sets.Select(set => PortalGearCatalog.Key(set.id, slot)),
                        Cards("Catalog Cards", "Shop Item "));
                    Capture("shop-" + PortalGearCatalog.Slots[slot], "Shop Canvas");
                    foreach (var set in sets)
                    {
                        string key = PortalGearCatalog.Key(set.id, slot);
                        Click("Shop Item " + key);
                        yield return null;
                        var sprite = Find("Shop Item " + key).transform.Find("Item Artwork Bounds/Item Art").GetComponent<Image>().sprite;
                        Assert.That(sprite.texture.name, Is.EqualTo(key));
                        Assert.That(Find("Shop Item " + key).transform.Find("Item Name").GetComponent<TMP_Text>().text,
                            Is.EqualTo(AppServices.Localization.Translate(PortalGearCatalog.NameKey(set.id, slot))));
                        Assert.That(Find("Purchase Primary").activeInHierarchy, Is.True, key);
                        if (set.id == "crusader" || PortalGearCatalog.Slots[slot] == "boots")
                            Capture("shop-details-" + key, "Shop Canvas");
                    }
                }

                Click("Equipment Type -1");
                yield return null;
                int total = 0;
                foreach (var (_, worn) in Outfits)
                    foreach (int slot in slots.Where(slot => !string.IsNullOrEmpty(worn[slot])))
                    {
                        var id = worn[slot];
                        Click("Shop Item " + PortalGearCatalog.Key(id, slot));
                        yield return null;
                        Click("Purchase Primary");
                        yield return null;
                        if (id == "pharaoh" && slot == PortalGearCatalog.WeaponSlot) Capture("purchase-artifact", "Shop Canvas");
                        Click("Shop Confirm Purchase");
                        yield return null;
                        Assert.That(wardrobe.Owns(id, slot), Is.True);
                        Assert.That(GameObject.Find("Purchase Primary"), Is.Null);
                        total += PortalGearCatalog.GetSet(id).Price(slot);
                    }
                Assert.That(wardrobe.tokens, Is.EqualTo(startingTokens - total));
                Click("Back Button");
                Click("Shop Deck Back");
                yield return null;

                foreach (var (species, worn) in Outfits)
                {
                    yield return OpenFitting(species);
                    foreach (int slot in slots)
                    {
                        Click("Portal Inventory Filter " + slot);
                        yield return null;
                        var expected = Outfits.Where(outfit => !string.IsNullOrEmpty(outfit.worn[slot]))
                            .Select(outfit => PortalGearCatalog.Key(outfit.worn[slot], slot));
                        CollectionAssert.AreEquivalent(expected, Cards("Portal Owned Gear", "Portal Inventory Item "));
                        if (string.IsNullOrEmpty(worn[slot])) continue;
                        Select(worn[slot], slot);
                        yield return null;
                        Click("Portal Equip Selected");
                        yield return null;
                    }
                    AssertLoadout(wardrobe, species, worn);
                    Click("Portal Inventory Filter -1");
                    yield return null;
                    Capture("mixed-" + species);
                    yield return CloseFitting();
                }

                yield return OpenFitting("golem");
                Select("pharaoh", PortalGearCatalog.WeaponSlot);
                yield return null;
                Assert.That(Find("Equipped Item").transform.Find("Comparison Icon").GetComponent<Image>().sprite.name,
                    Is.EqualTo("thunder_weapon"));
                Assert.That(Find("Selected Item").transform.Find("Comparison Icon").GetComponent<Image>().sprite.name,
                    Is.EqualTo("pharaoh_weapon"));
                Assert.That(Find("Portal Equip Selected").GetComponent<Button>().interactable, Is.False);
                Assert.That(Find("Equipment In Use").GetComponent<TMP_Text>().text, Is.Not.Empty);
                Assert.That(wardrobe.Equip("pharaoh", PortalGearCatalog.WeaponSlot, "golem"), Is.False);
                Assert.That(wardrobe.Equip("pharaoh", PortalGearCatalog.HeadSlot, "golem"), Is.False);
                Capture("equipped-by-another");
                Click("Portal Comparison Close");
                yield return null;
                yield return CloseFitting();

                yield return OpenFitting("raccoon");
                Select("pharaoh", PortalGearCatalog.WeaponSlot);
                yield return null;
                Click("Portal Unequip Current");
                yield return null;
                Assert.That(wardrobe.LoadoutFor("raccoon")[PortalGearCatalog.WeaponSlot], Is.Empty);
                Assert.That(wardrobe.Owns("pharaoh", PortalGearCatalog.WeaponSlot), Is.True);
                Capture("artifact-removed");
                yield return CloseFitting();

                yield return OpenFitting("golem");
                Select("pharaoh", PortalGearCatalog.WeaponSlot);
                yield return null;
                Assert.That(Find("Portal Equip Selected").GetComponent<Button>().interactable, Is.True);
                Capture("transfer-comparison");
                Click("Portal Equip Selected");
                yield return null;
                Assert.That(wardrobe.LoadoutFor("golem")[PortalGearCatalog.WeaponSlot], Is.EqualTo("pharaoh"));
                Assert.That(wardrobe.Owns("thunder", PortalGearCatalog.WeaponSlot), Is.True);
                Capture("transfer-equipped");

                var reloaded = SaveDataSerializer.FromJson(File.ReadAllText(file)).inventory.portalGear;
                foreach (var (species, worn) in Outfits)
                {
                    var expected = (string[])worn.Clone();
                    if (species == "raccoon") expected[PortalGearCatalog.WeaponSlot] = "";
                    if (species == "golem") expected[PortalGearCatalog.WeaponSlot] = "pharaoh";
                    Assert.That(reloaded.LoadoutFor(species).Select(id => id ?? ""), Is.EqualTo(expected), species);
                }
                Assert.That(reloaded.owned.Count(key => key == "pharaoh_weapon"), Is.EqualTo(1));
                var output = Environment.GetEnvironmentVariable("GAME_CREW_CAPTURE_DIR");
                if (!string.IsNullOrWhiteSpace(output))
                    File.WriteAllText(Path.Combine(output, "observations.txt"),
                        "shop_all=75;shop_helmets=15;shop_boots=15;shop_gloves=15;shop_weapon=15;shop_shield=15;"
                        + "same_hat_on_raccoon_and_golem=False;mixed_fighters=3;crew=5;transfer_persisted=True");
            }
            finally
            {
                Service(nameof(AppServices.SaveService), originalSave);
                Service(nameof(AppServices.Economy), originalEconomy);
                GameSessionContext.SelectDroid(originalSpecies);
                CommanderProgressionTable.ForceMaxLevel = originalMaxLevel;
                fixture.Delete();
            }
        }

        private static void AssertLoadout(PortalWardrobe wardrobe, string species, string[] worn)
        {
            Assert.That(wardrobe.LoadoutFor(species).Select(id => id ?? ""), Is.EqualTo(worn));
            var rig = Find("Crew Gear Fighter Preview").GetComponentInChildren<RoundFighterRig>();
            Assert.That(rig.name, Is.EqualTo("Round Fighter " + species));
            var nodesPerSlot = new[] { "helmet", "foot_near", "idle_near", "Equipped Artifact", "Equipped Shield" };
            foreach (int slot in Enumerable.Range(0, worn.Length).Where(slot => !string.IsNullOrEmpty(worn[slot])))
            {
                string key = PortalGearCatalog.Key(worn[slot], slot);
                Assert.That(rig.GetComponentsInChildren<SpriteRenderer>().Single(renderer => renderer.name == nodesPerSlot[slot]).sprite.name,
                    Is.EqualTo(key), species);
                Assert.That(Find(nodesPerSlot[slot] + " Preview").GetComponent<Image>().sprite.name, Is.EqualTo(key));
            }
        }

        private static IEnumerator OpenFitting(string species)
        {
            Click(species == "raccoon" ? "Menu Character" : "Inspect " + species);
            yield return null;
            Click("Crew Equipment");
            yield return null;
        }

        private static IEnumerator CloseFitting()
        {
            Click("Crew Gear Back");
            yield return null;
            Click("Crew Profile Close");
            yield return null;
        }

        private static void Select(string id, int slot) => Click("Portal Inventory Item " + PortalGearCatalog.Key(id, slot));
        private static string[] Cards(string parent, string prefix) => Find(parent).transform.Cast<Transform>()
            .Where(child => child.gameObject.activeInHierarchy && child.name.StartsWith(prefix))
            .Select(child => child.name[prefix.Length..]).ToArray();
        private static GameObject Find(string name)
        {
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            return target;
        }
        private static void Click(string name)
        {
            var button = Find(name).GetComponent<Button>();
            Assert.That(button != null && button.interactable, Is.True, name);
            button.onClick.Invoke();
        }
        private static void Capture(string name, string canvas = "Menu Canvas") => CrewLoungeTests.Capture(name, canvasName: canvas);
        private static void Service(string name, object service) => typeof(AppServices).GetProperty(name).SetValue(null, service);
    }
}
