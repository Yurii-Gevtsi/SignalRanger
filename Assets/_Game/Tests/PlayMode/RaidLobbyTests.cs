using System.Linq;
using System.Collections;
using System.IO;
using Game.App;
using Game.Core;
using Game.Core.Modes;
using Game.Progression.Modes;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Simulation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class RaidLobbyTests
    {
        [UnityTest]
        public IEnumerator AtlasRaidWaitsForClearBriefingBeforeStartingClock()
            => RunRaid(RaidMission.Clear);

        [UnityTest] public IEnumerator RaidIntercept() => RunRaid(RaidMission.Intercept);
        [UnityTest] public IEnumerator RaidTopOpening() => RunRaid(RaidMission.Sabotage);
        [UnityTest] public IEnumerator RaidCargo() => RunRaid(RaidMission.Cargo);
        [UnityTest] public IEnumerator RaidHunt() => RunRaid(RaidMission.Hunt);

        private static readonly string[] ExerciseMaps = CampaignPlanetCatalog.Sectors.SelectMany(s => s.Planets)
            .Select(p => p.ArenaId).Distinct().ToArray();

        [UnityTest]
        public IEnumerator AdminRaidMap([ValueSource(nameof(ExerciseMaps))] string map)
        {
            var effect = (RaidModifier)(System.Array.IndexOf(ExerciseMaps, map) % 7);
            // Each map runs a full selected scenario. Probe all other layouts on its loaded mask.
            var mission = map switch
            {
                "arena.forest" or "arena.laguna" => RaidMission.Sabotage,
                "arena.bones" or "arena.city" => RaidMission.Intercept,
                "arena.grib" or "arena.vines" => RaidMission.Cargo,
                "arena.monument" or "arena.robots" => RaidMission.Hunt,
                _ => RaidMission.Clear
            };
            if (map == "arena.forest") effect = RaidModifier.Wind;
            if (map == "arena.city") effect = RaidModifier.FireRain;
            yield return RunRaid(mission, map, effect);
        }

        private static void ValidateLayouts(BattleSceneController battle, BattleSimulation sim, string map)
        {
            var terrain = (Game.Gameplay.Battle.Terrain.BattleTerrain)typeof(BattleSceneController)
                .GetField("_battleTerrain", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(battle);
            var camera = Camera.main;
            Vector2 min = camera.ViewportToWorldPoint(Vector3.zero);
            var rect = new Rect(min, (Vector2)camera.ViewportToWorldPoint(Vector3.one) - min);
            var player = sim.State.GetTeam(BattleTeamId.Player).Units[0];
            var opponent = sim.State.GetTeam(BattleTeamId.Opponent).Units[0];
            // Clone only the terrain. The running goal's solid collider must not mask candidate sites.
            var mask = terrain.Grid;
            var cells = typeof(Game.Gameplay.Battle.Terrain.TerrainGrid)
                .GetField("_solid", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            var missing = new System.Collections.Generic.List<string>();
            foreach (var type in new[] { RaidMission.Intercept, RaidMission.Sabotage, RaidMission.Cargo, RaidMission.Hunt })
            {
                var copy = new Game.Gameplay.Battle.Terrain.TerrainGrid(mask.Origin, mask.CellSize, mask.Width, mask.Height);
                ((bool[])cells.GetValue(mask)).CopyTo((bool[])cells.GetValue(copy), 0);
                var state = new BattleState(sim.State.Teams, sim.State.Turn);
                var objective = RaidObjective.Create(state, copy, new RaidPlan(type, 2), rect);
                if (objective == null) { missing.Add(type.ToString()); continue; }
                if (type == RaidMission.Hunt) continue;
                foreach (var pad in objective.LandingDecks)
                {
                    // The untouched landscape must intersect each added support.
                    Assert.True(mask.TryFindSurfaceBelow(pad.center.x, pad.yMax + .04f, pad.height + .04f,
                        out float contact, true), $"{map} floating support at {pad}");
                    Assert.That(contact, Is.InRange(pad.yMin - .02f,pad.yMax + .02f));
                }
                void Check(Vector2 p, float height, float width)
                {
                    for (int k = -4; k <= 4; k++)
                    {
                        var x = p.x + width * k / 4;
                        Assert.IsTrue(copy.TryFindSurfaceBelow(x,p.y,.44f + height,out var ground,true),
                            $"{map} {type} missing support under {p}");
                        Assert.That(p.y - height - ground, Is.InRange(-.045f,.36f), $"{map} {type} tilted base at {p}");
                    }
                }
                if (type == RaidMission.Sabotage) Check(objective.Target, 1.04f, .82f);
                if (type == RaidMission.Cargo) Check(objective.Target, .54f, .82f);
                for (int i = 0; i < objective.Count; i++)
                {
                    var p = objective.Point(i);
                    Check(p,.54f,type == RaidMission.Intercept ? .4f : .52f);
                    Assert.Greater(Vector2.Distance(p,player.Position),1f);
                    Assert.Greater(Vector2.Distance(p,opponent.Position),1f);
                }
            }
            Assert.IsEmpty(missing, map + " missing " + string.Join(",",missing));
        }

        private static IEnumerator RunRaid(RaidMission expected, string map = null, RaidModifier effect = RaidModifier.None)
        {
            AppServices.Initialize();
            var oldSave = AppServices.SaveService;
            var oldSession = AppServices.Session;
            var language = AppServices.Localization.LanguageCode;
            var profile = new Game.Data.Save.JsonFileSaveService(Path.Combine(Application.temporaryCachePath,
                System.Guid.NewGuid() + ".json"));
            var data = profile.LoadOrCreate().Data;
            data.settings.hasSelectedLanguage = true;
            bool manual = map != null;
            data.settings.adminModeEnabled = manual;
            var chapters = CampaignPlanetCatalog.Sectors[0].Planets.Select(p => p.ChapterId);
            if (!manual) foreach (var m in AppServices.Missions.Where(m => chapters.Contains(m.ChapterId)))
                data.campaign.completedMissionIds.Add(m.MissionId);
            profile.Save(data);
            var folder = Path.Combine(Application.dataPath, "..", "Temp", "RaidMissions", expected.ToString());
            if (manual) folder = Path.Combine(Application.dataPath, "..", "Temp", "RaidExercise", map);
            IEnumerator Frame(string name)
            {
                yield return null;
                if (!Directory.Exists(folder)) yield break;
                yield return new WaitForEndOfFrame();
                var texture = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG());
                Object.Destroy(texture);
            }
            try
            {
                var campaign = new Game.Progression.Missions.CampaignProgressionService(data, AppServices.Missions,
                    new Game.Economy.EconomyService(data));
                typeof(AppServices).GetProperty(nameof(AppServices.SaveService)).SetValue(null, profile);
                var setups = new RaidSetupService(AppServices.Missions);
                var seed = manual ? "exercise-" + map : Enumerable.Range(0, 500).Select(i => "raid-e2e-" + i).First(key =>
                {
                    var setup = setups.CreateSetup(data.campaign.completedMissionIds, 1, RaidDifficulty.Hard, key);
                    return setup.Plan.Mission == expected;
                });
                typeof(AppServices).GetProperty(nameof(AppServices.Session)).SetValue(null,
                    new GameSessionService(data, campaign, AppServices.Content, () => seed));
                AppServices.Localization.SetLanguage("uk");
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                yield return null;
                float menuDeadline = Time.realtimeSinceStartup + 45;
                while (GameObject.Find("Loading Screen") && Time.realtimeSinceStartup < menuDeadline) yield return null;
                foreach (var back in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(back)) { Click(back); yield return null; }
                Click("Play Button");
                yield return null;
                Click("Campaign Mode Tab Raid");
                yield return null;
                if (expected == RaidMission.Clear) yield return Frame("01-menu");
                foreach (var id in new[] { "intercept", "sabotage", "cargo", "hunt", "clear" })
                    AssertClickable("Raid Mission " + id);
                if (manual)
                {
                    var session = AppServices.Session;
                    Assert.False(session.PrepareRaidExercise("missing",expected,effect,RaidDifficulty.Hard).IsAvailable);
                    var configured = session.PrepareRaidExercise(map,expected,effect,RaidDifficulty.Hard);
                    Assert.True(configured.IsAvailable);
                    data.settings.adminModeEnabled = false;
                    Assert.False(session.SelectRaid(configured));
                    Assert.False(session.PrepareRaidExercise(map,expected,effect,RaidDifficulty.Hard).IsAvailable);
                    data.settings.adminModeEnabled = true;
                    Click("Raid Test");
                    yield return null;
                    yield return Frame("02-sandbox");
                    Canvas.ForceUpdateCanvases();
                    AssertClickable("Test Mission Next");
                    Click("Test Mission Next");
                    Click("Raid Mission " + expected.ToString().ToLowerInvariant());
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    AssertClickable("Test Map Next");
                    AssertClickable("Test Difficulty Next");
                    AssertClickable("Test Modifier Previous");
                    for (int i = 0; i < System.Array.IndexOf(ExerciseMaps, map); i++) Click("Test Map Next");
                    for (int i = 0; i < (int)effect; i++) Click("Test Modifier Next");
                    Click("Test Difficulty Next");
                    Assert.IsNull(GameObject.Find("Raid Random Mission"));
                    Assert.IsNull(GameObject.Find("Selected Mission"));
                    Assert.That(GameObject.Find("Test Mission").transform.Find("Value").GetComponent<TMP_Text>().text,
                        Is.EqualTo(AppServices.Localization.Translate("raidLobby." + expected.ToString().ToLowerInvariant())));
                    yield return Frame("03-config");
                }
                else
                {
                    Click("Raid Mission sabotage");
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Canvas.ForceUpdateCanvases();
                    Assert.That(GameObject.Find("Brief Art").GetComponent<Image>().sprite.texture.name, Is.EqualTo("sabotage"));
                    Assert.IsNull(GameObject.Find("Next Reactor"));
                    Click("Raid Close Preview");
                    Click("Raid Hard");
                }
                yield return null;
                yield return new WaitForEndOfFrame();
                Canvas.ForceUpdateCanvases();
                AssertClickable("Start Raid");
                Click("Start Raid");
                float end = Time.realtimeSinceStartup + 45;
                while ((SceneManager.GetActiveScene().name != GameSceneNames.Battle || GameObject.Find("Loading Screen"))
                       && Time.realtimeSinceStartup < end) yield return null;
                Assert.That(GameSessionContext.SelectedBattleMode, Is.EqualTo(BattleMode.Raid));
                Assert.That(GameSessionContext.SelectedAiDifficulty, Is.EqualTo(2));
                var battle = Object.FindAnyObjectByType<BattleSceneController>();
                var sim = (BattleSimulation)typeof(BattleSceneController).GetField("_simulation",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(battle);
                Assert.That(battle.RaidPlan.Mission, Is.EqualTo(expected), GameSessionContext.SelectedArenaId);
                if (manual)
                {
                    Assert.AreEqual(map, GameSessionContext.SelectedArenaId);
                    Assert.AreEqual(effect, GameSessionContext.ActiveRaidModifier, map);
                    Assert.True(GameSessionContext.IsRaidExercise);
                    Assert.False(GameSessionContext.IsAdminTestRaid);
                    Assert.False(GameSessionContext.SupportDropsEnabled);
                }
                string mission = expected.ToString().ToLowerInvariant();
                Assert.That(GameObject.Find("Raid Brief Title").GetComponent<TMP_Text>().text,
                    Is.EqualTo(AppServices.Localization.Translate("raidLobby." + mission)));
                Assert.That(GameObject.Find("Brief Art").GetComponent<Image>().sprite.texture.name,
                    Is.EqualTo(mission));
                Assert.IsNull(GameObject.Find("Next Reactor"));
                string row = GameSessionContext.ActiveRaidModifier switch
                {
                    RaidModifier.None => "calm",
                    RaidModifier.FireRain => "fireRain",
                    _ => GameSessionContext.ActiveRaidModifier.ToString().ToLowerInvariant()
                };
                Assert.That(GameObject.Find("Brief " + row), Is.Not.Null);
                float time = sim.MovementTimeRemaining;
                yield return new WaitForSecondsRealtime(.35f);
                yield return Frame("05-brief");
                Assert.That(sim.MovementTimeRemaining, Is.EqualTo(time));
                Assert.That(GameObject.Find("Raid Brief Context").GetComponent<TMP_Text>().text,
                    Does.Contain(" · "));
                Assert.That(GameObject.Find("Battle HUD Canvas"), Is.Null);
                AssertClickable("Raid Begin Turn");
                Click("Raid Begin Turn");
                yield return null;
                yield return new WaitForSecondsRealtime(.35f);
                yield return Frame("06-battle");
                Assert.That(GameObject.Find("Raid Briefing"), Is.Null);
                Assert.That(GameObject.Find("Battle HUD Canvas"), Is.Not.Null);
                if (expected != RaidMission.Clear)
                {
                    var progress = GameObject.Find("Raid Progress").GetComponent<RectTransform>();
                    var corners = new Vector3[4];
                    progress.GetWorldCorners(corners);
                    float right = corners[2].x;
                    foreach (Transform child in progress.parent)
                    {
                        if (child is not RectTransform sibling || !sibling.gameObject.activeInHierarchy ||
                            !(sibling.name.EndsWith(" Indicator") || sibling.name == "Turn Timer")) continue;
                        sibling.GetWorldCorners(corners);
                        Assert.Less(right, corners[0].x, $"{map} overlapping {sibling.name}");
                    }
                    if (expected == RaidMission.Hunt)
                    {
                        var ship = GameObject.Find("Raid Hunt 0").GetComponent<SpriteRenderer>().sprite.texture;
                        Assert.AreEqual("hunt", ship.name);
                        Assert.LessOrEqual(ship.width, 256);
                        TestContext.WriteLine($"Raid Hunt {ship.width}x{ship.height} {ship.format} " +
                            $"resident {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(ship)} bytes");
                    }
                }
                Assert.That(sim.MovementTimeRemaining, Is.LessThan(time));
                if (manual)
                {
                    ValidateLayouts(battle, sim, map);
                    if (expected == RaidMission.Hunt)
                    {
                        sim.EndActiveTurn();
                        yield return Frame("07-turn");
                        if (sim.State.Turn.ActiveTeam == BattleTeamId.Opponent) sim.EndActiveTurn();
                        for (int i=0;i<4;i++) yield return Frame("08-flight-" + i);
                        yield return new WaitForSecondsRealtime(.45f);
                        yield return Frame("09-flight");
                    }
                    yield break;
                }
                if (expected == RaidMission.Clear)
                {
                    Assert.IsNull(GameObject.Find("Raid Progress"));
                    Assert.GreaterOrEqual(sim.State.GetTeam(BattleTeamId.Opponent).Units.Count, 2);
                    var cannon = Enumerable.Range(0, sim.ActiveInventory.Count)
                        .First(i => sim.ActiveInventory.Weapons[i].WeaponId == "weapon.impulse");
                    sim.ActiveInventory.Select(cannon);
                    var shooter = sim.State.GetUnit(sim.State.Turn.ActiveUnitId);
                    var target = sim.State.GetTeam(BattleTeamId.Opponent).Units[0];
                    var dir = ((target.Position - shooter.Position).normalized + Vector2.up * .37f).normalized;
                    var shot = sim.TryFire(new AimState(shooter.Position + dir * .7f, dir, 14f, true));
                    Assert.That(shot.Outcome, Is.EqualTo(BattleFireOutcome.Fired));
                    for (int i = 0; i < 12; i++)
                    {
                        yield return Frame("07-shot-" + i.ToString("D2"));
                        if (!sim.HasProjectilesInFlight && i > 2) break;
                    }
                    yield return new WaitForSecondsRealtime(.22f);
                    yield return Frame("08-after");
                    yield break;
                }
                Assert.That(GameObject.Find("Raid Counter").GetComponent<TMP_Text>().text, Is.Not.Empty);
                var r = sim.State.Raid;
                Assert.IsNull(GameObject.Find("Transport"));
                Assert.IsNull(GameObject.Find("Raid Guide"));
                if (expected == RaidMission.Intercept)
                {
                    Assert.AreEqual(0,r.TurnToLanding(0));
                    sim.EndActiveTurn();
                    Assert.AreEqual(BattleTeamId.Opponent, sim.State.Turn.ActiveTeam);
                    CollectionAssert.AreEqual(GameSessionContext.SelectedOpponentWeaponIds,
                        sim.ActiveInventory.Weapons.Select(w => w.WeaponId).ToArray());
                    yield return Frame("07-drop");
                    Assert.That(sim.State.GetTeam(BattleTeamId.Opponent).Units.Count, Is.EqualTo(2));
                    Assert.IsNotNull(GameObject.Find("raid.drop.1"));
                }
                if (expected == RaidMission.Hunt)
                {
                    var p = r.Point(0);
                    sim.EndActiveTurn();
                    yield return Frame("07-before");
                    if (sim.State.Turn.ActiveTeam==BattleTeamId.Opponent) sim.EndActiveTurn();
                    for (int i = 0; i < 4; i++) yield return Frame("08-move-" + i);
                    yield return new WaitForSecondsRealtime(.45f);
                    yield return Frame("09-patrol");
                    Assert.AreNotEqual(p,r.Point(0));
                }
                if (expected == RaidMission.Cargo || expected == RaidMission.Sabotage)
                {
                    var player = sim.State.GetTeam(BattleTeamId.Player).Units[0];
                    var motors = (System.Collections.Generic.Dictionary<string,Game.Gameplay.Battle.Motion.UnitMotor>)
                        typeof(BattleSceneController).GetField("_unitMotors",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(battle);
                    // Approach from the side so the switch remains visible after interaction.
                    var pos = r.Point(0);
                    if (expected == RaidMission.Sabotage) pos += Vector2.left * .89f;
                    player.MoveTo(pos);
                    motors[player.UnitId].Teleport(pos);
                    yield return new WaitForSecondsRealtime(.3f);
                    yield return Frame("07-reach");
                    if (expected == RaidMission.Cargo)
                    {
                        sim.EndActiveTurn();
                        yield return Frame("08-linked");
                        Assert.AreEqual(50,r.Progress(0));
                        sim.EndActiveTurn();
                        yield return Frame("09-data");
                        Assert.AreEqual(100,r.Progress(0));
                    }
                    else
                    {
                        var terminal = GameObject.Find("Raid Sabotage 0").GetComponent<SpriteRenderer>();
                        var marker = GameObject.Find("Raid Marker 0").GetComponent<SpriteRenderer>();
                        var texture = terminal.sprite.texture;
                        Assert.AreEqual("power_terminal", texture.name);
                        Assert.AreEqual(Color.white, terminal.color);
                        Assert.True(marker.enabled);
                        Assert.LessOrEqual(texture.width, 128);
                        TestContext.WriteLine($"Raid terminal {texture.width}x{texture.height} {texture.format} " +
                            $"resident {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(texture)} bytes");
                        Click("Disable Relay");
                        yield return Frame("08-disable");
                        Assert.AreEqual(1,r.Completed);
                        Assert.False(marker.enabled);
                        Assert.Less(terminal.color.maxColorComponent, .5f);
                        Assert.AreEqual(Color.white, GameObject.Find("Raid Sabotage 1").GetComponent<SpriteRenderer>().color);
                        Assert.False(battle.CanDisableRelay);
                    }
                }
            }
            finally
            {
                typeof(AppServices).GetProperty(nameof(AppServices.Session)).SetValue(null, oldSession);
                typeof(AppServices).GetProperty(nameof(AppServices.SaveService)).SetValue(null, oldSave);
                AppServices.Localization.SetLanguage(language);
                profile.Delete();
            }
        }

        [UnityTest]
        public IEnumerator SelectingDifficultyKeepsOneLobbyAndSurvivesLanguageChanges()
        {
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
            yield return null;
            MenuSceneController.EnsureCreated();
            foreach (var back in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
                if (GameObject.Find(back)) { Click(back); yield return null; }
            var menu = Object.FindAnyObjectByType<MenuSceneController>();
            var localization = AppServices.Localization;
            var language = localization.LanguageCode;
            var previous = AppServices.SaveService;
            var profile = new Game.Data.Save.JsonFileSaveService(System.IO.Path.Combine(
                Application.temporaryCachePath, System.Guid.NewGuid() + ".json"));
            profile.LoadOrCreate();
            profile.Current.settings.hasSelectedLanguage = true;
            try
            {
                // Normal three-difficulty layout with the first sector cleared.
                profile.Current.settings.adminModeEnabled = false;
                var chapters = CampaignPlanetCatalog.Sectors[0].Planets.Select(p => p.ChapterId);
                foreach (var mission in AppServices.Missions.Where(m => chapters.Contains(m.ChapterId)))
                    profile.Current.campaign.completedMissionIds.Add(mission.MissionId);
                typeof(AppServices).GetProperty(nameof(AppServices.SaveService)).SetValue(null, profile);
                localization.SetLanguage("en");
                Click("Play Button");
                Assert.That(GameObject.Find("Campaign Mode Tab Raid").GetComponent<Button>().IsInteractable(), Is.True);
                Click("Campaign Mode Tab Raid");
                Assert.That(GameObject.Find("Raid Random Mission"), Is.Not.Null,
                    "Lobby must announce a random mission instead of permanently marking Clear as active.");
                Assert.That(GameObject.Find("Raid Random Mission").GetComponent<TMP_Text>().text,
                    Is.EqualTo(localization.Translate("raidLobby.random")));

                foreach (var mission in new[] { "intercept", "sabotage", "cargo", "hunt", "clear" })
                {
                    Click("Raid Mission " + mission);
                    Assert.That(GameObject.Find("Raid Brief Title").GetComponent<TMP_Text>().text,
                        Is.EqualTo(localization.Translate("raidLobby." + mission)));
                    Assert.That(GameObject.Find("Raid Begin Turn"), Is.Null);
                    Click("Raid Close Preview");
                    Assert.That(GameObject.Find("Raid Briefing"), Is.Null);
                }

                Assert.That(GameObject.Find("Raid Preview Art").GetComponent<Image>().sprite.texture.name,
                    Is.EqualTo("raid_scene"));
                Assert.That(GameObject.Find("Raid Difficulty Panel").GetComponent<Image>().sprite.texture.name,
                    Is.EqualTo("panel-base"));
                Assert.That(GameObject.Find("Raid Mission sabotage").transform.Find("Icon").GetComponent<Image>()
                    .sprite.texture.name, Is.EqualTo("sabotage"));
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
                var buttons = Object.FindObjectsByType<Button>();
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
                    Is.EqualTo("primary"));
            }
            finally
            {
                typeof(AppServices).GetProperty(nameof(AppServices.SaveService)).SetValue(null, previous);
                profile.Delete();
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
                var card = GameObject.Find("Raid " + tier).GetComponent<Button>();
                Assert.That(card.IsInteractable(), Is.True, tier);
                Assert.That(card.transform.Find("Check").gameObject.activeInHierarchy, Is.EqualTo(tier == expected), tier);
            }
        }

        private static void AssertClickable(string name)
        {
            Assert.IsNotNull(GameObject.Find(name), name);
            var rect = GameObject.Find(name).GetComponent<RectTransform>();
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.Positive, name);
            Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.EqualTo(rect.GetComponent<Button>()), name + " hit " + hits[0].gameObject.name);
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
