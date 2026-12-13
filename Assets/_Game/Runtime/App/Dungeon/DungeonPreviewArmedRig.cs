using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.App.Dungeon
{
    internal abstract class DungeonPreviewArmedRig
    {
        [Serializable] private sealed class Definition
        {
            public Part[] parts;
            public float bladeHeading;
            public ArmDefinition near;
        }

        [Serializable] private sealed class Part
        {
            public string name;
            public int x, y, width, height;
            public Vector2 pivot;
            public Vector2[] outline;
        }

        [Serializable] private sealed class ArmDefinition
        {
            public Vector2 shoulder, elbow, wrist, hold;
        }

        private sealed class Arm
        {
            private readonly Transform _upper, _forearm, _hand;
            private readonly Vector2 _shoulder, _upperBone, _lowerBone, _wristToGrip;
            private readonly float _upperRest, _lowerRest;

            public Arm(ArmDefinition bind, Dictionary<string, SpriteRenderer> parts, string side)
            {
                _upper = parts[side + "Upper"].transform;
                _forearm = parts[side + "Forearm"].transform;
                _hand = parts[side + "Hand"].transform;
                _shoulder = ToLocalPixels(bind.shoulder);
                var elbow = ToLocalPixels(bind.elbow);
                var wrist = ToLocalPixels(bind.wrist);
                _upperBone = elbow - _shoulder;
                _lowerBone = wrist - elbow;
                _wristToGrip = ToLocalPixels(bind.hold) - wrist;
                _upperRest = Heading(_upperBone);
                _lowerRest = Heading(_lowerBone);
            }

            public Vector2 Grip(float upperHeading, float lowerHeading, float wristFlex, float pixelsPerUnit, bool poseArm)
            {
                var upperRotation = upperHeading - _upperRest;
                var lowerRotation = lowerHeading - _lowerRest;
                var handRotation = lowerRotation + wristFlex;
                var elbow = _shoulder + Rotate(_upperBone, upperRotation);
                var wrist = elbow + Rotate(_lowerBone, lowerRotation);
                var grip = wrist + Rotate(_wristToGrip, handRotation);
                if (poseArm)
                {
                    Place(_upper, _shoulder, upperRotation, pixelsPerUnit);
                    Place(_forearm, elbow, lowerRotation, pixelsPerUnit);
                    Place(_hand, grip, handRotation, pixelsPerUnit);
                }
                return grip;
            }
        }

        private static readonly string[] LayerOrder =
            { "Body", "NearUpper", "NearForearm", "Weapon", "NearHand" };
        private readonly Dictionary<string, SpriteRenderer> _parts = new();
        private readonly Arm _near;
        protected readonly float PixelsPerUnit;
        protected readonly float BladeHeading;

        public SpriteRenderer Weapon { get; }
        public Vector2[] WeaponOutline { get; }

        protected DungeonPreviewArmedRig(Transform artwork, string resourceStem, float pixelsPerUnit,
            Sprite gun = null, Vector2[] gunOutline = null)
        {
            PixelsPerUnit = pixelsPerUnit;
            var file = Resources.Load<TextAsset>(resourceStem);
            var atlas = Resources.Load<Texture2D>(resourceStem);
            if (file == null || atlas == null)
                throw new InvalidOperationException("Missing dungeon arm rig: " + resourceStem);
            var data = JsonUtility.FromJson<Definition>(file.text);
            foreach (var part in data.parts)
            {
                var isGun = gun != null && part.name == "Weapon";
                var sprite = gun;
                if (!isGun)
                {
                    var rect = new Rect(part.x, atlas.height - part.y - part.height, part.width, part.height);
                    sprite = Sprite.Create(atlas, rect, part.pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
                    sprite.name = atlas.name + "_" + part.name;
                }
                var renderer = new GameObject(isGun ? "Blaster" : part.name).AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(artwork, false);
                renderer.sprite = sprite;
                _parts.Add(part.name, renderer);
                if (part.name == "Weapon")
                {
                    Weapon = renderer;
                    WeaponOutline = isGun ? gunOutline : Array.ConvertAll(part.outline,
                        point => (Vector2.Scale(point, sprite.rect.size) - sprite.pivot) / pixelsPerUnit);
                }
            }
            BladeHeading = data.bladeHeading;
            _near = new Arm(data.near, _parts, "Near");
        }

        public abstract void Sample(float time);

        protected Vector2 Grip(float upper, float lower, float wrist, bool poseArm) =>
            _near.Grip(upper, lower, wrist, PixelsPerUnit, poseArm);

        public virtual void SetOrder(int order)
        {
            for (var i = 0; i < LayerOrder.Length; i++)
                _parts[LayerOrder[i]].sortingOrder = order + i;
        }

        public void Tint(Color color)
        {
            foreach (var renderer in _parts.Values)
                renderer.color = color;
        }

        public void Dispose()
        {
            foreach (var renderer in _parts.Values)
                Object.Destroy(renderer.sprite);
        }

        private static Vector2 ToLocalPixels(Vector2 image) => new(image.x - 370f, 481f - image.y);
        private static float Heading(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        protected static Vector2 Rotate(Vector2 offset, float angle)
        {
            var radians = angle * Mathf.Deg2Rad;
            var sine = Mathf.Sin(radians);
            var cosine = Mathf.Cos(radians);
            return new Vector2(offset.x * cosine - offset.y * sine, offset.x * sine + offset.y * cosine);
        }

        protected static void Place(Transform part, Vector2 pixels, float angle, float pixelsPerUnit)
        {
            part.localPosition = pixels / pixelsPerUnit;
            part.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
