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
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed partial class StarterWeaponsBattleSmokeTests
    {
        [UnityTest]
        public IEnumerator ElementalContact_CampaignShot([Values("weapon.toxic", "weapon.emp")] string id)
        {
            WeaponProgressionBridge.UnlockedResolver = key => key == id || Array.IndexOf(StarterIds, key) >= 0;
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu, LoadSceneMode.Single);
            MenuSceneController.EnsureCreated();
            yield return EnterFirstCampaignMission();
            var deadline = Time.realtimeSinceStartup + 50f;
            while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(GameSceneNames.Battle, SceneManager.GetActiveScene().name);
            yield return null;
            var scene = Object.FindAnyObjectByType<BattleSceneController>();
            var sim = Get<BattleSimulation>(scene, "_simulation");
            var grid = Get<BattleTerrain>(scene, "_battleTerrain").Grid;
            var inventory = Get<WeaponInventoryRuntime>(scene, "_inventory");
            var target = sim.State.GetTeam(BattleTeamId.Opponent).Units[0];
            var player = sim.State.GetTeam(BattleTeamId.Player).Units[0];
            var motor = Get<Dictionary<string, UnitMotor>>(scene, "_unitMotors")[target.UnitId];
            var view = GameObject.Find(target.UnitId).GetComponent<BattleUnitView>();
            scene.enabled = false;
            Set(scene, "_firstBattleGuide", null);
            var side = PreferredSide(grid, player.Position);
            var x = player.Position.x + side * 2.6f;
            Assert.IsTrue(grid.TryFindSurfaceBelow(x, player.Position.y + 3f, 7f, out var floor));
            target.MoveTo(new Vector2(x, floor + motor.BodyBounds.height * .5f));
            motor.Teleport(target.Position);
            inventory.TryAddTemporaryWeapon(PrototypeWeaponLibrary.CreateAll().Single(w => w.WeaponId == id), 1);
            Invoke(scene, "OnHudWeaponSelected", inventory.Weapons.ToList().FindIndex(w => w.WeaponId == id));
            Assert.AreEqual(id, inventory.Selected.WeaponId);
            var origin = player.Position + Vector2.up * .1f;
            Set(scene, "_aimState", new AimState(origin, (target.Position - origin).normalized, 14f, true));
            var before = CountTerrainCells(grid);
            var health = target.Health;
            var poison = id == "weapon.toxic";
            var contact = false;
            var cleared = false;
            var sawCloud = false;
            var hop = false;
            var folder = Environment.GetEnvironmentVariable("GAME_EXPOSURE_FRAMES");
            var camera = Camera.main;
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            var oldSize = camera.orthographicSize;
            var oldPosition = camera.transform.position;
            var oldDelta = Time.captureDeltaTime;
            var rt = RenderTexture.GetTemporary(800, 450, 24);
            var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            try
            {
                Time.captureDeltaTime = 1f / 24f;
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(Path.Combine(folder,id));
                for (var frame = 0; frame < 100; frame++)
                {
                    if (frame == 14) Invoke(scene, "Fire");
                    for (var tick = 0; tick < 5; tick++) sim.Tick(1f / 120f);
                    Invoke(scene, "RefreshUnitViews");
                    yield return null;
                    var layer = view.transform.Find("Elemental contact");
                    var lit = layer && layer.GetComponent<MeshRenderer>().enabled;
                    contact |= lit && target.Health < health;
                    cleared |= contact && !lit;
                    sawCloud |= GameObject.Find("Toxic Cloud and Pool") != null;
                    hop |= target.Health < health && motor.Velocity.y > .1f;
                    if (string.IsNullOrEmpty(folder)) continue;
                    camera.orthographicSize = 1.8f;
                    camera.transform.position = new Vector3((player.Position.x + target.Position.x) * .5f,
                        Mathf.Min(player.Position.y, target.Position.y) + .34f, oldPosition.z);
                    camera.targetTexture = rt;
                    camera.Render();
                    RenderTexture.active = rt;
                    image.ReadPixels(new Rect(0,0,rt.width,rt.height), 0,0,false);
                    File.WriteAllBytes(Path.Combine(folder,id,frame.ToString("D4")+".jpg"),image.EncodeToJPG(92));
                }
                Assert.IsTrue(contact, "The shot must reach and visibly affect the campaign target.");
                Assert.AreEqual(before, CountTerrainCells(grid));
                Assert.AreEqual(poison, sawCloud);
                if (poison)
                {
                    Assert.IsTrue(sim.IsUnitPoisoned(target.UnitId));
                    for (var turn = 0; turn < 8 && sim.IsUnitPoisoned(target.UnitId); turn++)
                        sim.AdvanceTurnDueToNoUsableWeapon();
                    Invoke(scene, "RefreshUnitViews");
                    for (var frame = 0; frame < 9; frame++) yield return null;
                    Assert.IsFalse(sim.IsUnitPoisoned(target.UnitId));
                    Assert.IsFalse(view.transform.Find("Elemental contact").GetComponent<MeshRenderer>().enabled);
                }
                else Assert.IsTrue(hop && cleared, "The target hops and the contact arcs expire.");
            }
            finally
            {
                Time.captureDeltaTime = oldDelta;
                camera.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                camera.orthographicSize = oldSize;
                camera.transform.position = oldPosition;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(image);
            }
        }
    }
}
