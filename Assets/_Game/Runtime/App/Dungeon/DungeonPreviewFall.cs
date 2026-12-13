using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.App.Dungeon
{
    internal sealed class DungeonPreviewFall
    {
        internal const float Duration = 2f;
        private const float GroundOffset = -0.04f;
        private const float SettleTime = 0.52f;
        private const float WeaponLandTime = 0.62f;

        [Serializable] private sealed class Sheet
        {
            public Cell[] poses;
            public Cell gun;
        }

        [Serializable] private sealed class Cell
        {
            public int x, y, width, height;
            public Vector2[] outline;
        }

        private readonly Transform _actor;
        private readonly SpriteRenderer[] _oldLayers;
        private readonly bool[] _oldVisibility;
        private readonly SpriteRenderer _corpse;
        private readonly SpriteRenderer _weapon;
        private readonly Sprite[] _poses;
        private readonly Vector2[][] _poseOutlines;
        private readonly bool _ownsWeaponSprite;
        private readonly Vector2[] _weaponOutline;
        private readonly Vector3 _start;
        private readonly Vector3 _weaponStart;
        private readonly float _weaponStartAngle;
        private readonly float _weaponEndAngle;
        private readonly float _height;
        private readonly float _direction;
        private readonly double _startedAt;
        private float _time;

        public bool Done => _time >= Duration;

        public DungeonPreviewFall(Transform actor, string artId, float height, float pixelsPerUnit, float direction,
            SpriteRenderer heldWeapon, Vector2[] weaponOutline, Vector3 muzzle)
        {
            _actor = actor;
            _height = height;
            _direction = direction;
            _start = actor.position;
            _startedAt = Time.timeAsDouble;

            var stem = "Visuals/DungeonPreview/" + artId + "_fall";
            var atlas = Resources.Load<Texture2D>(stem);
            var data = Resources.Load<TextAsset>(stem);
            if (atlas == null || data == null)
                throw new InvalidOperationException("Missing dungeon fall artwork: " + artId);
            var sheet = JsonUtility.FromJson<Sheet>(data.text);
            _poses = new Sprite[sheet.poses.Length];
            _poseOutlines = new Vector2[_poses.Length][];
            for (var i = 0; i < _poses.Length; i++)
            {
                _poses[i] = Slice(atlas, sheet.poses[i], new Vector2(0.5f, 0f), pixelsPerUnit);
                _poses[i].name = artId + "_fall_" + i;
                _poseOutlines[i] = LocalOutline(_poses[i], sheet.poses[i].outline);
            }

            _oldLayers = actor.GetComponentsInChildren<SpriteRenderer>();
            _oldVisibility = new bool[_oldLayers.Length];
            for (var i = 0; i < _oldLayers.Length; i++)
            {
                _oldVisibility[i] = _oldLayers[i].enabled;
                _oldLayers[i].enabled = false;
            }

            _corpse = Layer("FallingBody", actor, -12);
            _weapon = Layer("DroppedWeapon", actor, -11);
            if (heldWeapon != null)
            {
                _weapon.sprite = heldWeapon.sprite;
                _weapon.transform.localScale = heldWeapon.transform.lossyScale;
                _weaponOutline = weaponOutline ?? _weapon.sprite.vertices;
                _weaponStart = heldWeapon.transform.position;
                _weaponStartAngle = heldWeapon.transform.eulerAngles.z;
            }
            else
            {
                _ownsWeaponSprite = true;
                _weapon.sprite = Slice(atlas, sheet.gun, Vector2.one * 0.5f, pixelsPerUnit);
                _weaponOutline = LocalOutline(_weapon.sprite, sheet.gun.outline);
                _weaponStart = muzzle + Vector3.right * _weapon.sprite.bounds.size.x * 0.5f;
            }
            var horizontal = HorizontalAngle(_weaponOutline);
            _weaponEndAngle = _weaponStartAngle +
                Mathf.DeltaAngle(_weaponStartAngle, horizontal + Mathf.Round((_weaponStartAngle - horizontal) / 180f) * 180f);
            Tick();
        }

        public void Tick()
        {
            if (Done)
                return;
            _time = Mathf.Min(Duration, (float)(Time.timeAsDouble - _startedAt));
            var opacity = 1f - DungeonPreviewEnemy.Ease(Mathf.InverseLerp(1.58f, Duration, _time));
            ApplyCollapse(opacity);
            ApplyDrop(opacity);
            if (Done)
                _actor.gameObject.SetActive(false);
        }

        private void ApplyCollapse(float opacity)
        {
            var frame = _time < 0.14f ? 0 : _time < 0.30f ? 1 : _time < SettleTime ? 2 : _poses.Length - 1;
            _corpse.sprite = _poses[frame];
            var throughFall = Mathf.Clamp01(_time / SettleTime);
            var shift = DungeonPreviewEnemy.Ease(throughFall);
            var roll = Mathf.Sin(throughFall * Mathf.PI) * -_direction * 5f;
            var angle = Quaternion.Euler(0f, 0f, roll);
            var lowest = Bottom(_poseOutlines[frame], angle, Vector3.one);
            var position = _start + new Vector3(_direction * _height * 0.31f * shift, GroundOffset - lowest);
            _corpse.transform.SetPositionAndRotation(position, angle);
            _corpse.color = new Color(1f, 1f, 1f, opacity);
        }

        private void ApplyDrop(float opacity)
        {
            var dropTime = Mathf.Clamp01(_time / WeaponLandTime);
            var slide = DungeonPreviewEnemy.Ease(dropTime);
            var turn = Mathf.Lerp(_weaponStartAngle, _weaponEndAngle, slide);
            var angle = Quaternion.Euler(0f, 0f, turn);
            var floor = _start.y + GroundOffset - Bottom(_weaponOutline, angle, _weapon.transform.lossyScale);
            var hop = Mathf.Sin(dropTime * Mathf.PI) * (1f - dropTime) * _height * 0.16f;
            var heightAtTime = Mathf.Max(floor, Mathf.Lerp(_weaponStart.y, floor, dropTime * dropTime) + hop);
            var endX = _start.x - _direction * _height * 0.46f;
            _weapon.transform.SetPositionAndRotation(new Vector3(Mathf.Lerp(_weaponStart.x, endX, slide),
                heightAtTime, _start.z), angle);
            _weapon.color = new Color(1f, 1f, 1f, opacity);
        }

        public void Reset()
        {
            for (var i = 0; i < _oldLayers.Length; i++)
                _oldLayers[i].enabled = _oldVisibility[i];
            _actor.gameObject.SetActive(true);
            Dispose();
        }

        public void Dispose()
        {
            if (_corpse != null)
            {
                _corpse.gameObject.SetActive(false);
                Object.Destroy(_corpse.gameObject);
            }
            if (_weapon != null)
            {
                _weapon.gameObject.SetActive(false);
                if (_ownsWeaponSprite)
                    Object.Destroy(_weapon.sprite);
                Object.Destroy(_weapon.gameObject);
            }
            foreach (var pose in _poses)
                Object.Destroy(pose);
        }

        private static SpriteRenderer Layer(string name, Transform parent, int order)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sortingOrder = order;
            return renderer;
        }

        internal static Sprite LoadGun(string stem, Vector2 grip, float pixelsPerUnit, out Vector2[] outline)
        {
            var atlas = Resources.Load<Texture2D>(stem);
            var manifest = Resources.Load<TextAsset>(stem);
            var cell = manifest != null ? JsonUtility.FromJson<Sheet>(manifest.text).gun : null;
            if (atlas == null || cell == null)
                throw new InvalidOperationException("Missing dungeon gun: " + stem);
            var sprite = Slice(atlas, cell, grip, pixelsPerUnit);
            sprite.name = atlas.name + "_gun";
            outline = LocalOutline(sprite, cell.outline);
            return sprite;
        }

        private static Sprite Slice(Texture2D atlas, Cell cell, Vector2 pivot, float pixelsPerUnit)
        {
            var rectangle = new Rect(cell.x, atlas.height - cell.y - cell.height, cell.width, cell.height);
            return Sprite.Create(atlas, rectangle, pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        private static float Bottom(Vector2[] outline, Quaternion rotation, Vector3 scale)
        {
            var bottom = float.PositiveInfinity;
            foreach (var point in outline)
                bottom = Mathf.Min(bottom, (rotation * Vector3.Scale(point, scale)).y);
            return bottom;
        }

        private static Vector2[] LocalOutline(Sprite sprite, Vector2[] normalized)
        {
            var points = new Vector2[normalized.Length];
            for (var i = 0; i < normalized.Length; i++)
                points[i] = (Vector2.Scale(normalized[i], sprite.rect.size) - sprite.pivot) / sprite.pixelsPerUnit;
            return points;
        }

        private static float HorizontalAngle(Vector2[] outline)
        {
            var direction = Vector2.right;
            var max = 0f;
            foreach (var from in outline)
            foreach (var to in outline)
            {
                var delta = to - from;
                if (delta.sqrMagnitude <= max)
                    continue;
                max = delta.sqrMagnitude;
                direction = delta;
            }
            return -Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }
    }
}
