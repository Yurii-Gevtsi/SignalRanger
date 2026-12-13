using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools.Characters
{
    public static class RaidSigmaRigBuilder
    {
        private const string SpriteFolder = "Assets/_Game/Art/Characters/RaidSigma";
        private const string RigFolder = "Assets/_Game/Content/Resources/Visuals/Characters";
        private const string Chassis = "Chassis";
        private const string Moving = "IsMoving";
        private const int FrameCount = 4;

        [MenuItem("Game/Characters/Build Raid Sigma Rigs")]
        public static void Build()
        {
            BuildRig("scout", "RaidSigmaScout", new Vector2(-2.213f, 0.291f), 12f);
            BuildRig("assault", "RaidSigmaAssault", new Vector2(-0.991f, -0.074f), 9f);
            BuildRig("heavy", "RaidSigmaHeavy", new Vector2(0.02f, 0.365f), 10f);
            AssetDatabase.SaveAssets();
        }

        private static void BuildRig(string artId, string name, Vector2 cradlePosition, float frameRate)
        {
            var folder = $"{SpriteFolder}/{artId}";
            var frames = new Sprite[FrameCount];
            for (var i = 0; i < frames.Length; i++)
            {
                var path = $"{folder}/locomotion_{i + 1:00}.png";
                frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (frames[i] == null)
                {
                    throw new InvalidDataException($"Raid Sigma frame did not import as a sprite: {path}");
                }
            }

            var idle = SaveClip($"{folder}/{name}Idle.anim", frames, 1, frameRate);
            var move = SaveClip($"{folder}/{name}Move.anim", frames, FrameCount, frameRate);
            var controller = BuildController($"{folder}/{name}.controller", idle, move);
            var root = new GameObject(name);
            try
            {
                var chassis = new GameObject(Chassis);
                chassis.transform.SetParent(root.transform, false);
                // Match the scale of the other character rigs using the smaller packed frames.
                chassis.transform.localScale = new Vector3(2f, 2f, 1f);
                var renderer = chassis.AddComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.sortingOrder = 21;

                var cradle = new GameObject("WeaponCradle").transform;
                cradle.SetParent(root.transform, false);
                cradle.localPosition = cradlePosition;

                var animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                PrefabUtility.SaveAsPrefabAsset(root, $"{RigFolder}/{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static AnimationClip SaveClip(string path, Sprite[] frames, int frameCount, float frameRate)
        {
            var loop = frameCount > 1;
            var keys = new ObjectReferenceKeyframe[loop ? frameCount + 1 : 1];
            for (var i = 0; i < keys.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / frameRate, value = frames[i % frameCount] };
            }

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.frameRate = frameRate;
            var binding = EditorCurveBinding.PPtrCurve(Chassis, typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorController BuildController(string path, AnimationClip idle, AnimationClip move)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller != null)
            {
                return controller;
            }

            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter(Moving, AnimatorControllerParameterType.Bool);
            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Idle");
            idleState.motion = idle;
            var moveState = machine.AddState("Move");
            moveState.motion = move;
            machine.defaultState = idleState;
            AddTransition(idleState, moveState, AnimatorConditionMode.If);
            AddTransition(moveState, idleState, AnimatorConditionMode.IfNot);
            return controller;
        }

        private static void AddTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0f;
            transition.AddCondition(mode, 0f, Moving);
        }
    }
}
