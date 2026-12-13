using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Battle.Visuals
{
    public sealed class BackdropAmbientMotion : MonoBehaviour
    {
        private const string Root = "Visuals/Arenas/Ambience/";
        [Serializable] private sealed class Catalog { public Tile[] rects; public Plan[] plans; }
        [Serializable] private sealed class Tile { public int x, y, width, height; }
        [Serializable] private sealed class Plan { public string arena; public float clouds; public float[] heights; public Detail[] layers; }
        [Serializable] private sealed class Detail
        {
            public string motion;
            public int patch, sprite;
            public Vector2 center, size, anchor, travel;
            public float period, eclipse, phase, opacity, depth, orbitTilt;
        }

        private enum Motion { Orbit, Bob, Light, Island, Lift, Tow, Surface, Shot }
        private struct Layer
        {
            public SpriteRenderer Renderer;
            public Motion Mode;
            public Vector2 Center, Anchor, Travel;
            public Vector3 Scale;
            public float Omega, Eclipse, Phase, Depth, Height, OrbitTilt;
            public Color Color;
        }

        private static Catalog _catalog;
        private readonly List<Sprite> _ownedSprites = new();
        private Layer[] _layers;
        private float _elapsed;

        public static void Attach(SpriteRenderer backdrop, string arenaId)
        {
            if (_catalog == null)
            {
                var data = Resources.Load<TextAsset>(Root + "catalog");
                if (data == null) return;
                _catalog = JsonUtility.FromJson<Catalog>(data.text);
            }
            var plan = Array.Find(_catalog.plans, item => item.arena == arenaId);
            if (plan == null) return;
            if (plan.clouds > 0f)
                backdrop.gameObject.AddComponent<BackdropCloudDrift>().Initialize(backdrop, plan.clouds, plan.heights);
            if (plan.layers.Length > 0)
                backdrop.gameObject.AddComponent<BackdropAmbientMotion>().Build(backdrop, plan);
        }

        private void Build(SpriteRenderer backdrop, Plan plan)
        {
            var sheet = Resources.Load<Texture2D>(Root + "details");
            var sky = backdrop.sprite.bounds;
            var size = (Vector2)sky.size;
            var sprites = new Sprite[_catalog.rects.Length];
            var moving = new List<Layer>(plan.layers.Length);
            for (int i = 0; i < plan.layers.Length; i++)
            {
                var detail = plan.layers[i];
                var center = (Vector2)sky.min + Vector2.Scale(size, detail.center);
                if (detail.patch >= 0)
                    MakeSprite(detail.patch, center, detail.size, 1);
                var renderer = MakeSprite(detail.sprite, center, detail.size, detail.motion == "cover" ? 3 : 2);
                renderer.color *= new Color(1, 1, 1, detail.opacity);
                if (detail.motion == "still" || detail.motion == "cover") continue;
                var mode = detail.motion switch
                {
                    "orbit" => Motion.Orbit, "bob" => Motion.Bob, "light" => Motion.Light,
                    "island" => Motion.Island, "lift" => Motion.Lift, "tow" => Motion.Tow,
                    "surface" => Motion.Surface, "shot" => Motion.Shot,
                    _ => throw new ArgumentOutOfRangeException(nameof(detail.motion), detail.motion, "Unknown backdrop motion")
                };
                if (mode == Motion.Light)
                    renderer.color = plan.arena == "arena.quarry-miner"
                        ? new Color(1f, .66f, .27f) : new Color(.72f, .94f, 1f);
                if (mode == Motion.Shot)
                {
                    var direction = Vector2.Scale(size, detail.travel);
                    renderer.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                }
                moving.Add(new Layer
                {
                    Renderer = renderer, Mode = mode, Center = center, Color = renderer.color,
                    Anchor = (Vector2)sky.min + Vector2.Scale(size, detail.anchor),
                    Travel = Vector2.Scale(size, detail.travel), Eclipse = detail.eclipse * size.x,
                    Scale = renderer.transform.localScale, Depth = detail.depth, Height = size.y * detail.size.y,
                    OrbitTilt = detail.orbitTilt,
                    Omega = 2f * Mathf.PI / detail.period, Phase = mode == Motion.Light ? i * 2.1f : detail.phase * Mathf.PI * 2f
                });
            }
            _layers = moving.ToArray();
            Pose(0);

            SpriteRenderer MakeSprite(int index, Vector2 position, Vector2 normalizedSize, int order)
            {
                if (sprites[index] == null)
                {
                    var tile = _catalog.rects[index];
                    sprites[index] = Sprite.Create(sheet, new Rect(tile.x, tile.y, tile.width, tile.height), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect);
                    _ownedSprites.Add(sprites[index]);
                }
                var renderer = new GameObject(order == 1 ? "Restored Sky" : "Moving Detail").AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(transform, false);
                renderer.transform.localPosition = position;
                renderer.sprite = sprites[index];
                var extent = Vector2.Scale(size, normalizedSize);
                renderer.transform.localScale = new Vector3(extent.x / renderer.sprite.bounds.size.x, extent.y / renderer.sprite.bounds.size.y, 1f);
                renderer.sortingOrder = backdrop.sortingOrder + order;
                renderer.color = backdrop.color;
                return renderer;
            }
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            Pose(_elapsed);
        }

        private void Pose(float seconds)
        {
            foreach (var layer in _layers)
            {
                var angle = seconds * layer.Omega + layer.Phase;
                var sine = Mathf.Sin(angle);
                var color = layer.Color;
                switch (layer.Mode)
                {
                    case Motion.Orbit:
                        // Rotate in the orbital plane before projecting it into the painted sky.
                        var tilt = layer.OrbitTilt > 0f ? layer.OrbitTilt : .36f;
                        var delta = layer.Center - layer.Anchor;
                        var cosine = Mathf.Cos(angle);
                        var offset = new Vector2(delta.x * cosine - delta.y / tilt * sine,
                            delta.x * tilt * sine + delta.y * cosine);
                        layer.Renderer.transform.localPosition = layer.Anchor + offset;
                        if (layer.OrbitTilt <= 0f)
                        {
                            if (offset.y >= 0f)
                                color.a *= Mathf.InverseLerp(layer.Eclipse * .92f, layer.Eclipse * 1.08f, offset.magnitude);
                            color.a *= Mathf.InverseLerp(-layer.Eclipse * .32f, 0f, offset.y);
                        }
                        else if (offset.y < 0f)
                        {
                            // The far half passes behind the painted giant. Outside the disc
                            // the moon stays visible through haze as it returns to the start.
                            color.a *= Mathf.InverseLerp(layer.Eclipse * .94f, layer.Eclipse * 1.08f, offset.magnitude);
                            color.a *= Mathf.Lerp(.58f, 1f, Mathf.InverseLerp(-layer.Eclipse, 0f, offset.y));
                        }
                        layer.Renderer.color = color;
                        break;
                    case Motion.Bob:
                    case Motion.Lift:
                        layer.Renderer.transform.localPosition = layer.Center + layer.Travel * sine;
                        break;
                    case Motion.Island:
                        var drift = new Vector2(Mathf.Sin(angle) * layer.Travel.x,
                            (Mathf.Sin(angle + .65f) - Mathf.Sin(.65f)) * layer.Travel.y);
                        layer.Renderer.transform.localPosition = layer.Center + drift;
                        layer.Renderer.transform.localScale = layer.Scale * (1f + layer.Depth * sine);
                        break;
                    case Motion.Tow:
                        var progress = Mathf.Repeat(angle / (2f * Mathf.PI), 1f);
                        layer.Renderer.transform.localPosition = layer.Anchor + new Vector2(
                            progress * layer.Travel.x, layer.Travel.y * sine);
                        break;
                    case Motion.Shot:
                        var flight = Mathf.Repeat(angle / (2f * Mathf.PI), 1f) / .34f;
                        layer.Renderer.enabled = flight < 1f;
                        layer.Renderer.transform.localPosition = layer.Center + layer.Travel * flight;
                        color.a *= 1f - Mathf.SmoothStep(0f, 1f, flight);
                        layer.Renderer.color = color;
                        break;
                    case Motion.Surface:
                        var rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((sine + .45f) / 1.3f));
                        layer.Renderer.enabled = rise > .02f;
                        layer.Renderer.transform.localScale = new Vector3(layer.Scale.x * (.7f + .3f * rise), layer.Scale.y * rise, 1f);
                        layer.Renderer.transform.localPosition = layer.Center - Vector2.up * (layer.Height * .5f * (1f - rise));
                        color.a *= Mathf.Clamp01(rise * 3f);
                        layer.Renderer.color = color;
                        break;
                    case Motion.Light:
                        color.a *= .38f + .32f * sine;
                        layer.Renderer.color = color;
                        layer.Renderer.transform.localRotation = Quaternion.Euler(0, 0, 22f * sine);
                        break;
                }
            }
        }

        private void OnDestroy()
        {
            foreach (var sprite in _ownedSprites) Destroy(sprite);
        }
    }
}
