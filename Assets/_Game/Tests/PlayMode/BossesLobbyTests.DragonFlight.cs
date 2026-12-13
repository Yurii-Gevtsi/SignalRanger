using System.Collections;
using System.IO;
using System.Collections.Generic;
using Game.Gameplay.Battle.Motion;
using Game.App;
using Game.Core;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed partial class BossesLobbyTests
    {
        [UnityTest]
        public IEnumerator RecruitedDragonWalksGlidesAndLiftsWithUpControl()
        {
            AppServices.Initialize();
            var save = AppServices.SaveService;
            var economy = AppServices.Economy;
            var species = GameSessionContext.SelectedDroidId;
            var captureDelta = Time.captureDeltaTime;
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, "dragon-" + System.Guid.NewGuid() + ".json"));
            fixture.LoadOrCreate();
            fixture.Current.profile.introCompleted = true;
            fixture.Current.campaign.completedMissionIds.Add("mission.training.01");
            fixture.Current.campaign.highestUnlockedMissionIndex = 1;
            fixture.Current.profile.commanderExperience = CommanderProgressionTable.GetExperienceRequiredForLevel(9);
            fixture.Current.economy.softCurrency = 1000;
            fixture.Save(fixture.Current);
            var output = System.Environment.GetEnvironmentVariable("GAME_DRAGON_CAPTURE_DIR");
            var saveProperty = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economyProperty = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            try
            {
                saveProperty.SetValue(null, fixture);
                economyProperty.SetValue(null, new EconomyService(fixture.Current));
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (var name in new[] { "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(name)) Click(name);
                Click("Crew Button");
                Click("Crew Recruit");
                Click("Crew Candidate dragon");
                Click("Crew Hire");
                yield return null;
                Click("Crew Slot 1");
                Click("Crew Activate");
                yield return null;
                Assert.That(GameSessionContext.SelectedDroidId, Is.EqualTo("dragon"));
                if (!string.IsNullOrEmpty(output)) CrewLoungeTests.Capture("crew", output);
                Click("Crew Profile Close");
                Click("Crew Back");
                Click("Play Button");
                Click("Atlas Sector 1");
                _startedHunterBattle = true;
                Click("Open Selected Mission");
                float timeout = Time.realtimeSinceStartup + 60f;
                while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < timeout)
                    yield return null;
                yield return null;
                var battle = Object.FindAnyObjectByType<BattleSceneController>();
                Assert.That(battle, Is.Not.Null);
                var simulation = ReadBattleField<BattleSimulation>(battle, "_simulation");
                var player = simulation.State.GetTeam(BattleTeamId.Player).Units[0];
                Assert.That(player.Species, Is.EqualTo("dragon"));
                var rig = GameObject.Find(player.UnitId).GetComponentInChildren<RoundFighterRig>();
                var near = rig.transform.Find("wing_near hinge");
                var far = rig.transform.Find("wing_far hinge");
                foreach (var part in new[] { "tail", "idle_near", "idle_far", "foot_near", "foot_far",
                    "wing_near hinge/wing_near", "wing_far hinge/wing_far" })
                    Assert.That(rig.transform.Find(part).GetComponent<SpriteRenderer>().sprite, Is.Not.Null, part);
                var motor = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors")[player.UnitId];
                var camera = ReadBattleField<Camera>(battle, "_camera");
                Time.captureDeltaTime = 1f / 30f;
                for (int i = 0; i < 240 && (!GameObject.Find("Move Left").GetComponent<Button>().interactable || rig.Airborne); i++)
                    yield return null;
                float Walkable(int sign)
                {
                    var probe = new UnitMotor(simulation.Terrain.Grid, motor.Profile, motor.Position, -100f);
                    for (int i = 0; i < 100 && probe.IsStable; i++) probe.Walk(sign, 1f / 30f);
                    return Mathf.Abs(probe.Position.x - motor.Position.x);
                }
                int side = Walkable(1) >= Walkable(-1) ? 1 : -1;
                var move = GameObject.Find(side == 1 ? "Move Right" : "Move Left");
                var jump = GameObject.Find(side == 1 ? "Jump Left" : "Jump Right");
                var up = GameObject.Find("Jump Left");
                var down = GameObject.Find("Jump Right");
                var input = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                void Press(GameObject control) => ExecuteEvents.Execute(control, input, ExecuteEvents.pointerDownHandler);
                void Release(GameObject control) => ExecuteEvents.Execute(control, input, ExecuteEvents.pointerUpHandler);
                if (!string.IsNullOrEmpty(output))
                {
                    Vector2 focus = camera.WorldToScreenPoint(player.Position + Vector2.right * side);
                    typeof(BattleSceneController).GetMethod("AdjustCameraZoom",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(battle, new object[] { -camera.orthographicSize, focus });
                    camera.transform.position = new Vector3(player.Position.x + side, player.Position.y + 1f, camera.transform.position.z);
                    typeof(BattleSceneController).GetMethod("ClampCameraToArena",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(battle, null);
                }
                var centres = new List<string>();
                void CaptureFrame(string stage, int frame)
                {
                    if (string.IsNullOrEmpty(output) || frame % 2 != 0) return;
                    var file = $"{stage}-{frame:D3}.png";
                    CaptureBattle(battle, Path.Combine(output, file));
                    var relative = rig.Body.bounds.center - camera.transform.position;
                    int x = Mathf.RoundToInt(640 + relative.x * 360 / camera.orthographicSize);
                    int y = Mathf.RoundToInt(360 - relative.y * 360 / camera.orthographicSize);
                    centres.Add($"{file},{x},{y}");
                }
                Press(move);
                float distance = Mathf.Min(Walkable(side) * .78f, motor.WalkSpeed * 1.8f);
                float start = motor.Position.x;
                for (int f = 0; f < 72 && Mathf.Abs(motor.Position.x - start) < distance; f++)
                {
                    yield return null;
                    CaptureFrame("walk", f);
                }
                Release(move);
                yield return null;
                Assert.That(simulation.Embers.Count, Is.Positive);
                float nearMin = 0, nearMax = 0, farMin = 0, farMax = 0;
                float beforeLift = 0, nextPeak = 0;
                bool deployed = false, lifted = false;
                for (int frame = 0; frame < 180; frame++)
                {
                    if (frame == 3 || frame == 9) Press(jump);
                    if (frame == 5 || frame == 11) Release(jump);
                    if (frame == 14) Press(move);
                    if (frame == 46) Release(move);
                    if (frame == 27) { beforeLift = motor.Position.y; Press(up); }
                    if (frame == 29) Release(up);
                    if (frame == 55) Press(down);
                    if (frame == 88) Release(down);
                    yield return null;
                    if (frame >= 27 && frame < 55) nextPeak = Mathf.Max(nextPeak, motor.Position.y - beforeLift);
                    if (frame == 28) lifted = motor.Velocity.y > 0;
                    if (rig.Airborne)
                    {
                        Assert.AreEqual(0, motor.BackflipStartFacing);
                        var a = Mathf.DeltaAngle(0, near.localEulerAngles.z);
                        var b = Mathf.DeltaAngle(0, far.localEulerAngles.z);
                        nearMin = Mathf.Min(nearMin, a); nearMax = Mathf.Max(nearMax, a);
                        farMin = Mathf.Min(farMin, b); farMax = Mathf.Max(farMax, b);
                        deployed |= simulation.DragonGliding && near.Find("wing_near deployed").GetComponent<SpriteRenderer>().enabled;
                    }
                    CaptureFrame("flight", frame);
                    if (frame > 90 && motor.IsStable && Quaternion.Angle(near.localRotation, Quaternion.identity) < .1f) break;
                }
                if (!string.IsNullOrEmpty(output)) File.WriteAllLines(Path.Combine(output, "centres.csv"), centres);
                Assert.IsTrue(deployed);
                Assert.IsTrue(lifted);
                Assert.That(nextPeak, Is.GreaterThan(.1f));
                Assert.That(nearMax - nearMin, Is.GreaterThan(45f));
                Assert.That(farMax - farMin, Is.GreaterThan(45f));
                Assert.That(rig.Airborne, Is.False);
                Assert.That(Quaternion.Angle(Quaternion.identity, near.localRotation), Is.LessThan(.1f));
                Assert.That(Quaternion.Angle(Quaternion.identity, far.localRotation), Is.LessThan(.1f));
            }
            finally
            {
                Time.captureDeltaTime = captureDelta;
                saveProperty.SetValue(null, save);
                economyProperty.SetValue(null, economy);
                GameSessionContext.SelectDroid(species);
                fixture.Delete();
            }
        }
    }
}
