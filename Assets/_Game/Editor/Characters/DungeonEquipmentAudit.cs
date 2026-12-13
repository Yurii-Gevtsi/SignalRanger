using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;

namespace Game.EditorTools.Characters
{
    public static class DungeonEquipmentAudit
    {
        [Serializable] private sealed class Report
        {
            public bool ok;
            public string scene;
            public string error;
            public int samples;
            public string[] phases;
        }

        private static readonly HashSet<string> Phases = new();
        private static Animator _hero;
        private static Transform _hand;
        private static SpriteRenderer _weapon;
        private static SpriteRenderer _head;
        private static SpriteRenderer _fingers;
        private static double _deadline;
        private static int _samples;
        private static bool _restart;

        [MenuItem("Game/Testing/Audit Dungeon Equipment")]
        private static void Run()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused)
                throw new InvalidOperationException("Open the dungeon test in unpaused Play Mode at its start.");
            _hero = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)
                .Single(a => a.gameObject.scene.name == "DungeonScene");
            _hand = _hero.transform.Find("Motion/Hips/Chest/NearUpperArm/NearForearm/NearHand");
            _weapon = _hand.GetComponentsInChildren<SpriteRenderer>(true)
                .Single(r => r.transform.parent == _hand && r.name != "NearHandSprite");
            _head = _hero.transform.Find("Motion/Hips/Chest/Head/HeadSprite").GetComponent<SpriteRenderer>();
            _fingers = _hand.Find("NearHandSprite").GetComponent<SpriteRenderer>();
            Phases.Clear();
            _samples = 0;
            _restart = false;
            _deadline = EditorApplication.timeSinceStartup + 60;
            EditorApplication.update -= Check;
            EditorApplication.update += Check;
        }

        private static void Click(string name)
        {
            var button = GameObject.Find(name).GetComponents<MonoBehaviour>().Single(c => c.GetType().Name == "Button");
            ((UnityEvent)button.GetType().GetProperty("onClick").GetValue(button)).Invoke();
        }

        private static void Check()
        {
            try
            {
                if (!EditorApplication.isPlaying || _weapon == null || EditorApplication.timeSinceStartup > _deadline)
                    throw new InvalidOperationException("The live route stopped or timed out.");
                var camp = GameObject.Find("CampCards") != null;
                var complete = GameObject.Find("RouteComplete") != null;
                var action = GameObject.Find("RouteAction") != null;
                var state = _hero.IsInTransition(0) ? _hero.GetNextAnimatorStateInfo(0) : _hero.GetCurrentAnimatorStateInfo(0);
                var combat = state.IsName("Base Layer.SwordOverhead") || state.IsName("Base Layer.SwordCritical") || state.IsName("Base Layer.SwordLunge");
                var phase = complete ? "Complete" : camp ? "Camp" : action ? (_restart ? "Restart" : "Start") : combat ? "Combat" : "Travel";
                Phases.Add(phase);
                _samples++;
                if (!_weapon.enabled || !_weapon.gameObject.activeInHierarchy || _weapon.color.a != 1f || _weapon.sprite == null)
                    throw new InvalidOperationException(phase + ": the equipped sword is hidden or faded.");
                if (_weapon.transform.parent != _hand)
                    throw new InvalidOperationException(phase + ": the sword left the hand socket.");
                if (_weapon.sortingOrder <= _head.sortingOrder || _fingers.sortingOrder <= _weapon.sortingOrder)
                    throw new InvalidOperationException(phase + ": the head hides the sword or the sword covers the grip.");
                if (phase == "Restart")
                {
                    if (!new[] { "Start", "Travel", "Combat", "Camp", "Complete", "Restart" }.All(Phases.Contains))
                        throw new InvalidOperationException("The route skipped an acceptance phase.");
                    Finish(null);
                }
                else if (phase == "Start") Click("RouteAction");
                else if (camp) { Click("PowerCard"); Click("RouteAction"); }
                else if (complete) { _restart = true; Click("RouteAction"); }
            }
            catch (Exception error) { Finish(error.Message); }
        }

        private static void Finish(string error)
        {
            EditorApplication.update -= Check;
            var report = new Report { ok = error == null, scene = "DungeonScene", error = error, samples = _samples, phases = Phases.OrderBy(p => p).ToArray() };
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/dungeon-equipment-audit.json", JsonUtility.ToJson(report, true));
            Debug.Log("Dungeon equipment audit: " + (report.ok ? "passed" : error));
        }
    }
}
