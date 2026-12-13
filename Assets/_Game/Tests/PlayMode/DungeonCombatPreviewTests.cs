using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App.Dungeon;
using Game.App;
using Game.Data.Save;
using Game.Data.Progression;
using Game.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class DungeonCombatPreviewTests
    {
        private float? _previousMaximumDeltaTime;

        private ISaveService _previousSave;
        private JsonFileSaveService _testSave;

        [SetUp]
        public void CreateIsolatedEquipmentProfile()
        {
            _previousSave = AppServices.SaveService;
            _testSave = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid()+".json"));
            var data = _testSave.LoadOrCreate().Data;
            var gear = data.inventory.portalGear;
            gear.tokens = 1180;
            Assert.That(gear.Buy("samurai", 0), Is.True);
            Assert.That(gear.Equip("samurai", 0), Is.True);
            _testSave.Save(data);
            typeof(AppServices).GetProperty(nameof(AppServices.SaveService)).SetValue(null,_testSave);
        }

        [TearDown]
        public void RestoreRouteTimeStep()
        {
            typeof(AppServices).GetProperty(nameof(AppServices.SaveService)).SetValue(null,_previousSave);
            _testSave?.Delete();
            if (!_previousMaximumDeltaTime.HasValue)
                return;
            Time.maximumDeltaTime = _previousMaximumDeltaTime.Value;
            _previousMaximumDeltaTime = null;
        }

        private const string ScenePath = "Assets/_Game/Scenes/Dungeon/DungeonScene.unity";
        private static readonly string[] Names =
        {
            "01_reptiloid_Melee", "01_reptiloid_Ranged", "02_xenoid_Melee",
            "02_xenoid_Ranged", "03_mechanoid_Melee", "03_mechanoid_Ranged"
        };

        [UnityTest]
        public IEnumerator Route_PreviewsAllSixEnemies_HeroOnlyPlasmaAndTwoSecondFalls()
        {
            UnityEngine.Random.InitState(713);
            // A slow capture frame must not skip the sampling window around a join.
            _previousMaximumDeltaTime = Time.maximumDeltaTime;
            Time.maximumDeltaTime = Mathf.Min(Time.maximumDeltaTime, 0.1f);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("DungeonScene", LoadSceneMode.Single);
#endif
            yield return null;

            var driver = Object.FindAnyObjectByType<DungeonRunController>();
            Assert.That(driver, Is.Not.Null);
            Assert.That(driver.enabled, Is.True);
            var hero = GameObject.Find("RaccoonRig");
            var heroRig = hero.GetComponentInChildren<RoundFighterRig>();
            Assert.That(heroRig.Held.Find("sword_near"), Is.Not.Null, "The right paw travels with the hilt.");
            Assert.That((heroRig.Held.position.x - hero.transform.position.x) / heroRig.Height,
                Is.InRange(-.22f, -.12f), "The resting hilt sits left of the hero's center.");
            var camera = GameObject.Find("DungeonCamera").GetComponent<Camera>();
            camera.aspect = 16f / 9f;
            var background = new BackgroundRouteAudit(driver.transform, camera, hero.transform);
            var enemies = Names.Select(GameObject.Find).ToArray();
            Assert.That(enemies.All(enemy => enemy != null), Is.True);
            var rigs = enemies.Select(enemy => enemy.GetComponentInChildren<RoundFighterRig>()).ToArray();
            var bodies = rigs.Select(rig => rig.Body).ToArray();
            // Relative to the full camera height, the base fighter fits under one fifth of the screen.
            Assert.That(heroRig.Height / (2f * camera.orthographicSize), Is.InRange(.17f,.19f));
            Assert.That(rigs[2].Height / rigs[0].Height, Is.EqualTo(1.25f).Within(.001f));
            Assert.That(rigs[4].Height / rigs[0].Height, Is.EqualTo(1.5f).Within(.001f));
            var weapons = rigs.Select((rig, i) => i % 2 == 0 ? rig.Held : null).ToArray();
            var initialHold = weapons.Select(weapon => weapon != null ? weapon.localRotation : Quaternion.identity).ToArray();
            var footCenters = enemies.Select(enemy => enemy.transform.position).ToArray();
            Assert.That(camera.orthographicSize, Is.EqualTo(5.1f).Within(0.01f));
            Assert.That(footCenters[2].x - footCenters[1].x, Is.GreaterThan(12f));
            Assert.That(footCenters[4].x - footCenters[3].x, Is.GreaterThan(12f));
            var headwear = heroRig.transform.Find("helmet").GetComponent<SpriteRenderer>();
            var closestSkinGap = Enumerable.Repeat(float.PositiveInfinity, enemies.Length).ToArray();
            var firstFalls = Enumerable.Repeat(-1f, enemies.Length).ToArray();
            var lastStanding = new float[enemies.Length];
            var lastVisible = new float[enemies.Length];
            var grounded = new bool[enemies.Length];
            var fallenPositions = new Vector3[enemies.Length];
            var firstFallPoses = new Sprite[enemies.Length];
            var clears = new List<int>();
            var releases = new HashSet<int>();
            var swings = new HashSet<int>();
            var overlappedAlly = false;
            var playerImpact = false;
            var continued = false;

            yield return new WaitForSeconds(0.4f);
            Assert.That(GameObject.Find("EnemyPlasmaBolt"), Is.Null, "No shot before starting.");
            Capture(camera, "00_start");
            Click("RouteAction");

            int balanceAtStart = _testSave.Current.inventory.portalGear.tokens;
            var deadline = Time.unscaledTime + 55f;
            while ((clears.Count < enemies.Length || GameObject.Find("RouteComplete") == null) &&
                Time.unscaledTime < deadline)
            {
                background.Sample();
                if (GameObject.Find("CampCards") != null)
                {
                    // This scenario checks the six base bounties and all six contact poses.
                    // Allow economy and off-target effects in their own gameplay scenarios.
                    var choices = Enumerable.Range(1,3).Select(i=>GameObject.Find("Camp Skill "+i))
                        .Where(tile=>
                        {
                            var art=tile.GetComponentsInChildren<UnityEngine.UI.Image>().Single(i=>i.name=="Illustration").sprite;
                            var skill=(PortalSkill)int.Parse(art.name);
                            return skill is not (PortalSkill.FoundCache or PortalSkill.LootSorter or PortalSkill.FieldLibrary or PortalSkill.DoubleDownload
                                or PortalSkill.KillPierce or PortalSkill.CallSupport or PortalSkill.LastSignal
                                or PortalSkill.TwinMark or PortalSkill.SalvageDischarge or PortalSkill.BeaconSwap);
                        }).ToArray();
                    Assert.That(choices, Is.Not.Empty);
                    Click(choices[0].name);
                    Click("RouteAction");
                    continued = true;
                }

                for (var i = 0; i < enemies.Length; i++)
                {
                    var enemy = enemies[i];
                    var body = bodies[i];
                    if (weapons[i] != null && Quaternion.Angle(weapons[i].localRotation, initialHold[i]) > 12f &&
                        swings.Add(i))
                        Capture(camera, Names[i] + "_rig_windup");

                    if (i % 2 == 1 && GameObject.Find("PlasmaMuzzleFlash_" + Names[i]) != null &&
                        releases.Add(i))
                    {
                        var view = camera.WorldToViewportPoint(footCenters[i] + Vector3.up * body.bounds.size.y * 0.55f);
                        Assert.That(view.x, Is.InRange(0f, 1f), "The first shot must originate inside the forward view.");
                        Assert.That(hero.transform.position.x, Is.LessThan(footCenters[i].x));
                        Capture(camera, Names[i] + "_release");
                    }

                    bool fallen = enemy.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder == 8;
                    if (firstFalls[i] < 0f && fallen)
                    {
                        firstFalls[i] = Time.time;
                        firstFallPoses[i] = body.sprite;
                        Capture(camera, Names[i] + "_collapse");
                    }
                    if (!fallen)
                    {
                        float heroFront = Mathf.Max(heroRig.Body.bounds.max.x, headwear.bounds.max.x);
                        closestSkinGap[i] = Mathf.Min(closestSkinGap[i], body.bounds.min.x - heroFront);
                        Assert.That(enemy.transform.position, Is.EqualTo(footCenters[i]));
                        lastStanding[i] = Time.time;
                    }
                    if (!grounded[i] && fallen && Time.time - firstFalls[i] >= .68f)
                    {
                        Assert.That(body.sprite, Is.SameAs(firstFallPoses[i]));
                        Assert.That(Quaternion.Angle(rigs[i].transform.localRotation, Quaternion.identity), Is.EqualTo(90f).Within(.1f));
                        Assert.That(Mathf.Abs(body.bounds.min.y), Is.LessThan(.08f));
                        Assert.That(rigs[i].Held.gameObject.activeSelf, Is.False);
                        grounded[i] = true;
                        fallenPositions[i] = body.transform.position;
                        Capture(camera, Names[i] + "_fall");
                    }
                    if (grounded[i] && enemy.activeSelf)
                        Assert.That(body.transform.position, Is.EqualTo(fallenPositions[i]));
                    if (enemy.activeSelf)
                        lastVisible[i] = Time.time;
                    if (!enemy.activeSelf && !clears.Contains(i))
                    {
                        Assert.That(firstFalls[i], Is.GreaterThan(0f), "Never hide a standing foe.");
                        // The observed start and end intervals must overlap when shifted by two seconds.
                        Assert.That(Time.time - lastStanding[i], Is.GreaterThanOrEqualTo(1.98f));
                        Assert.That(lastVisible[i] - firstFalls[i], Is.LessThanOrEqualTo(2.02f));
                        clears.Add(i);
                    }
                }

                if (!overlappedAlly && !swings.Contains(0) && bodies[0].color == Color.white)
                {
                    foreach (Transform child in driver.transform)
                    {
                        if (child.name == "EnemyPlasmaBolt" && Mathf.Abs(child.position.x - footCenters[0].x) < 0.4f)
                        {
                            overlappedAlly = true;
                            Capture(camera, "01_ally_ignored");
                            break;
                        }
                    }
                }
                playerImpact |= GameObject.Find("PlasmaHeroImpact") != null;
                yield return null;
            }

            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, clears);
            background.AssertAllJoins();
            for (var i = 0; i < closestSkinGap.Length; i++)
                Assert.That(closestSkinGap[i] / heroRig.Height, Is.InRange(.035f, .18f),
                    Names[i] + " should stop a small gap beyond the hero's silhouette.");
            Assert.That(grounded.All(value => value), Is.True);
            CollectionAssert.AreEquivalent(new[] { 1, 3, 5 }, releases);
            CollectionAssert.AreEquivalent(new[] { 0, 2, 4 }, swings);
            Assert.That(overlappedAlly, Is.True, "A ranged foe should shoot past a living ally without a hit reaction.");
            Assert.That(playerImpact, Is.True, "Hostile plasma must still reach the hero.");
            Assert.That(continued, Is.True);
            Assert.That(hero.activeSelf, Is.True, "The defensive loadout must survive all six encounters.");
            Assert.That(_testSave.Current.inventory.portalGear.tokens - balanceAtStart, Is.EqualTo(160));
            Assert.That(GameObject.Find("RouteComplete"), Is.Not.Null);
            Capture(camera, "98_complete");

            driver.PreviewHeroDeath();
            var heroFall = hero.GetComponentInChildren<RoundFighterRig>();
            var skin = heroFall.Body.sprite;
            Capture(camera, "99_hero_collapse");
            yield return new WaitForSeconds(.72f);
            Assert.That(hero.activeSelf, Is.True);
            Assert.That(heroFall.Body.sprite, Is.SameAs(skin));
            Assert.That(Quaternion.Angle(heroFall.transform.localRotation, Quaternion.identity), Is.EqualTo(90f).Within(.1f));
            Assert.That(Mathf.Abs(heroFall.Body.bounds.min.y), Is.LessThan(.08f));
            Capture(camera, "99_hero_fall");
            yield return new WaitForSeconds(1.33f);
            Assert.That(hero.activeSelf, Is.False);
            Click("RouteAction");
            yield return null;
            Assert.That(hero.activeSelf, Is.True);
            Assert.That(enemies.All(enemy => enemy.activeSelf), Is.True);
            background.AssertRestart();
        }

        [UnityTest]
        public IEnumerator RangedShots_LeftHandHoldsGunAndPlasmaLeavesTheBarrelToTheLeft()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("DungeonScene", LoadSceneMode.Single);
#endif
            yield return null;
            var driver = Object.FindAnyObjectByType<DungeonRunController>();
            var hero = GameObject.Find("RaccoonRig");
            var camera = GameObject.Find("DungeonCamera").GetComponent<Camera>();
            var height = GameObject.Find("02_xenoid_Ranged").GetComponentInChildren<RoundFighterRig>().Body.bounds.size.y;
            var stage = hero.transform.position + Vector3.right * (height * 1.32f);
            driver.enabled = false;
            foreach (var id in Names.Where(name => name.EndsWith("_Melee")))
                GameObject.Find(id).GetComponentInChildren<RoundFighterRig>().gameObject.SetActive(false);
            camera.aspect = 1.5f;
            camera.orthographicSize = height * 0.84f;
            const float dt = 1f / 30f;
            foreach (var id in Names.Where(name => name.EndsWith("_Ranged")))
            {
                driver.SendMessage("ResetRoute");
                Click("RouteAction");
                camera.transform.position = new Vector3(stage.x - height * 0.70f, height * 0.57f, -10f);
                var actor = GameObject.Find(id).transform;
                var original = actor.position;
                actor.position = stage;
                var rig = actor.GetComponentInChildren<RoundFighterRig>();
                var hand = rig.Held.Find("fire_near").GetComponent<SpriteRenderer>();
                var tips = rig.Held.Find("fire_far_tips").GetComponent<SpriteRenderer>();
                var gun = rig.Held.Find("weapon").GetComponent<SpriteRenderer>();
                var muzzle = rig.Muzzle;
                var gripOffset = gun.transform.InverseTransformPoint(hand.transform.position);
                Assert.That(hand.sortingOrder, Is.GreaterThan(gun.sortingOrder));
                Assert.That(gun.sortingOrder, Is.GreaterThan(tips.sortingOrder));
                Assert.That(tips.sortingOrder, Is.GreaterThan(rig.Body.sortingOrder));
                var ready = gun.transform.rotation;
                var released = false;
                var sawRecoil = false;
                var advancedLeft = false;
                var sawImpact = false;
                var launchHeight = 0f;
                var previousBoltX = float.PositiveInfinity;
                for (var frame = 0; frame <= 30; frame++)
                {
                    if (frame > 0)
                        driver.SendMessage("TickEnemies", dt);
                    var bolt = GameObject.Find("EnemyPlasmaBolt");
                    var flash = GameObject.Find("PlasmaMuzzleFlash_" + id);
                    if (bolt != null && flash != null && !released)
                    {
                        Assert.That(Vector3.Distance(flash.transform.position, muzzle.position), Is.LessThan(0.002f));
                        Assert.That(Vector3.Distance(bolt.transform.position, muzzle.position), Is.LessThan(0.002f));
                        Assert.That(Vector3.Distance(bolt.transform.right, Vector3.left), Is.LessThan(0.0001f));
                        launchHeight = muzzle.position.y;
                        released = true;
                    }
                    if (Quaternion.Angle(ready, gun.transform.rotation) > 2f)
                        sawRecoil = true;
                    if (bolt != null)
                    {
                        Assert.That(bolt.transform.position.y, Is.EqualTo(launchHeight).Within(0.0001f), id);
                        if (previousBoltX < float.PositiveInfinity && bolt.transform.position.x < previousBoltX - 0.01f)
                            advancedLeft = true;
                        previousBoltX = bolt.transform.position.x;
                    }
                    var impact = GameObject.Find("PlasmaHeroImpact");
                    if (impact != null)
                    {
                        Assert.That(impact.transform.position.y, Is.EqualTo(launchHeight).Within(0.0001f), id);
                        sawImpact = true;
                    }
                    Assert.That(Vector3.Distance(gripOffset, gun.transform.InverseTransformPoint(hand.transform.position)), Is.LessThan(0.0001f));
                    Assert.That(muzzle.position.x, Is.LessThan(hand.transform.position.x));
                    Capture(camera, "ranged-left/" + id + "/" + frame.ToString("D3"), 576, 384);
                    driver.SendMessage("TickPlasma", dt);
                    yield return null;
                }
                Assert.That(released && advancedLeft && sawRecoil, Is.True, id + " release, flight and recoil");
                Assert.That(sawImpact, Is.True, id + " landed at muzzle height");
                Assert.That(Quaternion.Angle(ready, gun.transform.rotation), Is.LessThan(0.1f));
                actor.position = original;
            }
        }

        private sealed class BackgroundRouteAudit
        {
            private static readonly string[] Sections =
                { "01_approved_tunnel", "02_lava_channel", "03_basalt_arches" };
            private static readonly float[] SampleOffsets = { -0.23f, 0f, 0.23f };
            private readonly Transform _root;
            private readonly Camera _camera;
            private readonly Transform _hero;
            private readonly float[] _joins = new float[3];
            private readonly int[] _captures = new int[3];
            private readonly List<int> _passed = new();
            private float _previousCameraX;
            private float _previousHeroX;

            public BackgroundRouteAudit(Transform driver, Camera camera, Transform hero)
            {
                _root = driver.Find("VolcanicTunnelLoop");
                Assert.That(_root, Is.Not.Null);
                _camera = camera;
                _hero = hero;
                _previousCameraX = camera.transform.position.x;
                _previousHeroX = hero.position.x;
                var first = VisibleSlots().Single(s => s.bounds.min.x <= hero.position.x && s.bounds.max.x > hero.position.x);
                Assert.That(first.sprite.name, Is.EqualTo(Sections[0]));
                for (var i = 0; i < _joins.Length; i++)
                    _joins[i] = first.bounds.max.x + first.bounds.size.x * i;
            }

            public void Sample()
            {
                var slots = VisibleSlots();
                AssertViewportCovered(slots);
                var cameraX = _camera.transform.position.x;
                var heroX = _hero.position.x;
                var isRunning = heroX > _previousHeroX + 0.00001f;
                for (var i = 0; i < _joins.Length; i++)
                {
                    var join = _joins[i];
                    if (_previousCameraX < join && cameraX >= join)
                    {
                        Assert.That(isRunning, Is.True, "Camera must cross this join during normal hero movement.");
                        AssertJoin(slots, join, i);
                        _passed.Add(i);
                    }

                    if (!isRunning || _captures[i] == SampleOffsets.Length)
                        continue;
                    var frame = _captures[i];
                    var threshold = join + SampleOffsets[frame];
                    if (cameraX >= threshold && cameraX <= join + 1f)
                    {
                        AssertJoin(slots, join, i);
                        Capture(_camera, $"background/{i + 1}_to_{(i + 1) % 3 + 1}_{frame}", seamX: join);
                        _captures[i]++;
                    }
                }
                _previousHeroX = heroX;
                _previousCameraX = cameraX;
            }

            public void AssertAllJoins()
            {
                CollectionAssert.AreEqual(new[] { 0, 1, 2 }, _passed, "Expected A→B, B→C, C→A on the live route.");
                CollectionAssert.AreEqual(new[] { 3, 3, 3 }, _captures);
            }

            public void AssertRestart()
            {
                var slots = VisibleSlots();
                var first = slots.Single(s => s.bounds.min.x <= _hero.position.x && s.bounds.max.x > _hero.position.x);
                Assert.That(first.sprite.name, Is.EqualTo(Sections[0]));
                AssertViewportCovered(slots);
            }

            private SpriteRenderer[] VisibleSlots() => _root.GetComponentsInChildren<SpriteRenderer>()
                .Where(slot => slot.enabled).OrderBy(slot => slot.bounds.min.x).ToArray();

            private void AssertViewportCovered(SpriteRenderer[] slots)
            {
                var center = _camera.transform.position;
                var halfHeight = _camera.orthographicSize;
                var halfWidth = halfHeight * _camera.aspect;
                Assert.That(slots.Length, Is.EqualTo(3), "Reuse three panels throughout the test route.");
                Assert.That(slots[0].bounds.min.x, Is.LessThanOrEqualTo(center.x - halfWidth + 0.0005f));
                Assert.That(slots[^1].bounds.max.x, Is.GreaterThanOrEqualTo(center.x + halfWidth - 0.0005f));
                for (var i = 0; i < slots.Length; i++)
                {
                    var slot = slots[i];
                    Assert.That(slot.bounds.min.y, Is.LessThanOrEqualTo(center.y - halfHeight));
                    Assert.That(slot.bounds.max.y, Is.GreaterThanOrEqualTo(center.y + halfHeight));
                    Assert.That(slot.transform.position.y, Is.EqualTo(-0.04f).Within(0.0005f));
                    if (i > 0)
                        Assert.That(slot.bounds.min.x, Is.EqualTo(slots[i - 1].bounds.max.x).Within(0.0005f));
                }
            }

            private static void AssertJoin(SpriteRenderer[] slots, float x, int seam)
            {
                var left = slots.Single(slot => Mathf.Abs(slot.bounds.max.x - x) < 0.001f);
                var right = slots.Single(slot => Mathf.Abs(slot.bounds.min.x - x) < 0.001f);
                Assert.That(left.sprite.name, Is.EqualTo(Sections[seam]));
                Assert.That(right.sprite.name, Is.EqualTo(Sections[(seam + 1) % Sections.Length]));
            }
        }

        [UnityTest]
        public IEnumerator RigSweep_KeepsConnectedWristsAndRigidWeaponsAtSixtyFramesPerSecond()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("DungeonScene", LoadSceneMode.Single);
#endif
            yield return null;
            var driver = Object.FindAnyObjectByType<DungeonRunController>();
            Assert.That(driver, Is.Not.Null);
            driver.enabled = false;
            var camera = GameObject.Find("DungeonCamera").GetComponent<Camera>();
            camera.transform.position = new Vector3(-9f, 2.7f, -10f);
            camera.orthographicSize = 3.18f;
            camera.aspect = 1.125f;
            var type = typeof(DungeonRunController).Assembly.GetType("Game.App.Dungeon.DungeonPreviewMeleeRig", true);
            var sample = type.GetMethod("Sample");
            var dispose = type.GetMethod("Dispose");

            var reference = new (Vector2 upper, Vector2 lower, Vector2 blade)[64];
            var firstSkin = true;
            var previousBladeLength = 0f;
            foreach (var id in Names.Where(name => name.EndsWith("_Melee")))
            {
                var stem = id.Substring(0, id.Length - "_Melee".Length);
                var testActor = new GameObject(id + "_Sweep");
                testActor.transform.position = new Vector3(-8f, 0f);
                const float pixelsPerUnit = 100f;
                var resource = "Visuals/DungeonPreview/" + stem + "_melee_rig";
                var rig = Activator.CreateInstance(type, testActor.transform, resource, pixelsPerUnit);
                type.GetMethod("SetOrder").Invoke(rig, new object[] { 2 });
                var weapon = testActor.transform.Find("Weapon");
                var renderer = weapon.GetComponent<SpriteRenderer>();
                var blade = renderer.sprite;
                var points = blade.vertices;
                var length = Vector3.Distance(weapon.TransformPoint(points[0]), weapon.TransformPoint(points[3]));
                var startPosition = weapon.localPosition;
                var startAngle = weapon.localRotation;
                var bind = JsonUtility.FromJson<RigSockets>(Resources.Load<TextAsset>(resource).text).near;
                var upper = testActor.transform.Find("NearUpper");
                var lower = testActor.transform.Find("NearForearm");
                var hand = testActor.transform.Find("NearHand");
                var joints = new[] { upper, lower, hand, weapon };
                var previous = joints.Select(part => part.localRotation).ToArray();
                var previousPositions = joints.Select(part => part.localPosition).ToArray();
                var wake = testActor.transform.Find("BladeWake").GetComponent<LineRenderer>();
                var handToBlade = Quaternion.Inverse(hand.rotation) * weapon.rotation;
                var body = testActor.transform.Find("Body").GetComponent<SpriteRenderer>().bounds;
                Assert.That(upper.position.x, Is.GreaterThan(body.center.x + body.size.x * 0.12f),
                    id + " foreground sword shoulder must sit on the visible left flank");
                var outline = (Vector2[])type.GetProperty("WeaponOutline").GetValue(rig);
                var tipLocal = outline.OrderByDescending(point => point.sqrMagnitude).First();
                Assert.That(tipLocal.magnitude, Is.GreaterThan(previousBladeLength));
                previousBladeLength = tipLocal.magnitude;
                var tipAtContact = Vector3.zero;
                for (var i = 0; i <= 63; i++)
                {
                    sample.Invoke(rig, new object[] { Mathf.Min(i / 60f, 1.04f) });
                    Assert.That(renderer.sprite, Is.SameAs(blade));
                    Assert.That(weapon.localScale, Is.EqualTo(Vector3.one));
                    Assert.That(Vector3.Distance(weapon.TransformPoint(points[0]), weapon.TransformPoint(points[3])),
                        Is.EqualTo(length).Within(0.00002f));
                    var elbow = upper.TransformPoint(SocketOffset(bind.elbow, bind.shoulder, pixelsPerUnit));
                    var wrist = lower.TransformPoint(SocketOffset(bind.wrist, bind.elbow, pixelsPerUnit));
                    var handWrist = hand.TransformPoint(SocketOffset(bind.wrist, bind.hold, pixelsPerUnit));
                    Assert.That(Vector3.Distance(elbow, lower.position), Is.LessThan(0.00002f));
                    Assert.That(Vector3.Distance(wrist, handWrist), Is.LessThan(0.00002f));
                    Assert.That(Vector3.Distance(hand.position, weapon.position), Is.LessThan(0.00002f));
                    Assert.That(Quaternion.Angle(handToBlade, Quaternion.Inverse(hand.rotation) * weapon.rotation),
                        Is.LessThan(0.08f), id + " blade slipped in the grip");
                    Assert.That(Quaternion.Angle(hand.rotation, lower.rotation), Is.LessThan(30f));

                    Vector2 upperAxis = elbow - upper.position;
                    Vector2 lowerAxis = wrist - elbow;
                    var tip = weapon.TransformPoint(tipLocal);
                    if (i < 25 || i >= 42)
                        Assert.That(wake.enabled, Is.False, id + " wake outside the fast cut");
                    if (i == 34)
                    {
                        Assert.That(wake.enabled, Is.True);
                        var edge = weapon.TransformPoint(0.90f * tipLocal);
                        var front = wake.transform.TransformPoint(wake.GetPosition(wake.positionCount - 1));
                        var tail = wake.transform.TransformPoint(wake.GetPosition(0));
                        Assert.That(Vector3.Distance(front, edge), Is.LessThan(0.0001f));
                        Assert.That(tail.y, Is.GreaterThan(front.y + 0.1f));
                        wake.enabled = false;
                        Capture(camera, "blade-wake/" + stem + "-without", 450, 400);
                        wake.enabled = true;
                    }
                    Vector2 bladeAxis = tip - weapon.position;
                    Assert.That(Vector2.SignedAngle(upperAxis, lowerAxis), Is.InRange(-65f, -12f),
                        id + " elbow turned backwards at frame " + i);
                    if (firstSkin)
                        reference[i] = (upperAxis, lowerAxis, bladeAxis);
                    else
                    {
                        Assert.That(Vector2.Angle(upperAxis, reference[i].upper), Is.LessThan(0.1f));
                        Assert.That(Vector2.Angle(lowerAxis, reference[i].lower), Is.LessThan(0.1f));
                        Assert.That(Vector2.Angle(bladeAxis, reference[i].blade), Is.LessThan(4f));
                    }
                    if (i == 21)
                    {
                        Assert.That(tip.y, Is.GreaterThan(body.max.y), id + " tip must clear the crown");
                        Assert.That(tip.x, Is.GreaterThan(body.center.x), id + " tip must reach behind the head");
                    }
                    if (i == 34)
                    {
                        tipAtContact = tip;
                        Assert.That(tip.x, Is.LessThan(body.min.x), id + " must cut toward the opponent");
                    }
                    if (i == 42)
                    {
                        Assert.That(tip.y, Is.LessThan(hand.position.y), id + " low follow-through");
                        Assert.That(tip.y, Is.LessThan(tipAtContact.y - body.size.y * 0.15f));
                    }
                    for (var j = 0; j < joints.Length; j++)
                    {
                        Assert.That(Quaternion.Angle(previous[j], joints[j].localRotation), Is.LessThan(25f),
                            id + " " + joints[j].name + " sudden rotation at frame " + i);
                        Assert.That(Vector3.Distance(previousPositions[j], joints[j].localPosition), Is.LessThan(0.33f),
                            id + " " + joints[j].name + " sudden translation at frame " + i);
                        previous[j] = joints[j].localRotation;
                        previousPositions[j] = joints[j].localPosition;
                    }
                    Capture(camera, "natural-strikes/" + stem + "/" + i.ToString("D3"), 450, 400);
                    yield return null;
                }
                firstSkin = false;
                Assert.That(Vector3.Distance(weapon.localPosition, startPosition), Is.LessThan(0.00002f));
                Assert.That(Quaternion.Angle(startAngle, weapon.localRotation), Is.LessThan(0.01f));
                dispose.Invoke(rig, null);
                Object.Destroy(testActor);
                yield return null;
            }
        }

        [Serializable]
        private sealed class RigSockets
        {
            public ArmSockets near;
        }

        [Serializable]
        private sealed class ArmSockets
        {
            public Vector2 shoulder, wrist, elbow, hold;
        }

        private static Vector3 SocketOffset(Vector2 point, Vector2 origin, float pixelsPerUnit)
        {
            var offset = (point - origin) / pixelsPerUnit;
            return new Vector3(offset.x, -offset.y);
        }

        [UnityTest]
        public IEnumerator AlliedRaccoonSnarlsOnDamageAndRecovers()
        {
            var gear = _testSave.Current.inventory.portalGear;
            for (int i = 0; i < gear.equipped.Length; i++) gear.Equip("", i);
            _testSave.Save(_testSave.Current);
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
            MenuSceneController.EnsureCreated();
            yield return null;
            foreach (string back in new[] { "Rewards Back", "Arsenal Back" })
                if (GameObject.Find(back)) { Click(back); yield return null; }
            foreach (string button in new[] { "Play Button", "Campaign Mode Tab Portal", "Enter Portal", "Portal Start Dungeon" })
            {
                Click(button);
                yield return null;
            }
            float deadline = Time.realtimeSinceStartup + 45f;
            while (!GameObject.Find("RouteAction") && Time.realtimeSinceStartup < deadline) yield return null;
            var hero = GameObject.Find("RaccoonRig").GetComponentInChildren<RoundFighterRig>();
            var camera = GameObject.Find("DungeonCamera").GetComponent<Camera>();
            var health = GameObject.Find("Hero Health").GetComponent<TMPro.TMP_Text>();
            var initialHealth = health.text;
            var neutral = hero.Body.sprite;
            var frames = new HashSet<Sprite>();
            var capture = Environment.GetEnvironmentVariable("RACCOON_CAPTURE") == "1";
            bool Resting() => hero.Body.sprite == neutral && hero.Body.GetComponentsInChildren<SpriteRenderer>()
                .All(r => r == hero.Body || !r.enabled || !r.sprite || r.color.a == 0f);
            Assert.That(Resting(), Is.True);
            float oldDelta = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 24f;
                Click("RouteAction");
                int impact = -1;
                bool recovered = false;
                for (int frame = 0; frame < 360; frame++)
                {
                    yield return null;
                    if (impact < 0 && health.text != initialHealth) impact = frame;
                    if (capture) Capture(camera, $"raccoon-expression/{frame:D3}", 1440, 810);
                    if (impact < 0) continue;
                    foreach (var part in hero.Body.GetComponentsInChildren<SpriteRenderer>())
                        if (part.enabled && part.sprite && part.color.a > 0f && part.sprite != neutral)
                            frames.Add(part.sprite);
                    if (frame > impact + 1 && frames.Count > 0 && Resting()) recovered = true;
                    if (frame >= impact + 27) break;
                }
                Assert.That(impact, Is.GreaterThanOrEqualTo(0), "The hero must lose HP during the encounter.");
                Debug.Log("Raccoon expression impact frame " + impact);
                Assert.That(frames.Count, Is.GreaterThanOrEqualTo(2), "An actual hit should animate the glare and snarl.");
                Assert.That(recovered, Is.True, "The face should return to its original resting pose.");
            }
            finally { Time.captureDeltaTime = oldDelta; }
        }

        private static void Click(string name)
        {
            var button = GameObject.Find(name).GetComponents<MonoBehaviour>()
                .Single(behaviour => behaviour.GetType().Name == "Button");
            ((UnityEvent)button.GetType().GetProperty("onClick").GetValue(button)).Invoke();
        }

        internal static void Capture(Camera camera, string name, int width = 900, int height = 506,
            float? seamX = null)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var folder = Path.Combine(Application.dataPath, "../Logs/dungeon-combat-preview");
            var filename = Path.Combine(folder, name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(filename));
            var target = RenderTexture.GetTemporary(width, height, 24);
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                if (seamX.HasValue)
                    AssertNoClearColumn(camera, image, seamX.Value);
                File.WriteAllBytes(filename, image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
            }
        }

        private static void AssertNoClearColumn(Camera camera, Texture2D image, float seamX)
        {
            var seamViewport = camera.WorldToViewportPoint(new Vector3(seamX, 0f)).x;
            var screenX = Mathf.RoundToInt(seamViewport * image.width - 0.5f);
            Assert.That(screenX, Is.InRange(2, image.width - 3));
            var clear = camera.backgroundColor;
            for (var y = image.height / 12; y < image.height; y += image.height / 12)
            for (var x = screenX - 2; x <= screenX + 2; x++)
            {
                var c = image.GetPixel(x, y);
                Assert.That(ColorDistance(c, clear), Is.GreaterThan(0.015f), "Camera background exposed at a tile join.");
            }
        }

        private static float ColorDistance(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
    }
}
