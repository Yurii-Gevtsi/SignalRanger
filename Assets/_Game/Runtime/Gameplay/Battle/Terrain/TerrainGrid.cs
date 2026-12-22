using UnityEngine;

namespace Game.Gameplay.Battle.Terrain
{
    /// <summary>
    /// Solidity mask for the whole arena: the single source of truth for
    /// what counts as ground. Pure data + math (no scene objects) so unit
    /// motion and destruction can be edit-mode tested.
    /// </summary>
    public sealed class TerrainGrid
    {
        private readonly bool[] _solid;
        private readonly TerrainMaterial[] _materials;

        public TerrainGrid(Vector2 origin, Vector2 cellSize, int width, int height)
        {
            Origin = origin;
            CellSize = new Vector2(Mathf.Max(0.0001f, cellSize.x), Mathf.Max(0.0001f, cellSize.y));
            Width = Mathf.Max(1, width);
            Height = Mathf.Max(1, height);
            _solid = new bool[Width * Height];
            _materials = new TerrainMaterial[Width * Height];
        }

        /// <summary>World position of the bottom-left corner of cell (0, 0).</summary>
        public Vector2 Origin { get; }
        public Vector2 CellSize { get; }
        public int Width { get; }
        public int Height { get; }

        public float WorldMinX => Origin.x;
        // Non-destructible encounter geometry participates in movement, shots and teleport checks.
        internal System.Func<Vector2, bool> ObjectiveSolid { get; set; }
        public float WorldMinY => Origin.y;
        public float WorldMaxX => Origin.x + Width * CellSize.x;
        public float WorldMaxY => Origin.y + Height * CellSize.y;

        // Small fixed landing decks on uneven raid terrain are ground even
        // for terrain-only probes. They survive craters and mask rebuilds.
        internal System.Collections.Generic.List<Rect> FixedDecks { get; private set; }

        internal void AddFixedDeck(Rect deck)
        {
            FixedDecks ??= new System.Collections.Generic.List<Rect>();
            FixedDecks.Add(deck);
        }

        private bool GroundCell(int x, int y)
        {
            if (_solid[y * Width + x]) return true;
            if (FixedDecks == null) return false;
            var world = CellToWorld(x,y);
            foreach (var deck in FixedDecks)
                if (deck.Contains(world)) return true;
            return false;
        }

        public bool IsSolidCell(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height)
            {
                return false;
            }

            return GroundCell(x, y) || (ObjectiveSolid != null && ObjectiveSolid(CellToWorld(x, y)));
        }

        public void SetSolidCell(int x, int y, bool solid)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height)
            {
                return;
            }

            var index = y * Width + x;
            _solid[index] = solid;
            if (!solid)
            {
                _materials[index] = TerrainMaterial.Soil;
            }
        }

        public void ClearSolidCells()
        {
            System.Array.Clear(_solid, 0, _solid.Length);
            System.Array.Clear(_materials, 0, _materials.Length);
        }

        public void ClearSolidCells(RectInt region)
        {
            var minX = Mathf.Clamp(region.xMin, 0, Width - 1);
            var maxX = Mathf.Clamp(region.xMax - 1, 0, Width - 1);
            var minY = Mathf.Clamp(region.yMin, 0, Height - 1);
            var maxY = Mathf.Clamp(region.yMax - 1, 0, Height - 1);
            if (minX > maxX || minY > maxY)
            {
                return;
            }

            for (var y = minY; y <= maxY; y++)
            {
                var row = y * Width;
                for (var x = minX; x <= maxX; x++)
                {
                    _solid[row + x] = false;
                    _materials[row + x] = TerrainMaterial.Soil;
                }
            }
        }

        public TerrainMaterial GetMaterialCell(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height)
            {
                return TerrainMaterial.Soil;
            }

            return _materials[y * Width + x];
        }

        public TerrainMaterial GetMaterialWorld(Vector2 world)
        {
            var cell = WorldToCell(world);
            return GetMaterialCell(cell.x, cell.y);
        }

        public void SetMaterialCell(int x, int y, TerrainMaterial material)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height)
            {
                return;
            }

            _materials[y * Width + x] = material;
        }

        public bool IsSolidWorld(Vector2 world)
        {
            var cell = WorldToCell(world);
            return IsSolidCell(cell.x, cell.y);
        }

        public Vector2Int WorldToCell(Vector2 world)
        {
            return new Vector2Int(
                Mathf.FloorToInt((world.x - Origin.x) / CellSize.x),
                Mathf.FloorToInt((world.y - Origin.y) / CellSize.y));
        }

        /// <summary>World position of the center of the given cell.</summary>
        public Vector2 CellToWorld(int x, int y)
        {
            return new Vector2(
                Origin.x + (x + 0.5f) * CellSize.x,
                Origin.y + (y + 0.5f) * CellSize.y);
        }

        /// <summary>
        /// Clears all solid cells inside the world-space circle. Returns true
        /// when at least one cell changed; <paramref name="dirtyCells"/> is the
        /// changed cell region (valid only when the method returns true).
        /// </summary>
        public bool CarveCircle(Vector2 worldCenter, float worldRadius, out RectInt dirtyCells)
        {
            return CarveCircle(worldCenter, worldRadius, TerrainMaterial.Titanium, out dirtyCells, out _);
        }

        /// <summary>
        /// Clears all solid cells inside the world-space circle and reports the
        /// exact number of removed grid cells for progression and telemetry.
        /// </summary>
        public bool CarveCircle(Vector2 worldCenter, float worldRadius, out RectInt dirtyCells, out int removedCellCount)
        {
            return CarveCircle(worldCenter, worldRadius, TerrainMaterial.Titanium, out dirtyCells, out removedCellCount);
        }

        public bool CarveCircle(
            Vector2 worldCenter,
            float worldRadius,
            TerrainMaterial maximumMaterial,
            out RectInt dirtyCells,
            out int removedCellCount)
        {
            dirtyCells = default;
            removedCellCount = 0;
            if (worldRadius <= 0f)
            {
                return false;
            }

            var radiusX = worldRadius / CellSize.x;
            var radiusY = worldRadius / CellSize.y;
            var center = new Vector2(
                (worldCenter.x - Origin.x) / CellSize.x,
                (worldCenter.y - Origin.y) / CellSize.y);
            var minX = Mathf.Clamp(Mathf.FloorToInt(center.x - radiusX) - 1, 0, Width - 1);
            var maxX = Mathf.Clamp(Mathf.CeilToInt(center.x + radiusX) + 1, 0, Width - 1);
            var minY = Mathf.Clamp(Mathf.FloorToInt(center.y - radiusY) - 1, 0, Height - 1);
            var maxY = Mathf.Clamp(Mathf.CeilToInt(center.y + radiusY) + 1, 0, Height - 1);
            var changed = false;

            for (var y = minY; y <= maxY; y++)
            {
                var normalizedY = (y + 0.5f - center.y) / radiusY;
                for (var x = minX; x <= maxX; x++)
                {
                    var normalizedX = (x + 0.5f - center.x) / radiusX;
                    if (normalizedX * normalizedX + normalizedY * normalizedY > 1f)
                    {
                        continue;
                    }

                    var index = y * Width + x;
                    if (!_solid[index] || _materials[index] > maximumMaterial)
                    {
                        continue;
                    }

                    _solid[index] = false;
                    _materials[index] = TerrainMaterial.Soil;
                    changed = true;
                    removedCellCount++;
                }
            }

            if (changed)
            {
                dirtyCells = new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
            }

            return changed;
        }

        /// <summary>Marks every cell inside the world-space rectangle as solid (or clears it).</summary>
        public bool StampRect(Vector2 worldCenter, Vector2 worldSize, bool solid, out RectInt dirtyCells)
        {
            return StampRect(worldCenter, worldSize, solid, TerrainMaterial.Soil, out dirtyCells);
        }

        public bool StampRect(
            Vector2 worldCenter,
            Vector2 worldSize,
            bool solid,
            TerrainMaterial material,
            out RectInt dirtyCells)
        {
            dirtyCells = default;
            var halfSize = worldSize * 0.5f;
            var min = WorldToCell(worldCenter - halfSize);
            // The max edge is exclusive: a rect ending exactly on a cell
            // boundary must not claim the next cell.
            var maxX = Mathf.CeilToInt((worldCenter.x + halfSize.x - Origin.x) / CellSize.x) - 1;
            var maxY = Mathf.CeilToInt((worldCenter.y + halfSize.y - Origin.y) / CellSize.y) - 1;
            if (maxX < min.x || maxY < min.y)
            {
                return false;
            }

            var minX = Mathf.Clamp(min.x, 0, Width - 1);
            maxX = Mathf.Clamp(maxX, 0, Width - 1);
            var minY = Mathf.Clamp(min.y, 0, Height - 1);
            maxY = Mathf.Clamp(maxY, 0, Height - 1);
            var changed = false;

            for (var y = minY; y <= maxY; y++)
            {
                for (var x = minX; x <= maxX; x++)
                {
                    var index = y * Width + x;
                    if (_solid[index] == solid && (!solid || _materials[index] == material))
                    {
                        continue;
                    }

                    _solid[index] = solid;
                    _materials[index] = solid ? material : TerrainMaterial.Soil;
                    changed = true;
                }
            }

            if (changed)
            {
                dirtyCells = new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
            }

            return changed;
        }

        /// <summary>
        /// Scans straight down from the start height and returns the world Y of
        /// the top edge of the first solid cell in the column.
        /// </summary>
        public bool TryFindSurfaceBelow(float worldX, float startWorldY, float maxDrop, out float surfaceWorldY, bool terrainOnly = false)
        {
            surfaceWorldY = 0f;
            var x = Mathf.FloorToInt((worldX - Origin.x) / CellSize.x);
            if (x < 0 || x >= Width)
            {
                return false;
            }

            var startY = Mathf.Clamp(Mathf.FloorToInt((startWorldY - Origin.y) / CellSize.y), 0, Height - 1);
            var minY = Mathf.Max(0, Mathf.FloorToInt((startWorldY - maxDrop - Origin.y) / CellSize.y));
            var wasSolid = terrainOnly ? GroundCell(x, startY) : IsSolidCell(x, startY);
            for (var y = startY; y >= minY; y--)
            {
                var solid = terrainOnly ? GroundCell(x, y) : IsSolidCell(x, y);
                if (solid && !wasSolid)
                {
                    surfaceWorldY = Origin.y + (y + 1) * CellSize.y;
                    return true;
                }

                wasSolid = solid;
            }

            return false;
        }

        /// <summary>
        /// Steps one cell at a time from <paramref name="from"/> towards
        /// <paramref name="to"/> and reports the first solid point hit.
        /// The same anti-tunneling march the unit and projectile motion use.
        /// </summary>
        public bool Raycast(Vector2 from, Vector2 to, out Vector2 hitPoint)
        {
            hitPoint = to;
            var delta = to - from;
            var stepCount = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(
                Mathf.Abs(delta.x) / CellSize.x,
                Mathf.Abs(delta.y) / CellSize.y)));
            var step = delta / stepCount;
            var position = from;
            for (var i = 0; i < stepCount; i++)
            {
                position += step;
                if (IsSolidWorld(position))
                {
                    hitPoint = position;
                    return true;
                }
            }

            return false;
        }
    }
}
