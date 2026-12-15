using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Gameplay.Battle.Assembly;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Runtime;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class ProjectileFlightTrailTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [TestCase("projectile.weapon.bur-rocket", "weapon.bur-rocket", "Exhaust")]
        [TestCase("projectile.weapon.orbital-rocket", "weapon.orbital-rocket", "Exhaust")]
        [TestCase("projectile.weapon.missle.cluster.2", "weapon.missle", "Air")]
        [TestCase("projectile.weapon.mortira.fragment", "weapon.mortira", "Air")]
        [TestCase("projectile.weapon.emp", "weapon.emp", "Electric")]
        [TestCase("projectile.weapon.guardian-drone.shot", "weapon.guardian-drone", "Electric")]
        [TestCase("projectile.weapon.bomber.bomb", "weapon.bomber", "Air")]
        [TestCase("projectile.weapon.bomber", "weapon.bomber", null)]
        [TestCase("projectile.weapon.ufo-carrier", "weapon.ufo-carrier", null)]
        [TestCase("projectile.weapon.teleport", "weapon.teleport", null)]
        public void FlightTrailMatchesPhysicalPropulsion(string projectileId, string weaponId, string expected)
        {
            var resolve = typeof(BattleSceneController).GetMethod("ResolveFlightTrail", BindingFlags.NonPublic | BindingFlags.Static);
            var result = resolve.Invoke(null, new object[] { projectileId, weaponId });
            Assert.That(result?.ToString(), Is.EqualTo(expected));
        }

        [UnityTest]
        public IEnumerator BattleProjectilesLeaveDistinctWorldSpaceTrailsThatFadeAfterImpact()
        {
            AppServices.Initialize();
            var saveSlot = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var previous = AppServices.SaveService;
            var oldSpecies = GameSessionContext.SelectedDroidId;
            var oldCaptureDelta = Time.captureDeltaTime;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json"));
            var data = save.LoadOrCreate().Data;
            data.settings.hasSelectedLanguage = true;
            data.settings.adminModeEnabled = true;
            save.Save(data);
            try
            {
                saveSlot.SetValue(null, save);
                GameSessionContext.SelectDroid("raccoon");
                yield return OpenTestRaid();

                var controller = UnityEngine.Object.FindAnyObjectByType<BattleSceneController>();
                var simulation = (BattleSimulation)typeof(BattleSceneController).GetField("_simulation", Private).GetValue(controller);
                var terrain = ((BattleTerrain)typeof(BattleSceneController).GetField("_battleTerrain", Private).GetValue(controller)).Grid;
                var terrainBeforeShot = new bool[terrain.Width, terrain.Height];
                for (int y = 0; y < terrain.Height; y++)
                    for (int x = 0; x < terrain.Width; x++)
                        terrainBeforeShot[x, y] = terrain.IsSolidCell(x, y);

                bool WasSolid(Vector2 point)
                {
                    var cell = terrain.WorldToCell(point);
                    return cell.x >= 0 && cell.x < terrain.Width && cell.y >= 0 && cell.y < terrain.Height
                        && terrainBeforeShot[cell.x, cell.y];
                }

                var select = typeof(BattleSceneController).GetMethod("OnHudWeaponSelected", Private);
                var fire = typeof(BattleSceneController).GetMethod("Fire", Private);
                var aimState = typeof(BattleSceneController).GetField("_aimState", Private);
                var player = simulation.State.GetUnit(simulation.State.Turn.ActiveUnitId);
                Assert.That(player.TeamId, Is.EqualTo(BattleTeamId.Player));
                var enemy = simulation.State.GetLivingUnits(BattleTeamId.Opponent)
                    .OrderBy(unit => Vector2.SqrMagnitude(unit.Position - player.Position)).First();
                var view = GameObject.Find(player.UnitId).GetComponentInChildren<BattleUnitView>();
                var shootDirection = Mathf.Sign(enemy.Position.x - player.Position.x);
                var camera = Camera.main;
                var canvas = UnityEngine.Object.FindObjectsByType<Canvas>()
                    .FirstOrDefault(root => root.isRootCanvas && root.renderMode == RenderMode.ScreenSpaceOverlay);
                bool capture = Environment.GetEnvironmentVariable("GAME_FLIGHT_TRAIL_CAPTURE") == "1";
                Time.captureDeltaTime = 1f / 30f;

                foreach (var shot in new[] { ("weapon.bur-rocket", "Exhaust", .47f), ("weapon.impulse", "Air", .66f), ("weapon.emp", "Electric", .12f) })
                {
                    var (weapon, style, elevation) = shot;
                    var weapons = simulation.ActiveInventory.Weapons.ToList();
                    int index = weapons.FindIndex(candidate => candidate.WeaponId == weapon);
                    Assert.That(index, Is.GreaterThanOrEqualTo(0), weapon);
                    select.Invoke(controller, new object[] { index });
                    yield return null;
                    var aim = new AimState(view.FirePoint.position, new Vector2(shootDirection, elevation), 10.5f, true);
                    aimState.SetValue(controller, aim);
                    camera.orthographicSize = 4.45f;
                    camera.transform.position = new Vector3(player.Position.x + shootDirection * 4.7f,
                        player.Position.y + 1.6f, camera.transform.position.z);
                    if (capture) CampaignCombatTextTests.Capture(camera, canvas, $"flight-trails/{style}/000");
                    fire.Invoke(controller, null);

                    bool sawProjectile = false, sawTrailInFlight = false, sawFadeAfterImpact = false;
                    bool drilledTerrain = false, emergedFromTunnel = false, sawTunnelSmoke = false;
                    for (int frame = 1; frame <= 100; frame++)
                    {
                        yield return null;
                        if (weapon == "weapon.emp")
                            Assert.That(UnityEngine.Object.FindAnyObjectByType<ArcDischargeVisual>(), Is.Null,
                                "The EMP sphere only leaves detached sparks during flight and impact.");
                        var projectile = simulation.Projectiles.FirstOrDefault(round => round.OwnerUnitId == player.UnitId);
                        var trail = GameObject.Find(style + " Flight Trail")?.GetComponent<MeshFilter>();
                        bool trailVisible = trail && trail.sharedMesh.vertexCount > 0;
                        if (projectile != null)
                        {
                            sawProjectile = true;
                            emergedFromTunnel |= drilledTerrain && !projectile.IsTraversingTerrain;
                            drilledTerrain |= projectile.IsTraversingTerrain;
                            if (trailVisible && trail.sharedMesh.bounds.size.x > .35f)
                            {
                                float behind = (projectile.Position.x - trail.sharedMesh.bounds.center.x) * shootDirection;
                                sawTrailInFlight |= behind > .18f;
                            }
                            if (trailVisible && projectile.IsTraversingTerrain && !sawTunnelSmoke)
                            {
                                var vertices = trail.sharedMesh.vertices;
                                var colors = trail.sharedMesh.colors32;
                                var boreDirection = projectile.Velocity.normalized * .14f;
                                for (int vertex = 0; vertex < vertices.Length && !sawTunnelSmoke; vertex++)
                                {
                                    Vector2 point = trail.transform.TransformPoint(vertices[vertex]);
                                    sawTunnelSmoke = colors[vertex].a > 50 && !terrain.IsSolidWorld(point)
                                        && WasSolid(point - boreDirection) && WasSolid(point + boreDirection)
                                        && terrain.IsSolidWorld(point + Vector2.up * .33f)
                                        && terrain.IsSolidWorld(point - Vector2.up * .33f);
                                }
                            }
                        }
                        else if (sawProjectile) sawFadeAfterImpact |= trailVisible;
                        if (capture) CampaignCombatTextTests.Capture(camera, canvas, $"flight-trails/{style}/{frame:D3}");
                        if (frame >= 24 && sawFadeAfterImpact && !trail) break;
                    }

                    Assert.That(sawProjectile, Is.True, weapon);
                    Assert.That(sawTrailInFlight, Is.True, style + " stays behind the moving projectile at its previous world positions.");
                    Assert.That(sawFadeAfterImpact, Is.True, style + " continues to fade after the projectile disappears.");
                    Assert.That(GameObject.Find(style + " Flight Trail"), Is.Null, style + " is cleaned up after fading.");
                    if (weapon == "weapon.bur-rocket")
                    {
                        Assert.That(emergedFromTunnel, Is.True, "The fixture must enter and leave a real destructible wall.");
                        Assert.That(sawTunnelSmoke, Is.True, "Visible exhaust occupies the open tunnel while the rocket is drilling.");
                    }
                }

                int harpoon = simulation.ActiveInventory.Weapons.ToList().FindIndex(weapon => weapon.WeaponId == "weapon.electric-harpoon");
                Assert.That(harpoon, Is.GreaterThanOrEqualTo(0));
                select.Invoke(controller, new object[] { harpoon });
                yield return null;
                aimState.SetValue(controller, new AimState(view.FirePoint.position, new Vector2(shootDirection, .3f), 12f, true));
                if (capture) CampaignCombatTextTests.Capture(camera, canvas, "flight-trails/Harpoon/000");
                fire.Invoke(controller, null);
                bool sawHarpoonTether = false;
                for (int frame = 1; frame <= 30; frame++)
                {
                    yield return null;
                    var tether = GameObject.Find("Electric Harpoon Tether").GetComponent<LineRenderer>();
                    var hook = GameObject.Find("Electric Harpoon Hook");
                    if (hook && simulation.HasPlayerElectricHarpoon && tether.enabled && tether.positionCount == 2)
                    {
                        var end = tether.GetPosition(1);
                        sawHarpoonTether |= Vector3.Distance(tether.GetPosition(0), end) > .35f
                            && Vector2.Distance(end, hook.transform.position) < .05f;
                    }
                    if (capture) CampaignCombatTextTests.Capture(camera, canvas, $"flight-trails/Harpoon/{frame:D3}");
                }
                Assert.That(sawHarpoonTether, Is.True, "The harpoon retains a continuous tether to its hook.");
            }
            finally
            {
                Time.captureDeltaTime = oldCaptureDelta;
                saveSlot.SetValue(null, previous);
                GameSessionContext.SelectDroid(oldSpecies);
                AppServices.Session.SelectNextMission();
                save.Delete();
            }
        }

        internal static IEnumerator OpenTestRaid()
        {
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
            MenuSceneController.EnsureCreated();
            yield return null;
            foreach (var name in new[] { "Rewards Back", "Daily Login Close", "Arsenal Back" })
                if (GameObject.Find(name)) Click(name);
            foreach (var name in new[] { "Play Button", "Campaign Mode Tab Raid", "Raid Test", "Start Raid" })
            {
                Click(name);
                yield return null;
            }

            var timeout = Time.realtimeSinceStartup + 45f;
            while (SceneManager.GetActiveScene().name != GameSceneNames.Battle && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(GameSceneNames.Battle));
            yield return null;
            Assert.That(GameSessionContext.IsAdminTestRaid, Is.True);
        }

        private static void Click(string name)
        {
            var button = GameObject.Find(name)?.GetComponent<Button>();
            Assert.That(button && button.interactable, Is.True, name);
            button.onClick.Invoke();
        }
    }
}
