#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Core;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Weapons;
using NUnit.Framework;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed partial class StarterWeaponsBattleSmokeTests
    {
        [UnityTest]
        public IEnumerator CapturePlasmaSwordShopPreview()
        {
            var directory = Environment.GetEnvironmentVariable("GAME_SHOP_PREVIEW_CAPTURE");
            if (string.IsNullOrEmpty(directory))
                Assert.Ignore("Set GAME_SHOP_PREVIEW_CAPTURE to export the shop gameplay loop.");

            var previousDroid = GameSessionContext.SelectedDroidId;
            var previousDelta = Time.captureDeltaTime;
            var previousTarget = RenderTexture.active;
            const int width = 1280;
            const int height = 720;
            const int fps = 30;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Time.captureDeltaTime = 1f / fps;
                GameSessionContext.ConfigureWeaponAuditRange();
                GameSessionContext.SelectDroid("raccoon");
                GameSessionContext.SelectMission(0, 1, "shop-preview", "arena.desert-sci-fi",
                    new[] { "weapon.plasma-sword" }, null, null, null, null, null, 0, null, 0, false);
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Battle);
                var battle = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                battle.enabled = false;
                Set(battle, "_firstBattleGuide", null);

                var simulation = Get<BattleSimulation>(battle, "_simulation");
                var inventory = Get<WeaponInventoryRuntime>(battle, "_inventory");
                var player = simulation.State.GetLivingUnits(BattleTeamId.Player)[0];
                var opponent = simulation.State.GetLivingUnits(BattleTeamId.Opponent)[0];
                Assert.That(player.Species, Is.EqualTo("raccoon"));
                int swordIndex = inventory.Weapons.ToList().FindIndex(w => w.WeaponId == "weapon.plasma-sword");
                Assert.That(swordIndex, Is.GreaterThanOrEqualTo(0));
                Invoke(battle, "OnHudWeaponSelected", swordIndex);

                var motors = Get<Dictionary<string, UnitMotor>>(battle, "_unitMotors");
                var grid = Get<BattleTerrain>(battle, "_battleTerrain").Grid;
                float feetOffset = player.Position.y - motors[player.UnitId].BodyBounds.yMin;
                float floor = 0f;
                float opponentFloor = 0f;
                float x = 0f;
                float best = float.PositiveInfinity;
                for (float candidate = grid.WorldMinX + 1.5f; candidate < grid.WorldMaxX - 5f; candidate += .25f)
                {
                    if (!FindFloor(candidate, out float startFloor))
                        continue;
                    var floors = new float[10];
                    if (!Enumerable.Range(0, floors.Length).All(step =>
                        FindFloor(candidate + (step + 1) * .335f, out floors[step])
                        && Mathf.Abs(floors[step] - startFloor) < .28f))
                        continue;
                    float score = Mathf.Abs(candidate - player.Position.x) * .12f
                        + floors.Sum(y => Mathf.Abs(y - startFloor));
                    if (score >= best)
                        continue;
                    (x, floor, opponentFloor, best) = (candidate, startFloor, floors[^1], score);
                }
                Assert.That(float.IsPositiveInfinity(best), Is.False, "The two units need a clear, level stretch of desert.");
                var start = new Vector2(x, floor + feetOffset + .02f);
                Position(player, start, 1);
                Position(opponent, new Vector2(x + 3.35f, opponentFloor + feetOffset + .02f), -1);
                Invoke(battle, "RefreshUnitViews");

                var camera = Get<Camera>(battle, "_camera");
                camera.orthographicSize = 2.25f;
                camera.transform.position = new Vector3(x + 2.2f, floor + .82f, camera.transform.position.z);
                camera.targetTexture = target;
                int health = opponent.Health;
                bool fired = false;
                Directory.CreateDirectory(directory);
                using var encoder = new MediaEncoder(Path.Combine(directory, "plasma_sword.mp4"), new VideoTrackAttributes
                {
                    frameRate = new MediaRational(fps),
                    width = width,
                    height = height
                });

                for (int frame = 0; frame < fps * 4; frame++)
                {
                    if (frame >= 10 && !fired)
                    {
                        if (opponent.Position.x - player.Position.x > 1.26f)
                            simulation.Walk(1, 1f / fps);
                        else
                        {
                            simulation.Walk(0, 1f / fps);
                            Set(battle, "_aimState", new AimState(player.Position, Vector2.right, 1f, false));
                            Invoke(battle, "Fire");
                            fired = true;
                        }
                    }

                    simulation.Tick(1f / fps);
                    Invoke(battle, "RefreshUnitViews");
                    yield return null;
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    image.Apply();
                    encoder.AddFrame(image);
                    if (frame is 24 or 42 or 68)
                        File.WriteAllBytes(Path.Combine(directory, $"sword-{frame}.png"), image.EncodeToPNG());
                }
                camera.targetTexture = null;
                Assert.That(fired, Is.True);
                Assert.That(opponent.Health, Is.LessThan(health), "The actual melee simulation must land the strike.");

                bool FindFloor(float at, out float y) => grid.TryFindSurfaceBelow(at,
                    grid.WorldMaxY - grid.CellSize.y, grid.WorldMaxY - grid.WorldMinY, out y);

                void Position(BattleUnitState unit, Vector2 location, int facing)
                {
                    motors[unit.UnitId].Teleport(location);
                    unit.MoveTo(location);
                    unit.SetFacing(facing);
                }
            }
            finally
            {
                GameSessionContext.ConfigureWeaponAuditRange();
                GameSessionContext.SelectDroid(previousDroid);
                Time.captureDeltaTime = previousDelta;
                RenderTexture.active = previousTarget;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(image);
            }
        }
    }
}
#endif
