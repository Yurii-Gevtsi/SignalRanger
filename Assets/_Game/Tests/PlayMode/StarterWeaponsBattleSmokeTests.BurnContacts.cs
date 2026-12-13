using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Runtime;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed partial class StarterWeaponsBattleSmokeTests
    {
        [UnityTest]
        public IEnumerator FireGun_CampaignTargetHopsOnBurningGround() => CheckBurningGround(false);

        [UnityTest]
        public IEnumerator FireGun_BossTargetHopsOnBurningGround() => CheckBurningGround(true);

        private IEnumerator CheckBurningGround(bool boss)
        {
            const string weaponId = "weapon.fire-gun";
            WeaponProgressionBridge.UnlockedResolver = id => id == weaponId || Array.IndexOf(StarterIds, id) >= 0;
            MenuSceneController.EnsureCreated();
            if (boss)
            {
                foreach (var button in new[] { "Play Button", "Campaign Mode Tab Bosses", "Boss Slot 1", "Start Hunter Battle" })
                {
                    var control = GameObject.Find(button)?.GetComponent<Button>();
                    Assert.That(control != null && control.interactable, Is.True, button);
                    control.onClick.Invoke();
                    yield return null;
                }
            }
            else yield return EnterFirstCampaignMission();
            var deadline = Time.realtimeSinceStartup + 50f;
            while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(GameSceneNames.Battle, SceneManager.GetActiveScene().name);
            if (boss) Assert.AreEqual(GameSessionContext.HunterArenaId, GameSessionContext.SelectedArenaId);
            yield return null;
            var controller = Object.FindAnyObjectByType<BattleSceneController>();
            var simulation = Get<BattleSimulation>(controller, "_simulation");
            var inventory = Get<WeaponInventoryRuntime>(controller, "_inventory");
            var motors = Get<Dictionary<string, UnitMotor>>(controller, "_unitMotors");
            var player = simulation.State.GetTeam(BattleTeamId.Player).Units[0];
            var target = simulation.State.GetTeam(BattleTeamId.Opponent).Units[0];
            var targetMotor = motors[target.UnitId];
            var view = GameObject.Find(target.UnitId).GetComponent<BattleUnitView>();
            controller.enabled = false;
            Set(controller, "_firstBattleGuide", null);
            var spot = player.Position + Vector2.right * 2.2f;
            target.MoveTo(spot);
            targetMotor.Teleport(spot);
            inventory.TryAddTemporaryWeapon(PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == weaponId), 1);
            Invoke(controller, "OnHudWeaponSelected", inventory.Weapons.ToList().FindIndex(w => w.WeaponId == weaponId));
            Set(controller, "_aimState", new AimState(player.Position + Vector2.up * 0.2f, Vector2.right, 6.4f, true));
            var camera = Camera.main;
            var oldPosition = camera.transform.position;
            var oldSize = camera.orthographicSize;
            var oldDelta = Time.captureDeltaTime;
            var folder = Environment.GetEnvironmentVariable("GAME_BURN_CONTACT_FRAMES");
            var rt = RenderTexture.GetTemporary(720, 404, 24);
            var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            var startingHealth = target.Health;
            var scorchedCells = 0;
            simulation.TerrainCellsDestroyed += (_, cells) => scorchedCells += cells;
            try
            {
                Time.captureDeltaTime = 0.05f;
                if (!string.IsNullOrEmpty(folder))
                {
                    folder = Path.Combine(folder, boss ? "hunter" : "campaign");
                    Directory.CreateDirectory(folder);
                }
                var burned = false;
                var hops = 0;
                var wasRising = false;
                for (var frame = 0; frame < 176; frame++)
                {
                    if (frame == 8) Invoke(controller, "Fire");
                    for (var tick = 0; tick < 6; tick++) simulation.Tick(1f / 120f);
                    Invoke(controller, "RefreshUnitViews");
                    yield return null;
                    burned |= simulation.IsUnitLavaBurning(target.UnitId);
                    var rising = targetMotor.Velocity.y > 0.1f;
                    if (frame > 8 && rising && !wasRising) hops++;
                    wasRising = rising;
                    Assert.IsFalse(view.GetComponentsInChildren<SpriteRenderer>().Any(r => r.enabled && r.sprite != null &&
                        (r.sprite.texture.name == "flame_atlas" || r.sprite.texture.name == "smolder_atlas")),
                        "Flamethrower flames belong to the surface, including during subsequent status ticks.");
                    if (string.IsNullOrEmpty(folder)) continue;
                    camera.orthographicSize = 1.8f;
                    camera.transform.position = new Vector3((player.Position.x + target.Position.x) * 0.5f,
                        target.Position.y + 0.35f, oldPosition.z);
                    camera.targetTexture = rt;
                    camera.Render();
                    RenderTexture.active = rt;
                    image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
                    File.WriteAllBytes(Path.Combine(folder, frame.ToString("D3") + ".png"), image.EncodeToPNG());
                }
                Assert.That(burned, Is.True, "A live fire-gun hit still applies the shared fire status.");
                Assert.That(target.Health, Is.LessThan(startingHealth));
                Assert.That(scorchedCells, Is.GreaterThan(0));
                Assert.That(hops, Is.GreaterThanOrEqualTo(2), "A fighter on the burning ground hops again after landing.");
                for (var pass = 0; simulation.IsUnitLavaBurning(target.UnitId) && pass < 16; pass++)
                    simulation.EndActiveTurn();
                Invoke(controller, "RefreshUnitViews");
                yield return null;
                Assert.IsFalse(simulation.IsUnitLavaBurning(target.UnitId));
                Assert.IsFalse(view.GetComponentsInChildren<SpriteRenderer>().Any(r => r.enabled && r.sprite != null &&
                    (r.sprite.texture.name == "flame_atlas" || r.sprite.texture.name == "smolder_atlas")));
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
                camera.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                camera.transform.position = oldPosition;
                camera.orthographicSize = oldSize;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(image);
                if (boss) AppServices.Session.SelectNextMission();
            }
        }
    }
}
