using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    // Anchors are normalized within the original inventory texture, including transparent margins.
    [Serializable]
    public struct GripAnchors
    {
        public string id;
        public Vector2 near;
        public Vector2 far;
        public Vector2 oneHanded;
        public float groundInset;
        public float visibleSpan;
        public float nearSize;
        public float farSize;
        public float nearAngle;
        public float farAngle;
        public bool farPalm;
        public float magnetSplit;
        public Vector2 statusLight;
        public Vector2[] chargeLights;
        public float chargeLightWidth;

        [Serializable] private sealed class Catalog { public GripAnchors[] items; }
        private static Dictionary<string, GripAnchors> anchors;

        // A split launcher still uses the grips and muzzle measured on its assembled canvas.
        public static Bounds WeaponCanvas(Sprite sprite) => new Bounds(Vector3.zero,
            new Vector3(sprite.texture.width, sprite.texture.height, 0f) / sprite.pixelsPerUnit);

        public static Vector2 OneHanded(string sprite, bool flipped)
        {
            var anchor = For(sprite, flipped).oneHanded;
            return anchor == Vector2.zero ? new Vector2(flipped ? .76f : .24f, .34f) : anchor;
        }

        public static GripAnchors For(string sprite, bool flipped)
        {
            if (anchors == null)
            {
                anchors = new Dictionary<string, GripAnchors>(StringComparer.Ordinal);
                var data = Resources.Load<TextAsset>(RoundFighterRig.Art + "grips");
                foreach (var item in JsonUtility.FromJson<Catalog>(data.text).items)
                    anchors.Add(item.id, item);
            }

            return anchors.TryGetValue(flipped ? sprite + ":left" : sprite, out var pair) ? pair :
                new GripAnchors { near = new Vector2(.23f,.49f), far = new Vector2(.75f,.16f) };
        }
    }
}
