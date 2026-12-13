using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Game.App;
using Game.Core;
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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed partial class BossesLobbyTests
    {
        [UnityTest]
        public IEnumerator CrewUsesTheSameApprovedLimbsInFittingAndCampaign() => CheckCrewLimbs(null);

        [UnityTest]
        public IEnumerator CenturionPawGearFitsInEquipmentAndCampaign() => CheckCrewLimbs("centurion");

        [UnityTest]
        public IEnumerator PharaohPawGearFitsInEquipmentAndCampaign() => CheckCrewLimbs("pharaoh");

        [UnityTest]
        public IEnumerator DistinctPawGearFitsInEquipmentAndCampaign() =>
            CheckCrewLimbs("samurai", "pirate", "infernal", "druid", "trickster");

        [UnityTest]
        public IEnumerator CrusaderMetalSetFitsInEquipmentAndCampaign() => CheckCrewLimbs(true, "crusader");

        private IEnumerator CheckCrewLimbs(string gear, params string[] otherGear) => CheckCrewLimbs(false, gear, otherGear);

        private IEnumerator CheckCrewLimbs(bool fullSet, string gear, params string[] otherGear)
        {
            AppServices.Initialize();
            var originalSave = AppServices.SaveService;
            var originalEconomy = AppServices.Economy;
            var originalSpecies = GameSessionContext.SelectedDroidId;
            var originalStep = Time.captureDeltaTime;
            var save = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economy = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath,
                "crew-limbs-" + Guid.NewGuid() + ".json"));
            fixture.LoadOrCreate();
            var data = fixture.Current;
            data.profile.introCompleted = true;
            data.campaign.completedMissionIds.Add("mission.training.01");
            data.campaign.highestUnlockedMissionIndex = 1;
            var output = Environment.GetEnvironmentVariable("GAME_CREW_LIMB_CAPTURE_DIR");
            var proportions = new[]
            {
                ("raccoon", 76f * 1.35f * .95f, 122f), ("alien", 76f * 1.20f, 122f),
                ("golem", 81f * 1.40f, 122.5f), ("robot", 77f * 1.40f, 122.5f),
                ("dragon", 73.248f * 1.30f, 118f)
            };
            foreach (var (species, _, _) in proportions)
                if (!data.inventory.crew.hired.Contains(species)) data.inventory.crew.hired.Add(species);
            var wardrobe = data.inventory.portalGear;
            int[] gearSlots = fullSet
                ? new[] { PortalGearCatalog.HeadSlot, PortalGearCatalog.BootSlot, PortalGearCatalog.GloveSlot,
                    PortalGearCatalog.WeaponSlot, PortalGearCatalog.ShieldSlot }
                : new[] { PortalGearCatalog.HeadSlot, PortalGearCatalog.BootSlot, PortalGearCatalog.GloveSlot };
            if (gear != null)
            {
                wardrobe.tokens = 1500;
                foreach (int slot in gearSlots)
                {
                    Assert.That(wardrobe.Buy(gear, slot), Is.True);
                    foreach (string set in otherGear) Assert.That(wardrobe.Buy(set, slot), Is.True);
                }
            }
            string previousWearer = null;
            int fighterIndex = 0;
            try
            {
                save.SetValue(null, fixture);
                economy.SetValue(null, new EconomyService(data));
                foreach (var (species, handWidth, footWidth) in proportions)
                {
                    string equipped = fighterIndex == 0 || otherGear.Length == 0 ? gear : otherGear[fighterIndex - 1];
                    fighterIndex++;
                    Time.captureDeltaTime = 0f;
                    data.inventory.crew.TryAssign(species, 0);
                    data.inventory.selectedSpecies = species;
                    GameSessionContext.SelectDroid(species);
                    if (equipped != null)
                    {
                        foreach (int slot in gearSlots)
                        {
                            if (previousWearer != null) Assert.That(wardrobe.Equip("", slot, previousWearer), Is.True);
                            Assert.That(wardrobe.Equip(equipped, slot, species), Is.True);
                        }
                        previousWearer = species;
                    }
                    fixture.Save(data);
                    yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                    MenuSceneController.EnsureCreated();
                    yield return null;
                    foreach (var name in new[] { "Rewards Back", "Arsenal Back" })
                        if (GameObject.Find(name)) { Click(name); yield return null; }
                    Click(species == "raccoon" ? "Menu Character" : "Inspect " + species);
                    yield return null;
                    Click("Crew Equipment");
                    yield return null;
                    var preview = GameObject.Find("Crew Gear Fighter Preview").GetComponentInChildren<RoundFighterRig>();
                    Assert.That(preview.name, Is.EqualTo("Round Fighter " + species));
                    if (equipped != null) AssertPawGear(preview, equipped);
                    else AssertCrewLimbs(preview, species, handWidth, footWidth);
                    if (fullSet) AssertHeldKit(preview, equipped);
                    var sprite = preview.transform.Find("idle_near").GetComponent<SpriteRenderer>().sprite;
                    var spriteName = sprite.name;
                    Assert.That(GameObject.Find("idle_near Preview").GetComponent<Image>().sprite, Is.SameAs(sprite));
                    if (!string.IsNullOrEmpty(output)) CrewLoungeTests.Capture("fitting-" + species, output);
                    Click("Crew Gear Back");
                    yield return null;
                    Click("Crew Profile Close");
                    yield return null;

                    Click("Play Button");
                    Click("Atlas Sector 1");
                    _startedHunterBattle = true;
                    Click("Open Selected Mission");
                    float deadline = Time.realtimeSinceStartup + 60f;
                    while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneNames.Battle));
                    yield return null;
                    var battle = Object.FindAnyObjectByType<BattleSceneController>();
                    var simulation = ReadBattleField<BattleSimulation>(battle, "_simulation");
                    var unit = simulation.State.GetTeam(BattleTeamId.Player).Units[0];
                    Assert.That(unit.Species, Is.EqualTo(species));
                    var rig = GameObject.Find(unit.UnitId).GetComponentInChildren<RoundFighterRig>();
                    if (equipped != null) AssertPawGear(rig, equipped);
                    else AssertCrewLimbs(rig, species, handWidth, footWidth);
                    if (fullSet) AssertHeldKit(rig, equipped);
                    Assert.That(rig.transform.Find("idle_near").GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo(spriteName));
                    if (GameObject.Find("Tutorial Skip")) { Click("Tutorial Skip"); yield return null; }
                    var motor = ReadBattleField<Dictionary<string, UnitMotor>>(battle, "_unitMotors")[unit.UnitId];
                    var camera = ReadBattleField<Camera>(battle, "_camera");
                    Time.captureDeltaTime = 1f / 30f;
                    var move = FindButton("Move Right");
                    for (int f = 0; f < 240 && (!move.interactable || !motor.IsStable); f++) yield return null;
                    Assert.That(move.interactable && motor.IsStable, Is.True, species);
                    float Reach(int side)
                    {
                        var probe = new UnitMotor(simulation.Terrain.Grid, motor.Profile, motor.Position, -100f);
                        for (int f = 0; f < 34 && probe.IsStable; f++) probe.Walk(side, 1f / 30f);
                        return Mathf.Abs(probe.Position.x - motor.Position.x);
                    }
                    int sign = Reach(1) >= Reach(-1) ? 1 : -1;
                    move = FindButton(sign > 0 ? "Move Right" : "Move Left");
                    if (!string.IsNullOrEmpty(output))
                    {
                        Directory.CreateDirectory(output);
                        Vector2 focus = camera.WorldToScreenPoint(unit.Position + Vector2.right * sign);
                        typeof(BattleSceneController).GetMethod("AdjustCameraZoom", BindingFlags.Instance | BindingFlags.NonPublic)
                            .Invoke(battle, new object[] { -camera.orthographicSize, focus });
                        camera.transform.position = new Vector3(unit.Position.x + sign * .55f, unit.Position.y + .75f, camera.transform.position.z);
                        typeof(BattleSceneController).GetMethod("ClampCameraToArena", BindingFlags.Instance | BindingFlags.NonPublic)
                            .Invoke(battle, null);
                    }
                    var centres = new List<string>();
                    void Capture(int frame)
                    {
                        if (string.IsNullOrEmpty(output)) return;
                        var file = $"battle-{species}-{frame:D3}.png";
                        CaptureBattle(battle, Path.Combine(output, file));
                        var relative = rig.Body.bounds.center - camera.transform.position;
                        centres.Add($"{file},{Mathf.RoundToInt(640 + relative.x * 360 / camera.orthographicSize)},"
                            + $"{Mathf.RoundToInt(360 - relative.y * 360 / camera.orthographicSize)}");
                    }
                    Capture(0);
                    var input = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                    float start = motor.Position.x;
                    ExecuteEvents.Execute(move.gameObject, input, ExecuteEvents.pointerDownHandler);
                    for (int f = 1; f <= 24; f++)
                    {
                        yield return null;
                        if (f % 2 == 0) Capture(f);
                    }
                    ExecuteEvents.Execute(move.gameObject, input, ExecuteEvents.pointerUpHandler);
                    Assert.That(Mathf.Abs(motor.Position.x - start), Is.GreaterThan(.12f), species);
                    if (!string.IsNullOrEmpty(output)) File.WriteAllLines(Path.Combine(output, species + "-centres.csv"), centres);
                }
            }
            finally
            {
                save.SetValue(null, originalSave);
                economy.SetValue(null, originalEconomy);
                GameSessionContext.SelectDroid(originalSpecies);
                Time.captureDeltaTime = originalStep;
                fixture.Delete();
            }
        }

        private static void AssertHeldKit(RoundFighterRig rig, string gear)
        {
            Assert.That(rig.transform.Find("helmet").GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo(gear + "_helmet"));
            var sword = rig.transform.Find("idle_near/Equipped Artifact").GetComponent<SpriteRenderer>();
            Assert.That(sword.sprite.name, Is.EqualTo(gear + "_weapon"));
            Assert.That(Quaternion.Angle(sword.transform.rotation, rig.transform.rotation), Is.LessThan(.01f));
            Assert.That(rig.transform.Find("idle_far/Equipped Shield").GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo(gear + "_shield"));
        }

        internal static void AssertPawGear(RoundFighterRig rig, string gear)
        {
            SpriteRenderer Part(string name) => rig.transform.Find(name).GetComponent<SpriteRenderer>();
            var near = Part("idle_near");
            var far = Part("idle_far");
            Assert.That(near.sprite.name, Is.EqualTo(gear + "_gloves"));
            Assert.That(far.sprite, Is.SameAs(near.sprite));
            Assert.That(near.flipX, Is.False);
            Assert.That(far.flipX, Is.True);
            var nearBoot = Part("foot_near");
            var farBoot = Part("foot_far");
            Assert.That(nearBoot.sprite.name, Is.EqualTo(gear + "_boots"));
            Assert.That(farBoot.sprite, Is.SameAs(nearBoot.sprite));
            Assert.That(nearBoot.sprite.rect.width / nearBoot.sprite.rect.height, Is.InRange(2.90f, 3.00f));
            float Width(SpriteRenderer r) => r.sprite.bounds.size.x * r.transform.localScale.x;
            float gap = Mathf.Abs(nearBoot.transform.localPosition.x - farBoot.transform.localPosition.x)
                - (Width(nearBoot) + Width(farBoot)) * .5f;
            Assert.That(gap, Is.GreaterThanOrEqualTo(2.99f));
        }

        private static void AssertCrewLimbs(RoundFighterRig rig, string species, float handWidth, float footWidth)
        {
            void Check(string part, string art, float width)
            {
                var node = rig.transform.Find(part).GetComponent<SpriteRenderer>();
                Assert.That(node.sprite, Is.SameAs(Resources.Load<Sprite>(RoundFighterRig.Art + species + "/" + art)));
                Assert.That(node.sprite.bounds.size.x * node.transform.localScale.x, Is.EqualTo(width).Within(.01f));
            }
            Check("idle_near", "idle_near", handWidth);
            Check("foot_near", "foot", footWidth);
            Assert.That(rig.Body.sprite, Is.SameAs(Resources.Load<Sprite>(RoundFighterRig.Art + species + "/body")));
        }
    }
}
