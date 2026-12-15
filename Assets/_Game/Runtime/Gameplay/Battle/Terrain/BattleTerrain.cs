using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Battle.Terrain
{
    /// <summary>
    /// Owns the arena-wide solidity grid and all mutable destructible sprite
    /// surfaces. Every crater is applied to the shared grid and to each visual
    /// surface it intersects, so separate high-detail sprites behave as one
    /// continuous battlefield.
    /// </summary>
    public sealed class BattleTerrain
    {
        private const byte SolidAlphaThreshold = 96;
        private const float ProceduralCellsPerUnit = 32f;
        private const float SpriteCollisionCellsPerUnit = 56f;
        private const float VisualCraterEdgePaddingPixels = 2f;
        private const float CraterRevealDelay = .020f;
        private const float MaximumCraterRevealDelay = CraterRevealDelay * 2f;

        private readonly List<DestructibleVisual> _visuals;
        private readonly List<DestructibleVisual> _movingVisuals;
        private readonly List<PlacedTerrainSpriteSurface> _placedSurfaces = new();
        private float _craterUploadDue;
        private float _craterUploadLimit;

        private BattleTerrain(TerrainGrid grid, List<DestructibleVisual> visuals = null)
        {
            Grid = grid;
            _visuals = visuals ?? new List<DestructibleVisual>();
            _movingVisuals = new List<DestructibleVisual>();
            for (var i = 0; i < _visuals.Count; i++)
            {
                if (_visuals[i].IsMoving)
                {
                    _movingVisuals.Add(_visuals[i]);
                }
            }
        }

        public TerrainGrid Grid { get; }
        public bool HasDestructibleVisual => _visuals.Count > 0;

        public bool TryFindVisibleSoleSurface(float worldX, float startY, float maxDrop, out float surfaceY)
        {
            if (!Grid.TryFindSurfaceBelow(worldX, startY, maxDrop, out surfaceY)) return false;

            // The collision cell can extend beyond the painted edge of a slope.
            // Refine only around that contact, never to a lower platform or across a gap.
            float collisionY = surfaceY;
            float paintedY = float.NegativeInfinity;
            foreach (var visual in _visuals)
            {
                if (visual.TryFindPaintedEdge(worldX, collisionY, maxDrop * .23f, out float edge))
                    paintedY = Mathf.Max(paintedY, edge);
            }
            if (!float.IsNegativeInfinity(paintedY)) surfaceY = paintedY;
            return true;
        }

        public static BattleTerrain CreateProcedural(Rect worldBounds)
        {
            var cellSize = Vector2.one / ProceduralCellsPerUnit;
            return new BattleTerrain(CreateGrid(worldBounds, cellSize));
        }

        public static BattleTerrain CreateFromSprite(SpriteRenderer renderer, Sprite sourceSprite, Rect worldBounds)
        {
            if (renderer == null || sourceSprite == null)
            {
                return null;
            }

            renderer.sprite = sourceSprite;
            return CreateFromSprites(new[] { renderer }, worldBounds);
        }

        public static BattleTerrain CreateFromSprites(IReadOnlyList<SpriteRenderer> renderers, Rect worldBounds)
        {
            if (renderers == null || renderers.Count == 0)
            {
                return null;
            }

            var surfaces = new BattleTerrainSpriteSurface[renderers.Count];
            for (var i = 0; i < renderers.Count; i++)
            {
                surfaces[i] = new BattleTerrainSpriteSurface(renderers[i], null);
            }

            return CreateFromSpriteSurfaces(surfaces, worldBounds);
        }

        public static BattleTerrain CreateFromSpriteSurfaces(
            IReadOnlyList<BattleTerrainSpriteSurface> surfaces,
            Rect worldBounds)
        {
            if (surfaces == null || surfaces.Count == 0)
            {
                return null;
            }

            var grid = CreateGrid(worldBounds, Vector2.one / SpriteCollisionCellsPerUnit);
            var visuals = new List<DestructibleVisual>(surfaces.Count);
            for (var i = 0; i < surfaces.Count; i++)
            {
                var visual = CreateVisual(surfaces[i]);
                if (visual == null)
                {
                    continue;
                }

                RasterizeIntoGrid(visual, grid);
                visuals.Add(visual);
            }

            if (visuals.Count == 0)
            {
                return null;
            }

            return new BattleTerrain(grid, visuals);
        }

        public bool ApplyCrater(Vector2 worldCenter, float worldRadius)
        {
            return ApplyCraterAndGetDestroyedCellCount(worldCenter, worldRadius) > 0;
        }

        /// <summary>Leaves the previous GPU texture visible briefly under the initial flash.</summary>
        internal void DelayCraterRevealForFlash()
        {
            // Consecutive impacts share a texture upload, but cannot postpone it indefinitely.
            if (_craterUploadLimit == 0f) _craterUploadLimit = Time.time + MaximumCraterRevealDelay;
            _craterUploadDue = Mathf.Min(Time.time + CraterRevealDelay, _craterUploadLimit);
        }

        /// <summary>Uploads the terrain texture changes that are ready to appear this frame.</summary>
        public void FlushTextureUploads()
        {
            if (Time.time < _craterUploadDue) return;
            _craterUploadDue = 0f;
            _craterUploadLimit = 0f;
            for (var i = 0; i < _visuals.Count; i++)
            {
                _visuals[i].FlushUpload();
            }

            foreach (var surface in _placedSurfaces)
            {
                surface.FlushUpload();
            }
        }

        public int ApplyCraterAndGetDestroyedCellCount(
            Vector2 worldCenter,
            float worldRadius,
            TerrainMaterial maximumMaterial = TerrainMaterial.Titanium)
        {
            if (!Grid.CarveCircle(worldCenter, worldRadius, maximumMaterial, out var dirtyCells, out var destroyedCellCount))
            {
                return 0;
            }

            for (var i = 0; i < _visuals.Count; i++)
            {
                _visuals[i].ApplyCrater(worldCenter, worldRadius);
            }
            if (maximumMaterial >= TerrainMaterial.Titanium)
                foreach (var surface in _placedSurfaces) surface.ApplyCrater(worldCenter, worldRadius);

            // A crater may cross overlapping cluster sprites. Re-rasterizing
            // the surviving pixels preserves union semantics: a cell remains
            // solid while at least one surface still owns solid mask data.
            // Only cells inside the crater's own dirty rect could have
            // changed, so re-scanning is scoped to that rect instead of each
            // visual's full sprite (which is what made drill/lava freeze the
            // game: one small crater used to re-rasterize every destructible
            // surface in the arena, pixel by pixel).
            for (var i = 0; i < _visuals.Count; i++)
            {
                if (_visuals[i].HasExactMask)
                {
                    RasterizeIntoGrid(_visuals[i], Grid, dirtyCells);
                }
            }

            return destroyedCellCount;
        }

        /// <summary>
        /// Rebuilds the shared collision grid after a sprite-backed surface has
        /// moved. Runtime textures already contain any craters, so rebuilding
        /// from the surviving pixels preserves destruction while removing the
        /// old position from collision queries.
        /// </summary>
        public void RefreshMovingSpriteSurfaces()
        {
            if (_movingVisuals.Count > 0)
            {
                var hasDirtyBounds = false;
                var dirtyWorldBounds = default(Rect);
                for (var i = 0; i < _movingVisuals.Count; i++)
                {
                    var visual = _movingVisuals[i];
                    var previousBounds = visual.WorldBounds;
                    visual.RefreshWorldTransform();
                    var currentBounds = visual.WorldBounds;
                    var bounds = Encapsulate(previousBounds, currentBounds);
                    dirtyWorldBounds = hasDirtyBounds
                        ? Encapsulate(dirtyWorldBounds, bounds)
                        : bounds;
                    hasDirtyBounds = true;
                }

                if (!hasDirtyBounds)
                {
                    return;
                }

                var dirtyCells = WorldBoundsToCellRegion(dirtyWorldBounds);
                Grid.ClearSolidCells(dirtyCells);
                for (var i = 0; i < _visuals.Count; i++)
                {
                    if (Intersects(_visuals[i].WorldBounds, dirtyWorldBounds))
                    {
                        RasterizeIntoGrid(_visuals[i], Grid, dirtyCells);
                    }
                }
                foreach (var surface in _placedSurfaces) surface.Rasterize(Grid, dirtyCells);

                return;
            }

            Grid.ClearSolidCells();
            for (var i = 0; i < _visuals.Count; i++)
            {
                _visuals[i].RefreshWorldTransform();
                RasterizeIntoGrid(_visuals[i], Grid);
            }
            foreach (var surface in _placedSurfaces)
                surface.Rasterize(Grid, new RectInt(0, 0, Grid.Width, Grid.Height));
        }

        public void AddPlacedSurface(PlacedTerrainSpriteSurface surface)
        {
            _placedSurfaces.Add(surface);
            surface.Rasterize(Grid, new RectInt(0, 0, Grid.Width, Grid.Height));
        }

        public void StampSolidRect(Vector2 worldCenter, Vector2 worldSize)
        {
            StampSolidRect(worldCenter, worldSize, TerrainMaterial.Soil);
        }

        public void StampSolidRect(Vector2 worldCenter, Vector2 worldSize, TerrainMaterial material)
        {
            Grid.StampRect(worldCenter, worldSize, true, material, out _);
        }

        public void Dispose()
        {
            foreach (var surface in _placedSurfaces) surface.Dispose();
            _placedSurfaces.Clear();
            for (var i = 0; i < _visuals.Count; i++)
            {
                _visuals[i].Dispose();
            }

            _visuals.Clear();
        }

        private static TerrainGrid CreateGrid(Rect worldBounds, Vector2 cellSize)
        {
            var width = Mathf.Max(1, Mathf.CeilToInt(worldBounds.width / cellSize.x));
            var height = Mathf.Max(1, Mathf.CeilToInt(worldBounds.height / cellSize.y));
            return new TerrainGrid(worldBounds.min, cellSize, width, height);
        }

        private static DestructibleVisual CreateVisual(BattleTerrainSpriteSurface surface)
        {
            var renderer = surface.Renderer;
            var sourceSprite = renderer != null ? renderer.sprite : null;
            if (sourceSprite == null || sourceSprite.texture == null)
            {
                return null;
            }

            Color32[] sourcePixels;
            try
            {
                sourcePixels = sourceSprite.texture.GetPixels32();
            }
            catch (UnityException)
            {
                return null;
            }

            var sourceTexture = sourceSprite.texture;
            byte[] maskPixels = null;
            if (surface.HasCollisionMask)
            {
                if (surface.CollisionMask.width != sourceTexture.width
                    || surface.CollisionMask.height != sourceTexture.height)
                {
                    return null;
                }

                try
                {
                    var sourceMaskPixels = surface.CollisionMask.GetPixels32();
                    maskPixels = new byte[sourceMaskPixels.Length];
                    for (var i = 0; i < sourceMaskPixels.Length; i++)
                    {
                        maskPixels[i] = sourceMaskPixels[i].r;
                    }
                }
                catch (UnityException)
                {
                    return null;
                }

            }

            var runtimeTexture = new Texture2D(sourceTexture.width, sourceTexture.height, TextureFormat.RGBA32, false)
            {
                filterMode = sourceTexture.filterMode,
                wrapMode = TextureWrapMode.Clamp
            };
            runtimeTexture.SetPixels32(sourcePixels);
            runtimeTexture.Apply(false, false);

            var runtimeSprite = Sprite.Create(
                runtimeTexture,
                sourceSprite.rect,
                new Vector2(sourceSprite.pivot.x / sourceSprite.rect.width, sourceSprite.pivot.y / sourceSprite.rect.height),
                sourceSprite.pixelsPerUnit,
                0,
                SpriteMeshType.FullRect);
            renderer.sprite = runtimeSprite;

            var scale = renderer.transform.lossyScale;
            var pixelWorldSize = new Vector2(
                Mathf.Abs(scale.x) / sourceSprite.pixelsPerUnit,
                Mathf.Abs(scale.y) / sourceSprite.pixelsPerUnit);
            var pixelWidth = Mathf.RoundToInt(sourceSprite.rect.width);
            var pixelHeight = Mathf.RoundToInt(sourceSprite.rect.height);
            var worldMin = (Vector2)renderer.transform.position - Vector2.Scale(sourceSprite.pivot, pixelWorldSize);
            var worldSize = new Vector2(pixelWidth * pixelWorldSize.x, pixelHeight * pixelWorldSize.y);

            return new DestructibleVisual(
                runtimeTexture,
                runtimeSprite,
                renderer,
                runtimeTexture.GetPixels32(),
                maskPixels,
                Mathf.RoundToInt(sourceSprite.rect.x),
                Mathf.RoundToInt(sourceSprite.rect.y),
                pixelWidth,
                pixelHeight,
                worldMin,
                worldSize,
                surface.IsMoving);
        }

        private RectInt WorldBoundsToCellRegion(Rect worldBounds)
        {
            var min = Grid.WorldToCell(worldBounds.min);
            var max = Grid.WorldToCell(worldBounds.max - Grid.CellSize * 0.001f);
            var minX = Mathf.Clamp(min.x, 0, Grid.Width - 1);
            var maxX = Mathf.Clamp(max.x, 0, Grid.Width - 1);
            var minY = Mathf.Clamp(min.y, 0, Grid.Height - 1);
            var maxY = Mathf.Clamp(max.y, 0, Grid.Height - 1);
            return new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }

        private static Rect Encapsulate(Rect first, Rect second)
        {
            var min = Vector2.Min(first.min, second.min);
            var max = Vector2.Max(first.max, second.max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static bool Intersects(Rect first, Rect second)
        {
            return first.xMin < second.xMax
                && first.xMax > second.xMin
                && first.yMin < second.yMax
                && first.yMax > second.yMin;
        }

        private static void RasterizeIntoGrid(DestructibleVisual visual, TerrainGrid grid)
        {
            RasterizeIntoGrid(visual, grid, new RectInt(0, 0, grid.Width, grid.Height));
        }

        private static void RasterizeIntoGrid(DestructibleVisual visual, TerrainGrid grid, RectInt cellRegion)
        {
            if (visual.WorldSize.x <= 0f || visual.WorldSize.y <= 0f)
            {
                return;
            }

            var worldMax = visual.WorldMin + visual.WorldSize;
            var minCell = grid.WorldToCell(visual.WorldMin);
            var maxCell = grid.WorldToCell(worldMax - grid.CellSize * 0.001f);
            var minX = Mathf.Clamp(minCell.x, 0, grid.Width - 1);
            var maxX = Mathf.Clamp(maxCell.x, 0, grid.Width - 1);
            var minY = Mathf.Clamp(minCell.y, 0, grid.Height - 1);
            var maxY = Mathf.Clamp(maxCell.y, 0, grid.Height - 1);

            // Only cells the crater could actually have touched need
            // re-scanning; intersect with the visual's own cell bounds.
            minX = Mathf.Max(minX, cellRegion.xMin);
            maxX = Mathf.Min(maxX, cellRegion.xMax - 1);
            minY = Mathf.Max(minY, cellRegion.yMin);
            maxY = Mathf.Min(maxY, cellRegion.yMax - 1);
            if (minX > maxX || minY > maxY)
            {
                return;
            }

            for (var cellY = minY; cellY <= maxY; cellY++)
            {
                var cellWorldMinY = grid.Origin.y + cellY * grid.CellSize.y;
                var cellWorldMaxY = cellWorldMinY + grid.CellSize.y;
                var minPixelY = Mathf.Clamp(Mathf.FloorToInt((cellWorldMinY - visual.WorldMin.y) / visual.WorldSize.y * visual.PixelHeight), 0, visual.PixelHeight - 1);
                var maxPixelY = Mathf.Clamp(Mathf.CeilToInt((cellWorldMaxY - visual.WorldMin.y) / visual.WorldSize.y * visual.PixelHeight) - 1, minPixelY, visual.PixelHeight - 1);
                for (var cellX = minX; cellX <= maxX; cellX++)
                {
                    var cellWorldMinX = grid.Origin.x + cellX * grid.CellSize.x;
                    var cellWorldMaxX = cellWorldMinX + grid.CellSize.x;
                    var minPixelX = Mathf.Clamp(Mathf.FloorToInt((cellWorldMinX - visual.WorldMin.x) / visual.WorldSize.x * visual.PixelWidth), 0, visual.PixelWidth - 1);
                    var maxPixelX = Mathf.Clamp(Mathf.CeilToInt((cellWorldMaxX - visual.WorldMin.x) / visual.WorldSize.x * visual.PixelWidth) - 1, minPixelX, visual.PixelWidth - 1);
                    var isSolid = visual.HasExactMask
                        ? HasSolidMaskPixel(visual, minPixelX, maxPixelX, minPixelY, maxPixelY)
                        : HasSolidSurfaceAbove(visual, minPixelX, maxPixelX, minPixelY);
                    if (isSolid)
                    {
                        grid.SetSolidCell(cellX, cellY, true);
                    }
                }
            }
        }

        private static bool HasSolidMaskPixel(
            DestructibleVisual visual,
            int minX,
            int maxX,
            int minY,
            int maxY)
        {
            for (var y = minY; y <= maxY; y++)
            {
                var row = (visual.TextureRectY + y) * visual.Texture.width + visual.TextureRectX;
                for (var x = minX; x <= maxX; x++)
                {
                    if (visual.MaskPixels[row + x] >= SolidAlphaThreshold)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool HasSolidSurfaceAbove(DestructibleVisual visual, int minX, int maxX, int minY)
        {
            for (var y = minY; y < visual.PixelHeight; y++)
            {
                var row = (visual.TextureRectY + y) * visual.Texture.width + visual.TextureRectX;
                for (var x = minX; x <= maxX; x++)
                {
                    if (visual.Pixels[row + x].a >= SolidAlphaThreshold)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private sealed class DestructibleVisual
        {
            public DestructibleVisual(
                Texture2D texture,
                Sprite sprite,
                SpriteRenderer renderer,
                Color32[] pixels,
                byte[] maskPixels,
                int textureRectX,
                int textureRectY,
                int pixelWidth,
                int pixelHeight,
                Vector2 worldMin,
                Vector2 worldSize,
                bool isMoving)
            {
                Texture = texture;
                Sprite = sprite;
                Pixels = pixels;
                MaskPixels = maskPixels;
                TextureRectX = textureRectX;
                TextureRectY = textureRectY;
                PixelWidth = pixelWidth;
                PixelHeight = pixelHeight;
                WorldMin = worldMin;
                WorldSize = worldSize;
                Renderer = renderer;
                IsMoving = isMoving;
            }

            public Texture2D Texture { get; }
            public Sprite Sprite { get; }
            public Color32[] Pixels { get; }
            public byte[] MaskPixels { get; }
            public bool HasExactMask => MaskPixels != null;
            public int TextureRectX { get; }
            public int TextureRectY { get; }
            public int PixelWidth { get; }
            public int PixelHeight { get; }
            public Vector2 WorldMin { get; private set; }
            public Vector2 WorldSize { get; private set; }
            public Rect WorldBounds => new Rect(WorldMin, WorldSize);
            public bool IsMoving { get; }
            public SpriteRenderer Renderer { get; }

            public bool TryFindPaintedEdge(float worldX, float top, float depth, out float edge)
            {
                edge = 0f;
                if (worldX < WorldMin.x || worldX >= WorldMin.x + WorldSize.x ||
                    top < WorldMin.y || top - depth > WorldMin.y + WorldSize.y) return false;

                int x = Mathf.Clamp(Mathf.FloorToInt((worldX - WorldMin.x) / WorldSize.x * PixelWidth),
                    0, PixelWidth - 1);
                float pixelHeight = WorldSize.y / PixelHeight;
                int first = Mathf.Min(PixelHeight - 1, Mathf.FloorToInt((top - WorldMin.y) / pixelHeight));
                int last = Mathf.Max(0, Mathf.FloorToInt((top - depth - WorldMin.y) / pixelHeight));
                for (int y = first; y >= last; --y)
                {
                    int index = (TextureRectY + y) * Texture.width + TextureRectX + x;
                    if (Pixels[index].a < SolidAlphaThreshold) continue;
                    edge = Mathf.Min(top, WorldMin.y + (y + 1) * pixelHeight);
                    return true;
                }
                return false;
            }

            public void RefreshWorldTransform()
            {
                if (Renderer == null || Sprite == null)
                {
                    return;
                }

                var scale = Renderer.transform.lossyScale;
                var pixelWorldSize = new Vector2(
                    Mathf.Abs(scale.x) / Sprite.pixelsPerUnit,
                    Mathf.Abs(scale.y) / Sprite.pixelsPerUnit);
                WorldMin = (Vector2)Renderer.transform.position - Vector2.Scale(Sprite.pivot, pixelWorldSize);
                WorldSize = new Vector2(PixelWidth * pixelWorldSize.x, PixelHeight * pixelWorldSize.y);
            }

            public void ApplyCrater(Vector2 worldCenter, float worldRadius)
            {
                if (Texture == null || WorldSize.x <= 0f || WorldSize.y <= 0f)
                {
                    return;
                }

                var centerX = (worldCenter.x - WorldMin.x) / WorldSize.x * PixelWidth;
                var centerY = (worldCenter.y - WorldMin.y) / WorldSize.y * PixelHeight;
                float pixelsPerUnitX = PixelWidth / WorldSize.x;
                float pixelsPerUnitY = PixelHeight / WorldSize.y;
                var radiusX = worldRadius * pixelsPerUnitX + VisualCraterEdgePaddingPixels;
                var radiusY = worldRadius * pixelsPerUnitY + VisualCraterEdgePaddingPixels;
                var rimX = radiusX + CraterRimColor.MaxWidth * pixelsPerUnitX;
                var rimY = radiusY + CraterRimColor.MaxWidth * pixelsPerUnitY;
                var minX = Mathf.Max(Mathf.FloorToInt(centerX - rimX), 0);
                var maxX = Mathf.Min(Mathf.CeilToInt(centerX + rimX), PixelWidth - 1);
                var minY = Mathf.Max(Mathf.FloorToInt(centerY - rimY), 0);
                var maxY = Mathf.Min(Mathf.CeilToInt(centerY + rimY), PixelHeight - 1);
                if (minX > maxX || minY > maxY)
                {
                    return;
                }

                var width = maxX - minX + 1;
                var height = maxY - minY + 1;
                var region = new Color32[width * height];
                bool removed = false;
                float inverseRadiusX = 1f / radiusX;
                float inverseRadiusY = 1f / radiusY;
                float worldRadiusX = radiusX / pixelsPerUnitX;
                float worldRadiusY = radiusY / pixelsPerUnitY;
                float rimLimit = 1f + CraterRimColor.MaxWidth / Mathf.Min(worldRadiusX, worldRadiusY);
                float rimLimitSquared = rimLimit * rimLimit;
                for (var y = 0; y < height; y++)
                {
                    var pixelRow = (TextureRectY + minY + y) * Texture.width + TextureRectX + minX;
                    var normalizedY = (minY + y + 0.5f - centerY) * inverseRadiusY;
                    for (var x = 0; x < width; x++)
                    {
                        var normalizedX = (minX + x + 0.5f - centerX) * inverseRadiusX;
                        var distanceSquared = normalizedX * normalizedX + normalizedY * normalizedY;
                        int index = pixelRow + x;
                        var pixel = Pixels[index];
                        if (distanceSquared <= 1f)
                        {
                            removed |= pixel.a != 0;
                            pixel = default;
                            if (HasExactMask)
                            {
                                removed |= MaskPixels[index] != 0;
                                MaskPixels[index] = 0;
                            }
                        }
                        else if (pixel.a != 0 && distanceSquared < rimLimitSquared)
                        {
                            float inverseDistance = 1f / Mathf.Sqrt(distanceSquared);
                            float offsetX = normalizedX * worldRadiusX;
                            float offsetY = normalizedY * worldRadiusY;
                            float worldDistance = new Vector2(offsetX, offsetY).magnitude;
                            float depth = worldDistance * (1f - inverseDistance);
                            pixel = CraterRimColor.Scorch(pixel, depth, worldRadius, worldCenter.x + offsetX * inverseDistance,
                                worldCenter.y + offsetY * inverseDistance);
                        }

                        region[y * width + x] = pixel;
                    }
                }
                if (!removed) return;
                for (int y = 0; y < height; y++)
                    System.Array.Copy(region, y * width, Pixels,
                        (TextureRectY + minY + y) * Texture.width + TextureRectX + minX, width);

                Texture.SetPixels32(TextureRectX + minX, TextureRectY + minY, width, height, region);
                // Uploading the whole texture per crater stalled the drill rocket, which cuts a crater every
                // few centimetres: the upload is deferred to FlushTextureUploads once per frame, and only the
                // rectangle the craters changed is sent to the GPU.
                _dirtyMinX = Mathf.Min(_dirtyMinX, TextureRectX + minX);
                _dirtyMinY = Mathf.Min(_dirtyMinY, TextureRectY + minY);
                _dirtyMaxX = Mathf.Max(_dirtyMaxX, TextureRectX + maxX);
                _dirtyMaxY = Mathf.Max(_dirtyMaxY, TextureRectY + maxY);
                HasPendingUpload = true;
            }

            public bool HasPendingUpload { get; private set; }

            private int _dirtyMinX = int.MaxValue;
            private int _dirtyMinY = int.MaxValue;
            private int _dirtyMaxX = -1;
            private int _dirtyMaxY = -1;
            private Texture2D _uploadStaging;
            private Color32[] _uploadStagingPixels;

            public void FlushUpload()
            {
                if (!HasPendingUpload || Texture == null)
                {
                    return;
                }

                HasPendingUpload = false;
                var x = _dirtyMinX;
                var y = _dirtyMinY;
                var width = _dirtyMaxX - _dirtyMinX + 1;
                var height = _dirtyMaxY - _dirtyMinY + 1;
                _dirtyMinX = _dirtyMinY = int.MaxValue;
                _dirtyMaxX = _dirtyMaxY = -1;
                if (!TryUploadRegion(x, y, width, height))
                {
                    Texture.Apply(false, false);
                }
            }

            /// <summary>
            /// Sends only the changed rectangle to the GPU: it is written into a small staging texture and copied
            /// into place on the GPU. A large arena texture (tens of megabytes) uploaded whole every frame is what
            /// made the drill rocket stutter on phones. False when the device cannot copy regions or the rectangle
            /// is so large that a whole upload costs about the same.
            /// </summary>
            private bool TryUploadRegion(int x, int y, int width, int height)
            {
                if ((SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.Basic) == 0
                    || width <= 0 || height <= 0
                    || x < 0 || y < 0 || x + width > Texture.width || y + height > Texture.height
                    || (long)width * height * 4 > (long)Texture.width * Texture.height)
                {
                    return false;
                }

                var stagingWidth = Mathf.NextPowerOfTwo(Mathf.Max(32, width));
                var stagingHeight = Mathf.NextPowerOfTwo(Mathf.Max(32, height));
                if (_uploadStaging == null || _uploadStaging.width < stagingWidth || _uploadStaging.height < stagingHeight)
                {
                    if (_uploadStaging != null)
                    {
                        stagingWidth = Mathf.Max(stagingWidth, _uploadStaging.width);
                        stagingHeight = Mathf.Max(stagingHeight, _uploadStaging.height);
                        DestroyRuntimeObject(_uploadStaging);
                    }

                    _uploadStaging = new Texture2D(stagingWidth, stagingHeight, TextureFormat.RGBA32, false)
                    {
                        hideFlags = HideFlags.HideAndDontSave,
                        filterMode = Texture.filterMode,
                        wrapMode = TextureWrapMode.Clamp
                    };
                    _uploadStagingPixels = new Color32[stagingWidth * stagingHeight];
                }

                var stride = _uploadStaging.width;
                for (var row = 0; row < height; row++)
                {
                    System.Array.Copy(Pixels, (y + row) * Texture.width + x, _uploadStagingPixels, row * stride, width);
                }

                _uploadStaging.SetPixels32(_uploadStagingPixels);
                _uploadStaging.Apply(false, false);
                Graphics.CopyTexture(_uploadStaging, 0, 0, 0, 0, width, height, Texture, 0, 0, x, y);
                return true;
            }

            public void Dispose()
            {
                if (Sprite != null)
                {
                    DestroyRuntimeObject(Sprite);
                }

                if (Texture != null)
                {
                    DestroyRuntimeObject(Texture);
                }

                if (_uploadStaging != null)
                {
                    DestroyRuntimeObject(_uploadStaging);
                    _uploadStaging = null;
                }
            }

            private static void DestroyRuntimeObject(Object value)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(value);
                }
                else
                {
                    Object.DestroyImmediate(value);
                }
            }
        }
    }
}
