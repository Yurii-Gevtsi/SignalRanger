using System.Collections;
using System.Reflection;
using Game.App.Dungeon;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class DungeonFarArmArtworkTests
    {
        [UnityTest]
        public IEnumerator StartingRun_AlternatesFeetAndKeepsSwordInNearHand()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Game/Scenes/Dungeon/DungeonScene.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("DungeonScene", LoadSceneMode.Single);
#endif
            yield return null;
            var driver = Object.FindAnyObjectByType<DungeonRunController>();
            Assert.That(driver, Is.Not.Null);
            Assert.That(driver.enabled, Is.True);
            var hero = GameObject.Find("RaccoonRig");
            var rig = hero.GetComponentInChildren<Game.Core.RoundFighterRig>();
            var far = rig.transform.Find("idle_far").GetComponent<SpriteRenderer>();
            var nearFoot = rig.transform.Find("foot_near");
            var farFoot = rig.transform.Find("foot_far");
            var blade = rig.Held.Find("weapon");
            var hand = rig.Held.Find("sword_near");
            Assert.That(far.sortingOrder, Is.LessThan(rig.Body.sortingOrder));
            var offset = blade.InverseTransformPoint(hand.position);
            var nearRest = nearFoot.localPosition;
            var farRest = farFoot.localPosition;
            var start = hero.transform.position.x;
            var startAngle = rig.Held.localRotation;
            var stepped = false;
            var swung = false;
            typeof(DungeonRunController).GetMethod("UseAction", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(driver, null);
            for (var frame = 0; frame < 12; frame++)
            {
                yield return new WaitForSecondsRealtime(.04f);
                Assert.That(Vector3.Distance(offset, blade.InverseTransformPoint(hand.position)), Is.LessThan(.0001f));
                var nearDelta = nearFoot.localPosition.x - nearRest.x;
                var farDelta = farFoot.localPosition.x - farRest.x;
                stepped |= nearDelta * farDelta < -1f;
                swung |= Quaternion.Angle(startAngle, rig.Held.localRotation) > 1f;
            }
            Assert.That(stepped && swung, Is.True);
            Assert.That(hero.transform.position.x, Is.GreaterThan(start + .15f));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            var scene = SceneManager.GetSceneByName("DungeonScene");
            var cleanup = SceneManager.CreateScene("DungeonFarArmCleanup");
            SceneManager.SetActiveScene(cleanup);
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
