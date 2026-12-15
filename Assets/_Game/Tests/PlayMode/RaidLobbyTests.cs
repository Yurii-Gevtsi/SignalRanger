using System.Linq;
using Game.App;
using Game.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class RaidLobbyTests
    {
        [Test]
        public void SelectingDifficultyKeepsOneLobbyAndSurvivesLanguageChanges()
        {
            MenuSceneController.EnsureCreated();
            var menu = Object.FindAnyObjectByType<MenuSceneController>();
            var localization = AppServices.Localization;
            var language = localization.LanguageCode;
            try
            {
                localization.SetLanguage("en");
                Click("Play Button");
                Click("Campaign Mode Tab Raid");

                Assert.That(GameObject.Find("Raid Preview Art").GetComponent<Image>().sprite.texture.name,
                    Is.EqualTo("raid_scene"));
                Assert.That(GameObject.Find("Raid Difficulty Panel").GetComponent<Image>().sprite,
                    Is.SameAs(GlassUiStyle.Sprite(GlassUiStyle.PearlDetails, GlassUiStyle.PearlDetailsBorder)));
                AssertSelected("Normal");
                var normalCoins = ReadCoinAmount();
                Click("Raid Easy");
                AssertSelected("Easy");
                Assert.That(ReadCoinAmount(), Is.LessThan(normalCoins));
                Click("Raid Hard");
                AssertSelected("Hard");
                var hardCoins = ReadCoinAmount();
                Assert.That(hardCoins, Is.GreaterThan(normalCoins));
                Assert.That(GameObject.Find("Coin Label"), Is.Null);
                Assert.That(GameObject.Find("Experience Label"), Is.Null);
                Assert.That(GameObject.Find("Chip Label"), Is.Null);
                var buttons = Object.FindObjectsByType<Button>(FindObjectsSortMode.None);
                Assert.That(buttons.Count(button => button.name == "Raid Hard"), Is.EqualTo(1));
                Assert.That(buttons.Count(button => button.name == "Start Raid"), Is.EqualTo(1));

                var mediumArt = GameObject.Find("Raid Normal").transform.Find("Droid").GetComponent<RectTransform>();
                var heavyArt = GameObject.Find("Raid Hard").transform.Find("Droid").GetComponent<RectTransform>();
                Assert.That(heavyArt.rect.height, Is.GreaterThan(mediumArt.rect.height));
                Assert.That(heavyArt.rect.width, Is.GreaterThan(mediumArt.rect.width));

                localization.SetLanguage("uk");
                AssertSelected("Hard");
                Assert.That(ReadCoinAmount(), Is.EqualTo(hardCoins));
                Assert.That(GameObject.Find("Raid Arena Caption").GetComponent<TMP_Text>().text,
                    Is.EqualTo(localization.Translate("raidLobby.autoArena")));
                Assert.That(GameObject.Find("Start Raid Label").GetComponent<TMP_Text>().text,
                    Is.EqualTo(localization.Translate("campaign.enterBattle")));
                Assert.That(GameObject.Find("Start Raid").GetComponent<Image>().sprite.texture.name,
                    Is.EqualTo("button"));
            }
            finally
            {
                Object.DestroyImmediate(menu.gameObject);
                DestroyNamed("Menu Canvas");
                DestroyNamed("Menu Camera");
                DestroyNamed("Menu EventSystem");
                localization.SetLanguage(language);
            }
        }

        private static int ReadCoinAmount() => int.Parse(GameObject.Find("Coin Amount").GetComponent<TMP_Text>().text);

        private static void AssertSelected(string expected)
        {
            foreach (var tier in new[] { "Easy", "Normal", "Hard" })
            {
                var image = GameObject.Find("Raid " + tier).GetComponent<Image>();
                var art = tier == expected ? GlassUiStyle.PearlSelectedCard : GlassUiStyle.PearlCard;
                Assert.That(image.sprite, Is.SameAs(GlassUiStyle.Sprite(art, GlassUiStyle.PearlCardBorder)), tier);
            }
        }

        private static void Click(string name)
        {
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void DestroyNamed(string name)
        {
            var target = GameObject.Find(name);
            if (target != null)
            {
                Object.DestroyImmediate(target);
            }
        }
    }
}
