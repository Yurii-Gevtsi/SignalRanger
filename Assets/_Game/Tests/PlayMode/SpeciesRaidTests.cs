using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Runtime;
using Game.Gameplay.Battle.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static Game.Tests.PlayMode.CampaignCombatTextTests;

namespace Game.Tests.PlayMode
{
    public sealed class SpeciesRaidTests
    {
        [UnityTest]
        public IEnumerator AdminSpecies()
        {
            AppServices.Initialize();
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var original = AppServices.SaveService;
            var species = GameSessionContext.SelectedDroidId;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var folder = Path.Combine(Application.dataPath, "..", "Temp", "SpeciesA2Frames");
            var capture = Directory.Exists(folder);
            float oldDelta = Time.captureDeltaTime;
            try
            {
                var data = save.LoadOrCreate().Data;
                data.settings.adminModeEnabled = true;
                data.settings.hasSelectedLanguage = true;
                data.inventory.selectedSpecies = "raccoon";
                save.Save(data);
                slot.SetValue(null,save);
                GameSessionContext.SelectDroid("raccoon");
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach(var name in new[] {"Daily Login Close","Rewards Back","Arsenal Back"})
                    if(GameObject.Find(name)) { Click(name); yield return null; }
                foreach(var name in new[] {"Play Button","Campaign Mode Tab Raid","Raid Test","Start Raid"})
                {
                    Click(name);
                    yield return null;
                }
                float deadline = Time.realtimeSinceStartup+55;
                while(SceneManager.GetActiveScene().name!=GameSceneNames.Battle && Time.realtimeSinceStartup<deadline)
                    yield return null;
                Assert.IsTrue(GameSessionContext.IsAdminTestRaid);
                for(int i=0;i<25;i++) yield return null;
                var view = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                var sim = (BattleSimulation)typeof(BattleSceneController).GetField("_simulation",
                    BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);
                var camera = Camera.main;
                var leader = sim.State.GetUnit(sim.State.Turn.ActiveUnitId);
                var enemy = sim.State.GetTeam(BattleTeamId.Opponent).Units[0];
                Assert.AreEqual("robot", enemy.Species);
                // Build a fixed training corner from the game's destructible beam, above the random spawn.
                var start = leader.Position + Vector2.up * 2;
                var texture = Resources.Load<Texture2D>("UI/Weapons/titanium_barrier");
                void Beam(Vector2 point, float length, float angle)
                {
                    var size = new Vector2(length, .54f);
                    var surface = new Game.Gameplay.Battle.Terrain.PlacedTerrainSpriteSurface(texture,point,size,angle);
                    sim.Terrain.AddPlacedSurface(surface);
                    var obj = new GameObject("Training beam");
                    obj.transform.position = point;
                    obj.transform.rotation = Quaternion.Euler(0,0,angle);
                    var sprite = obj.AddComponent<SpriteRenderer>();
                    sprite.sprite = surface.Sprite;
                    var bounds = sprite.sprite.bounds;
                    obj.transform.localScale = new Vector3(size.x/bounds.size.x,size.y/bounds.size.y,1);
                    sprite.sortingOrder = 18;
                }
                // The visible beam occupies only the center of the texture's placement canvas.
                Beam(start - Vector2.up * .72f, 24, 0);
                Beam(start + new Vector2(1.03f,1.65f), 12, 90);
                var pointer = new PointerEventData(EventSystem.current);
                var jump = GameObject.Find("Jump Right");
                var walk = GameObject.Find("Move Right");
                void Down(GameObject button) => ExecuteEvents.Execute(button,pointer,ExecuteEvents.pointerDownHandler);
                void Up(GameObject button) => ExecuteEvents.Execute(button,pointer,ExecuteEvents.pointerUpHandler);
                int index = 0;
                Time.captureDeltaTime = 1f/24;
                Vector2 focus = start + Vector2.up * 1.74f;
                IEnumerator Frames(int count)
                {
                    for (int i=0; i<count; i++)
                    {
                        yield return null;
                        if (!capture) continue;
                        var fighter = sim.State.GetUnit(sim.State.Turn.ActiveUnitId);
                        bool close = index < 160;
                        camera.orthographicSize = close ? 1.71f : 2.45f;
                        var center = close ? fighter.Position + new Vector2(.06f,.32f) : focus;
                        camera.transform.position = new Vector3(center.x,center.y,camera.transform.position.z);
                        yield return new WaitForEndOfFrame();
                        var frame = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder,$"{index++:D4}.jpg"),frame.EncodeToJPG(95));
                        UnityEngine.Object.Destroy(frame);
                    }
                }

                Click("Range alien");
                var alien = sim.State.GetUnit(sim.State.Turn.ActiveUnitId);
                Assert.AreEqual("alien", alien.Species);
                Assert.True(view.TryPositionAuditUnit(alien.UnitId,start));
                Assert.True(view.TryPositionAuditUnit(enemy.UnitId,start + Vector2.right * 7));
                yield return Frames(8);
                Down(jump);
                yield return Frames(26);
                bool climbed = sim.IsClimbing;
                float climbHeight = alien.Position.y - start.y;
                var rig = GameObject.Find(alien.UnitId).GetComponentInChildren<RoundFighterRig>();
                float onWall = rig.WallSeconds;
                var normalSkin = rig.Body.sharedMaterial;
                Up(jump);
                yield return Frames(4);
                bool fell = rig.WallFall;
                Assert.AreEqual("Game/Alien Wall Fall", rig.Body.sharedMaterial.shader.name);
                Assert.IsTrue(rig.Body.sharedMaterial.shader.isSupported);
                float separation = alien.Position.x - rig.transform.position.x;
                yield return Frames(26);
                Assert.False(sim.HasActiveMotion);
                Assert.AreSame(normalSkin, rig.Body.sharedMaterial);
                Down(jump);
                yield return Frames(9);
                float retry = sim.ClimbRemaining;
                bool armed = view.TrySelectAuditWeapon("weapon.impulse");
                bool dropped = sim.IsDropping;
                Up(jump);
                yield return Frames(24);
                Assert.False(sim.HasActiveMotion);

                Click("Range robot");
                var robot = sim.State.GetUnit(sim.State.Turn.ActiveUnitId);
                Assert.AreEqual("robot",robot.Species);
                Assert.True(view.TryPositionAuditUnit(alien.UnitId,leader.Position + Vector2.left*2));
                Assert.True(view.TryPositionAuditUnit(robot.UnitId,start - Vector2.right*3));
                var robotRig = GameObject.Find(robot.UnitId).GetComponentInChildren<RoundFighterRig>();
                var metal = robotRig.Body.color;
                focus = start + new Vector2(-1.6f, .95f);
                yield return Frames(8);
                Down(jump);
                yield return Frames(2);
                Up(jump);
                yield return Frames(8);
                Down(jump);
                yield return Frames(2);
                Up(jump);
                Assert.Greater(robot.SpeciesFlash,0);
                Assert.AreEqual(metal, robotRig.Body.color, "Impulse must leave the metal untinted");
                var signals = GameObject.Find("Species signals").GetComponent<MeshFilter>().sharedMesh;
                var centers = new[] {"idle_near","idle_far","foot_near","foot_far"};
                foreach (var part in centers)
                {
                    var bounds = robotRig.transform.Find(part).GetComponent<SpriteRenderer>().bounds;
                    var outlet = new Vector2(bounds.center.x,bounds.min.y);
                    Assert.IsTrue(Array.Exists(signals.vertices,
                        v => Vector2.Distance(outlet, v) < robotRig.Height * .06f), part);
                }
                Assert.IsFalse(Array.Exists(signals.vertices, v => Mathf.Abs(v.x-robot.Position.x) < .055f*robotRig.Height
                    && v.y < robot.Position.y-.5f*robotRig.Height), "No central exhaust");
                yield return Frames(43);
                Assert.AreEqual(0, signals.vertexCount, "All four pulses must fade after the jump");
                Assert.False(sim.HasActiveMotion);
                int hp = enemy.Health;
                view.TryPositionAuditUnit(robot.UnitId,start - Vector2.right*2.1f);
                view.TryPositionAuditUnit(enemy.UnitId,start - Vector2.right*.32f);
                focus = start + new Vector2(-1.3f,.58f);
                yield return Frames(10);
                Click("Range robot");
                yield return Frames(9);
                Assert.Less(enemy.Health,hp);
                var face = GameObject.Find(robot.UnitId).GetComponentInChildren<RoundFighterRig>()
                    .Body.transform.Find("Painted face").GetComponent<SpriteRenderer>();
                Assert.True(face.enabled, "Robot anger during discharge");
                yield return Frames(18);

                Click("Range alien");
                view.TryPositionAuditUnit(robot.UnitId,start + Vector2.right * 4);
                view.TryPositionAuditUnit(alien.UnitId,start - Vector2.right * 3.6f);
                focus = start + new Vector2(-1.8f,.58f);
                yield return Frames(8);
                int before = alien.Health;
                Down(walk);
                for (int i=0;i<28 && alien.Health == before;i++) yield return Frames(1);
                Up(walk);
                yield return Frames(20);
                Assert.AreEqual(before-8, alien.Health);
                Assert.AreEqual(alien.UnitId,sim.State.Turn.ActiveUnitId);
                Assert.True(sim.CanUseMovement());
                Assert.True(climbed, $"Climb from {start}, height {climbHeight}");
                Assert.Greater(onWall, 0);
                Assert.Greater(climbHeight, 1);
                Assert.True(fell);
                Assert.AreEqual(rig.Height * RoundFighterRig.WallClearance, separation, .002f);
                Assert.Greater(retry,4.6f);
                Assert.True(armed);
                Assert.True(dropped);
            }
            finally
            {
                Time.captureDeltaTime=oldDelta;
                slot.SetValue(null,original);
                GameSessionContext.SelectDroid(species);
                AppServices.Session.SelectNextMission();
                save.Delete();
            }
        }
    }
}
