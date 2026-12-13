using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Runtime;
using Game.Gameplay.Battle.Simulation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class CampaignCombatTextTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [UnityTest]
        public IEnumerator CampaignShowsActualHealthLossOnBothSides()
        {
            AppServices.Initialize();
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var previous = AppServices.SaveService;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var data = save.LoadOrCreate().Data;
            data.settings.hasSelectedLanguage = true;
            data.profile.introCompleted = true;
            data.settings.adminModeEnabled = false;
            save.Save(data);
            float oldDelta = Time.captureDeltaTime;
            try
            {
                slot.SetValue(null, save);
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (string name in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(name)) Click(name);
                foreach (string name in new[] { "Play Button", "Atlas Sector 1", "Campaign Planet 1", "Open Selected Mission" })
                {
                    Click(name);
                    yield return null;
                }

                float deadline = Time.realtimeSinceStartup + 30f;
                while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneNames.Battle));
                yield return null;

                var controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                var sim = (BattleSimulation)controller.GetType().GetField("_simulation", Private).GetValue(controller);
                controller.GetType().GetField("_firstBattleGuide", Private).SetValue(controller, null);
                controller.GetType().GetField("_botTurnController", Private).SetValue(controller, null);
                var ally = sim.State.GetLivingUnits(BattleTeamId.Player).Single();
                var enemy = sim.State.GetLivingUnits(BattleTeamId.Opponent).Single();
                var allyView = GameObject.Find(ally.UnitId).GetComponentInChildren<BattleUnitView>();
                var enemyView = GameObject.Find(enemy.UnitId).GetComponentInChildren<BattleUnitView>();
                string capture = Environment.GetEnvironmentVariable("GAME_COMBAT_TEXT_CAPTURE");
                int frame = 0, playerHitFrame = -1, enemyHitFrame = -1;
                var playerHit = default(DamageEvent);
                var enemyHit = default(DamageEvent);
                sim.DamageApplied += (team, hit) =>
                {
                    if (hit.HealthBefore <= hit.HealthAfter) return;
                    if (hit.TargetTeam == BattleTeamId.Opponent && playerHitFrame < 0)
                    {
                        CheckFirstDamageFrame(enemyView);
                        enemyHit = hit;
                        playerHitFrame = frame;
                    }

                    if (hit.TargetTeam == BattleTeamId.Player && enemyHitFrame < 0)
                    {
                        CheckFirstDamageFrame(allyView);
                        playerHit = hit;
                        enemyHitFrame = frame;
                    }
                };

                Time.captureDeltaTime = 1f / 30f;
                var camera = Camera.main;
                var canvas = UnityEngine.Object.FindObjectsByType<Canvas>()
                    .FirstOrDefault(root => root.isRootCanvas && root.renderMode == RenderMode.ScreenSpaceOverlay);
                var normalCameraPosition = camera.transform.position;
                var viewport = camera.WorldToViewportPoint(allyView.transform.position);
                camera.transform.position += Vector3.up * ((viewport.y - .965f) * 2f * camera.orthographicSize);
                var edgeCameraPosition = camera.transform.position;
                yield return null;
                var atEdge = allyView.transform.Find("Health Label").GetComponent<TextMeshPro>();
                var fighterBody = allyView.GetComponentInChildren<RoundFighterRig>().Body;
                Assert.That(atEdge.enabled, Is.True);
                atEdge.ForceMeshUpdate();
                Assert.That(atEdge.transform.position.x, Is.EqualTo(allyView.transform.position.x).Within(.005f));
                Assert.That(atEdge.renderer.bounds.min.y, Is.GreaterThan(fighterBody.bounds.max.y),
                    "The entire HP label must remain above the fighter's head at the upper screen edge.");
                Assert.That(camera.WorldToViewportPoint(atEdge.renderer.bounds.max).y, Is.LessThanOrEqualTo(.99f));
                Assert.That(camera.transform.position.y, Is.GreaterThan(edgeCameraPosition.y));
                if (!string.IsNullOrEmpty(capture)) Capture(camera, canvas, "combat-text/top-edge");
                camera.transform.position = normalCameraPosition;
                yield return null;
                Click("Arsenal");
                yield return null;
                Click("Weapon 1");
                yield return null;
                controller.GetType().GetField("_aimState", Private).SetValue(controller, AimAt(allyView.FirePoint.position, enemy.Position));
                yield return null;
                Click("Fire Weapon");

                bool opponentFired = false;
                for (; frame < 450; frame++)
                {
                    yield return null;
                    if (!opponentFired && sim.State.Turn.ActiveTeam == BattleTeamId.Opponent)
                    {
                        var inventory = sim.ActiveInventory;
                        int impulse = inventory.Weapons.ToList().FindIndex(weapon => weapon.WeaponId == "weapon.impulse");
                        Assert.That(impulse, Is.GreaterThanOrEqualTo(0));
                        inventory.Select(impulse);
                        var result = sim.TryFire(AimAt(enemy.Position, ally.Position));
                        opponentFired = result.Outcome == BattleFireOutcome.Fired;
                    }
                    if (frame == playerHitFrame + 1 && playerHitFrame >= 0) CheckLabels(enemyView, enemyHit);
                    if (frame == enemyHitFrame + 1 && enemyHitFrame >= 0) CheckLabels(allyView, playerHit);

                    if (!string.IsNullOrEmpty(capture)
                        && ((playerHitFrame < 0 && frame % 3 == 0) || IsImpactFrame(frame, playerHitFrame)
                            || IsImpactFrame(frame, enemyHitFrame)))
                    {
                        Capture(camera, canvas, $"combat-text/{frame:D3}");
                    }

                    if (playerHitFrame >= 0 && enemyHitFrame >= 0 && frame > Mathf.Max(playerHitFrame, enemyHitFrame) + 29) break;
                }
                Assert.That(playerHitFrame, Is.GreaterThanOrEqualTo(0), "A player shot must remove enemy HP.");
                Assert.That(enemyHitFrame, Is.GreaterThanOrEqualTo(0), "The opponent's turn must remove player HP.");
                Assert.That(enemyView.transform.Find("Damage Number").GetComponent<TextMeshPro>().enabled, Is.False);
                Assert.That(allyView.transform.Find("Damage Number").GetComponent<TextMeshPro>().enabled, Is.False);
                Debug.Log($"Campaign combat text: enemy {enemyHit.HealthBefore} to {enemyHit.HealthAfter} at frame {playerHitFrame}, player {playerHit.HealthBefore} to {playerHit.HealthAfter} at frame {enemyHitFrame}");
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
                slot.SetValue(null, previous);
            }
        }

        private static bool IsImpactFrame(int frame, int hit) => hit >= 0 && frame <= hit + 30;

        internal static void Capture(Camera camera, Canvas canvas, string name)
        {
            var mode = canvas ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
            var previousCamera = canvas ? canvas.worldCamera : null;
            var previousDistance = canvas ? canvas.planeDistance : 0f;
            try
            {
                if (canvas)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = camera.nearClipPlane + .5f;
                    Canvas.ForceUpdateCanvases();
                }
                DungeonCombatPreviewTests.Capture(camera, name, 1000, 481);
            }
            finally
            {
                if (canvas)
                {
                    canvas.renderMode = mode;
                    canvas.worldCamera = previousCamera;
                    canvas.planeDistance = previousDistance;
                }
            }
        }

        private static AimState AimAt(Vector2 origin, Vector2 target)
        {
            Vector2 delta = target - origin;
            float gravity = Mathf.Abs(Physics2D.gravity.y);
            float power = Mathf.Sqrt(gravity * (delta.y + delta.magnitude)) * 1.12f;
            float reach = Mathf.Pow(power, 4f) - gravity * (gravity * delta.x * delta.x + 2f * delta.y * power * power);
            float angle = Mathf.Atan2(power * power + Mathf.Sqrt(Mathf.Max(0f, reach)), gravity * Mathf.Abs(delta.x));
            return new AimState(origin, new Vector2(Mathf.Sign(delta.x) * Mathf.Cos(angle), Mathf.Sin(angle)), power, true);
        }

        private static void CheckLabels(BattleUnitView view, DamageEvent hit)
        {
            var health = view.transform.Find("Health Label")?.GetComponent<TextMeshPro>();
            var damage = view.transform.Find("Damage Number")?.GetComponent<TextMeshPro>();
            Assert.That(health, Is.Not.Null);
            Assert.That(damage, Is.Not.Null, "Ordinary campaign should display loss next to the target.");
            Assert.That(damage.enabled, Is.True);
            Assert.That(health.text, Is.EqualTo(hit.HealthAfter.ToString()));
            Assert.That(damage.text, Is.EqualTo("−" + (hit.HealthBefore - hit.HealthAfter)));
        }

        private static void CheckFirstDamageFrame(BattleUnitView view)
        {
            var health = view.transform.Find("Health Label");
            var number = view.transform.Find("Damage Number");
            Assert.That(number, Is.Not.Null);
            Assert.That(number.localScale.x, Is.EqualTo(health.localScale.x).Within(.001f),
                "The first render after the damage event must already use normal label scale.");
            Assert.That(Vector2.Distance(health.position, number.position), Is.InRange(.12f, 1.6f),
                "The new number is positioned next to its target immediately.");
        }

        private static void Click(string name)
        {
            var button = GameObject.Find(name)?.GetComponent<Button>();
            Assert.That(button, Is.Not.Null, name);
            Assert.That(button.interactable, Is.True, name);
            button.onClick.Invoke();
        }
    }
}
