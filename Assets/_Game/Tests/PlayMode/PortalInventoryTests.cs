using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Data.Progression;
using Game.Economy;
using Game.Infrastructure;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class PortalInventoryTests
    {
        private static void Service(string name, object value) => typeof(AppServices).GetProperty(name).SetValue(null, value);
        private static void Click(string name)
        {
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            ExecuteEvents.Execute(target, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
        }

        [UnityTest]
        public IEnumerator InventoryFiltersComparisonExperienceAndDungeonUseSavedGear()
        {
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
            MenuSceneController.EnsureCreated();
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousConfig = AppServices.RemoteConfig;
            var previousClock = AppServices.ServerTime;
            bool forceLevel = CommanderProgressionTable.ForceMaxLevel;
            CommanderProgressionTable.ForceMaxLevel = false;
            string savePath = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(savePath);
            fixture.LoadOrCreate();
            fixture.Current.inventory.portalGear.tokens = 1000;
            fixture.Current.inventory.portalGear.Buy("centurion", 0);
            fixture.Current.inventory.portalGear.Equip("centurion", 0);
            fixture.Current.inventory.portalGear.Buy("pharaoh", 0);
            fixture.Current.profile.commanderExperience = 150;
            Service(nameof(AppServices.SaveService), fixture);
            Service(nameof(AppServices.Economy), new EconomyService(fixture.Current));
            Service(nameof(AppServices.RemoteConfig), new OpenConfig());
            Service(nameof(AppServices.ServerTime), new Clock());
            try
            {
                yield return null;
                foreach (var back in new[] { "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(back) != null) { Click(back); yield return null; }
                Service(nameof(AppServices.RemoteConfig), new OpenConfig());
                Service(nameof(AppServices.ServerTime), new Clock());
                Click("Play Button");
                yield return null;
                Click("Campaign Mode Tab Portal");
                yield return null;
                Click("Enter Portal");
                yield return null;
                Click("Portal Page Tab Shop");
                yield return null;
                Click("Shop Tab Equipment");
                Click("Equipment Type 0");
                Assert.That(PortalGearCatalog.Current.sets.Length, Is.EqualTo(15));
                Assert.That(GameObject.Find("Shop Item arena_helmet"), Is.Null);
                foreach (int slot in new[] { 1, 2, 3, 4 })
                {
                    Click("Equipment Type " + slot);
                    yield return null;
                    Assert.That(GameObject.Find("Empty Catalog"), Is.Null);
                    Assert.That(GameObject.Find("Shop Item centurion_helmet"), Is.Null);
                    foreach (var set in PortalGearCatalog.Current.sets)
                        Assert.That(GameObject.Find("Shop Item " + PortalGearCatalog.Key(set.id, slot)), Is.Not.Null, set.id);
                }
                Click("Equipment Type 0");
                yield return null;
                yield return null;
                PortalLobbyTests.CaptureGear("headwear-shop");
                foreach (var set in PortalGearCatalog.Current.sets)
                {
                    var item = "Shop Item " + set.id + "_helmet";
                    Click(item);
                    yield return null;
                    Assert.That(GameObject.Find(item).transform.Find("Item Artwork Bounds/Item Art").GetComponent<Image>().sprite.texture.name,
                        Is.EqualTo(set.id + "_helmet"));
                    if (set.id == "pirate")
                    {
                        Click("Purchase Primary");
                        Click("Shop Confirm Purchase");
                        yield return null;
                        Assert.That(fixture.Current.inventory.portalGear.Owns("pirate", 0), Is.True);
                    }
                    if (GameObject.Find("Shop Details Close")) Click("Shop Details Close");
                }
                Click("Back Button");
                yield return null;
                Click("Portal Page Tab Inventory");
                yield return null;
                Assert.That(GameObject.Find("Portal Inventory Filters").transform.childCount, Is.EqualTo(6));
                Assert.That(GameObject.Find("Portal Equipment Details"), Is.Null);
                Assert.That(GameObject.Find("Portal Inventory Item pharaoh_helmet"), Is.Not.Null);
                Assert.That(GameObject.Find("Portal Inventory Item ice_weapon"), Is.Null);
                Assert.That(GameObject.Find("Value melee").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameObject.Find("Value ranged").GetComponent<TMP_Text>().text));
                var fill = GameObject.Find("Portal XP Fill").GetComponent<RectTransform>();
                float before = fill.anchorMax.x;
                fixture.Current.profile.commanderExperience = 200;
                yield return null;
                Assert.That(fill.anchorMax.x, Is.GreaterThan(before));
                Assert.That(GameObject.Find("Portal Level Number").GetComponent<TMP_Text>().text, Is.EqualTo("2"));
                Assert.That(GameObject.Find("Portal Next Level").GetComponent<TMP_Text>().text, Is.EqualTo("3"));
                Assert.That(GameObject.Find("Portal XP Value").GetComponent<TMP_Text>().text, Does.Contain("200"));
                PortalLobbyTests.CaptureGear("headwear-inventory");
                foreach (var (slot, key) in new[] { (1, "portalMenu.boots"), (2, "portalMenu.gloves"),
                    (3, "portalGear.artifacts"), (4, "portalMenu.shields") })
                {
                    Click("Portal Worn Slot " + key);
                    yield return null;
                    Assert.That(GameObject.Find("Portal Empty Collection"), Is.Not.Null, key);
                    Assert.That(GameObject.Find("Portal Inventory Item pharaoh_helmet"), Is.Null, key);
                    Assert.That(GameObject.Find("Portal Worn Slot " + key).transform.Find("Slot Hint").GetComponent<Image>().sprite, Is.Not.Null);
                    Click("Portal Inventory Filter -1");
                    yield return null;
                    Assert.That(GameObject.Find("Portal Inventory Item pharaoh_helmet"), Is.Not.Null);
                    Click("Portal Inventory Filter " + slot);
                    yield return null;
                    Assert.That(GameObject.Find("Portal Empty Collection"), Is.Not.Null, key);
                }
                Click("Portal Inventory Filter 0");
                yield return null;
                Assert.That(GameObject.Find("Portal Inventory Item ice_weapon"), Is.Null);
                Assert.That(GameObject.Find("Portal Inventory Item pharaoh_helmet"), Is.Not.Null);
                Click("Portal Inventory Item centurion_helmet");
                yield return null;
                Assert.That(GameObject.Find("Equipped Item"), Is.Not.Null);
                Assert.That(GameObject.Find("Selected Item"), Is.Null);
                Click("Portal Comparison Close");
                yield return null;
                Click("Portal Inventory Item pharaoh_helmet");
                yield return null;
                Assert.That(GameObject.Find("Equipped Item"), Is.Not.Null);
                Assert.That(GameObject.Find("Selected Item"), Is.Not.Null);
                foreach (var cardName in new[] { "Equipped Item", "Selected Item" })
                    foreach (var label in GameObject.Find(cardName).GetComponentsInChildren<TMP_Text>())
                    {
                        label.ForceMeshUpdate();
                        Assert.That(label.isTextOverflowing, Is.False, label.name + " " + label.text);
                    }
                PortalLobbyTests.CaptureGear("headwear-comparison");
                Click("Portal Comparison Close");
                yield return null;
                Assert.That(fixture.Current.inventory.portalGear.equipped[0], Is.EqualTo("centurion"));
                Click("Portal Inventory Item pharaoh_helmet");
                yield return null;
                Click("Portal Equip Selected");
                yield return null;
                Assert.That(fixture.Current.inventory.portalGear.equipped[0], Is.EqualTo("pharaoh"));
                Assert.That(SaveDataSerializer.FromJson(File.ReadAllText(savePath)).inventory.portalGear.equipped[0], Is.EqualTo("pharaoh"));
                Assert.That(GameObject.Find("Portal Raccoon Preview").GetComponentInChildren<RoundFighterRig>().transform.Find("helmet").GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("pharaoh_helmet"));
                Click("Portal Inventory Item pirate_helmet");
                yield return null;
                Click("Portal Equip Selected");
                yield return null;
                Assert.That(fixture.Current.inventory.portalGear.equipped[0], Is.EqualTo("pirate"));
                Click("Portal Start Dungeon");
                float deadline = Time.realtimeSinceStartup + 12;
                while (SceneManager.GetActiveScene().name != GameSceneNames.Dungeon && Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return null;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneNames.Dungeon));
                Assert.That(GameObject.Find("RaccoonRig").transform.Find("Round Fighter raccoon_dungeon/helmet")
                    .GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("pirate_helmet"));
                PortalLobbyTests.CaptureGear("headwear-dungeon");
            }
            finally
            {
                Service(nameof(AppServices.SaveService), previousSave);
                Service(nameof(AppServices.Economy), previousEconomy);
                Service(nameof(AppServices.RemoteConfig), previousConfig);
                Service(nameof(AppServices.ServerTime), previousClock);
                CommanderProgressionTable.ForceMaxLevel = forceLevel;
                fixture.Delete();
            }
        }

        private sealed class OpenConfig : IRemoteConfigService
        {
            public bool GetBool(string key, bool fallback) => fallback;
            public int GetInt(string key, int fallback) => fallback;
            public float GetFloat(string key, float fallback) => fallback;
            public string GetString(string key, string fallback) => key switch
            {
                "portal_event_start_utc" => "2025-02-04T13:00:00Z",
                "portal_event_end_utc" => "2025-02-06T00:00:00Z",
                _ => fallback
            };
        }

        private sealed class Clock : IServerTimeService
        {
            public bool IsServerAuthoritative => true;
            public DateTime UtcNow => new(2025, 2, 4, 15, 0, 0, DateTimeKind.Utc);
        }
    }
}
