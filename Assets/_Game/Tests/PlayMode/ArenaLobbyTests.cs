using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.Core;
using Game.Core.Modes;
using Game.Gameplay.Battle.Assembly;
using Game.Infrastructure;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class ArenaLobbyTests
    {
        private Scene _duelBattleScene;

        [UnityTest]
        public IEnumerator ArenaTab_ShowsSeasonAndCanJumpToOwnPlace()
        {
            MenuSceneController.EnsureCreated();
            var menu = Object.FindAnyObjectByType<MenuSceneController>();
            var language = AppServices.Localization.LanguageCode;
            try
            {
                AppServices.Localization.SetLanguage("en");
                Click("Play Button");
                Click("Campaign Mode Tab Arena");
                Assert.That(GameObject.Find("Arena Preview Art").GetComponent<Image>().sprite.texture.name, Is.EqualTo("sector_table"));
                Assert.That(GameObject.Find("Arena Leaders").GetComponentsInChildren<TMP_Text>().Count(t => t.name == "Player"), Is.EqualTo(3));
                Assert.That(GameObject.Find("Arena Tokens"), Is.Not.Null);
                Assert.That(GameObject.Find("Arena Dark Matter"), Is.Not.Null);
                Assert.That(GameObject.Find("Arena Waiting"), Is.Null);

                var summary = FindButton("Arena Personal Rank");
                Assert.That(summary.transform.Find("My Place").GetComponent<TMP_Text>().text, Is.EqualTo("149"));
                Assert.That(summary.transform.Find("My Points").GetComponent<TMP_Text>().text, Does.Contain("840"));
                Click("Arena Personal Rank");
                yield return null;
                var direct = GameObject.Find("Standings Viewport").GetComponent<ScrollRect>();
                Assert.That(direct.verticalNormalizedPosition, Is.LessThan(.1f));
                Assert.That(direct.content.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Place" && t.text == "149"), Is.True);
                Click("Close Standings");
                yield return null;

                Click("Arena Standings Open");
                var scroll = GameObject.Find("Standings Viewport").GetComponent<ScrollRect>();
                Assert.That(scroll.verticalNormalizedPosition, Is.EqualTo(1f).Within(.01f));
                Assert.That(GameObject.Find("Standings Content").GetComponentsInChildren<TMP_Text>().Any(t => t.text == "NovaFox"), Is.True);
                Click("Arena My Place");
                yield return null;
                Assert.That(scroll.verticalNormalizedPosition, Is.LessThan(.1f));
                Assert.That(scroll.content.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Place" && t.text == "149"), Is.True);
                var pinned = GameObject.Find("Pinned Reward Tier");
                Assert.That(pinned, Is.Not.Null);
                Assert.That(pinned.transform.Find("Player").GetComponent<TMP_Text>().text,
                    Is.EqualTo(string.Format(AppServices.Localization.Translate("arenaSector.range"), 101, 150)));
                Assert.That(pinned.transform.Find("Coins Amount").GetComponent<TMP_Text>().text, Is.EqualTo("100"));
                Assert.That(pinned.transform.Find("Crystals Amount").GetComponent<TMP_Text>().text, Is.EqualTo("2"));
                AppServices.Localization.SetLanguage("uk");
                yield return null;
                Assert.That(GameObject.Find("Standings Title").GetComponent<TMP_Text>().text,
                    Is.EqualTo(AppServices.Localization.Translate("arenaSector.rankingRewards")));
                Assert.That(GameObject.Find("Standings Viewport").GetComponent<ScrollRect>().verticalNormalizedPosition, Is.LessThan(.1f));
                Click("Close Standings");
                Assert.That(GameObject.Find("Arena Standings"), Is.Null);
                Assert.That(FindButton("Find Arena Match").GetComponentInChildren<TMP_Text>().text,
                    Is.EqualTo(AppServices.Localization.Translate("bossLobby.startBattle")));
                Click("Find Arena Match");
                Assert.That(Object.FindAnyObjectByType<DuelScreenController>(), Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(menu.gameObject);
                DestroyNamed("Duel Screen");
                DestroyNamed("Menu Canvas");
                DestroyNamed("Menu Camera");
                DestroyNamed("Menu EventSystem");
                AppServices.Localization.SetLanguage(language);
            }
        }

        [UnityTest]
        public IEnumerator ArenaDuel_CanCancelSearchAndEnterBattleAfterMatchmakingChanges()
        {
            AppServices.Initialize();
            var matchmakerBefore = AppServices.Matchmaking;
            var saved = AppServices.SaveService;
            var session = AppServices.Session;
            var fixture = new Game.Data.Save.JsonFileSaveService(System.IO.Path.Combine(
                Application.temporaryCachePath, "duel-" + System.Guid.NewGuid() + ".json"));
            var data = fixture.LoadOrCreate().Data;
            data.settings.hasSelectedLanguage = true;
            var progress = data.campaign.completedMissionIds;
            var cancellableSearch = new LocalPvpMatchmakingService(float.PositiveInfinity);
            try
            {
                progress.Clear();
                progress.AddRange(AppServices.Missions
                    .Where(mission => mission.ChapterId == "chapter.tactical-tools")
                    .Select(mission => mission.MissionId));
                fixture.Save(data);
                var campaign = new Game.Progression.Missions.CampaignProgressionService(data, AppServices.Missions,
                    new Game.Economy.EconomyService(data));
                typeof(AppServices).GetProperty(nameof(AppServices.SaveService)).SetValue(null, fixture);
                typeof(AppServices).GetProperty(nameof(AppServices.Session)).SetValue(null,
                    new GameSessionService(data, campaign, AppServices.Content));
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                yield return null;
                foreach (var back in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(back)) { Click(back); yield return null; }
                Assert.That(AppServices.Session.AreRepeatableModesUnlocked, Is.True);
                AppServices.AttachMatchmakingService(cancellableSearch);
                Click("Play Button");
                Click("Campaign Mode Tab Arena");
                Click("Find Arena Match");
                Assert.That(cancellableSearch.IsSearching, Is.True);
                yield return null;

                ClickVisibleDuelButton("Back");
                yield return null;
                Assert.That(Object.FindAnyObjectByType<DuelScreenController>(), Is.Null);
                Assert.That(cancellableSearch.IsSearching, Is.False);

                var ongoingSearch = new LocalPvpMatchmakingService(0.25f);
                AppServices.AttachMatchmakingService(ongoingSearch);
                Click("Find Arena Match");
                Assert.That(ongoingSearch.IsSearching, Is.True);
                Assert.That(FindDuelButton("Start").gameObject.activeInHierarchy, Is.False);

                // Online sign-in may install a new adapter before this queue completes.
                AppServices.AttachMatchmakingService(new LocalPvpMatchmakingService());
                var deadline = Time.realtimeSinceStartup + 3f;
                while (ongoingSearch.IsSearching && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.That(ongoingSearch.IsSearching, Is.False, "The original matchmaking request must complete.");
                // Let Unity render the button that was just activated by the search callback.
                yield return null;
                ClickVisibleDuelButton("Start");
                Assert.That(GameSessionContext.SelectedBattleMode, Is.EqualTo(BattleMode.Pvp));
                Assert.That(GameSessionContext.SelectedPvpOpponent?.IsBotBackfill, Is.True);

                deadline = Time.realtimeSinceStartup + 15f;
                while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                _duelBattleScene = SceneManager.GetSceneByName(GameSceneNames.Battle);
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(_duelBattleScene));
                Assert.That(Object.FindAnyObjectByType<BattleSceneController>(), Is.Not.Null);
            }
            finally
            {
                DestroyNamed("Duel Screen");
                DestroyNamed("Loading Screen");
                DestroyNamed("Menu Scene Controller");
                DestroyNamed("Menu Canvas");
                DestroyNamed("Menu Camera");
                DestroyNamed("Menu EventSystem");
                typeof(AppServices).GetProperty(nameof(AppServices.SaveService)).SetValue(null, saved);
                typeof(AppServices).GetProperty(nameof(AppServices.Session)).SetValue(null, session);
                fixture.Delete();
                AppServices.AttachMatchmakingService(matchmakerBefore);
                AppServices.Session.SelectNextMission();
            }
        }

        [UnityTearDown]
        public IEnumerator UnloadDuelBattleScene()
        {
            if (_duelBattleScene.IsValid() && _duelBattleScene.isLoaded)
            {
                SceneManager.SetActiveScene(SceneManager.CreateScene("ArenaDuelTestCleanup"));
                yield return SceneManager.UnloadSceneAsync(_duelBattleScene);
            }
        }

        private static Button FindDuelButton(string name)
        {
            var duel = Object.FindAnyObjectByType<DuelScreenController>();
            Assert.That(duel, Is.Not.Null);
            return duel.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
        }

        private static void ClickVisibleDuelButton(string name)
        {
            var button = FindDuelButton(name);
            Assert.That(button.gameObject.activeInHierarchy && button.IsInteractable(), Is.True, name);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var panel = (RectTransform)rect.parent;
            var canvas = button.GetComponentInParent<Canvas>();
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var position = RectTransformUtility.WorldToScreenPoint(null, corner);
                Assert.That(canvas.pixelRect.Contains(position), Is.True, $"{name} extends beyond the Game View.");
                Assert.That(RectTransformUtility.RectangleContainsScreenPoint(panel, position), Is.True,
                    $"{name} extends beyond the duel panel.");
            }

            var pointer = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            Assert.That(hits, Is.Not.Empty, name);
            Assert.That(hits[0].gameObject, Is.SameAs(button.gameObject), name);
            ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void DestroyNamed(string name)
        {
            var target = GameObject.Find(name);
            if (target != null)
            {
                Object.DestroyImmediate(target);
            }
        }

        private static void Click(string name)
        {
            var button = FindButton(name);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static Button FindButton(string name)
        {
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            var button = target.GetComponent<Button>();
            Assert.That(button, Is.Not.Null, name);
            return button;
        }
    }
}
