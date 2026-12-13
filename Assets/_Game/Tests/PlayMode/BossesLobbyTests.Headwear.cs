using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed partial class BossesLobbyTests
    {
        [UnityTest]
        public IEnumerator RaccoonRunsAndBackflipsWithEquippedHeadwear()
        {
            AppServices.Initialize();
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousSpecies = GameSessionContext.SelectedDroidId;
            var previousCaptureDelta = Time.captureDeltaTime;
            var saveProperty = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economyProperty = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, "headwear-" + Guid.NewGuid() + ".json"));
            fixture.LoadOrCreate();
            var data = fixture.Current;
            data.profile.introCompleted = true;
            data.profile.commanderExperience = CommanderProgressionTable.GetExperienceRequiredForLevel(9);
            data.campaign.completedMissionIds.Add("mission.training.01");
            data.campaign.highestUnlockedMissionIndex = 1;
            data.inventory.portalGear.tokens = 1000;
            var output = Environment.GetEnvironmentVariable("GAME_HEADWEAR_BATTLE_CAPTURE_DIR");
            try
            {
                saveProperty.SetValue(null, fixture);
                economyProperty.SetValue(null, new EconomyService(data));
                GameSessionContext.SelectDroid(SaveCrewRoster.Starter);
                foreach (var (hat, bodySprite) in new[] { ("trickster", "body"), ("stovepipe", "body_earless"),
                    ("crusader", "body_earless"), ("caesar", "body") })
                {
                    Assert.That(data.inventory.portalGear.Buy(hat, PortalGearCatalog.HeadSlot), Is.True);
                    Assert.That(data.inventory.portalGear.Equip(hat, PortalGearCatalog.HeadSlot), Is.True);
                    fixture.Save(data);
                    Time.captureDeltaTime = 0f;
                    yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                    MenuSceneController.EnsureCreated();
                    yield return null;
                    foreach (var name in new[] { "Rewards Back", "Arsenal Back" })
                        if (GameObject.Find(name)) { Click(name); yield return null; }
                    Click("Play Button");
                    Click("Atlas Sector 1");
                    _startedHunterBattle = true;
                    Click("Open Selected Mission");
                    float deadline = Time.realtimeSinceStartup + 60f;
                    while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneNames.Battle));
                    yield return null;

                    var battle = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                    var simulation = ReadBattleField<BattleSimulation>(battle, "_simulation");
                    var unit = simulation.State.GetTeam(BattleTeamId.Player).Units[0];
                    var motor = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors")[unit.UnitId];
                    var rig = GameObject.Find(unit.UnitId).GetComponentInChildren<RoundFighterRig>();
                    var renderer = rig.transform.Find("helmet").GetComponent<SpriteRenderer>();
                    var camera = ReadBattleField<Camera>(battle, "_camera");
                    var fit = PortalGearCatalog.GetSet(hat).FitFor(SaveCrewRoster.Starter);
                    Assert.That(renderer.transform.localPosition.x, Is.EqualTo(fit.x + fit.width / 2f - 250f).Within(.01f));
                    Assert.That(renderer.transform.localPosition.y, Is.EqualTo(410f - fit.y - fit.height / 2f).Within(.01f));
                    if (GameObject.Find("Tutorial Skip")) { Click("Tutorial Skip"); yield return null; }
                    Time.captureDeltaTime = 1f / 30f;
                    var moveRight = FindButton("Move Right");
                    for (int frame = 0; frame < 240 && (!moveRight.interactable || !motor.IsStable); frame++)
                        yield return null;
                    Assert.That(moveRight.interactable && motor.IsStable, Is.True, "ready for a grounded move");
                    if (!string.IsNullOrEmpty(output))
                    {
                        Directory.CreateDirectory(output);
                        Vector2 focus = camera.WorldToScreenPoint(unit.Position + Vector2.right);
                        typeof(BattleSceneController).GetMethod("AdjustCameraZoom", BindingFlags.Instance | BindingFlags.NonPublic)
                            .Invoke(battle, new object[] { -camera.orthographicSize, focus });
                        camera.transform.position = new Vector3(unit.Position.x + .7f, unit.Position.y + .8f, camera.transform.position.z);
                        typeof(BattleSceneController).GetMethod("ClampCameraToArena", BindingFlags.Instance | BindingFlags.NonPublic)
                            .Invoke(battle, null);
                    }

                    var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                    var centres = new List<string>();
                    void Capture(string stage, int frame)
                    {
                        Assert.That(rig.Body.sprite.name, Is.EqualTo(bodySprite), stage);
                        Assert.That(renderer.sprite.name, Is.EqualTo(hat + "_helmet"), stage);
                        if (string.IsNullOrEmpty(output) || frame % 2 != 0) return;
                        var file = $"{hat}-{stage}-{frame:D3}.png";
                        CaptureBattle(battle, Path.Combine(output, file));
                        var relative = rig.Body.bounds.center - camera.transform.position;
                        centres.Add($"{file},{Mathf.RoundToInt(640 + relative.x * 360 / camera.orthographicSize)},"
                            + $"{Mathf.RoundToInt(360 - relative.y * 360 / camera.orthographicSize)}");
                    }

                    float start = motor.Position.x;
                    ExecuteEvents.Execute(moveRight.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                    for (int frame = 0; frame < 26; frame++)
                    {
                        yield return null;
                        Capture("run", frame);
                    }
                    ExecuteEvents.Execute(moveRight.gameObject, pointer, ExecuteEvents.pointerUpHandler);
                    Assert.That(motor.Position.x, Is.GreaterThan(start + .12f));
                    for (int frame = 0; frame < 90 && !motor.IsStable; frame++) yield return null;
                    var jumpLeft = FindButton("Jump Left");
                    Assert.That(jumpLeft.interactable, Is.True, "ready for a backward jump after the run");
                    ExecuteEvents.Execute(jumpLeft.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                    yield return null;
                    ExecuteEvents.Execute(jumpLeft.gameObject, pointer, ExecuteEvents.pointerUpHandler);
                    bool flipped = false;
                    for (int frame = 0; frame < 100; frame++)
                    {
                        yield return null;
                        Capture("jump", frame);
                        flipped |= motor.IsJumping && motor.BackflipStartFacing == 1;
                        if (frame >= 12 && flipped && !motor.IsJumping && motor.IsStable) break;
                    }
                    Assert.That(flipped, Is.True, "the jump traveled against the takeoff facing");
                    if (!string.IsNullOrEmpty(output)) File.WriteAllLines(Path.Combine(output, hat + "-centres.csv"), centres);
                }
            }
            finally
            {
                Time.captureDeltaTime = previousCaptureDelta;
                GameSessionContext.SelectDroid(previousSpecies);
                saveProperty.SetValue(null, previousSave);
                economyProperty.SetValue(null, previousEconomy);
                fixture.Delete();
            }
        }
    }
}
