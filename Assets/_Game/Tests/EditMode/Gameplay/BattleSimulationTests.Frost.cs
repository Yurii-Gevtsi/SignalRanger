using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed partial class BattleSimulationTests
    {
        private static Harness IceBattle(int health = 100)
        {
            var h = CreateHarness(CreateWeapon("weapon.test.arc"), playerMaxHealth:health);
            SettleUnits(h);
            h.Simulation.EnableFrostFront();
            Assert.True(h.Simulation.OnFront("player.test.01"));
            return h;
        }

        [Test]
        public void FrostFront_HitsOnlyAtRoundBoundaryAndLeavesShootingAvailable()
        {
            var h = IceBattle(135);
            var sim = h.Simulation;
            var player = h.State.GetUnit("player.test.01");
            Assert.AreEqual(2, sim.Front.Remaining);
            sim.EndActiveTurn();
            Assert.AreEqual(135, player.Health);
            Assert.AreEqual(1, sim.Front.Remaining);
            sim.EndActiveTurn();
            Assert.AreEqual(121, player.Health);
            Assert.AreEqual(100, h.State.GetUnit("opponent.test.01").Health);
            Assert.True(sim.IsUnitFrozen(player.UnitId));
            Assert.False(sim.CanUseMovement());
            Assert.False(sim.CanActiveUnitUseWeapon(CreateWeapon("weapon.teleport")));
            Assert.False(sim.CanActiveUnitUseWeapon(CreateWeapon("weapon.rope")));
            Assert.False(sim.CanActiveUnitUseWeapon(CreateWeapon("weapon.boost")));
            Assert.AreEqual(BattleFireOutcome.Fired,sim.TryFire(new AimState(player.Position,Vector2.up,12,true)).Outcome);
        }

        [Test]
        public void FrostFront_OneFrozenTurnThenSlowWalkingThenThaw()
        {
            var h = IceBattle();
            var sim = h.Simulation;
            var player = h.State.GetUnit("player.test.01");
            for(int i=0;i<4;i++) sim.EndActiveTurn();
            Assert.False(sim.IsUnitFrozen(player.UnitId));
            Assert.AreEqual(90,player.Health);
            float Walk()
            {
                float x=player.Position.x;
                sim.Walk(1,0);
                for(int i=0;i<30;i++) sim.Tick(1f/60);
                sim.Walk(0,0);
                return player.Position.x-x;
            }
            float onIce = Walk();
            sim.EndActiveTurn();
            sim.EndActiveTurn();
            Assert.True(sim.Front.Warning);
            Assert.False(sim.OnFront(player.UnitId));
            Assert.AreEqual(90,player.Health);
            float dry = Walk();
            Assert.Greater(dry,.6f);
            Assert.AreEqual(.3f,onIce/dry,.09f);
        }

        [Test]
        public void FrostFront_LostShelfDoesNotRetargetCrater()
        {
            var h = IceBattle();
            h.Terrain.ApplyCrater(new Vector2(-3,-1),1f);
            h.Simulation.EndActiveTurn();
            h.Simulation.EndActiveTurn();
            Assert.False(h.Simulation.OnFront("player.test.01"));
            Assert.AreEqual(100,h.State.GetUnit("player.test.01").Health);
        }

        [Test]
        public void FrostFront_OnlyChecksFeetAtImpactAndAffectsBothSides()
        {
            var h = IceBattle();
            var player = h.State.GetUnit("player.test.01");
            var opponent = h.State.GetUnit("opponent.test.01");
            h.Simulation.EndActiveTurn();
            var a = player.Position;
            var b = opponent.Position;
            h.Motors[player.UnitId].Teleport(b);
            h.Motors[opponent.UnitId].Teleport(a);
            player.MoveTo(b);
            opponent.MoveTo(a);
            SettleUnits(h);
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(100,player.Health);
            Assert.AreEqual(90,opponent.Health);
            Assert.IsTrue(h.Simulation.IsUnitFrozen(opponent.UnitId));
            h.Simulation.EndActiveTurn();
            Assert.False(h.Simulation.CanUseMovement());
            h.Simulation.EndActiveTurn();
            Assert.False(h.Simulation.IsUnitFrozen(opponent.UnitId));
        }

        [Test]
        public void FrostFront_LethalHitEndsBattleBeforeNewTurn()
        {
            var h = IceBattle();
            h.State.GetUnit("player.test.01").ApplyDamage(91,"test");
            h.Simulation.EndActiveTurn();
            h.Simulation.EndActiveTurn();
            Assert.AreEqual(BattleTeamId.Opponent,h.Simulation.Result.WinningTeam);
            Assert.AreEqual(2,h.State.Turn.TurnNumber);
        }

        [Test]
        public void FrostFront_DisabledByDefaultAndExclusiveWithWind()
        {
            var h = CreateHarness(CreateWeapon("weapon.test.arc"));
            Assert.Null(h.Simulation.Front);
            h.State.ConfigureWind(33,1);
            h.Simulation.EnableFrostFront();
            Assert.Null(h.Simulation.Front);
        }

        [Test]
        public void FrostFront_SharedA4OverlayIsOpaqueWithClearMargins()
        {
            var sprite = Resources.Load<Sprite>("Visuals/frozen_feet");
            Assert.IsNotNull(sprite, "Missing shared A4 sprite for frozen fighters.");
            var texture = sprite.texture;
            Assert.LessOrEqual(texture.width, 512);
            var rt = RenderTexture.GetTemporary(texture.width, texture.height);
            var old = RenderTexture.active;
            var pixels = new Texture2D(texture.width, texture.height);
            try
            {
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                Assert.Greater(pixels.GetPixelBilinear(.5f, .5f).a, .9f);
                Assert.Less(pixels.GetPixel(0, 0).a, .01f);
            }
            finally
            {
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(pixels);
            }
        }
    }
}
