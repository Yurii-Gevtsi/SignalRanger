using System.Collections.Generic;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    [RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
    public sealed partial class SurfaceFireVisual : MonoBehaviour
    {
        public enum Finish { MoltenGlass, Obsidian, EmberCrust, SurfaceFlame }
        [SerializeField] private Finish finish = Finish.SurfaceFlame;
        public Finish Appearance { get => finish; set => finish = value; }
        private bool LeavesResidue => finish == Finish.EmberCrust || finish == Finish.SurfaceFlame;

        private const float ColumnStep = 0.065f;
        private static readonly int FlowTime = Shader.PropertyToID("_FlowTime");
        private static readonly int FinishId = Shader.PropertyToID("_Finish");
        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector2> _flow = new();
        private readonly List<Vector2> _thermal = new();
        private readonly List<int> _indices = new();
        private readonly List<FireBlobPose> _poses = new();
        private readonly Dictionary<Vector2Int, int> _columnIndex = new();
        private readonly List<PoolColumn> _columns = new();
        private BattleSimulation _simulation;
        private Mesh _mesh;
        private Material _material;

        private struct PoolColumn
        {
            public int X, Left, Right, IgnitionTurn;
            public float Floor, Height, Heat, Top;
        }

        internal void Initialize(BattleSimulation simulation)
        {
            _simulation = simulation;
            _simulation.FireCutSurface += CoatCutSurface;
            _mesh = new Mesh { name = "Molten stream and pools" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            _material = new Material(Resources.Load<Shader>("Visuals/MoltenFlow"));
            _material.SetTexture("_FlameAtlas", Resources.Load<Texture2D>("Visuals/Burn/flame_atlas"));
            _material.SetTexture("_SmolderAtlas", Resources.Load<Texture2D>("Visuals/Burn/smolder_atlas"));
            var renderer = GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.sortingOrder = 32;
        }

        private void LateUpdate()
        {
            if (_simulation == null || (_simulation.ActiveFireBlobCount == 0 && _simulation.Embers.Count == 0 &&
                _simulation.Rain?.Warning != false && _vertices.Count == 0 && _residue.Count == 0)) return;
            _vertices.Clear();
            _flow.Clear();
            _thermal.Clear();
            _indices.Clear();
            _poses.Clear();
            _columns.Clear();
            _columnIndex.Clear();
            var grid = _simulation.Terrain.Grid;
            var rain = _simulation.Rain;
            if (rain != null && !rain.Toxic && !rain.Warning && !_simulation.Result.IsFinished)
            {
                float strength = rain.Remaining == 2 ? 1f : .77f;
                for (int i = 0; i < rain.Count; i += 2)
                {
                    if (!rain.Sample(i, out var p)) continue;
                    var seed = Mathf.Repeat(i * .618034f, 1f);
                    AddUprightFlame(p, (.37f + seed * .21f) * strength, seed, strength, grid);
                }
            }
            for (var i = _simulation.ActiveFireBlobCount - 1; i >= 0; i--)
                _poses.Add(_simulation.GetFireBlobPose(i));

            foreach (var ember in _simulation.Embers)
            {
                float heat = _simulation.EmberStrength(ember);
                float seed = Mathf.Repeat(ember.Id * .618034f, 1f);
                float height = Mathf.Lerp(.30f, .43f, seed) * Mathf.Sqrt(heat);
                var foot = ember.Position + Vector2.up * grid.CellSize.y * .25f;
                AddUprightFlame(foot, height, seed, heat, grid);
            }
            AddAirborneFlow(grid);
            foreach (var pose in _poses)
                if (pose.Contact > 0f) Deposit(pose, grid);
            if (LeavesResidue) RestoreGroundedCrust(grid);
            else _residue.Clear();
            AddPools(grid);
            if (LeavesResidue && (finish != Finish.SurfaceFlame || _poses.Count == 0)) AddContactLoops(grid);
            _material.SetFloat(FlowTime, LeavesResidue ? Time.timeSinceLevelLoad : _simulation.SurfaceFireTime);
            _material.SetFloat(FinishId, (int)finish);
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0, _flow);
            _mesh.SetUVs(1, _thermal);
            _mesh.SetTriangles(_indices, 0);
        }

        private void AddAirborneFlow(TerrainGrid grid)
        {
            foreach (var pose in _poses)
            {
                if (pose.IsPending) continue;
                if (finish == Finish.SurfaceFlame)
                {
                    if (pose.IsMuzzlePulse && pose.InLaunchFlight) AddStreamFlame(pose, grid);
                    else AddUprightFlame(pose, grid);
                    continue;
                }
                if (pose.StreamId == 0)
                {
                    if (pose.Contact < 1f) AddTongue(pose, grid);
                }
                else if (pose.Contact < 0.85f)
                {
                    AddStreamFlame(pose, grid);
                }
            }
        }

        private void AddStreamFlame(FireBlobPose pose, TerrainGrid grid)
        {
            var axis = pose.Velocity.sqrMagnitude > 0.00001f ? pose.Velocity.normalized : Vector2.down;
            var across = Vector2.Perpendicular(axis) * (pose.FacesLeft ? -1f : 1f);
            var seed = Mathf.Repeat(pose.Id * 0.618034f, 1f);
            var length = Mathf.Lerp(0.78f, 0.93f, seed);
            var tip = pose.Position + axis * 0.09f;
            var tail = tip - axis * length;
            if (pose.InLaunchFlight)
                tail = tip - axis * Mathf.Min(length, Vector2.Distance(pose.Origin, tip));
            if (grid.Raycast(pose.Position, tail, out var cut)) tail = cut;
            if (grid.Raycast(pose.Position, tip, out cut)) tip = cut;
            var width = Mathf.Lerp(0.16f, 0.20f, seed);
            var opacity = Mathf.Sqrt((1f - pose.Contact) * pose.Heat);

            // Each drop has its own animated silhouette, oriented along its flight.
            var index = _vertices.Count;
            var thermal = new Vector2(seed, 7f + opacity);
            for (var row = 0; row < 2; row++)
            for (var col = 0; col < 2; col++)
            {
                _vertices.Add((row == 0 ? tail : tip) + across * ((col - 0.5f) * width));
                _flow.Add(new Vector2(col, row));
                _thermal.Add(thermal);
            }
            Join(index, index + 2);
        }

        private void AddTongue(FireBlobPose pose, TerrainGrid grid)
        {
            var axis = pose.Velocity.sqrMagnitude > 0.00001f ? pose.Velocity.normalized : Vector2.down;
            var normal = Vector2.Perpendicular(axis) * (pose.FacesLeft ? -1f : 1f);
            var reach = Mathf.Lerp(0.34f, 0.10f, pose.Contact);
            var tail = pose.Position - axis * Mathf.Min(reach, pose.Age * pose.Velocity.magnitude);
            if (grid.Raycast(pose.Position, tail, out var hit)) tail = hit;
            var radius = 0.095f * (1f - pose.Contact);
            var last = -1;
            for (var i = 0; i <= 8; i++)
            {
                var u = i / 8f;
                var r = radius * Mathf.Sin(Mathf.PI * u) * (0.40f + u);
                var p = Vector2.Lerp(tail, pose.Position, u) + normal * (r * 0.21f * Mathf.Sin(u * 5f + pose.Id));
                var next = Section(p - normal * r, p + normal * r, pose.Id * 0.37f + u * reach, pose.Heat, pose.Contact);
                if (last >= 0) Join(last, next);
                last = next;
            }
        }

        private void Deposit(FireBlobPose pose, TerrainGrid grid)
        {
            if (LeavesResidue && _simulation.State.Turn.TurnNumber > pose.IgnitionTurn + 1) return;
            if (!grid.TryFindSurfaceBelow(pose.Position.x, pose.Position.y + 0.12f, 0.49f, out var floor)) return;
            var centerColumn = Mathf.RoundToInt(pose.Position.x / ColumnStep);
            var spread = pose.SurfaceReach * Mathf.Lerp(0.32f, 1f, pose.Contact) * Mathf.Lerp(0.65f, 1f, pose.Heat);
            var trace = Mathf.Clamp(pose.TrailX - pose.Position.x, -0.42f, 0.42f) * pose.Contact;
            for (var side = -1; side <= 1; side += 2)
            {
                var reach = spread + Mathf.Max(0f, trace * side);
                var previous = new Vector2(pose.Position.x, floor);
                for (var n = 0; n <= Mathf.CeilToInt(reach / ColumnStep); n++)
                {
                    var column = centerColumn + side * n;
                    var x = column * ColumnStep;
                    var u = Mathf.Abs(x - pose.Position.x) / reach;
                    if (u > 1f) break;
                    var probe = previous + Vector2.up * 0.083f;
                    if (grid.Raycast(probe, new Vector2(x, probe.y), out _) ||
                        !grid.TryFindSurfaceBelow(x, probe.y, 0.20f, out var y)) break;
                    previous = new Vector2(x, y);
                    if (side > 0 && n == 0) continue;
                    var crown = Mathf.Sqrt(1f - u * u);
                    var height = crown * pose.Contact * Mathf.Lerp(0.085f, 0.245f, pose.Heat);
                    if (finish != Finish.Obsidian)
                        height += crown * pose.Contact * Mathf.Clamp(floor - y, -0.055f, 0.095f);
                    var key = new Vector2Int(column, Mathf.RoundToInt(y / grid.CellSize.y));
                    if (!_columnIndex.TryGetValue(key, out var index))
                    {
                        _columnIndex.Add(key, _columns.Count);
                        _columns.Add(new PoolColumn { X = column, Left = -1, Right = -1,
                            Floor = y, Height = height, Heat = pose.Heat, IgnitionTurn = pose.IgnitionTurn });
                        continue;
                    }
                    var joint = _columns[index];
                    joint.Height = Mathf.Max(joint.Height, height);
                    joint.Heat = Mathf.Max(joint.Heat, pose.Heat);
                    joint.IgnitionTurn = Mathf.Max(joint.IgnitionTurn, pose.IgnitionTurn);
                    _columns[index] = joint;
                }
            }
        }

        private void AddPools(TerrainGrid grid)
        {
            _columns.Sort(CompareColumns);
            for (var i = 0; i < _columns.Count; i++)
            {
                var a = _columns[i];
                for (var j = i + 1; j < _columns.Count; j++)
                {
                    var b = _columns[j];
                    if (b.X > a.X + 1) break;
                    if (b.X == a.X || b.Left >= 0 || Mathf.Abs(b.Floor - a.Floor) > 0.17f) continue;
                    var bridgeY = Mathf.Max(a.Floor, b.Floor) + 0.045f;
                    if (grid.Raycast(new Vector2(a.X * ColumnStep, bridgeY), new Vector2(b.X * ColumnStep, bridgeY), out _)) continue;
                    a.Right = j;
                    b.Left = i;
                    _columns[i] = a;
                    _columns[j] = b;
                    break;
                }
            }

            for (var i = 0; i < _columns.Count; i++)
            {
                var c = _columns[i];
                var height = c.Height;
                if (finish != Finish.Obsidian)
                {
                    // Surface tension levels the free surface between connected samples only.
                    var left = _columns[c.Left < 0 ? i : c.Left];
                    var right = _columns[c.Right < 0 ? i : c.Right];
                    var mean = (left.Floor + left.Height + right.Floor + right.Height) * 0.5f;
                    height += Mathf.Clamp((mean - c.Floor - height) * 0.64f, -height * 0.32f, 0.075f);
                    if (c.Left < 0 || c.Right < 0) height *= 0.45f;
                }
                var ripple = finish == Finish.Obsidian ? 0.095f : 0.035f;
                if (finish == Finish.SurfaceFlame) height *= 0.47f;
                if (LeavesResidue && c.IgnitionTurn < _simulation.State.Turn.TurnNumber) height *= 0.72f;
                c.Top = c.Floor + height * (1f + ripple * Mathf.Sin(c.X * ColumnStep * 8.1f - _simulation.SurfaceFireTime * 1.4f));
                _columns[i] = c;
                if (!LeavesResidue && c.X % 13 == 0 && height > 0.06f && c.Heat > 0.2f && (c.Left >= 0 || c.Right >= 0))
                    AddSmoke(c, grid);
            }
            if (finish == Finish.SurfaceFlame) return;
            foreach (var a in _columns)
            {
                if (a.Right < 0) continue;
                var b = _columns[a.Right];
                var contactBand = LeavesResidue && Mathf.Max(a.IgnitionTurn, b.IgnitionTurn) < _simulation.State.Turn.TurnNumber ? -1f : 1f;
                var start = PoolSection(a.X * ColumnStep, a.Floor, a.Top, a.Heat, contactBand);
                if (finish != Finish.Obsidian)
                {
                    var leftTop = a.Left < 0 ? a.Top : _columns[a.Left].Top;
                    var rightTop = b.Right < 0 ? b.Top : _columns[b.Right].Top;
                    var midFloor = (a.Floor + b.Floor) * 0.5f;
                    // Midpoint of a cubic through the four heights, bounded above the actual floor.
                    var midTop = (a.Top + b.Top) * 0.5f + (a.Top + b.Top - leftTop - rightTop) * 0.0625f;
                    var middle = PoolSection((a.X + 0.5f) * ColumnStep, midFloor,
                        Mathf.Max(midFloor, midTop), (a.Heat + b.Heat) * 0.5f, contactBand);
                    Join(start, middle);
                    start = middle;
                }
                Join(start, PoolSection(b.X * ColumnStep, b.Floor, b.Top, b.Heat, contactBand));
            }
        }

        private static int CompareColumns(PoolColumn a, PoolColumn b) =>
            a.X == b.X ? a.Floor.CompareTo(b.Floor) : a.X.CompareTo(b.X);

        private int PoolSection(float x, float floor, float top, float heat, float contactBand)
        {
            return Section(new Vector2(x, floor - 0.018f), new Vector2(x, top), x, heat, contactBand);
        }

        private void AddSmoke(PoolColumn source, TerrainGrid grid)
        {
            var seed = Mathf.Repeat(source.X * 0.618034f, 1f);
            var foot = new Vector2(source.X * ColumnStep, source.Top - 0.025f);
            var rise = Mathf.Lerp(0.52f, 0.78f, seed);
            var halfWidth = Mathf.Lerp(0.15f, 0.21f, seed);
            // Limit the wisp to the free air above its own ledge, including its drifting edges.
            for (var side = -1; side <= 1; side++)
            {
                var from = foot + Vector2.right * (side * halfWidth);
                if (grid.Raycast(from, from + Vector2.up * rise, out var roof))
                    rise = Mathf.Min(rise, roof.y - foot.y - 0.025f);
            }
            if (rise < 0.15f) return;
            var strength = Mathf.SmoothStep(0f, 1f, (source.Heat - 0.2f) / 0.75f)
                * Mathf.Clamp01((source.Top - source.Floor) / 0.19f);
            var index = _vertices.Count;
            var wind = halfWidth * (0.18f + 0.40f * Mathf.Sin(_simulation.SurfaceFireTime * 1.6f + seed * 15f));
            for (var row = 0; row <= 1; row++)
            {
                var center = foot + new Vector2(row * wind, row * rise);
                var span = halfWidth * Mathf.Lerp(0.50f, 1f, row);
                for (var side = -1; side <= 1; side += 2)
                {
                    _vertices.Add(center + Vector2.right * (side * span));
                    _flow.Add(new Vector2(side, row));
                    // Values 0..1 describe liquid contact. Smoke uses its own band in the same mesh.
                    _thermal.Add(new Vector2(strength, 2f + seed));
                }
            }
            Join(index, index + 2);
        }

        private int Section(Vector2 bottom, Vector2 top, float longitudinal, float heat, float settled)
        {
            var index = _vertices.Count;
            _vertices.Add(bottom);
            _vertices.Add(top);
            _flow.Add(new Vector2(longitudinal, -1f));
            _flow.Add(new Vector2(longitudinal, 1f));
            var thermal = new Vector2(heat, settled);
            _thermal.Add(thermal);
            _thermal.Add(thermal);
            return index;
        }

        private void Join(int a, int b)
        {
            _indices.Add(a); _indices.Add(a + 1); _indices.Add(b);
            _indices.Add(b); _indices.Add(a + 1); _indices.Add(b + 1);
        }

        private void OnDestroy()
        {
            if (_simulation != null) _simulation.FireCutSurface -= CoatCutSurface;
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
