using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Core.Localization;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;
using Game.Inventory;
using Game.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class WorkshopProjectionTests
    {
        [TestCase(0f, 0f, 0f)]
        [TestCase(.083f, 0f, .024f)]
        [TestCase(0f, .083f, .024f)]
        public void WorkshopPanelsStayInsideTheSafeAreaInBothLandscapeDirections(
            float leftInset, float rightInset, float bottomInset)
        {
            var safe = Rect.MinMaxRect(leftInset, bottomInset, 1f - rightInset, .98f);
            var method = typeof(ArchitectScreenController).GetMethod("WorkshopPanelBounds",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            var left = (Rect)method.Invoke(null, new object[] { safe, .13f });
            Assert.That(left.xMin, Is.GreaterThan(safe.xMin));
            Assert.That(1f - left.xMin, Is.LessThan(safe.xMax));
            Assert.That(left.yMin, Is.GreaterThan(safe.yMin));
            Assert.That(left.yMax, Is.LessThanOrEqualTo(safe.yMax - .13f + .001f));
            Assert.That(left.width, Is.GreaterThan(.20f));
        }

        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void ModuleAnchorsFormASymmetricArc(int count)
        {
            var method = typeof(ArchitectScreenController).GetMethod("WorkshopModuleAnchor",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            var positions = Enumerable.Range(0, count)
                .Select(i => (Vector2)method.Invoke(null, new object[] { i, count })).ToArray();
            for (var i = 0; i < count; i++)
            {
                var mirror = positions[count - 1 - i];
                Assert.That(positions[i].x + mirror.x, Is.EqualTo(1f).Within(.001f));
                Assert.That(positions[i].y, Is.EqualTo(mirror.y).Within(.001f));
                Assert.That(positions[i].x, Is.InRange(.30f, .70f));
                if (i > 0)
                {
                    var distance = positions[i] - positions[i - 1];
                    Assert.That(distance.x, Is.Positive);
                    distance.y *= .5f;
                    Assert.That(distance.magnitude, Is.GreaterThan(.077f));
                }
            }
            Assert.That(positions[count / 2].y, Is.GreaterThan(positions[0].y));
        }

        [UnityTest]
        public IEnumerator WorkshopProjectsTheSelectedWeaponAndReusesTheCatalogArtwork()
        {
            AppServices.Initialize();
            var names = new[] { nameof(AppServices.SaveService), nameof(AppServices.Economy),
                nameof(AppServices.Inventory), nameof(AppServices.HistoricalPower) };
            var properties = names.Select(name => typeof(AppServices).GetProperty(name)).ToArray();
            var previous = properties.Select(property => property.GetValue(null)).ToArray();
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath,
                "workshop-projection-" + Guid.NewGuid() + ".json"));
            fixture.LoadOrCreate();
            fixture.Current.settings.hasSelectedLanguage = true;
            fixture.Current.economy.softCurrency = 100000;
            fixture.Current.economy.premiumCurrency = 500;
            var unlocked = fixture.Current.inventory.unlockedWeaponIds;
            foreach (var weapon in new[] { "weapon.ion-shotgun", "weapon.c4", "weapon.mine", "weapon.heal",
                         "weapon.titanium-disc", "weapon.bur-rocket", "weapon.titanium-barrier", "weapon.mortira",
                         "weapon.sticky-grenade", "weapon.cryo-grenade", "weapon.plasma-sword" })
                if (!unlocked.Contains(weapon))
                    unlocked.Add(weapon);
            var save = fixture.Current;
            save.settings.adminModeEnabled = false;
            var impulse = save.inventory.GetOrCreateWeaponProgress("weapon.impulse");
            impulse.blueprints = 0;
            save.inventory.GetOrCreateWeaponProgress("weapon.mortira").blueprints = 250;
            var language = AppServices.Localization.LanguageCode;
            var previousOverride = CommanderProgressionTable.ForceMaxLevel;
            CommanderProgressionTable.ForceMaxLevel = false;
            save.profile.commanderExperience = 0;
            properties[0].SetValue(null, fixture);
            properties[1].SetValue(null, new EconomyService(save));
            properties[2].SetValue(null, new InventoryService(save));
            properties[3].SetValue(null, new HistoricalPowerService(save));
            try
            {
                AppServices.Localization.SetLanguage("uk");
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (var dialog in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(dialog) is GameObject above)
                        above.GetComponent<Button>().onClick.Invoke();

                Find("Architect Button").GetComponent<Button>().onClick.Invoke();
                yield return null;
                var backdrop = Find("Architect Blueprint").GetComponent<Image>().sprite;
                Assert.That(backdrop.texture.name, Is.EqualTo("projection_hangar"));
                foreach (var panel in new[] { "Architect Current Weapon Panel", "Architect Next Upgrade Panel" })
                {
                    var corners = new Vector3[4];
                    ((RectTransform)Find(panel).transform).GetWorldCorners(corners);
                    foreach (var corner in corners)
                        Assert.That(Screen.safeArea.Contains(RectTransformUtility.WorldToScreenPoint(null, corner)),
                            Is.True, panel + " exceeds the screen safe area");
                }
                Assert.That(Find("Architect Current Weapon Frame").GetComponent<Image>().sprite,
                    Is.SameAs(GlassUiStyle.Sprite("UI/Generated/MainMenu/Satin/panel-base")));
                Assert.That(Find("Architect Next Upgrade Frame").GetComponent<Image>().sprite,
                    Is.SameAs(Find("Architect Current Weapon Frame").GetComponent<Image>().sprite));
                Assert.That(Find("Architect Current Damage").transform.Find("Icon").GetComponent<Image>().sprite,
                    Is.SameAs(GlassUiStyle.PearlStatIcon(0)));
                Assert.That(Find("Architect Current Damage").GetComponent<Graphic>().GetType(),
                    Is.EqualTo(Find("Upgrade Stat Section").GetComponent<Graphic>().GetType()));
                var unsupported = Find("Architect Upgrade Card 2").GetComponent<Button>();
                Assert.That(unsupported.interactable, Is.True);
                Assert.That(Find("Architect Upgrade Lock 2"), Is.Not.Null);
                var captureDirectory = Environment.GetEnvironmentVariable("WORKSHOP_PROJECTION_CAPTURES");
                CaptureWorkshop("workshop-lock-01-before");
                ExecuteEvents.Execute(unsupported.gameObject, new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
                yield return null;
                Assert.That(Find("Resource Info Description").GetComponent<TMP_Text>().text,
                    Is.EqualTo(AppServices.Localization.Translate("architect.statUnavailable")));
                CaptureWorkshop("workshop-lock-02-unsupported");
                Find("Resource Info Close").GetComponent<Button>().onClick.Invoke();
                Find("Architect Upgrade Card 0").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(Find("Resource Info Description").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.ResourceInsufficientLevel(2)));
                CaptureWorkshop("workshop-lock-03-level");
                Find("Resource Info Close").GetComponent<Button>().onClick.Invoke();
                CommanderProgressionTable.ForceMaxLevel = true;
                Button Coins() => Find("Architect Upgrade Coins").GetComponent<Button>();
                Button Crystals() => Find("Architect Upgrade Crystals").GetComponent<Button>();
                void RefreshCore() => Find("Architect Upgrade Card 0").GetComponent<Button>().onClick.Invoke();
                RefreshCore();
                yield return null;
                Assert.That(Coins().interactable, Is.False);
                Assert.That(Crystals().interactable, Is.False);
                yield return new WaitForSecondsRealtime(.12f);
                CaptureWorkshop("chips-missing");
                impulse.blueprints = 25;
                save.economy.premiumCurrency = 0;
                RefreshCore();
                yield return null;
                Assert.That(Coins().interactable, Is.True);
                Assert.That(Crystals().interactable, Is.False);
                save.economy.premiumCurrency = 500;
                RefreshCore();
                yield return new WaitForSecondsRealtime(.12f);
                CaptureWorkshop("chips-ready");
                foreach (var payment in new[] { Coins(), Crystals() })
                {
                    Assert.That(payment.interactable, Is.True);
                    ExecuteEvents.Execute(payment.gameObject, new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
                    yield return null;
                    Assert.That(Find("Architect Confirm Chips").GetComponent<TMP_Text>().text, Is.EqualTo("10"));
                    Assert.That(Find("Architect Confirm Purchase Price").GetComponent<TMP_Text>().text,
                        Is.EqualTo(payment == Coins() ? "300" : "3"));
                    Assert.That(Find("Architect Confirm Purchase Icon").GetComponent<Image>().sprite,
                        Is.SameAs(Find(payment.name + " Icon").GetComponent<Image>().sprite));
                    CaptureWorkshop(payment == Coins() ? "coins" : "crystals");
                    Find("Architect Weapon Details Close").GetComponent<Button>().onClick.Invoke();
                    yield return null;
                    Assert.That(GameObject.Find("Architect Confirm Purchase"), Is.Null);
                    CaptureWorkshop(payment == Coins() ? "coins-closed" : "crystals-closed");
                    Assert.That(impulse.blueprints, Is.EqualTo(25));
                    Assert.That(save.economy.softCurrency, Is.EqualTo(100000));
                    Assert.That(save.economy.premiumCurrency, Is.EqualTo(500));
                }
                var strip = Find("Architect Weapon Strip");
                var scroll = new PointerEventData(EventSystem.current) { scrollDelta = Vector2.down };
                var weaponName = Find("Architect Current Weapon Name").GetComponent<TMP_Text>();
                for (var i = 0; i < 20 && !weaponName.text.Contains("мортира"); i++)
                {
                    var previousWeapon = weaponName.text;
                    ExecuteEvents.Execute(strip, scroll, ExecuteEvents.scrollHandler);
                    var deadline = Time.realtimeSinceStartup + 2f;
                    while (weaponName.text == previousWeapon && Time.realtimeSinceStartup < deadline)
                        yield return null;
                }
                Assert.That(Find("Architect Current Weapon Name").GetComponent<TMP_Text>().text, Is.EqualTo("Важка мортира"));
                for (var i = 0; i < 5; i++)
                    Assert.That(Find("Architect Upgrade Card " + i), Is.Not.Null);
                Assert.That(Find("Architect Upgrade Lock 4"), Is.Not.Null);
                Assert.That(Find("Architect Blueprint").GetComponent<Image>().sprite, Is.SameAs(backdrop));
                var slots = strip.transform.Cast<RectTransform>().Where(slot => slot.gameObject.activeSelf).ToArray();
                Assert.That(slots, Has.Length.EqualTo(7));
                var selected = slots.Single(slot => !slot.GetComponentInChildren<TMP_Text>(true).enabled);
                Assert.That(selected.anchoredPosition.x, Is.EqualTo(0f).Within(.1f));
                Assert.That(selected.Find("Weapon Pedestal Ring").GetComponent<Image>().color.a, Is.Zero);
                foreach (var neighbor in slots.Where(slot => slot != selected))
                    Assert.That(neighbor.Find("Weapon Pedestal Ring").GetComponent<Image>().color.a, Is.GreaterThan(0f));
                var selectedArt = selected.GetComponentsInChildren<Image>().Single(image => image.name.StartsWith("Architect Weapon Art"));
                Assert.That(selectedArt.sprite.texture.name, Is.EqualTo("mortira"));
                var adjacentArt = slots.Where(slot => slot != selected).SelectMany(slot => slot.GetComponentsInChildren<Image>())
                    .Where(image => image.name.StartsWith("Architect Weapon Art")).ToArray();
                Assert.That(adjacentArt.All(image => Mathf.Abs(image.rectTransform.anchoredPosition.y -
                    adjacentArt[0].rectTransform.anchoredPosition.y) < .1f));
                Assert.That(adjacentArt.All(image => image.rectTransform.rect.width < selectedArt.rectTransform.rect.width));
                Capture("workshop-mortar");
                CaptureWorkshop("long-description");
                Find("Architect Upgrade Card 1").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(Find("Architect Upgrade Card 1").transform.Find("Frame").GetComponent<Image>().sprite.texture.name,
                    Is.EqualTo("module_socket_selected"));
                var coinsBefore = save.economy.softCurrency;
                Find("Architect Upgrade Coins").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(Find("Architect Confirm Purchase"), Is.Not.Null);
                Assert.That(Find("Architect Purchase Confirmation Item").GetComponent<TMP_Text>().text,
                    Does.Contain(Find("Architect Selected Upgrade Stat Value").GetComponent<TMP_Text>().text));
                Assert.That(Find("Architect Confirm Chips").GetComponent<TMP_Text>().text,
                    Is.EqualTo(Find("Architect Required Chips Value").GetComponent<TMP_Text>().text.Split('/').Last()));
                CaptureWorkshop("workshop-confirmation");
                Find("Architect Weapon Details Close").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(save.economy.softCurrency, Is.EqualTo(coinsBefore));

                var pointer = new PointerEventData(EventSystem.current) { position = new Vector2(Screen.width * .51f, Screen.height * .17f) };
                ExecuteEvents.Execute(strip, pointer, ExecuteEvents.pointerDownHandler);
                for (var frame = 0; frame < 12; frame++)
                {
                    pointer.position -= Vector2.right * (Screen.width * .009f);
                    ExecuteEvents.Execute(strip, pointer, ExecuteEvents.dragHandler);
                    Capture("swipe-" + frame.ToString("00"));
                    yield return null;
                }
                ExecuteEvents.Execute(strip, pointer, ExecuteEvents.endDragHandler);
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(Find("Architect Current Weapon Name").GetComponent<TMP_Text>().text, Is.Not.EqualTo("Важка мортира"));
                Assert.That(Find("Architect Blueprint").GetComponent<Image>().sprite, Is.SameAs(backdrop));
                Capture("swipe-12");

                void CaptureWorkshop(string name)
                {
                    if (!string.IsNullOrEmpty(captureDirectory))
                        CrewLoungeTests.Capture(name, captureDirectory, "Architect Canvas");
                }
            }
            finally
            {
                CommanderProgressionTable.ForceMaxLevel = previousOverride;
                for (var i = 0; i < properties.Length; i++)
                    properties[i].SetValue(null, previous[i]);
                AppServices.Localization.SetLanguage(language);
                fixture.Delete();
            }
        }

        private static GameObject Find(string name, bool required = true)
        {
            var result = GameObject.Find(name);
            if (required)
                Assert.That(result, Is.Not.Null, name);
            return result;
        }

        private static void Capture(string name)
        {
            var directory = Environment.GetEnvironmentVariable("WORKSHOP_PROJECTION_CAPTURES");
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, name + ".png"));
            }
        }
    }
}
