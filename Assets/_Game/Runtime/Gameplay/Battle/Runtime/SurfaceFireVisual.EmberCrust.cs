using System.Collections.Generic;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    public sealed partial class SurfaceFireVisual
    {
        // One deposit per sampled terrain surface, including vertically stacked ledges.
        private readonly Dictionary<Vector2Int, PoolColumn> _residue = new();
        private readonly List<Vector2Int> _expired = new();

        private void CoatCutSurface(Vector2 center, float radius, int turn)
        {
            if (!LeavesResidue) return;
            var grid = _simulation.Terrain.Grid;
            for (var x = Mathf.CeilToInt((center.x - radius) / ColumnStep);
                 x <= Mathf.FloorToInt((center.x + radius) / ColumnStep); x++)
            {
                var worldX = x * ColumnStep;
                var dx = worldX - center.x;
                var depth = Mathf.Sqrt(Mathf.Max(0f, radius * radius - dx * dx));
                // A fire cut exposes one lower arc. Do not project a coating across an open shaft.
                var top = center.y + grid.CellSize.y;
                if (!grid.TryFindSurfaceBelow(worldX, top, depth + 3f * grid.CellSize.y, out var floor)
                    || Mathf.Abs(floor - (center.y - depth)) > 2f * grid.CellSize.y) continue;
                Retain(new Vector2Int(x, Mathf.RoundToInt(floor / grid.CellSize.y)), new PoolColumn {
                    X = x, Floor = floor, Height = 0.058f + 0.085f * depth / radius,
                    IgnitionTurn = turn, Heat = 1f, Left = -1, Right = -1 });
            }
        }

        private void Retain(Vector2Int key, PoolColumn deposit)
        {
            if (_residue.TryGetValue(key, out var old))
            {
                if (old.IgnitionTurn > deposit.IgnitionTurn) return;
                if (old.IgnitionTurn == deposit.IgnitionTurn) deposit.Height = Mathf.Max(old.Height, deposit.Height);
            }
            _residue[key] = deposit;
        }

        private void RestoreGroundedCrust(TerrainGrid grid)
        {
            var turn = _simulation.State.Turn.TurnNumber;
            foreach (var entry in _columnIndex)
            {
                var live = _columns[entry.Value];
                if (live.Height < 0.023f || live.Heat < 0.42f) continue;
                live.Height *= 0.72f;
                Retain(entry.Key, live);
            }

            _expired.Clear();
            foreach (var entry in _residue)
            {
                var crust = entry.Value;
                var foot = new Vector2(crust.X * ColumnStep, crust.Floor);
                var halfCell = Vector2.up * (grid.CellSize.y * 0.5f);
                if (turn > crust.IgnitionTurn + 1 || !grid.IsSolidWorld(foot - halfCell) || grid.IsSolidWorld(foot + halfCell))
                {
                    _expired.Add(entry.Key);
                    continue;
                }
                if (_columnIndex.TryGetValue(entry.Key, out var index))
                {
                    var live = _columns[index];
                    live.Height = Mathf.Max(live.Height, crust.Height);
                    live.IgnitionTurn = Mathf.Max(live.IgnitionTurn, crust.IgnitionTurn);
                    _columns[index] = live;
                }
                else _columns.Add(crust);
            }
            foreach (var key in _expired) _residue.Remove(key);
        }

        private void AddContactLoops(TerrainGrid grid)
        {
            if (finish == Finish.SurfaceFlame)
            {
                AddGroundFlameClusters(grid);
                return;
            }
            // Anchor large patches in world space; even a small isolated pool gets one flame.
            for (var i = 0; i < _columns.Count; i++)
            {
                if (_columns[i].Left >= 0 || _columns[i].Right < 0) continue;
                var last = i;
                while (_columns[last].Right >= 0) last = _columns[last].Right;
                var span = (_columns[last].X - _columns[i].X) * ColumnStep;
                if (span < 0.17f) continue;
                var hasAnchor = false;
                var thickest = i;
                for (var j = i; j >= 0; j = _columns[j].Right)
                {
                    var c = _columns[j];
                    if (c.Height > _columns[thickest].Height) thickest = j;
                    if (c.X % 17 == 0 && c.Height >= 0.045f)
                        hasAnchor |= AddContactLoop(c, grid, span);
                }
                if (!hasAnchor && _columns[thickest].Height >= 0.045f)
                    AddContactLoop(_columns[thickest], grid, span);
            }
        }

        private bool AddContactLoop(PoolColumn column, TerrainGrid grid, float span)
        {
            var smolder = column.IgnitionTurn < _simulation.State.Turn.TurnNumber;
            var footY = finish == Finish.SurfaceFlame
                ? column.Floor + 0.006f : Mathf.Lerp(column.Floor, column.Top, 0.72f);
            var foot = new Vector2(column.X * ColumnStep, footY);
            var seed = Mathf.Repeat(column.X * 0.618034f, 1f);
            var size = Mathf.Lerp(0.38f, 0.79f, Mathf.Clamp01(column.Height / 0.22f))
                * Mathf.Lerp(0.86f, 1.07f, seed);
            if (smolder) size *= 0.90f;
            if (finish == Finish.SurfaceFlame) size *= Mathf.Lerp(0.52f, 0.85f, seed);
            size = Mathf.Min(size, span * 1.5f);
            const float pivotY = 28f / 256f;
            for (var side = -1; side <= 1; side++)
            {
                var probe = foot + Vector2.right * (size * 0.18f * side);
                if (grid.Raycast(probe, probe + Vector2.up * (size * (1f - pivotY)), out var roof))
                    size = Mathf.Min(size, (roof.y - foot.y - 0.015f) / (1f - pivotY));
            }
            if (size < 0.14f) return false;
            var index = _vertices.Count;
            var origin = foot - new Vector2(0.5f, pivotY) * size;
            var thermal = new Vector2(seed, smolder ? 5f : 4f);
            for (var row = 0; row < 2; row++)
            for (var col = 0; col < 2; col++)
            {
                var uv = new Vector2(col, row);
                _vertices.Add(origin + uv * size);
                _flow.Add(uv);
                _thermal.Add(thermal);
            }
            Join(index, index + 2);
            return true;
        }
    }
}
