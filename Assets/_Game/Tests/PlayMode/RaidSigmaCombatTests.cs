using System.Collections;
using System.Linq;
using Game.App;
using Game.Core;
using Game.Core.Modes;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Runtime;
using Game.Progression.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class RaidSigmaCombatTests
    {
        [UnityTest]
        public IEnumerator CampaignMissionsUseRoundSigmaDroidsByDifficulty()
        {
            AppServices.Initialize();
            var previousMission = AppServices.Session.SelectedMissionIndex;
            var previousTimeScale = Time.timeScale;
            var cases = new[]
            {
                ("mission.training.01", 0, "sigma_scout"),
                ("mission.training.02", 1, "sigma_assault"),
                ("mission.training.03", 2, "sigma_heavy")
            };

            try
            {
                Time.timeScale = 0f;
                foreach (var (missionId, difficulty, expectedBody) in cases)
                {
                    var index = System.Array.FindIndex(AppServices.Missions, mission => mission?.MissionId == missionId);
                    Assert.That(index, Is.GreaterThanOrEqualTo(0), missionId);
                    Assert.That(AppServices.Missions[index].Difficulty, Is.EqualTo(difficulty), missionId);
                    AppServices.Session.SelectMission(index);
                    yield return SceneManager.LoadSceneAsync(GameSceneNames.Battle, LoadSceneMode.Single);
                    yield return null;

                    Assert.That(GameSessionContext.SelectedBattleMode, Is.EqualTo(BattleMode.Story));
                    Assert.That(GameSessionContext.SelectedMissionId, Is.EqualTo(missionId));
                    var rig = FindOpponent().GetComponentInChildren<RoundFighterRig>();
                    Assert.That(rig, Is.Not.Null, $"{missionId} must show a round modular Sigma fighter.");
                    Assert.That(rig.Body.sprite.name, Is.EqualTo(expectedBody), missionId);
                }

                AppServices.Session.SelectTrainingSkirmish();
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Battle, LoadSceneMode.Single);
                yield return null;

                Assert.That(GameSessionContext.SelectedBattleMode, Is.EqualTo(BattleMode.Training));
                Assert.That(FindOpponent().GetComponentInChildren<Animator>().runtimeAnimatorController.name, Is.EqualTo("SigmaRig"));
            }
            finally
            {
                AppServices.Session.SelectMission(previousMission);
                Time.timeScale = previousTimeScale;
            }
        }

        [UnityTest]
        public IEnumerator RaidDifficultiesUseSharedHandsThroughMovementAndWeaponChanges()
        {
            AppServices.Initialize();
            var setupService = new RaidSetupService(AppServices.Missions);
            var chapter = AppServices.Missions.Where(mission => mission != null && !string.IsNullOrEmpty(mission.ChapterId))
                .GroupBy(mission => mission.ChapterId)
                .First(missions => missions.Any(mission => !string.IsNullOrEmpty(mission.ArenaId)
                    && mission.ArenaId != CampaignArenaUnlockService.TrainingArenaId));
            var completed = chapter.Select(mission => mission.MissionId).ToArray();
            var expected = new[]
            {
                (RaidDifficulty.Easy, "sigma_scout"),
                (RaidDifficulty.Normal, "sigma_assault"),
                (RaidDifficulty.Hard, "sigma_heavy")
            };
            var firstWeapon = LoadWeapon("emp");
            var secondWeapon = LoadWeapon("electric_harpoon");

            foreach (var (difficulty, expectedBody) in expected)
            {
                var setup = setupService.CreateSetup(completed, 5, difficulty, "sigma-raid-test");
                Assert.That(setup.IsAvailable, Is.True, "The test needs a cleared planet with a raid arena.");
                Assert.That(AppServices.Session.SelectRaid(setup), Is.True);
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Battle, LoadSceneMode.Single);
                yield return null;

                Assert.That(GameSessionContext.SelectedBattleMode, Is.EqualTo(BattleMode.Raid));
                var opponent = FindOpponent();
                var rig = opponent.GetComponentInChildren<RoundFighterRig>();
                Assert.That(rig, Is.Not.Null, expectedBody);
                Assert.That(rig.Body.sprite.name, Is.EqualTo(expectedBody));
                // Keep the live scene and renderers while isolating the view input from simulation updates.
                var battle = Object.FindAnyObjectByType<BattleSceneController>();
                battle.enabled = false;
                try
                {
                    yield return VerifySharedHands(opponent, rig, expectedBody, firstWeapon, secondWeapon);
                }
                finally
                {
                    battle.enabled = true;
                }
            }
        }

        private static IEnumerator VerifySharedHands(BattleUnitView opponent, RoundFighterRig rig,
            string expectedBody, Sprite firstWeapon, Sprite secondWeapon)
        {
            var freeNear = rig.transform.Find("idle_near").GetComponent<SpriteRenderer>();
            var freeFar = rig.transform.Find("idle_far").GetComponent<SpriteRenderer>();
            AssertSharedSprite(freeNear, "idle_near");
            AssertSharedSprite(freeFar, "idle_far");
            opponent.ClearEquippedWeapon();
            yield return null;
            Assert.That(freeNear.gameObject.activeSelf && freeFar.gameObject.activeSelf, Is.True, expectedBody);

            var foot = rig.transform.Find("foot_near");
            var footRest = foot.localPosition;
            var handRest = freeNear.transform.localPosition;
            var moved = false;
            // The landing pose holds both feet still briefly. Sample a walk cycle in game time.
            var walkUntil = Time.time + .8f;
            var deadline = Time.realtimeSinceStartup + 5f;
            while (Time.time < walkUntil && Time.realtimeSinceStartup < deadline)
            {
                opponent.SetMoving(true);
                yield return null;
                moved |= (foot.localPosition - footRest).sqrMagnitude > 1f
                    && (freeNear.transform.localPosition - handRest).sqrMagnitude > 1f;
            }

            Assert.That(moved, Is.True, expectedBody);
            var settleBy = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < settleBy && foot.localPosition != footRest)
                yield return null;
            Assert.That(foot.localPosition, Is.EqualTo(footRest), expectedBody);

            opponent.SetEquippedWeapon(firstWeapon, true);
            var weapon = opponent.transform.Find("Weapon Mount").GetComponent<SpriteRenderer>();
            opponent.SetFacing(1);
            opponent.SetWeaponAim(new Vector2(1f, .25f));
            yield return null;
            var right = weapon.transform.localPosition;
            Assert.That(rig.transform.localScale.x, Is.Positive);
            Assert.That(weapon.sprite, Is.SameAs(firstWeapon));
            Assert.That(freeNear.gameObject.activeSelf || freeFar.gameObject.activeSelf, Is.False, expectedBody);
            var near = weapon.transform.Find("fire_near").GetComponent<SpriteRenderer>();
            var far = weapon.transform.Find("fire_far_tips").GetComponent<SpriteRenderer>();
            AssertSharedSprite(near, "fire_near");
            AssertSharedSprite(far, "fire_far_tips");
            AssertWeaponGrip(weapon, near, far);
            var firstGrip = near.transform.localPosition;

            opponent.SetFacing(-1);
            opponent.SetWeaponAim(new Vector2(-1f, .25f));
            yield return null;
            var left = weapon.transform.localPosition;
            Assert.That(rig.transform.localScale.x, Is.Negative);
            Assert.That(left.x, Is.EqualTo(-right.x).Within(0.001f));
            Assert.That(left.y, Is.EqualTo(right.y).Within(0.001f));
            Assert.That(weapon.flipY, Is.True);
            AssertWeaponGrip(weapon, near, far);

            opponent.SetEquippedWeapon(secondWeapon, true);
            yield return null;
            Assert.That(weapon.sprite, Is.SameAs(secondWeapon));
            Assert.That(near.transform.localPosition, Is.Not.EqualTo(firstGrip));
            AssertWeaponGrip(weapon, near, far);

            opponent.ClearEquippedWeapon();
            yield return null;
            Assert.That(near.enabled || far.enabled, Is.False, expectedBody);
            Assert.That(freeNear.gameObject.activeSelf && freeFar.gameObject.activeSelf, Is.True, expectedBody);
        }

        private static void AssertSharedSprite(SpriteRenderer renderer, string name)
            => Assert.That(renderer.sprite, Is.SameAs(Resources.Load<Sprite>($"Visuals/Species/sigma/shared/{name}")));

        private static void AssertWeaponGrip(SpriteRenderer weapon, SpriteRenderer near, SpriteRenderer far)
        {
            Assert.That(near.enabled && far.enabled, Is.True);
            Assert.That(near.sortingOrder, Is.GreaterThan(weapon.sortingOrder));
            Assert.That(far.sortingOrder, Is.LessThan(weapon.sortingOrder));
            Assert.That(near.transform.localPosition.x, Is.LessThan(far.transform.localPosition.x));
        }

        private static BattleUnitView FindOpponent() => Object.FindObjectsByType<BattleUnitView>()
            .Single(view => view.name.StartsWith("opponent."));

        private static Sprite LoadWeapon(string id)
        {
            var texture = Resources.Load<Texture2D>("UI/Weapons/" + id);
            Assert.That(texture, Is.Not.Null, id);
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
        }
    }
}
