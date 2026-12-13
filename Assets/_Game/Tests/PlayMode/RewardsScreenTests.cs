using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Core.Localization;
using Game.Data.Save;
using Game.Economy;
using Game.Infrastructure;
using Game.Progression;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class RewardsScreenTests
    {
        [UnityTest]
        public IEnumerator FirstLoginOpensTheTerminalOverTheMainMenu()
        {
            AppServices.Initialize();
            const BindingFlags StartupFlags = BindingFlags.Static | BindingFlags.NonPublic;
            var pending = typeof(AppServices).GetProperty("IsDailyLoginTerminalPending", StartupFlags);
            var prepareLaunch = typeof(AppServices).GetMethod("PrepareDailyLoginTerminalForLaunch", StartupFlags);
            var saveProperty = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economyProperty = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var activityProperty = typeof(AppServices).GetProperty(nameof(AppServices.ActivityProgress));
            var previous = pending.GetValue(null);
            var originalSave = AppServices.SaveService;
            var originalEconomy = AppServices.Economy;
            var originalActivity = AppServices.ActivityProgress;
            var path = Path.Combine(Application.temporaryCachePath, "daily-terminal-" + Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
            fixture.Current.profile.introCompleted = true;
            var day = new DateTime(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);
            var progress = new ActivityProgressService(fixture.Current, () => day);
            saveProperty.SetValue(null, fixture);
            economyProperty.SetValue(null, new EconomyService(fixture.Current));
            activityProperty.SetValue(null, progress);

            IEnumerator Enter(bool newLaunch = true)
            {
                if (newLaunch)
                {
                    prepareLaunch.Invoke(null, null);
                    if (progress.RecordLogin()) pending.SetValue(null, true);
                    fixture.Save(fixture.Current);
                }
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
            }

            try
            {
                yield return Enter();
                Assert.That(GameObject.Find("Daily Login Terminal Canvas"), Is.Not.Null,
                    "The first login should open a dedicated terminal over the home menu.");
                Assert.That(GameObject.Find("Rewards Canvas"), Is.Null);
                AssertPreview(1, "coin", "500");
                AssertCenteredText("Daily Login Title");
                AssertCenteredText("Login Preview Day");
                AssertCenteredText("Login Preview Amount");
                AssertCenteredText("Login Reward Claim Label");
                CaptureTerminal("01-day-one");
                var coins = fixture.Current.economy.softCurrency;
                Click(Find("Login Reward Claim"));
                yield return null;
                Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(coins + 500));
                Assert.That(Find("Login Reward Claim").GetComponent<Button>().interactable, Is.False);
                Assert.That(Find("Login Day 1").transform.Find("Day Reward Claimed").gameObject.activeSelf, Is.True);
                AssertCenteredText("Login Reward Claim Label");
                CaptureTerminal("02-day-one-claimed");
                Click(Find("Daily Login Close"));
                yield return null;
                yield return Enter(newLaunch: false);
                Assert.That(GameObject.Find("Daily Login Terminal Canvas"), Is.Null,
                    "Loading the menu again in the same launch should not reopen the terminal.");
                CrewLoungeTests.Capture("development-menu-reload", CaptureDirectory);

                yield return Enter();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Assert.That(GameObject.Find("Daily Login Terminal Canvas"), Is.Not.Null,
                    "A new development launch should show the terminal again, even after today's claim.");
                AssertPreview(1, "coin", "500");
                var alreadyClaimedButton = Find("Login Reward Claim").GetComponent<Button>();
                Assert.That(alreadyClaimedButton.interactable, Is.False);
                Assert.That(Find("Login Reward Claim Label").GetComponent<TMP_Text>().text, Is.EqualTo(GameText.RewardClaimed()));
                Assert.That(Find("Login Day 1").transform.Find("Day Reward Claimed").gameObject.activeSelf, Is.True);
                alreadyClaimedButton.onClick.Invoke();
                CaptureTerminal("development-reopened-claimed");
                Click(Find("Daily Login Close"));
                yield return null;
#else
                Assert.That(GameObject.Find("Daily Login Terminal Canvas"), Is.Null);
#endif
                Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(coins + 500));

                day = day.AddDays(1);
                yield return Enter();
                AssertPreview(2, "reward_crystal", "10");
                Assert.That(Find("Login Day 1").transform.Find("Day Reward Claimed").gameObject.activeSelf, Is.True);
                Assert.That(Find("Login Day 2").transform.Find("Day Reward Claimed").gameObject.activeSelf, Is.False);
                CaptureTerminal("03-day-two");
                var crystals = fixture.Current.economy.premiumCurrency;
                Click(Find("Login Reward Claim"));
                yield return null;
                Assert.That(fixture.Current.economy.premiumCurrency, Is.EqualTo(crystals + 10));
                Click(Find("Daily Login Close"));
                yield return null;

                day = day.AddDays(1);
                yield return Enter();
                AssertPreview(3, "bonus_box", null);
                Click(Find("Login Reward Claim"));
                Assert.That(fixture.Current.inventory.supplyChests, Is.EqualTo(1));
                Click(Find("Daily Login Close"));
                yield return null;

                day = day.AddDays(1);
                yield return Enter();
                AssertPreview(4, "coin", "500");
                Assert.That(Find("Login Day 3").transform.Find("Day Reward Claimed").gameObject.activeSelf, Is.True);
                Assert.That(Find("Daily Login Card").GetComponent<RectTransform>().rect.width, Is.GreaterThanOrEqualTo(1700f),
                    "The terminal should fill the landscape viewport like the approved concept.");
                Assert.That(Find("Login Hologram Glow").GetComponent<Image>().sprite, Is.Not.Null);
                var activeGlow = Find("Login Day 4").transform.Find("Card State Glow").GetComponent<Image>();
                Assert.That(activeGlow.gameObject.activeSelf, Is.True);
                Assert.That(activeGlow.sprite.texture.name, Is.EqualTo("current"));
                Assert.That(activeGlow.rectTransform.rect.size, Is.EqualTo(Find("Login Day 4").GetComponent<RectTransform>().rect.size));
                var finaleCard = Find("Login Day 7").GetComponent<RectTransform>();
                var chest = (RectTransform)finaleCard.Find("Day Reward Icon");
                Assert.That(chest.anchoredPosition.x, Is.Zero);
                Assert.That(chest.rect.height + Mathf.Abs(chest.anchoredPosition.y) * 2f, Is.LessThan(finaleCard.rect.height));
                Assert.That(Find("Login Day 4").transform.Find("Day Label").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.RewardDay(4)));
                Assert.That(Find("Login Day 5").transform.Find("Card State Glow").gameObject.activeSelf, Is.False);
                CaptureTerminal("04-day-four");
                Click(Find("Daily Login Close"));
                yield return null;
                yield return Enter(newLaunch: false);
                Assert.That(GameObject.Find("Daily Login Terminal Canvas"), Is.Null);
                yield return Enter();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                AssertPreview(4, "coin", "500");
                Assert.That(Find("Login Reward Claim").GetComponent<Button>().interactable, Is.True);
                CaptureTerminal("development-reopened-unclaimed");
                Click(Find("Daily Login Close"));
                yield return null;
#else
                Assert.That(GameObject.Find("Daily Login Terminal Canvas"), Is.Null);
#endif
                Assert.That(progress.IsDailyLoginRewardClaimed(), Is.False);

                fixture.Current.activity.dailyLoginStreakDay = 5;
                Assert.That(progress.TryClaimDailyLoginReward(), Is.True);
                day = day.AddDays(1);
                yield return Enter();
                AssertPreview(6, "chip_2", "20");
                Click(Find("Login Reward Claim"));
                yield return null;
                Assert.That(Find("Chip Reward Card").GetComponent<Image>().sprite.texture.name, Is.EqualTo("dialog_glass"));
                Click(Find("Chip Reward Close"));
                yield return null;
                Assert.That(GameObject.Find("Chip Reward Canvas"), Is.Null);
                Click(Find("Daily Login Close"));
                yield return null;

                day = day.AddDays(1);
                yield return Enter();
                AssertPreview(7, "rewards_week_chest", null);
                var chestPreview = Find("Login Preview Icon").GetComponent<Image>();
                var chestCard = Find("Login Day 7").transform.Find("Day Reward Icon").GetComponent<Image>();
                var previewSize = chestPreview.rectTransform.rect.size;
                var cardSize = chestCard.rectTransform.rect.size;
                Assert.That(chestPreview.preserveAspect, Is.EqualTo(chestCard.preserveAspect));
                Assert.That(previewSize.x / previewSize.y, Is.EqualTo(cardSize.x / cardSize.y).Within(.001f));
                Assert.That(previewSize.x, Is.GreaterThan(cardSize.x));
                CaptureTerminal("07-day-seven");
                Click(Find("Login Reward Claim"));
                Assert.That(fixture.Current.inventory.superChests, Is.EqualTo(1));
                var persisted = new JsonFileSaveService(path);
                persisted.LoadOrCreate();
                Assert.That(persisted.Current.inventory.supplyChests, Is.EqualTo(1));
                Assert.That(persisted.Current.inventory.superChests, Is.EqualTo(1));
            }
            finally
            {
                pending.SetValue(null, previous);
                saveProperty.SetValue(null, originalSave);
                economyProperty.SetValue(null, originalEconomy);
                activityProperty.SetValue(null, originalActivity);
                fixture.Delete();
            }
        }

        [UnityTest]
        public IEnumerator FestiveOfferFollowsLoginAndGrantsConfiguredItemsOnlyOnce()
        {
            AppServices.Initialize();
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var pending = typeof(AppServices).GetProperty("IsDailyLoginTerminalPending", flags);
            var previousPending = pending.GetValue(null);
            var saveProperty = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economyProperty = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var activityProperty = typeof(AppServices).GetProperty(nameof(AppServices.ActivityProgress));
            var remoteProperty = typeof(AppServices).GetProperty(nameof(AppServices.RemoteConfig));
            var timeProperty = typeof(AppServices).GetProperty(nameof(AppServices.ServerTime));
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousActivity = AppServices.ActivityProgress;
            var previousRemote = AppServices.RemoteConfig;
            var previousTime = AppServices.ServerTime;
            var path = Path.Combine(Application.temporaryCachePath, "festive-reward-" + Guid.NewGuid().ToString("N") + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
            fixture.Current.profile.introCompleted = true;
            var clock = new FestiveClock { UtcNow = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc) };
            var config = new FestiveConfig
            {
                Offer = Offer("test-gift", @"{""kind"":""credits"",""amount"":500},
                    {""kind"":""crystals"",""amount"":20},{""kind"":""supplyChest"",""amount"":1}")
            };

            void UseEventConfig()
            {
                remoteProperty.SetValue(null, config);
                timeProperty.SetValue(null, clock);
            }

            void BindEventConfigForMenu(Scene scene, LoadSceneMode _) => UseEventConfig();

            void UseSave(JsonFileSaveService service)
            {
                saveProperty.SetValue(null, service);
                economyProperty.SetValue(null, new EconomyService(service.Current));
                activityProperty.SetValue(null, new ActivityProgressService(service.Current, () => clock.UtcNow));
            }

            IEnumerator Enter(bool daily)
            {
                pending.SetValue(null, daily);
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
            }

            try
            {
                UseSave(fixture);
                SceneManager.sceneLoaded += BindEventConfigForMenu;
                yield return Enter(daily: true);
                Assert.That(GameObject.Find("Festive Reward Canvas"), Is.Null);
                UseEventConfig();
                Click(Find("Daily Login Close"));
                yield return null;

                Assert.That(Find("Festive Reward Title").GetComponent<TMP_Text>().text, Is.EqualTo(GameText.FestiveRewardTitle()));
                Assert.That(Find("Festive Reward Claim Label").GetComponent<TMP_Text>().text, Is.EqualTo(GameText.ClaimReward()));
                AssertCenteredText("Festive Reward Title");
                AssertCenteredText("Festive Reward Claim Label");
                var coins = FestiveTile("Credits", "coin", "500");
                var crystals = FestiveTile("Crystals", "reward_crystal", "20");
                var chest = FestiveTile("SupplyChest", "bonus_box", "1");
                Assert.That(crystals.anchoredPosition.x, Is.Zero);
                Assert.That(coins.anchoredPosition.x, Is.EqualTo(-chest.anchoredPosition.x));
                CaptureTerminal("festive-three-rewards", "Festive Reward Canvas");

                int oldCoins = fixture.Current.economy.softCurrency;
                int oldCrystals = fixture.Current.economy.premiumCurrency;
                int oldChests = fixture.Current.inventory.supplyChests;
                var claim = Find("Festive Reward Claim").GetComponent<Button>();
                claim.onClick.Invoke();
                claim.onClick.Invoke();
                yield return null;
                Assert.That(GameObject.Find("Festive Reward Canvas"), Is.Null);
                Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(oldCoins + 500));
                Assert.That(fixture.Current.economy.premiumCurrency, Is.EqualTo(oldCrystals + 20));
                Assert.That(fixture.Current.inventory.supplyChests, Is.EqualTo(oldChests + 1));

                var reloaded = new JsonFileSaveService(path);
                reloaded.LoadOrCreate();
                Assert.That(reloaded.Current.activity.claimedFestiveRewardIds, Is.EqualTo(new[] { "test-gift" }));
                Assert.That(reloaded.Current.inventory.supplyChests, Is.EqualTo(oldChests + 1));
                UseSave(reloaded);
                yield return Enter(daily: false);
                Assert.That(GameObject.Find("Festive Reward Canvas"), Is.Null);

                config.Offer = Offer("test-single", @"{""kind"":""superChest"",""amount"":1}");
                yield return Enter(daily: false);
                Assert.That(FestiveTile("SuperChest", "rewards_week_chest", "1").anchoredPosition.x, Is.Zero);
                Assert.That(GameObject.Find("Festive Reward Credits"), Is.Null);
                CaptureTerminal("festive-one-reward", "Festive Reward Canvas");
                int oldSuperChests = reloaded.Current.inventory.superChests;
                clock.UtcNow = clock.UtcNow.AddDays(2);
                UseEventConfig();
                Click(Find("Festive Reward Claim"));
                Assert.That(reloaded.Current.inventory.superChests, Is.EqualTo(oldSuperChests));
                yield return Enter(daily: false);
                Assert.That(GameObject.Find("Festive Reward Canvas"), Is.Null);
            }
            finally
            {
                SceneManager.sceneLoaded -= BindEventConfigForMenu;
                pending.SetValue(null, previousPending);
                saveProperty.SetValue(null, previousSave);
                economyProperty.SetValue(null, previousEconomy);
                activityProperty.SetValue(null, previousActivity);
                remoteProperty.SetValue(null, previousRemote);
                timeProperty.SetValue(null, previousTime);
                fixture.Delete();
            }
        }

        private static string Offer(string id, string rewards) =>
            $@"{{""id"":""{id}"",""startsUtc"":""2026-12-02T00:00:00Z"",""endsUtc"":""2026-12-04T00:00:00Z"",""rewards"":[{rewards}]}}";

        private sealed class FestiveConfig : IRemoteConfigService
        {
            internal string Offer;
            public bool GetBool(string key, bool fallback) => fallback;
            public int GetInt(string key, int fallback) => fallback;
            public float GetFloat(string key, float fallback) => fallback;
            public string GetString(string key, string fallback) => key == "festive_reward_offer" ? Offer : fallback;
        }

        private sealed class FestiveClock : IServerTimeService
        {
            public bool IsServerAuthoritative => true;
            public DateTime UtcNow { get; set; }
        }

        private static RectTransform FestiveTile(string kind, string sprite, string amount)
        {
            var tile = (RectTransform)Find("Festive Reward " + kind).transform;
            Assert.That(tile.Find("Reward Icon").GetComponent<Image>().sprite.texture.name, Is.EqualTo(sprite));
            Assert.That(tile.Find("Reward Amount").GetComponent<TMP_Text>().text, Is.EqualTo(amount));
            return tile;
        }

        [UnityTest]
        public IEnumerator TasksAndLoginRewardsAreUsableThroughTheMenu()
        {
            AppServices.Initialize();
            var originalLanguage = AppServices.Localization.LanguageCode;
            var originalSave = AppServices.SaveService;
            var originalEconomy = AppServices.Economy;
            var originalActivity = AppServices.ActivityProgress;
            var saveProperty = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economyProperty = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var activityProperty = typeof(AppServices).GetProperty(nameof(AppServices.ActivityProgress));
            var path = Path.Combine(Application.temporaryCachePath, "rewards-" + Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
            fixture.Current.profile.introCompleted = true;
            fixture.Current.settings.languageCode = "uk";
            fixture.Current.settings.hasSelectedLanguage = true;
            fixture.Current.economy.softCurrency = 700;
            var now = new DateTime(2026, 11, 24, 17, 41, 36, DateTimeKind.Utc);
            var progress = new ActivityProgressService(fixture.Current, () => now);
            progress.RecordLogin();
            progress.RecordPlayerDamage(2700);
            progress.RecordTerrainDestroyed(560);
            progress.RecordResourcesCollected(3);
            progress.RecordBattleFinished(playerWon: true, isStoryBattle: false, isArenaBattle: true);
            progress.RecordPlayerMovement(42f, wasJumping: false);
            progress.RecordPlayerMovement(18f, wasJumping: true);
            for (var i = 0; i < 4; i++)
                progress.RecordShotFired("weapon.granata");
            fixture.Save(fixture.Current);
            saveProperty.SetValue(null, fixture);
            economyProperty.SetValue(null, new EconomyService(fixture.Current));
            activityProperty.SetValue(null, progress);
            AppServices.Localization.SetLanguage("uk");

            try
            {
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (var name in new[] { "Daily Login Close", "Festive Reward Close", "Arsenal Back" })
                {
                    if (GameObject.Find(name) != null)
                        Click(Find(name));
                    yield return null;
                }
                Assert.That(GameObject.Find("Home Reward Available"), Is.Not.Null);
                CrewLoungeTests.Capture("home-badge", Environment.GetEnvironmentVariable("GAME_REWARDS_CAPTURE_DIR"));
                Click(Find("Rewards Button"));
                yield return null;

                Assert.That(GameObject.Find("Quest Summary"), Is.Not.Null,
                    "The task screen should expose the period summary and reset countdown.");
                Assert.That(GameObject.Find("Quest Reset Timer"), Is.Not.Null);
                Assert.That(GameObject.Find("Bosses Rewards Tab"), Is.Not.Null);
                Assert.That(Find("Reset Countdown").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.RewardsRefresh("06:18:24")));
                Assert.That(Find("Completed Quest Count").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.QuestCompletedCount(1, ActivityQuestCatalog.VisibleQuestCount)));

                var first = Find("Reward Row 1").transform;
                Assert.That(first.Find("Task Title").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.RewardQuest("dailyLogin", string.Empty)));
                Assert.That(first.Find("Task Progress").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.CampaignSectorMissionProgress(1, 1)));
                Assert.That(Find("Rewards Background").GetComponent<Image>().sprite.texture.name, Is.EqualTo("rewards_vault"));
                Assert.That(Find("Daily Rewards Available Badge"), Is.Not.Null);
                Assert.That(GameObject.Find("Rewards Long Card"), Is.Null);
                Assert.That(GameObject.Find("Login Day 1"), Is.Null);
                Assert.That(Find("Rewards Main Panel").GetComponent<RectTransform>().rect.width, Is.GreaterThan(1500f));
                var windowAccent = Find("Rewards Window Accent").GetComponent<Image>();
                var dailyAccent = windowAccent.color;
                var categoryAccents = new HashSet<Color> { dailyAccent };
                var before = first.GetComponent<Image>().sprite;
                Capture("01-daily");

                Click(first.Find("Reward Icon").gameObject);
                yield return null;
                Capture("02-reward-info");
                Click(Find("Resource Info Close"));
                var claim = first.Find("Quest Action").GetComponent<Button>();
                var coinsBeforeClaim = fixture.Current.economy.softCurrency;
                Click(claim.gameObject);
                yield return null;
                Assert.That(progress.IsClaimed(ActivityPeriod.Daily, "dailyLogin"), Is.True);
                Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(coinsBeforeClaim + 200));
                claim.onClick.Invoke();
                Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(coinsBeforeClaim + 200));
                Assert.That(first.GetComponent<Image>().sprite, Is.Not.SameAs(before));
                Assert.That(first.Find("Task Title").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.RewardQuest("dailyLogin", string.Empty)));
                Assert.That(first.Find("Claimed Stamp/Claimed Status").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.RewardClaimed()));
                Assert.That(first.Find("Claimed Check").gameObject.activeInHierarchy, Is.True);
                Assert.That(first.Find("Quest Action").gameObject.activeInHierarchy, Is.False);
                Assert.That(windowAccent.color, Is.EqualTo(dailyAccent));
                Capture("03-claimed");

                Click(Find("Weekly Rewards Tab"));
                yield return null;
                Assert.That(categoryAccents.Add(windowAccent.color), Is.True);
                Assert.That(first.Find("Task Title").GetComponent<TMP_Text>().text,
                    Is.Not.EqualTo(GameText.RewardQuest("dailyLogin", string.Empty)));
                var viewport = Find("Quest Scroll Viewport").GetComponent<RectTransform>();
                for (var i = 1; i <= ActivityQuestCatalog.VisibleQuestCount; i++)
                {
                    var row = Find($"Reward Row {i}").transform;
                    var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, row);
                    Assert.That(bounds.max.y, Is.LessThanOrEqualTo(viewport.rect.yMax + .1f), $"Row {i} top");
                    Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(viewport.rect.yMin - .1f), $"Row {i} bottom");
                }
                Assert.That(Find("Reset Countdown").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.RewardsRefresh(GameText.QuestMultiDayTime(5, "06:18"))));
                Capture("02-weekly");

                now = now.Date.AddDays(1).AddSeconds(2);
                Click(Find("Daily Rewards Tab"));
                yield return null;
                Assert.That(windowAccent.color, Is.EqualTo(dailyAccent));
                Assert.That(Find("Reset Countdown").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.RewardsRefresh("23:59:58")));
                Assert.That(Find("Completed Quest Count").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.QuestCompletedCount(0, ActivityQuestCatalog.VisibleQuestCount)));
                Assert.That(first.Find("Quest Action").gameObject.activeInHierarchy, Is.True);

                Click(Find("Bosses Rewards Tab"));
                yield return null;
                Assert.That(categoryAccents.Add(windowAccent.color), Is.True);
                Assert.That(GameObject.Find("Quest Reset Timer"), Is.Null);
                Assert.That(Find("Quest Category Empty Label").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.QuestCategoryEmpty()));
                Capture("04-bosses");

                Click(Find("Arena Rewards Tab"));
                yield return null;
                Assert.That(categoryAccents.Add(windowAccent.color), Is.True);
                Capture("05-arena");

                Click(Find("Dungeons Rewards Tab"));
                yield return null;
                Assert.That(categoryAccents.Add(windowAccent.color), Is.True);
                Capture("06-dungeons");

                var checkSave = new JsonFileSaveService(path);
                checkSave.LoadOrCreate();
                Assert.That(checkSave.Current.activity.dailyClaimedQuestIds, Does.Contain("dailyLogin"));
                Click(Find("Rewards Close"));
                yield return null;
                Assert.That(GameObject.Find("Rewards Canvas"), Is.Null);
            }
            finally
            {
                saveProperty.SetValue(null, originalSave);
                economyProperty.SetValue(null, originalEconomy);
                activityProperty.SetValue(null, originalActivity);
                AppServices.Localization.SetLanguage(originalLanguage);
                fixture.Delete();
            }
        }

        private static GameObject Find(string name)
        {
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            return target;
        }

        private static void Click(GameObject target)
        {
            var button = target.GetComponent<Button>();
            Assert.That(button != null && button.interactable, Is.True, target.name);
            button.onClick.Invoke();
        }

        private static void AssertCenteredText(string name)
        {
            var label = Find(name).GetComponent<TMP_Text>();
            label.ForceMeshUpdate();
            float bottom = float.PositiveInfinity;
            float top = float.NegativeInfinity;
            for (int i = 0; i < label.textInfo.characterCount; i++)
            {
                var glyph = label.textInfo.characterInfo[i];
                if (!glyph.isVisible) continue;
                bottom = Mathf.Min(bottom, glyph.bottomLeft.y);
                top = Mathf.Max(top, glyph.topRight.y);
            }
            Assert.That((bottom + top) * .5f, Is.EqualTo(label.rectTransform.rect.center.y).Within(.5f), name);
        }

        private static void AssertPreview(int day, string sprite, string amount)
        {
            Assert.That(Find("Login Preview Day").GetComponent<TMP_Text>().text,
                Is.EqualTo(GameText.RewardDayProgress(day, SaveActivityProgressData.DailyLoginStreakLength)));
            var icon = Find("Login Preview Icon").GetComponent<Image>();
            var platform = Find("Login Hologram Stage").GetComponent<RectTransform>();
            Assert.That(icon.sprite.texture.name, Is.EqualTo(sprite));
            Assert.That(icon.rectTransform.anchoredPosition.x, Is.EqualTo(platform.anchoredPosition.x));

            var cardAmount = Find($"Login Day {day}").transform.Find("Day Reward Amount");
            if (amount == null)
            {
                Assert.That(GameObject.Find("Login Amount Plaque"), Is.Null);
                Assert.That(cardAmount, Is.Null);
                return;
            }

            var amountLabel = Find("Login Preview Amount").GetComponent<TMP_Text>();
            var amountPlaque = Find("Login Amount Plaque").GetComponent<RectTransform>();
            Assert.That(amountLabel.text, Is.EqualTo(amount));
            Assert.That(cardAmount.GetComponent<TMP_Text>().text, Is.EqualTo(amount));
            Assert.That(amountLabel.rectTransform.parent, Is.EqualTo(amountPlaque));
            Assert.That(amountPlaque.anchoredPosition.x, Is.GreaterThan(platform.anchoredPosition.x));
        }

        private static string CaptureDirectory => Environment.GetEnvironmentVariable("GAME_REWARDS_CAPTURE_DIR")
            ?? Path.Combine(Application.dataPath, "..", "Captures", "daily-login-terminal");

        private static void CaptureTerminal(string name, string canvasName = "Daily Login Terminal Canvas")
        {
            if (!Application.isEditor) return;
            var main = Find("Menu Canvas").GetComponent<Canvas>();
            var previous = main.renderMode;
            var distance = main.planeDistance;
            var camera = main.worldCamera;
            try
            {
                main.renderMode = RenderMode.ScreenSpaceCamera;
                main.worldCamera = Camera.main;
                main.planeDistance = Camera.main.nearClipPlane + 1f;
                CrewLoungeTests.Capture(name, CaptureDirectory, canvasName);
            }
            finally
            {
                main.renderMode = previous;
                main.worldCamera = camera;
                main.planeDistance = distance;
            }
        }

        private static void Capture(string name)
        {
            if (Application.isEditor)
                CrewLoungeTests.Capture("tasks-" + name, CaptureDirectory,
                    "Rewards Canvas");
        }
    }
}
