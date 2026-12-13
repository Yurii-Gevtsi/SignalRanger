using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    public sealed partial class SurfaceFireVisual
    {
        private void AddUprightFlame(FireBlobPose pose, TerrainGrid grid)
        {
            var seed = Mathf.Repeat(pose.Id * 0.618034f, 1f);
            var root = pose.Position;
            if (!pose.InLaunchFlight && grid.TryFindSurfaceBelow(root.x, root.y + 0.055f, 0.16f, out var floor))
                root.y = floor;
            var height = Mathf.Lerp(0.39f, 0.62f, seed) * Mathf.Lerp(0.52f, 1f, pose.Heat);
            height *= Mathf.Lerp(0.46f, 1f, pose.Contact);
            AddUprightFlame(root, height, seed, pose.Heat, grid);
        }

        private void AddUprightFlame(Vector2 root, float height, float seed, float heat, TerrainGrid grid)
        {
            var width = height * 0.88f;
            if (grid.Raycast(root + Vector2.up * 0.018f, root + Vector2.up * height, out var roof))
                height = Mathf.Max(0f, roof.y - root.y);
            var index = _vertices.Count;
            for (var y = 0; y < 2; y++)
            for (var x = 0; x < 2; x++)
            {
                _vertices.Add(root + new Vector2((x - 0.5f) * width, y * height));
                _flow.Add(new Vector2(x, y));
                _thermal.Add(new Vector2(seed, 9f + heat));
            }
            Join(index, index + 2);
        }

        private void AddGroundFlameClusters(TerrainGrid grid)
        {
            for (var first = 0; first < _columns.Count; first++)
            {
                if (_columns[first].Left >= 0 || _columns[first].IgnitionTurn >= _simulation.State.Turn.TurnNumber) continue;
                var nextAnchor = _columns[first].X + 1;
                var thickest = first;
                var drawn = false;
                for (var i = first; i >= 0; i = _columns[i].Right)
                {
                    var column = _columns[i];
                    if (column.Height > _columns[thickest].Height) thickest = i;
                    if (column.X < nextAnchor || column.Height < 0.028f) continue;
                    if (!AddContactLoop(column, grid, 0.28f)) continue;
                    drawn = true;
                    // Keep patches distinct and vary the spacing between their bases.
                    var seed = Mathf.Repeat(column.X * 0.618034f, 1f);
                    nextAnchor = column.X + (seed < 0.45f ? 5 : 6);
                }
                if (!drawn)
                    AddContactLoop(_columns[thickest], grid, 0.20f);
            }
        }
    }
}

