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
    public sealed class FrostBattleTests
    {
        [UnityTest]
        public IEnumerator AdminRaidFront() => AdminWeather(false);

        [UnityTest]
        public IEnumerator AdminRaidFireRain() => AdminWeather(true);

        [UnityTest]
        public IEnumerator AdminRaidMeteors() => AdminWeather(false, true);

        [UnityTest]
        public IEnumerator AdminRaidGravity() => AdminWeather(false, gravity: true);

        [UnityTest]
        public IEnumerator AdminRaidToxicRain() => AdminWeather(true, toxic: true);

        private IEnumerator AdminWeather(bool rain, bool meteors = false, bool gravity = false, bool toxic = false)
        {
            AppServices.Initialize();
            var slot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var original = AppServices.SaveService;
            var species = GameSessionContext.SelectedDroidId;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var folder = Path.Combine(Application.dataPath, "..", "Temp",
                toxic ? "ToxicA2Frames" : gravity ? "GravityBFrames" : meteors ? "MeteorA1Frames" : rain ? "RainA1Frames" : "FrostA4Frames");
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
                var unit = sim.State.GetUnit(sim.State.Turn.ActiveUnitId);
                Assert.IsNull(sim.Front);
                int initial = unit.Health;
                int frame = 0;
                if (capture || rain || meteors || gravity) Time.captureDeltaTime = 1f/24;
                IEnumerator Frames(int count)
                {
                    for(int i=0;i<(capture || rain || meteors || gravity ? count : 4);i++)
                    {
                        yield return null;
                        if(!capture) continue;
                        yield return new WaitForEndOfFrame();
                        var tex = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder,$"{frame++:D4}.jpg"),tex.EncodeToJPG(90));
                        UnityEngine.Object.Destroy(tex);
                    }
                }
                yield return Frames(8);
                if (gravity)
                {
                    const string badge = "Gravity Indicator";
                    var pointer = new PointerEventData(EventSystem.current);
                    var right = GameObject.Find("Move Right");
                    var left = GameObject.Find("Move Left");
                    var jump = GameObject.Find("Jump Right");
                    Assert.False(sim.State.Gravity.Active);
                    float lastHeight = float.MaxValue;
                    float lastLength = float.MaxValue;
                    foreach (int level in new[] {-1,0,1})
                    {
                        Click(badge);
                        yield return Frames(12);
                        Assert.True(sim.State.Gravity.Active);
                        Assert.AreEqual(level,sim.State.Gravity.Level);
                        Assert.Greater(GameObject.Find("Gravity Symbol").GetComponent<CanvasRenderer>().GetMesh().vertexCount,0);
                        var start = unit.Position;
                        ExecuteEvents.Execute(jump,pointer,ExecuteEvents.pointerDownHandler);
                        yield return Frames(1);
                        ExecuteEvents.Execute(jump,pointer,ExecuteEvents.pointerUpHandler);
                        float peak = 0;
                        for (int i=0;i<58;i++)
                        {
                            yield return Frames(1);
                            peak = Mathf.Max(peak,unit.Position.y-start.y);
                            if (i==9) Click(badge);
                            if (i>10 && !sim.HasActiveMotion) break;
                        }
                        Assert.AreEqual(level,sim.State.Gravity.Level,"No switching while airborne");
                        Assert.True(sim.CanUseMovement());
                        float length = unit.Position.x - start.x;
                        Debug.Log($"Gravity {level} jump height {peak:F2} distance {length:F2}");
                        Assert.That(peak,Is.GreaterThan(.2f).And.LessThan(lastHeight));
                        Assert.That(length,Is.GreaterThan(.2f).And.LessThan(lastLength));
                        lastHeight = peak;
                        lastLength = length;
                        yield return Frames(6);
                        ExecuteEvents.Execute(left,pointer,ExecuteEvents.pointerDownHandler);
                        for (int i=0;i<55 && unit.Position.x > start.x+.06f;i++) yield return Frames(1);
                        ExecuteEvents.Execute(left,pointer,ExecuteEvents.pointerUpHandler);
                        yield return Frames(3);
                        ExecuteEvents.Execute(right,pointer,ExecuteEvents.pointerDownHandler);
                        yield return Frames(1);
                        ExecuteEvents.Execute(right,pointer,ExecuteEvents.pointerUpHandler);
                        yield return Frames(3);
                        Assert.AreEqual(1,unit.FacingDirectionX);
                    }
                    Assert.True(view.TrySelectAuditWeapon("weapon.impulse"));
                    yield return Frames(4);
                    var characterView = GameObject.Find(unit.UnitId).GetComponentInChildren<BattleUnitView>();
                    var aimField = typeof(BattleSceneController).GetField("_aimState", BindingFlags.Instance|BindingFlags.NonPublic);
                    aimField.SetValue(view,new AimState(characterView.FirePoint.position,new Vector2(1,.66f).normalized,10,true));
                    foreach (int level in new[] {-1,0,1})
                    {
                        Click(badge);
                        yield return Frames(21);
                        Assert.AreEqual(level,sim.State.Gravity.Level);
                    }
                    bool launched = false;
                    sim.ProjectileSpawned += p => launched = true;
                    typeof(BattleSceneController).GetMethod("Fire",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);
                    yield return Frames(63);
                    Assert.True(launched);
                    Assert.False(sim.HasProjectilesInFlight);
                    Click("Meteor Shower Indicator");
                    Assert.False(sim.State.Gravity.Active);
                    Assert.AreEqual(1f,sim.State.Gravity.Scale);
                    Assert.NotNull(sim.Meteors);
                    yield break;
                }
                if (meteors)
                {
                    const string meteorButton = "Meteor Shower Indicator";
                    Assert.Null(sim.Meteors);
                    Click(meteorButton);
                    yield return Frames(26);
                    var sky = sim.Meteors;
                    Assert.NotNull(sky);
                    Assert.GreaterOrEqual(sky.Paths.Count, 2);
                    Assert.AreEqual(2,sky.Remaining);
                    var predicted = sky.Paths[0];
                    Assert.AreEqual(3,predicted.Size);
                    var cut = predicted.Point + Vector2.down * .65f;
                    Assert.True(sim.Terrain.Grid.IsSolidWorld(cut));
                    Click(meteorButton);
                    yield return Frames(24);
                    Assert.AreEqual(1,sky.Remaining);
                    Assert.AreEqual(initial,unit.Health);
                    Click(meteorButton);
                    Assert.True(sky.Resolving);
                    yield return Frames(74);
                    Assert.False(sky.Resolving);
                    Assert.False(sim.Terrain.Grid.IsSolidWorld(cut));
                    Assert.True(predicted.Landed);
                    Assert.Less(unit.Health,initial);
                    Assert.GreaterOrEqual(unit.Health,initial*.85f);
                    Assert.True(sim.CanUseMovement());
                    for (int i=0;i<4;i++)
                    {
                        Click(meteorButton);
                        yield return Frames(i==3 ? 24 : 9);
                    }
                    Assert.True(sky.Warning);
                    Click("Fire Rain Indicator");
                    Assert.Null(sim.Meteors);
                    Assert.NotNull(sim.Rain);
                    yield break;
                }
                if (rain)
                {
                    string button = toxic ? "Toxic Rain Indicator" : "Fire Rain Indicator";
                    Assert.Null(sim.Rain);
                    Assert.Greater(GameObject.Find(toxic ? "Biohazard" : "Flame").GetComponent<CanvasRenderer>().GetMesh().vertexCount,0);
                    Click(button);
                    yield return Frames(21);
                    Assert.NotNull(sim.Rain);
                    Assert.True(sim.OnRain(unit.UnitId),unit.Position.ToString());
                    Click(button);
                    yield return Frames(15);
                    Assert.AreEqual(1,sim.Rain.Remaining);
                    Assert.AreEqual(initial,unit.Health);
                    Click(button);
                    yield return Frames(48);
                    int hit = (unit.MaxHealth * (toxic ? 3 : 6) + 99) / 100;
                    Assert.AreEqual(initial-hit,unit.Health);
                    Assert.False(sim.Rain.Warning);
                    Assert.True(sim.CanUseMovement());
                    var turn = sim.State.Turn.TurnNumber;
                    var origin = unit.Position.x;
                    IEnumerator Move(string name, Func<bool> reached)
                    {
                        var arrow = GameObject.Find(name);
                        var pointer = new PointerEventData(EventSystem.current);
                        ExecuteEvents.Execute(arrow, pointer, ExecuteEvents.pointerDownHandler);
                        for (int i = 0; i < 48 && !reached(); i++) yield return Frames(1);
                        ExecuteEvents.Execute(arrow, pointer, ExecuteEvents.pointerUpHandler);
                        yield return Frames(8);
                        Assert.True(reached(), name + " at " + unit.Position);
                    }
                    yield return Move("Move Right", () => unit.Position.x > origin + 1.45f);
                    Assert.False(sim.OnRain(unit.UnitId));
                    Assert.AreEqual(initial-hit,unit.Health);
                    if (toxic)
                    {
                        var fighter = GameObject.Find(unit.UnitId).GetComponentInChildren<BattleUnitView>();
                        var mark = fighter.transform.Find("Poison Mark").GetComponent<SpriteRenderer>();
                        var rig = fighter.GetComponentInChildren<RoundFighterRig>();
                        Assert.True(mark.enabled && sim.IsUnitPoisoned(unit.UnitId));
                        Assert.Less(rig.Body.color.r,rig.Body.color.g);
                        for (int step=0;step<5;step++)
                        {
                            Click(button);
                            yield return Frames(step==3 ? 32 : 18);
                            Assert.AreEqual(initial-(2+step/2)*hit,unit.Health);
                            Assert.AreEqual(step<4,sim.IsUnitPoisoned(unit.UnitId));
                            Assert.AreEqual(step<4,mark.enabled);
                        }
                        Assert.True(sim.Rain.Quiet);
                        Assert.AreEqual(Color.white,rig.Body.color);
                        Click("Fire Rain Indicator");
                        Assert.False(sim.Rain.Toxic);
                        Click("Gravity Indicator");
                        Assert.Null(sim.Rain);
                        Assert.True(view.TrySelectAuditWeapon("weapon.toxic"));
                        yield return Frames(10);
                        typeof(BattleSceneController).GetField("_aimState",BindingFlags.Instance|BindingFlags.NonPublic)
                            .SetValue(view,new AimState(fighter.FirePoint.position,new Vector2(.06f,-1),10,true));
                        typeof(BattleSceneController).GetMethod("Fire",BindingFlags.Instance|BindingFlags.NonPublic)
                            .Invoke(view,null);
                        yield return Frames(60);
                        Assert.True(sim.IsUnitPoisoned(unit.UnitId) && mark.enabled,"Toxic charge uses the same mark");
                        Assert.Less(rig.Body.color.r,rig.Body.color.g);
                        yield break;
                    }
                    yield return Move("Move Left", () => unit.Position.x <= origin + .1f);
                    Assert.True(sim.OnRain(unit.UnitId));
                    Assert.AreEqual(initial-2*hit,unit.Health);
                    Assert.AreEqual(turn, sim.State.Turn.TurnNumber);
                    yield return Frames(13);
                    for (int i=0; i<4; i++)
                    {
                        Click(button);
                        yield return Frames(i==3 ? 34 : 16);
                        Assert.AreEqual(initial - (3+i/2)*hit, unit.Health);
                    }
                    Assert.True(sim.Rain.Warning);
                    Assert.AreEqual(initial-4*hit,unit.Health);
                    Click("Frost Indicator");
                    Assert.Null(sim.Rain);
                    Assert.NotNull(sim.Front);
                    yield break;
                }
                var flake = GameObject.Find("Snowflake").GetComponent<CanvasRenderer>();
                Assert.Greater(flake.GetMesh().vertexCount,0);
                Click("Frost Indicator");
                yield return Frames(23);
                Assert.NotNull(sim.Front);
                Assert.IsTrue(sim.OnFront(unit.UnitId),unit.Position.ToString());
                Click("Frost Indicator");
                yield return Frames(18);
                Assert.AreEqual(initial,unit.Health);
                Click("Frost Indicator");
                yield return Frames(45);
                Assert.AreEqual(initial-(initial+9)/10,unit.Health);
                Assert.IsTrue(sim.IsUnitFrozen(unit.UnitId));
                Assert.IsFalse(sim.CanUseMovement());
                var rim = GameObject.Find("A4 frozen feet");
                Assert.IsTrue(rim && rim.GetComponent<SpriteRenderer>().enabled);
                Click("Frost Indicator");
                yield return Frames(14);
                Assert.IsFalse(sim.IsUnitFrozen(unit.UnitId));
                for(int i=0;i<3;i++)
                {
                    Click("Frost Indicator");
                    yield return Frames(i==2?23:12);
                }
                Assert.True(sim.Front.Warning);
                Assert.IsFalse(sim.OnFront(unit.UnitId));
                Assert.AreEqual(initial-(initial+9)/10,unit.Health);
                Assert.True(view.TrySelectAuditWeapon("weapon.freeze"));
                yield return Frames(6);
                var character = GameObject.Find(unit.UnitId).GetComponentInChildren<BattleUnitView>();
                typeof(BattleSceneController).GetField("_aimState",BindingFlags.Instance|BindingFlags.NonPublic)
                    .SetValue(view,new AimState(character.FirePoint.position,new Vector2(.06f,-1),10,true));
                // As in ProjectileFlightTrailTests, use the battle fire handler with a fixed aim.
                // The touch-only button appears only after a physical drag in the game view.
                typeof(BattleSceneController).GetMethod("Fire", BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(view,null);
                yield return Frames(38);
                Assert.True(sim.IsUnitChilled(unit.UnitId), "Close cryo impact chills the shooter");
                Assert.True(rim.GetComponent<SpriteRenderer>().enabled);
                Assert.False(sim.OnFront(unit.UnitId));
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
