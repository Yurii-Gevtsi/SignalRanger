using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.App.Dungeon
{
    internal sealed class DungeonLoopingBackground : IDisposable
    {
        private const string ResourcePath = "Visuals/DungeonPreview/VolcanicLoop/";
        private const int TextureWidth = 1672;
        private const int TextureHeight = 941;
        private const int FloorRowFromTop = 663;
        private const float WorldHeight = 11.6f;
        private const float GroundY = -0.04f;
        private const float StartInset = 15.3f;
        private const int MinimumSlots = 3;
        private const int BackdropOrder = -100;
        private static readonly string[] SectionNames =
            { "01_approved_tunnel", "02_lava_channel", "03_basalt_arches" };

        private readonly Transform _root;
        private readonly List<SpriteRenderer> _slots = new();
        private readonly Sprite[] _sections;
        private readonly float _originX;
        private readonly float _stride = WorldHeight * TextureWidth / TextureHeight;
        private int _firstIndex = int.MinValue;
        private int _visibleSlots;

        public DungeonLoopingBackground(Transform parent, float routeStartX)
        {
            _originX = routeStartX - StartInset;
            _sections = new Sprite[SectionNames.Length];
            for (var i = 0; i < _sections.Length; i++)
            {
                var name = SectionNames[i];
                var texture = Resources.Load<Texture2D>(ResourcePath + name);
                if (texture == null || texture.width != TextureWidth || texture.height != TextureHeight)
                    throw new InvalidOperationException("Missing or rescaled volcanic tunnel section: " + name);

                var pivot = new Vector2(0f, (TextureHeight - FloorRowFromTop) / (float)TextureHeight);
                var sprite = Sprite.Create(texture, new Rect(0, 0, TextureWidth, TextureHeight), pivot,
                    TextureHeight / WorldHeight, 0, SpriteMeshType.FullRect);
                sprite.name = name;
                _sections[i] = sprite;
            }
            _root = new GameObject("VolcanicTunnelLoop").transform;
            _root.SetParent(parent, false);
        }

        public void Follow(Camera camera)
        {
            var halfView = camera.orthographicSize * camera.aspect;
            var viewLeft = camera.transform.position.x - halfView;
            var viewRight = camera.transform.position.x + halfView;
            var first = Mathf.FloorToInt((viewLeft - _originX) / _stride);
            var last = Mathf.FloorToInt((viewRight - _originX) / _stride);
            var used = Mathf.Max(MinimumSlots, last - first + 1);
            if (_firstIndex == first && _visibleSlots == used)
                return;

            _firstIndex = first;
            _visibleSlots = used;
            while (_slots.Count < used)
            {
                var slot = new GameObject("BackdropSlot").AddComponent<SpriteRenderer>();
                slot.transform.SetParent(_root, false);
                slot.sortingOrder = BackdropOrder;
                _slots.Add(slot);
            }

            for (var i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                slot.enabled = i < used;
                if (!slot.enabled)
                    continue;

                var index = first + i;
                var section = (index % _sections.Length + _sections.Length) % _sections.Length;
                slot.sprite = _sections[section];
                slot.transform.position = new Vector3(_originX + index * _stride, GroundY);
            }
        }

        public void Dispose()
        {
            foreach (var section in _sections)
                Object.Destroy(section);
            if (_root != null)
                Object.Destroy(_root.gameObject);
        }
    }
}
