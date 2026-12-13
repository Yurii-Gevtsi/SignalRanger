using System;
using Unity.Profiling;
using UnityEngine;

namespace Game.Gameplay.Battle.Visuals
{
    public sealed class ArenaFlybys : MonoBehaviour
    {
        [Flags]
        private enum Kind { None = 0, Birds = 1, Ray = 2, Drone = 4, Meteor = 8 }

        private static readonly ProfilerMarker PoseMarker = new("ArenaFlybys.Pose");
        private const float BirdFlapShare = .34f;
        private readonly SpriteRenderer[] _actors = new SpriteRenderer[3];
        private readonly Sprite[] _frames = new Sprite[11];
        private readonly System.Random _random = new();
        private CreatureFlightPath _creaturePath;
        private Camera _camera;
        private Func<Vector2> _playerPosition;
        private Kind _allowed, _active, _previous;
        private float _remaining, _elapsed, _duration, _size, _arc;
        private float _wingCycleSeconds, _wingLift;
        private Vector2 _start, _end;
        private Quaternion _rotation;
        private int _direction, _count, _flockSide;
        private bool IsCreature => _active is Kind.Birds or Kind.Ray;

        public static ArenaFlybys Attach(Transform parent, Camera camera, string arenaId, Func<Vector2> playerPosition)
        {
            var allowed = arenaId switch
            {
                "arena.laguna" or "arena.kraken" or "arena.bones" or "arena.forest" => Kind.Birds,
                "arena.vines" or "arena.hunter" => Kind.Ray,
                "arena.robots" or "arena.quarry-miner" or "arena.city" or "arena.salvage" => Kind.Drone,
                "arena.training-meadow" or "arena.monument" or "arena.desert-sci-fi" => Kind.Meteor,
                "arena.grib" => Kind.Ray | Kind.Meteor,
                _ => Kind.None
            };
            if (allowed == Kind.None || camera == null) return null;
            var atlas = Resources.Load<Texture2D>("Visuals/Arenas/Ambience/flybys");
            if (atlas == null) return null;

            var root = new GameObject("Arena Flybys");
            root.transform.SetParent(parent, false);
            var flybys = root.AddComponent<ArenaFlybys>();
            flybys.Initialize(camera, playerPosition, allowed, atlas);
            return flybys;
        }

        private void Initialize(Camera camera, Func<Vector2> playerPosition, Kind allowed, Texture2D atlas)
        {
            _camera = camera;
            _playerPosition = playerPosition;
            _allowed = allowed;
            _remaining = Range(14f, 24f);
            if ((allowed & (Kind.Birds | Kind.Ray)) != 0) _creaturePath = new CreatureFlightPath();

            for (int i = 0; i < _frames.Length; i++)
            {
                var rect = new Rect(i % 4 * 64, (2 - i / 4) * 32, 64, 32);
                _frames[i] = Sprite.Create(atlas, rect, new Vector2(.5f, .5f), 64f, 0, SpriteMeshType.FullRect);
            }
            var count = (allowed & Kind.Birds) != 0 ? _actors.Length : 1;
            for (int i = 0; i < count; i++)
            {
                var actor = new GameObject("Flyby");
                actor.transform.SetParent(transform, false);
                var renderer = actor.AddComponent<SpriteRenderer>();
                renderer.sortingOrder = 12;
                renderer.enabled = false;
                _actors[i] = renderer;
            }
        }

        private void Update()
        {
            if (_active == Kind.None)
            {
                _remaining -= Time.deltaTime;
                if (_remaining <= 0f) Begin();
                return;
            }

            using var marker = PoseMarker.Auto();
            _elapsed += Time.deltaTime;
            if (_elapsed >= _duration)
            {
                for (int i = 0; i < _count; i++) _actors[i].enabled = false;
                _active = Kind.None;
                _remaining = Range(24f, 46f);
                return;
            }
            Pose(_elapsed / _duration);
        }

        private void Begin()
        {
            _active = _allowed;
            if (_allowed == (Kind.Ray | Kind.Meteor))
            {
                bool useMeteor = _previous == Kind.Ray || _previous == Kind.None && Range(0, 1) < .5f;
                _active = useMeteor ? Kind.Meteor : Kind.Ray;
            }
            _previous = _active;
            _elapsed = 0f;
            _direction = Range(0, 1) < .5f ? -1 : 1;
            _count = 1;

            var player = _camera.WorldToViewportPoint(_playerPosition());
            var close = _active != Kind.Meteor && Range(0, 1) < .33f
                && player.x > .12f && player.x < .88f && player.y > .1f && player.y < .68f;
            if (IsCreature)
            {
                BeginCreatureFlight(player, close);
                return;
            }

            _duration = _active == Kind.Meteor ? Range(2.6f, 3.45f) : Range(8f, 10f);
            var y = close ? Mathf.Clamp(player.y + .10f, .23f, .73f) : Range(.62f, .80f);
            var endY = _active == Kind.Meteor ? y - Range(.18f, .27f) : close ? y + .04f : Range(.65f, .86f);
            _arc = _camera.orthographicSize * (close ? -.035f : .08f);
            _size = Mathf.Clamp(_camera.orthographicSize * (close ? .23f : .14f), .44f, 1.55f);
            if (_active == Kind.Meteor) _size *= 1.5f;
            _start = _camera.ViewportToWorldPoint(new Vector3(_direction > 0 ? -.12f : 1.12f, y));
            _end = _camera.ViewportToWorldPoint(new Vector3(_direction > 0 ? 1.12f : -.12f, endY));
            var angle = Mathf.Atan2(_end.y - _start.y, Mathf.Abs(_end.x - _start.x)) * Mathf.Rad2Deg * _direction;
            _rotation = Quaternion.Euler(0f, 0f, angle);

            var actor = _actors[0];
            actor.sortingOrder = 12;
            actor.flipX = _direction < 0;
            actor.transform.localScale = Vector3.one * _size;
            actor.enabled = true;
            Pose(0f);
        }

        private void BeginCreatureFlight(Vector2 player, bool close)
        {
            bool ray = _active == Kind.Ray;
            var focus = close
                ? new Vector2(Mathf.Clamp(player.x, .17f, .83f), Mathf.Clamp(player.y + .07f, .24f, .74f))
                : new Vector2(Range(.30f, .70f), Range(.37f, .70f));
            _duration = _creaturePath.Generate(_camera, _random, focus, ray, _direction);
            _size = .5f * Mathf.Clamp(_camera.orthographicSize * (ray ? .34f : .27f), .85f, ray ? 2.65f : 2.10f);
            _count = ray ? 1 : _random.Next(1, _actors.Length + 1);
            _flockSide = _random.Next(2) == 0 ? 1 : -1;
            _wingCycleSeconds = ray ? Range(5.2f, 6.4f) : Range(3.5f, 4.5f);
            _wingLift = ray ? _camera.orthographicSize * .20f : _size * .66f;

            for (int i = 0; i < _count; i++)
            {
                var actor = _actors[i];
                // Above arena art and below the combatants and projectile cues.
                actor.sortingOrder = 19;
                actor.flipX = _direction < 0;
                actor.transform.localScale = Vector3.one * (_size * (1f - i * .09f));
                actor.color = Color.white;
                actor.enabled = true;
            }
            Pose(0f);
        }

        private void Pose(float t)
        {
            if (IsCreature)
            {
                PoseCreatureFlight(t);
                return;
            }

            float travel = t;
            if (_active == Kind.Drone)
                travel += .105f * Mathf.Sin(t * (2f * Mathf.PI));
            var position = Vector2.Lerp(_start, _end, travel);
            if (_active != Kind.Meteor) position.y += _arc * Mathf.Sin(t * Mathf.PI);
            float opacity = Mathf.Min(Mathf.Clamp01(t * 12f), Mathf.Clamp01((1f - t) * 10f));
            var color = new Color(1f, 1f, 1f, opacity * (_active == Kind.Meteor ? .74f : .80f));
            var actor = _actors[0];
            int frame = _active == Kind.Drone ? 8 + (int)(_elapsed * 3f) % 2 : 10;
            if (actor.sprite != _frames[frame]) actor.sprite = _frames[frame];
            actor.transform.SetPositionAndRotation(position, _rotation);
            actor.color = color;
        }

        private void PoseCreatureFlight(float time)
        {
            var position = _creaturePath.Sample(time, out var tangent);
            var bearing = Mathf.Atan2(tangent.y, Mathf.Abs(tangent.x)) * Mathf.Rad2Deg;
            bool ray = _active == Kind.Ray;
            for (int i = 0; i < _count; i++)
            {
                var actor = _actors[i];
                float pitch = bearing;
                int frame = WingPose(i, ray, out var altitude, ref pitch);
                if (actor.sprite != _frames[frame]) actor.sprite = _frames[frame];
                float side = i == 0 ? 0f : (i == 1 ? 1f : -1f) * _flockSide;
                var offset = new Vector2(-_direction * _size * .87f * i, altitude + side * _size * .56f);
                var bank = Quaternion.Euler(0f, 0f, _direction * Mathf.Clamp(pitch, -28f, 28f));
                actor.transform.SetPositionAndRotation(position + offset, bank);
            }
        }

        private int WingPose(int index, bool ray, out float altitude, ref float pitch)
        {
            float cycle = Mathf.Repeat(_elapsed / _wingCycleSeconds + index * .07f, 1f);
            float flapShare = ray ? .36f : BirdFlapShare;
            bool flapping = cycle < flapShare;
            float phase = flapping ? cycle / flapShare : (cycle - flapShare) / (1f - flapShare);
            float lift = Mathf.SmoothStep(0f, 1f, phase);
            altitude = _wingLift * (flapping ? lift : 1f - lift);
            pitch += Mathf.Sin(phase * Mathf.PI) * (flapping ? (ray ? 12f : 17f) : -8f);
            int firstFrame = ray ? 4 : 0;
            if (!flapping) return firstFrame + 1;

            // The ray builds lift with two broad strokes while birds beat three times.
            float beat = Mathf.Sin(phase * (ray ? 4f : 6f) * Mathf.PI);
            return firstFrame + (beat > .40f ? 0 : beat < -.40f ? 2 : 1);
        }

        private float Range(float min, float max) => min + (max - min) * (float)_random.NextDouble();

        private void OnDestroy()
        {
            foreach (var frame in _frames)
                if (frame != null) Destroy(frame);
        }
    }
}
