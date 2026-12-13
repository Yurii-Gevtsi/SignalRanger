using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.Data.Progression;

namespace Game.App.Dungeon
{
    internal sealed class DungeonPreviewEnemy
    {
        private readonly UnityEngine.Rendering.SortingGroup _sorting;
        private static readonly (string Id, string Skin, float Scale, Color Plasma)[] Art =
        {
            ("01_reptiloid", "reptiloid", 1f, new Color(1f, .74f, .28f)),
            ("02_xenoid", "xenoid", 1.25f, new Color(1f, .55f, .21f)),
            ("03_mechanoid", "mechanoid", 1.5f, new Color(1f, .31f, .29f))
        };

        private readonly RoundFighterRig _rig;
        private float _fallTime;
        private float _actionTime = -1f;
        private float _cooldown;
        private float _hitTime;
        private float _hitStrength;


        public GameObject View { get; }
        public bool Ranged { get; }
        public int Tier { get; }
        public SkillOpponent State { get; }
        public int Health => State.Health;
        public int HitDamage => (Ranged ? 3 : 5) + 2 * Tier;
        public int Bounty => 12 + 8 * Tier;
        public float Height { get; }
        public Color Plasma { get; }
        public float X => View.transform.position.x;
        public float StandingFrontX => _rig.GetStandingSkinBounds().min.x;
        public bool Alive { get; private set; } = true;
        
        public Vector3 Muzzle => _rig.Muzzle ? _rig.Muzzle.position : _rig.Body.bounds.center;

        public DungeonPreviewEnemy(Transform parent, int tier, float x, bool ranged, float heroHeight)
        {
            var art = Art[tier];
            Tier = tier;
            State = new SkillOpponent(ranged, tier);
            Height = heroHeight * art.Scale;
            Plasma = art.Plasma;
            Ranged = ranged;
            View = new GameObject(art.Id + (ranged ? "_Ranged" : "_Melee"));
            View.transform.SetParent(parent, false);
            View.transform.localPosition = new Vector3(x, 0f);
            _rig = RoundFighterRig.Create(View.transform,art.Skin,Height,sword:!ranged,gun:ranged);
            _sorting = View.AddComponent<UnityEngine.Rendering.SortingGroup>();
            _sorting.sortingOrder = 13;
            var scale = _rig.transform.localScale;
            _rig.transform.localScale = new Vector3(-scale.x,scale.y,scale.z);
        }

        public bool InForwardView(Camera camera, Vector3 heroPosition)
        {
            if (heroPosition.x >= Muzzle.x)
                return false;
            var viewport = camera.WorldToViewportPoint(View.transform.position + Vector3.up * (Height * 0.55f));
            return viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f &&
                viewport.y >= 0f && viewport.y <= 1f;
        }

        // Returns true once at the contact or release point. The route owns targets and impacts.
        public bool Tick(float deltaTime, bool canAct, bool stunned)
        {
            if (!Alive)
            {
                _fallTime += deltaTime;
                _rig.Fall(_fallTime,1f);
                if (_fallTime >= 2f) View.SetActive(false);
                return false;
            }

            _hitTime = Mathf.Max(0f, _hitTime - deltaTime);
            var tint = stunned ? new Color(.48f,.84f,1f) : State.Marked ? new Color(1f,.71f,.84f) : Color.white;
            _rig.Body.color = Color.Lerp(tint, new Color(1f, 0.55f, 0.54f), _hitTime / 0.20f * _hitStrength);
            _cooldown = Mathf.Max(0f, _cooldown - deltaTime);
            if (Health <= 0) return false;
            if (_actionTime < 0f)
            {
                if (!canAct || _cooldown > 0f)
                    return false;
                _actionTime = 0f;
            }

            var previousTime = _actionTime;
            _actionTime += deltaTime;
            var releaseAt = Ranged ? DungeonPreviewRangedRig.Release : DungeonPreviewMeleeRig.ContactTime;
            var release = previousTime < releaseAt && _actionTime >= releaseAt && (!Ranged || canAct);
            if (release)
                State.Acted = true;
            if (Ranged)
                _rig.Strike = Mathf.Sin(Mathf.Min(1f, _actionTime / releaseAt) * Mathf.PI) * 8f;
            else
                _rig.SetSwordPose(_actionTime / DungeonPreviewMeleeRig.Duration,
                    releaseAt / DungeonPreviewMeleeRig.Duration, RoundFighterRig.SwordPose.EnemyOverhead);
            if (_actionTime >= (Ranged ? DungeonPreviewRangedRig.Duration : DungeonPreviewMeleeRig.Duration))
            {
                _actionTime = -1f;
                _cooldown = Ranged ? 1.05f : .7f;
                ResetGrip();
            }
            return release;
        }

        private void ResetGrip()
        {
            if (Ranged) _rig.Strike = 0;
            else _rig.SetSwordPose(0, .5f);
        }

        public void Flash(bool strong)
        {
            if (Alive)
            {
                _hitTime = 0.20f;
                _hitStrength = strong ? 1f : 0.64f;
            }
        }

        public void Fall()
        {
            if (!Alive)
                return;
            _sorting.sortingOrder = 8;
            Alive = false;
            _fallTime = 0f;
        }

        public void Reset()
        {
            _rig.Fall(0f,1f);
            _sorting.sortingOrder = 13;
            Alive = true;
            State.Reset();
            _actionTime = -1f;
            _cooldown = _hitTime = 0f;
            ResetGrip();
            _rig.Body.color = Color.white;
        }

        public void Dispose()
        {
            if (View) UnityEngine.Object.Destroy(View);
        }

        internal static float Ease(float value) => value * value * (3f - 2f * value);
    }

    internal static class DungeonPreviewSilhouettes
    {
        [Serializable] private sealed class FileData
        {
            public Entry[] silhouettes;
        }

        [Serializable] private sealed class Entry
        {
            public string texture;
            public Vector2[] outline;
        }

        private static readonly Dictionary<string, Vector2[]> Outlines = Load();

        private static Dictionary<string, Vector2[]> Load()
        {
            var outlines = new Dictionary<string, Vector2[]>();
            var source = Resources.Load<TextAsset>("Visuals/DungeonPreview/fall_support");
            if (source != null)
                foreach (var entry in JsonUtility.FromJson<FileData>(source.text).silhouettes)
                    outlines.Add(entry.texture, entry.outline);
            return outlines;
        }

        public static Vector2[] GetLocalPoints(Sprite sprite)
        {
            if (sprite == null)
                return Array.Empty<Vector2>();
            if (!Outlines.TryGetValue(sprite.texture.name, out var outline))
                return sprite.vertices;
            var points = new Vector2[outline.Length];
            for (var i = 0; i < points.Length; i++)
                points[i] = (Vector2.Scale(outline[i], sprite.rect.size) - sprite.pivot) / sprite.pixelsPerUnit;
            return points;
        }
    }
}
