using System;
using System.Collections.Generic;
using Game.Core.Modes;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;

namespace Game.Gameplay.Battle.Domain
{
    public sealed class RaidObjective
    {
        public const float ZoneRadius = 1.08f;
        public const float RadiationRadius = 2.35f;
        public const float TunnelHalfWidth = .23f;
        public const float DroneRadius = .51f;
        private readonly TerrainGrid _grid;
        private readonly BattleState _battle;
        private readonly Vector2[] _sites;
        private readonly HashSet<string> _exposed = new();
        private readonly byte[] _progress;
        private BattleUnitState _downloader;
        private int _link = -1;
        private bool _evacuated;
        private int _round = 1;
        private bool _awaitReply;
        public RaidPlan Plan { get; }
        public IReadOnlyList<Rect> LandingDecks => _grid.FixedDecks ?? (IReadOnlyList<Rect>)Array.Empty<Rect>();
        public BattleUnitState Commander { get; }
        public Vector2 Target => _sites[0];
        public Vector2 Core => Target + Vector2.down * .27f;
        public Vector2 BodySize => new Vector2(1.98f,1.98f);
        public bool CoreOpen => Plan.Mission == RaidMission.Sabotage && Completed == Plan.Relays;
        public bool Destroyed { get; private set; }
        public int TurnsLeft { get; private set; }
        public int Completed { get; private set; }
        public int Count => _progress.Length;
        public int Required => Plan.Mission switch
        {
            RaidMission.Intercept => Plan.Waves,
            RaidMission.Cargo => Plan.Downloads,
            _ => Count
        };
        public int Progress(int i) => _progress[i];
        public int TurnToLanding(int i) => Plan.LandingTurn(i) - _round;
        public int WaveProgress
        {
            get
            {
                for (int i = 0; i < Count; i++)
                    if (_progress[i] < 100) return Mathf.Min(i,Plan.Waves-1);
                return Plan.Waves;
            }
        }
        public Vector2 Point(int i) => Plan.Mission switch
        {
            RaidMission.Hunt => _sites[i*2 + ((_round-1)/(Plan.Tier == 0 ? 2 : 1)) % 2],
            RaidMission.Intercept => _sites[i],
            _ => _sites[i+1]
        };
        public event Action<BattleUnitState> Reinforcement;
        public event Action<Vector2, bool> Detonated;
        internal Action<BattleUnitState,int> RadiationDamage;

        private RaidObjective(BattleState battle,TerrainGrid grid,RaidPlan plan,Vector2[] sites)
        {
            _battle = battle;
            _grid = grid;
            _sites = sites;
            Plan = plan;
            Commander = battle.GetTeam(BattleTeamId.Opponent).Units[0];
            TurnsLeft = plan.TurnLimit;
            _progress = new byte[plan.Mission switch
            {
                RaidMission.Intercept => plan.PodCount,
                RaidMission.Hunt => plan.Drones,
                _ => sites.Length - 1
            }];
        }

        public static RaidObjective Create(BattleState battle, TerrainGrid grid, RaidPlan plan, Rect? visible = null)
        {
            if (plan.Mission == RaidMission.Clear || grid == null) return null;
            var sites = RaidSites.Find(grid, plan, battle.GetTeam(BattleTeamId.Player).Units[0].Position,
                battle.GetTeam(BattleTeamId.Opponent).Units[0].Position, visible);
            if (sites == null) return null;
            var goal = new RaidObjective(battle,grid,plan,sites);
            battle.Raid = goal;
            if (plan.Mission != RaidMission.Hunt) grid.ObjectiveSolid = goal.Blocks;
            return goal;
        }

        public BattleResult Evaluate()
        {
            if (!_battle.GetTeam(BattleTeamId.Player).HasLivingUnits) return BattleResult.Win(BattleTeamId.Opponent);
            bool won = Plan.Mission switch
            {
                RaidMission.Intercept => Completed == Count && !EnemiesAlive,
                RaidMission.Sabotage => Destroyed,
                RaidMission.Cargo => _evacuated,
                RaidMission.Hunt => Completed == Count,
                _ => false
            };
            if (won) return BattleResult.Win(BattleTeamId.Player);
            return Plan.TurnLimit > 0 && TurnsLeft <= 0 ? BattleResult.Win(BattleTeamId.Opponent) : BattleResult.InProgress;
        }

        private bool EnemiesAlive => _battle.GetTeam(BattleTeamId.Opponent).HasLivingUnits;
        private bool Pod(int i) => _progress[i] == 0 && TurnToLanding(i) == 0;

        // Ground supports remain solid when a crater removes the terrain beneath them.
        public bool Blocks(Vector2 p)
        {
            if (Plan.Mission == RaidMission.Intercept)
            {
                for (int i = 0; i < Count; i++)
                    if (Pod(i) && Mathf.Abs(p.x-_sites[i].x)<.46f && Mathf.Abs(p.y-_sites[i].y)<.52f) return true;
                return false;
            }
            if (Plan.Mission == RaidMission.Hunt) return false;
            for (int i = Plan.Mission == RaidMission.Cargo ? 0 : 1; i < _sites.Length; i++)
            {
                var delta = p - _sites[i];
                if (Mathf.Abs(delta.x)<.61f && delta.y < -.49f && delta.y > -.66f) return true;
            }
            if (Plan.Mission != RaidMission.Sabotage || Destroyed) return false;
            Vector2 local = p - Target;
            return Mathf.Abs(local.x) <= .95f && Mathf.Abs(local.y) <= .96f &&
                (!CoreOpen || p.y <= Core.y || Mathf.Abs(local.x) > TunnelHalfWidth);
        }

        public bool ProjectileTarget(Vector2 p, float radius)
        {
            if (Plan.Mission == RaidMission.Hunt)
            {
                for (int i = 0; i < Count; i++)
                    if (_progress[i] == 0 && Vector2.Distance(Point(i),p) <= DroneRadius + radius) return true;
                return false;
            }
            if (Plan.Mission == RaidMission.Sabotage)
                return Mathf.Abs(p.x-Target.x)<=.95f && Mathf.Abs(p.y-Target.y)<=.96f && Blocks(p);
            return Plan.Mission == RaidMission.Intercept && Blocks(p);
        }

        public void Impact(Vector2 p, float radius, int damage, BattleTeamId source)
        {
            if (damage <= 0 || source != BattleTeamId.Player) return;
            if (Plan.Mission == RaidMission.Sabotage)
            {
                var d = p - Core;
                if (CoreOpen && Mathf.Abs(d.x)<=TunnelHalfWidth+.035f && d.y >= -.14f && d.y <= .42f)
                    Destroyed = true;
                return;
            }
            bool pod = Plan.Mission == RaidMission.Intercept;
            if (!pod && Plan.Mission != RaidMission.Hunt) return;
            for (int i = 0; i < Count; i++)
                if (_progress[i] == 0 && (!pod || Pod(i)) && Vector2.Distance(Point(i),p) <= radius + (pod ? .69f : DroneRadius))
                    Detonate(i,pod);
        }

        private void Finish(int i)
        {
            _progress[i] = 100;
            Completed++;
        }

        private void Detonate(int i,bool pod)
        {
            Finish(i);
            var p = Point(i);
            Detonated?.Invoke(p,pod);
            for (int j=0; j<Count; j++)
                if (_progress[j]==0 && (!pod || Pod(j)) && Vector2.Distance(p,Point(j)) <= 1.85f)
                    Detonate(j,pod);
        }

        private int Nearby(BattleUnitState unit)
        {
            if (unit == null || unit.IsDefeated || unit.TeamId != BattleTeamId.Player) return -1;
            for (int i=0; i<Count; i++)
                if (_progress[i]<100 && Vector2.Distance(Point(i),unit.Position)<=ZoneRadius) return i;
            return -1;
        }

        public bool NearRelay => Plan.Mission == RaidMission.Sabotage && Nearby(_battle.GetUnit(_battle.Turn.ActiveUnitId))>=0;
        internal void DisableRelay()
        {
            Finish(Nearby(_battle.GetUnit(_battle.Turn.ActiveUnitId)));
            Observe(false);
        }

        public void Observe(bool settled)
        {
            if (CoreOpen && !Destroyed)
            {
                foreach (var team in _battle.Teams)
                foreach (var u in team.Units)
                {
                    if (u.IsDefeated) continue;
                    if (Vector2.Distance(u.Position,Target)>RadiationRadius) _exposed.Remove(u.UnitId);
                    else if (_exposed.Add(u.UnitId)) Irradiate(u);
                }
            }
            if (Plan.Mission == RaidMission.Cargo && settled && Completed>=Required)
                foreach (var u in _battle.GetTeam(BattleTeamId.Player).Units)
                    if (!u.IsDefeated && Vector2.Distance(u.Position,Target)<=ZoneRadius) _evacuated = true;
        }

        private void Irradiate(BattleUnitState u)
        {
            int amount = Mathf.CeilToInt(u.MaxHealth * .1f * (Plan.Tier + 1));
            if (RadiationDamage == null) u.ApplyDamage(amount,"raid.radiation");
            else RadiationDamage(u,amount);
        }

        private void Download(BattleUnitState active)
        {
            int i = Nearby(active);
            if (i < 0 || Completed>=Required) return;
            if (!EnemiesAlive || _progress[i]==50) Finish(i);
            else
            {
                _progress[i]=50;
                _link=i;
                _downloader=active;
            }
        }

        private void NextRound()
        {
            if (_link >= 0)
            {
                if (!_downloader.IsDefeated && Vector2.Distance(_downloader.Position,Point(_link))<=ZoneRadius)
                    Finish(_link);
                _link=-1;
                _downloader=null;
            }
            _round++;
            _awaitReply=false;
            SettlePods();
        }

        public void SettlePods()
        {
            if (Plan.Mission != RaidMission.Intercept) return;
            // Ground uses the terrain cells only. A capsule cannot support itself.
            for (int i=0;i<Count;i++)
            {
                if (!Pod(i)) continue;
                var p = _sites[i];
                if (!_grid.TryFindSurfaceBelow(p.x,p.y+.14f,_grid.WorldMaxY-_grid.WorldMinY+2,out var floor, true)) { Finish(i); continue; }
                // Check both skids against the same deck, without snapping to a different x.
                float highest = floor;
                for (int k = -2; k <= 2; k++)
                    if (_grid.TryFindSurfaceBelow(p.x + k * .21f, floor + .36f, .72f, out float side, true))
                        highest = Mathf.Max(highest, side);
                p.y = highest + .54f;
                foreach (var team in _battle.Teams)
                foreach (var u in team.Units)
                    if (!u.IsDefeated && Vector2.Distance(u.Position,p)<.94f) p.y = u.Position.y + 1.15f;
                _sites[i]=p;
            }
        }

        private void OpenPods()
        {
            SettlePods();
            for (int i=0;i<Count;i++)
            {
                if (!Pod(i)) continue;
                Finish(i);
                int grade = Plan.ClassAt(i+1);
                var unit = new BattleUnitState("raid.drop." + (i+1), BattleTeamId.Opponent, Point(i),
                    Mathf.Max(1,Commander.MaxHealth * (4 + grade) / 10), Commander.FacingDirectionX, Commander.Species);
                _battle.GetTeam(BattleTeamId.Opponent).AddReinforcement(unit);
                Reinforcement?.Invoke(unit);
            }
        }

        public void EndTeamTurn()
        {
            Observe(true);
            var turn = _battle.Turn;
            var actor = _battle.GetUnit(turn.ActiveUnitId);
            if (CoreOpen && !Destroyed && actor != null && _exposed.Contains(actor.UnitId)) Irradiate(actor);
            if (turn.ActiveTeam == BattleTeamId.Opponent)
            {
                if (_awaitReply) NextRound();
                return;
            }
            if (Plan.Mission == RaidMission.Cargo) Download(actor);
            if (Plan.Mission == RaidMission.Intercept) OpenPods();
            if (TurnsLeft>0) TurnsLeft--;
            _awaitReply=EnemiesAlive;
            if (!_awaitReply) NextRound();
        }
    }
}
