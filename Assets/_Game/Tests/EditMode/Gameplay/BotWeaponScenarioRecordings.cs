using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Gameplay.Battle.AI;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed partial class BotTurnControllerTests
    {
        // This fixture drives the same controller, motor, projectile and damage code as BattleScene.
        // The optional trace is a frame-by-frame recording of those objects and events.
        [Test]
        public void RecordBotWeaponScenarios()
        {
            var directory = Environment.GetEnvironmentVariable("GAME_BOT_REPLAY_DIR");
            var weapons = new List<WeaponDefinition>(PrototypeWeaponLibrary.CreateAll())
                { PrototypeWeaponLibrary.CreateHunterEncounterBlaster() };
            var failures = new List<string>();
            foreach (var weapon in weapons)
            {
                var id = weapon.WeaponId.Substring("weapon.".Length);
                if (id == "rope") continue; // Player-only traversal. The previous demonstration is archived.
                var close = id is "bur" or "plasma-sword" or "c4" or "mine" or "spider-mine"
                    or "guardian-drone" or "virus" or "repair-jammer" or "electric-harpoon" or "fire-gun" or "self-destruct";
                var harness = CreateHarness(weapon, opponentX: close ? -1.6f : id == "laser-fence" ? 1f : 3f,
                    withAlly: id is "self-destruct" or "turn-transfer");
                var sim = harness.Simulation;
                AdvanceToOpponentTurn(harness);
                var shooter = harness.State.GetUnit(harness.State.Turn.ActiveUnitId);
                var player = harness.State.GetTeam(BattleTeamId.Player).Units[0];
                if (id is "heal" or "titanium-barrier" or "force-field" or "grounder" or "self-destruct")
                    shooter.ApplyDamage(shooter.Health - (id == "self-destruct" ? 12 : 25), "fixture");
                if (id is "boost" or "teleport" or "swap-jump")
                    harness.Terrain.StampSolidRect(new Vector2(1.8f, -0.55f), new Vector2(0.55f, 1.75f));
                if (id == "sky-hook")
                {
                    var platform = shooter.Position + Vector2.up * 2.7f;
                    harness.Terrain.StampSolidRect(platform, new Vector2(2f, 0.32f));
                    var spawn = platform + Vector2.up * 0.7f;
                    harness.Motors[player.UnitId].Teleport(spawn);
                    player.MoveTo(spawn);
                }
                if (id == "titanium-barrier")
                {
                    var texture = new Texture2D(20, 4);
                    texture.SetPixels(Enumerable.Repeat(Color.white, 80).ToArray());
                    texture.Apply();
                    sim.ConfigureTitaniumBarrier(texture);
                }
                if (id == "ufo-carrier")
                    sim.RegisterCarryablePickup(shooter.Position + new Vector2(-1f, 0.5f));

                var bot = CreateController(harness, AiDifficulty.Hard, 42);
                var replay = new WeaponReplay { id = id, icon = weapon.IconId };
                var grid = harness.Terrain.Grid;
                for (var x = -9f; x <= 9f; x += 0.125f)
                {
                    for (var y = -3f; y <= 5f; y += 0.125f)
                        if (grid.IsSolidWorld(new Vector2(x,y))) replay.terrain.Add(new Vector2(x,y));
                }
                var marks = new List<ReplayMark>();
                void Mark(Vector2 p, string kind) => marks.Add(new ReplayMark { position = p, kind = kind });
                var fired = false;
                var handedBack = false;
                var flames = new Dictionary<int, (FireBlobEvent blob, int tick)>();
                var burnPoints = new Dictionary<int, Vector2>();
                var tick = 0;
                sim.FireBlobSpawned += blob => flames[blob.PuddleId] = (blob, tick);
                sim.FirePuddleMoved += (key, point) => burnPoints[key] = point;
                sim.FirePuddleExtinguished += key => { flames.Remove(key); burnPoints.Remove(key); };
                var delayedImpact = false;
                var delayFrames = 0;
                var nodes = 0;
                var grabbedCargo = false;
                var droppedCargo = false;
                sim.ShotFired += (team, used, _) =>
                {
                    if (team != BattleTeamId.Opponent || used.WeaponId != weapon.WeaponId) return;
                    fired = true;
                    if (BattleSimulation.IsMarkedStrikeWeapon(weapon)) Mark(player.Position, "target");
                };
                sim.ImpactResolved += impact => Mark(impact.Point, "impact");
                sim.ImpactResolved += impact => delayedImpact |= impact.Weapon?.WeaponId == weapon.WeaponId;
                sim.ChargeDeployed += charge => Mark(charge.Point, "charge");
                sim.MineDeployed += mine => Mark(mine.Point, "mine");
                sim.CoverDeployed += cover => Mark(cover.Position, "cover");
                sim.ForceFieldDeployed += field => Mark(field.Point, "field");
                sim.GrounderDeployed += device => Mark(device.Point, "grounder");
                sim.LaserFenceNodeDeployed += node => { nodes++; Mark(node.Position, "node"); };
                sim.HealthRestored += _ => Mark(shooter.Position, "repair");
                sim.TerrainCraterApplied += (_, p, r) => marks.Add(new ReplayMark {position=p, kind="crater", radius=r});
                sim.LinearWeaponEffectStarted += beam => marks.Add(new ReplayMark {position=beam.Origin, end=beam.Origin+beam.Direction*beam.Range, kind="beam"});
                sim.SwordSwingStarted += _ => Mark(shooter.Position, "swing");
                sim.TurnTransferred += (_, unitId) => Mark(harness.State.GetUnit(unitId).Position, "transfer");
                sim.GroundObjectCarried += (_, grabbed) =>
                {
                    grabbedCargo |= grabbed;
                    droppedCargo |= !grabbed && grabbedCargo;
                    Mark(sim.Projectiles.Count > 0 ? sim.Projectiles[0].Position : shooter.Position, grabbed ? "grab" : "drop");
                };
                for (var i = 0; i < 4800; i++)
                {
                    tick = i;
                    if (!handedBack) bot.Tick(TickSeconds);
                    sim.Tick(TickSeconds);
                    handedBack |= harness.State.Turn.ActiveTeam == BattleTeamId.Player;
                    var delayed = fired && BattleSimulation.IsMarkedStrikeWeapon(weapon);
                    if (delayed && handedBack && harness.State.Turn.ActiveTeam == BattleTeamId.Player && ++delayFrames == 72)
                        sim.EndActiveTurn();
                    var terminal = sim.Result.IsFinished || handedBack && (!delayed || delayedImpact) && flames.Count == 0;
                    if (i % 10 == 0 || terminal)
                    {
                        replay.frames.Add(new ReplayFrame
                        {
                            at = i * TickSeconds, phase=bot.Activity.ToString(), aim=bot.PlannedAim?.Direction ?? Vector2.zero,
                            tether=sim.HasPlayerRopeTraversal || sim.HasPlayerElectricHarpoon,
                            anchor=sim.HasPlayerRopeTraversal ? sim.RopeHookPosition : sim.ElectricHarpoonHookPosition,
                            cargo=sim.CopterHasCargo,
                            flames=flames.Values.Select(f =>
                            {
                                var t = (tick - f.tick) * TickSeconds;
                                if (t < f.blob.TravelSeconds)
                                    return f.blob.Origin + f.blob.InitialVelocity * t + 0.5f * f.blob.Gravity * t * t;
                                return burnPoints.TryGetValue(f.blob.PuddleId, out var burn) ? burn : f.blob.ImpactPoint;
                            }).ToArray(),
                            units=harness.State.Teams.SelectMany(t => t.Units).Select(u => new ReplayUnit
                            { p=u.Position, hp=u.Health, team=(int)u.TeamId, facing=u.FacingDirectionX, active=u.UnitId == shooter.UnitId }).ToArray(),
                            shots=sim.Projectiles.Select(p=>p.Position).ToArray(), marks=marks.ToArray()
                        });
                        marks.Clear();
                    }
                    if (terminal) break;
                }
                if (!fired || !sim.Result.IsFinished && !handedBack || BattleSimulation.IsMarkedStrikeWeapon(weapon) && !delayedImpact)
                    failures.Add($"{id} (action={fired}, team={harness.State.Turn.ActiveTeam})");
                if (id == "laser-fence" && nodes < 2) failures.Add($"{id}: only {nodes} nodes reached terrain");
                if (id == "ufo-carrier" && !droppedCargo) failures.Add($"{id}: no completed pickup and delivery");
                if (fired && !string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                    File.WriteAllText(Path.Combine(directory, id + ".json"), JsonUtility.ToJson(replay));
                }
            }
            Assert.IsEmpty(failures, string.Join(", ",failures));
        }

        [Serializable] private class WeaponReplay { public string id, icon; public List<Vector2> terrain=new(); public List<ReplayFrame> frames=new(); }
        [Serializable] private class ReplayFrame { public float at; public string phase; public Vector2 aim,anchor; public bool cargo,tether; public ReplayUnit[] units; public Vector2[] shots,flames; public ReplayMark[] marks; }
        [Serializable] private class ReplayUnit { public Vector2 p; public int hp,team,facing; public bool active; }
        [Serializable] private class ReplayMark { public Vector2 position,end; public float radius; public string kind; }
    }
}
