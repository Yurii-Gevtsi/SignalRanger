using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Core;
using Game.Core.Modes;
using Game.Core.Battle;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Core.Localization;
using Game.Gameplay.Battle.Arenas;
using Game.Gameplay.Battle.AI;
using Game.Gameplay.Battle.AI.Ballistics;
using Game.Gameplay.Battle.AI.Movement;
using Game.Gameplay.Battle.Domain;
using Game.Gameplay.Battle.Feedback;
using Game.Gameplay.Battle.Motion;
using Game.Gameplay.Battle.Net;
using Game.Gameplay.Battle.Projectiles;
using Game.Gameplay.Battle.Results;
using Game.Gameplay.Battle.Runtime;
using Game.Gameplay.Battle.Simulation;
using Game.Gameplay.Battle.Terrain;
using Game.Gameplay.Battle.Units;
using Game.Gameplay.Battle.Visuals;
using Game.Gameplay.Battle.Weapons;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Game.Gameplay.Battle.Assembly
{
    public sealed partial class BattleSceneController
    {
        private readonly Dictionary<int, (ProjectileFlightTrail Trail, Transform Body, Vector2 Nozzle)> _projectileTrails = new();
        private GameObject _flightTrailRoot;
        private ProjectileFlightTrail _harpoonTrail;

        private Vector2 SpawnRocketFlame(SpriteRenderer bodyRenderer, Vector2 nozzle, float tailScale, bool emitting)
        {
            var sprite = LoadCenteredTextureSprite(RocketTrailResourcePath, "Rocket Exhaust Trail");
            if (bodyRenderer.sprite == null) return Vector2.zero;
            var attachment = Vector2.Scale((Vector2)bodyRenderer.sprite.bounds.extents, nozzle);
            if (sprite == null) return attachment;

            var tail = new GameObject("Rocket Nozzle Flame");
            tail.transform.SetParent(bodyRenderer.transform, false);
            // The nozzle is measured from the canvas centre in half-extents. The bright end of the
            // exhaust sprite is on the right, so its local +X axis points back toward the body.
            var forward = -nozzle.normalized;
            tail.transform.localScale = new Vector3(tailScale * .54f, tailScale * .78f, 1f);
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg);
            tail.transform.localPosition = attachment - forward * (sprite.bounds.extents.x * tail.transform.localScale.x * .98f);
            var renderer = tail.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = bodyRenderer.sortingOrder - 1;
            tail.SetActive(emitting);
            return attachment;
        }

        private ProjectileFlightTrail CreateFlightTrail(ProjectileFlightTrail.Style style)
        {
            if (!_flightTrailRoot)
            {
                _flightTrailRoot = new GameObject("Projectile Flight Trails");
                _arenaObjects.Add(_flightTrailRoot);
            }
            var trail = new GameObject(style + " Flight Trail").AddComponent<ProjectileFlightTrail>();
            trail.transform.SetParent(_flightTrailRoot.transform, false);
            trail.Initialize(style);
            return trail;
        }

        private void StartProjectileFlightTrail(SimProjectile projectile, SpriteRenderer body, WeaponDefinition weapon)
        {
            var weaponId = weapon?.WeaponId;
            var style = ResolveFlightTrail(projectile.Definition.ProjectileId, weaponId);
            if (!style.HasValue) return;

            Vector2 nozzle = style == ProjectileFlightTrail.Style.Exhaust ? weaponId switch
            {
                "weapon.sky-hook" => SpawnRocketFlame(body, Vector2.down * .83f, 1f, !projectile.IsSkyHookArming),
                "weapon.nuclear-charge" => SpawnRocketFlame(body, new Vector2(.52f, .52f), .55f, true),
                _ => SpawnRocketFlame(body, Vector2.left * .56f, 1.35f, true)
            } : Vector2.zero;
            var trail = CreateFlightTrail(style.Value);
            trail.Follow(body.transform.TransformPoint(nozzle), !projectile.IsSkyHookArming);
            _projectileTrails.Add(projectile.Id, (trail, body.transform, nozzle));
        }

        private static ProjectileFlightTrail.Style? ResolveFlightTrail(string projectileId, string weaponId)
        {
            // The dropped bomb and discharged bolt have their own trails. Their carrier bodies do not.
            if (projectileId is "projectile.weapon.bomber.bomb" or "projectile.weapon.ufo-carrier.fall")
                return ProjectileFlightTrail.Style.Air;
            if (projectileId == "projectile.weapon.guardian-drone.shot") return ProjectileFlightTrail.Style.Electric;
            if (projectileId.StartsWith("projectile.weapon.missle.cluster.", System.StringComparison.Ordinal))
                return ProjectileFlightTrail.Style.Air;

            return weaponId switch
            {
                "weapon.bur-rocket" or "weapon.missle" or "weapon.orbital-rocket"
                    or "weapon.sky-hook" or "weapon.nuclear-charge" => ProjectileFlightTrail.Style.Exhaust,
                "weapon.emp" => ProjectileFlightTrail.Style.Electric,
                "weapon.blaster-caset" or "weapon.impulse" or "weapon.granata" or "weapon.ion-shotgun"
                    or "weapon.titanium-disc" or "weapon.mortira" or "weapon.sticky-grenade" or "weapon.rail-rifle"
                    or "weapon.cryo-grenade" or "weapon.hopping-grenade" or "weapon.incendiary-grenade"
                    or "weapon.mine" or "weapon.spider-mine" or "weapon.freeze" or "weapon.toxic"
                    or "weapon.virus" or "weapon.repair-jammer" => ProjectileFlightTrail.Style.Air,
                _ => null
            };
        }

        private void FinishProjectileFlightTrail(int projectileId)
        {
            if (_projectileTrails.Remove(projectileId, out var trail)) trail.Trail.Finish();
        }

        private void UpdateHarpoonFlightTrail(bool flying, Vector2 position)
        {
            if (!flying)
            {
                if (_harpoonTrail) _harpoonTrail.Finish();
                _harpoonTrail = null;
                return;
            }
            if (!_harpoonTrail) _harpoonTrail = CreateFlightTrail(ProjectileFlightTrail.Style.Electric);
            _harpoonTrail.Follow(position);
        }

        private void ApplyProjectileVisualTransform(Transform projectileTransform, SimProjectile projectile)
        {
            var weapon = ResolveWeaponFromProjectileId(projectile.Definition.ProjectileId);
            var diameter = projectile.Definition.Radius * 2f;
            if (weapon == null)
            {
                projectileTransform.localScale = Vector3.one * diameter;
                return;
            }

            if (projectile.Definition.ProjectileId == GuardianDeployProjectileId)
            {
                projectileTransform.localScale = Vector3.one * GuardianPlacedVisualScale;
                return;
            }

            if (IsCopterBody(projectile.Definition.ProjectileId))
            {
                // The copter art is about 10 units across at 100 px/unit; it faces right and never rotates.
                projectileTransform.localScale = Vector3.one * 0.085f;
                projectileTransform.rotation = Quaternion.identity;
                return;
            }

            if (projectile.Definition.ProjectileId == "projectile.weapon.bomber.bomb")
            {
                // The capsule texture is already upright in the direction of the fall.
                projectileTransform.localScale = Vector3.one * .095f;
                projectileTransform.rotation = Quaternion.identity;
                return;
            }

            projectileTransform.localScale = ResolveProjectileVisualScale(weapon, diameter);
            if (weapon.WeaponId != "weapon.fpv-drone")
            {
                projectileTransform.rotation = Quaternion.Euler(0f, 0f,
                    Mathf.Atan2(projectile.Velocity.y, projectile.Velocity.x) * Mathf.Rad2Deg
                    + ResolveProjectileArtRotationOffset(weapon));
            }
        }

        /// <summary>The bomber and the carrier copters (and the carrier falling after its window) share one upright body look.</summary>
        private static bool IsCopterBody(string projectileId)
        {
            return projectileId == "projectile.weapon.bomber"
                || projectileId == "projectile.weapon.ufo-carrier"
                || projectileId == "projectile.weapon.ufo-carrier.fall";
        }

        /// <summary>Most flight skins face +X; the signal rocket art points up.</summary>
        private static float ResolveProjectileArtRotationOffset(WeaponDefinition weapon)
        {
            // The signal rocket points up; the nuclear bomb's nose points towards the lower left (225 degrees).
            return weapon?.WeaponId switch
            {
                "weapon.sky-hook" => -90f,
                "weapon.nuclear-charge" => 135f,
                _ => 0f
            };
        }

        private static Vector3 ResolveProjectileVisualScale(WeaponDefinition weapon, float diameter)
        {
            diameter *= 0.5f;
            return weapon.WeaponId switch
            {
                "weapon.blaster-caset" => Vector3.one * (diameter * 0.42f),
                // Plain black pellets; at the former 0.02 they could not be seen (owner decision 2026-10-09).
                "weapon.ion-shotgun" => Vector3.one * 0.08f,
                // blaster_shot is 1254 px wide (opaque bolt 781x241 px): this scale gives a bolt about 0.035 world units thick, close to a shotgun pellet.
                "weapon.rail-rifle" => Vector3.one * 0.0145f,
                "weapon.impulse" => Vector3.one * (diameter * 0.40572f),
                "weapon.freeze" => Vector3.one * (diameter * 0.315f),
                "weapon.mortira" => Vector3.one * (diameter * 0.36f),
                "weapon.guardian-drone" => Vector3.one * (diameter * 0.24f),
                // sky_hook is 1024 x 1536 px (15.4 world units tall at 100 px/unit); this makes the rocket about 0.75 tall.
                "weapon.sky-hook" => Vector3.one * 0.049f,
                "weapon.granata" => Vector3.one * (diameter * 0.35f),
                // The new grenade art has more empty canvas than the original
                // grenade. Its flight scale compensates for that so it matches
                // the intentionally smaller held presentation below.
                "weapon.sticky-grenade" => Vector3.one * (diameter * 0.455f),
                "weapon.hopping-grenade" => Vector3.one * (diameter * 0.455f),
                "weapon.cryo-grenade" => Vector3.one * (diameter * 0.455f),
                "weapon.incendiary-grenade" => Vector3.one * (diameter * 0.455f),
                "weapon.titanium-disc" => Vector3.one * (diameter * 0.85f),
                "weapon.laser-fence" => Vector3.one * (diameter * 0.35f),
                "weapon.teleport" => Vector3.one * (diameter * 0.72f),
                "weapon.swap-jump" => Vector3.one * (diameter * 0.72f),
                "weapon.toxic" => Vector3.one * (diameter * 1.05f),
                "weapon.emp" => new Vector3(diameter * 0.46f, diameter * 0.33f, 1f),
                "weapon.mine" => Vector3.one * (diameter * 0.55f),
                "weapon.bur-rocket" => Vector3.one * (diameter * 0.68f),
                "weapon.missle" => Vector3.one * (diameter * 1.25f),
                "weapon.orbital-rocket" => Vector3.one * (diameter * 1.1f),
                // nuclear_charge is 1254 px square (12.5 units at 100 px/unit); the bomb is drawn about 0.8 long.
                "weapon.nuclear-charge" => Vector3.one * 0.06f,
                "weapon.fpv-drone" => Vector3.one * (diameter * 1.4f),
                _ => Vector3.one * (diameter * 1.15f)
            };
        }

        private Color ResolveProjectileVisualColor(WeaponDefinition weapon)
        {
            if (weapon == null)
            {
                return Color.black;
            }

            return weapon.WeaponId == "weapon.ion-shotgun"
                ? Color.black
                : ProjectileWeaponEffect.GetProjectileColor(weapon.Role);
        }

        private Sprite ResolveProjectileSprite(SimProjectile projectile, WeaponDefinition weapon)
        {
            if (weapon == null)
            {
                return null;
            }

            if (projectile?.Definition != null && projectile.Definition.ProjectileId == "projectile.weapon.bomber.bomb")
            {
                return LoadWeaponIconSprite("bomber_pod");
            }

            // The thrown guardian body flies with the same skin it shows on the ground; only its bullet is small.
            if (projectile?.Definition != null && projectile.Definition.ProjectileId == GuardianDeployProjectileId)
            {
                return LoadWeaponIconSprite(ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId));
            }

            var spriteId = weapon.WeaponId switch
            {
                // These are explicit projectile sprites. Never substitute the held
                // weapon/evolution icon here: it makes the gun itself look as though
                // it was fired from the character.
                "weapon.blaster-caset" => "blaster_shot",
                "weapon.rail-rifle" => "blaster_shot",
                "weapon.impulse" => "impulse_shot",
                "weapon.mortira" => "mortira_shot",
                "weapon.guardian-drone" => "mortira_shot",
                "weapon.emp" => "emp_shot",
                "weapon.freeze" => "ice_shot",
                "weapon.toxic" => "toxic_shot",
                "weapon.missle" => MissileInFlightSpriteId,
                "weapon.orbital-rocket" => "orbital_rocket_fly",
                "weapon.nuclear-charge" => "nuclear_charge",
                "weapon.bur-rocket" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.bur" => "bur_lazer",
                "weapon.fire-gun" => "fire_shot_1",
                // The following launch their actual placed/thrown object. Their
                // rank-aware art is therefore the correct in-flight representation.
                "weapon.granata" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.sticky-grenade" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.hopping-grenade" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.cryo-grenade" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.incendiary-grenade" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.titanium-disc" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.laser-fence" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.mine" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.c4" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.heal" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                 "weapon.teleport" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                 "weapon.swap-jump" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.bonus-box" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.fpv-drone" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.repair-jammer" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.virus" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.sky-hook" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.spider-mine" => ResolveOwnerAwareEvolvedIconId(weapon, projectile.OwnerUnitId),
                "weapon.bomber" => "bomber_body",
                "weapon.ufo-carrier" => "ufo_carrier_body",
                _ => null
            };
            return LoadWeaponIconSprite(spriteId);
        }

        /// <summary>
        /// Rank/branch-aware icon for a weapon's in-flight/held visual, resolved from
        /// the progression of whichever side fired it.
        /// </summary>
        private string ResolveOwnerAwareEvolvedIconId(WeaponDefinition weapon, string ownerUnitId)
        {
            var isPlayerOwned = !string.IsNullOrWhiteSpace(ownerUnitId)
                && ownerUnitId.StartsWith("player.", System.StringComparison.Ordinal);
            var evolved = ResolveEvolvedIconId(
                weapon?.IconId,
                weapon,
                isPlayerOwned ? _playerProgression : _opponentProgression);
            if (!string.Equals(evolved, weapon?.IconId, System.StringComparison.Ordinal))
            {
                return evolved;
            }

            return weapon.IconId;
        }

        private WeaponDefinition ResolveWeaponFromProjectileId(string projectileId)
        {
            if (projectileId == "projectile.weapon.mine.deploy")
            {
                return _weaponsById.TryGetValue("weapon.mine", out var mine) ? mine : null;
            }

            if (projectileId == "projectile.weapon.laser-fence.deploy")
            {
                return _weaponsById.TryGetValue("weapon.laser-fence", out var laserFence) ? laserFence : null;
            }

            if (projectileId == "projectile.weapon.bomber.bomb")
            {
                return _weaponsById.TryGetValue("weapon.bomber", out var bomber) ? bomber : null;
            }

            if (projectileId == "projectile.weapon.ufo-carrier.fall")
            {
                return _weaponsById.TryGetValue("weapon.ufo-carrier", out var carrier) ? carrier : null;
            }

            // The thrown guardian body; without this it had no weapon and flew as a plain black ball.
            if (projectileId == GuardianDeployProjectileId || projectileId == "projectile.weapon.guardian-drone.shot")
            {
                return _weaponsById.TryGetValue("weapon.guardian-drone", out var guardian) ? guardian : null;
            }

            if (projectileId != null
                && (projectileId.StartsWith("projectile.weapon.mortira.fragment", System.StringComparison.Ordinal)
                    || projectileId.StartsWith("projectile.weapon.mortira.cascade.", System.StringComparison.Ordinal)))
            {
                return _weaponsById.TryGetValue("weapon.mortira", out var mortar) ? mortar : null;
            }

            if (projectileId != null
                && projectileId.StartsWith("projectile.weapon.missle.cluster.", System.StringComparison.Ordinal))
            {
                return _weaponsById.TryGetValue("weapon.missle", out var missile) ? missile : null;
            }

            if (!string.IsNullOrWhiteSpace(projectileId)
                && projectileId.StartsWith("projectile.", System.StringComparison.Ordinal))
            {
                var weaponId = projectileId.Substring("projectile.".Length);
                if (_weaponsById.TryGetValue(weaponId, out var weapon))
                {
                    return weapon;
                }
            }

            return null;
        }

        private void AddArsenalProjectileLayers(SimProjectile projectile, SpriteRenderer body)
        {
            switch (projectile.Definition.ProjectileId)
            {
                case "projectile.weapon.bomber":
                    for (var index = 0; index < 4; index++)
                    {
                        var pod = AddProjectilePart(body, "Bomb Pod " + index, "bomber_pod");
                        var extents = body.sprite.bounds.extents;
                        var specificY = index == 0 || index == 3 ? -.40f : -.44f;
                        pod.transform.localPosition = new Vector3(extents.x * (-.382f + .268f * index),
                            extents.y * specificY);
                        pod.transform.localScale = Vector3.one * .58f;
                    }
                    break;
                case "projectile.weapon.ufo-carrier":
                case "projectile.weapon.ufo-carrier.fall":
                    var claw = AddProjectilePart(body, "Carrier Claw", "ufo_carrier_claw");
                    claw.transform.localPosition = new Vector3(0f, -4.7f);
                    claw.transform.localScale = Vector3.one * .76f;
                    var line = new GameObject("Carrier Cable").AddComponent<LineRenderer>();
                    line.transform.SetParent(body.transform, false);
                    line.useWorldSpace = false;
                    line.sharedMaterial = body.sharedMaterial;
                    line.startColor = line.endColor = new Color(.64f, .71f, .74f);
                    line.widthMultiplier = .19f;
                    line.sortingOrder = body.sortingOrder - 1;
                    line.positionCount = 2;
                    line.SetPosition(0, Vector3.down * 2.95f);
                    line.SetPosition(1, claw.transform.localPosition);
                    break;
                case "projectile.weapon.hopping-grenade":
                    var hop = body.gameObject.AddComponent<HoppingGrenadeVisual>();
                    hop.Initialize(body, LoadWeaponIconSprite("hopping_grenade_open"),
                        LoadWeaponIconSprite("hopping_grenade_down"));
                    break;
            }
        }

        private SpriteRenderer AddProjectilePart(SpriteRenderer body, string partName, string iconId)
        {
            var renderer = new GameObject(partName).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(body.transform, false);
            renderer.sprite = LoadWeaponIconSprite(iconId);
            renderer.sortingOrder = body.sortingOrder + 1;
            return renderer;
        }

        private void SyncProjectileVisuals()
        {
            if (_simulation == null)
            {
                return;
            }

            foreach (var projectile in _simulation.Projectiles)
            {
                if (_projectileVisuals.TryGetValue(projectile.Id, out var projectileObject) && projectileObject != null)
                {
                    projectileObject.transform.position = projectile.Position;
                    if (projectileObject.transform.childCount > 0
                        && projectileObject.transform.GetChild(0).TryGetComponent<HoppingGrenadeVisual>(out var hopping))
                        hopping.Sync(projectile);
                    if (projectile.Definition.ProjectileId == "projectile.weapon.sky-hook"
                        && projectileObject.transform.childCount > 0)
                    {
                        var rocket = projectileObject.transform.GetChild(0);
                        if (rocket.childCount > 0) rocket.GetChild(0).gameObject.SetActive(!projectile.IsSkyHookArming);
                        var sprite = rocket.GetComponent<SpriteRenderer>().sprite;
                        rocket.localPosition = projectile.IsSkyHookArming
                            ? Vector3.up * GroundStandingLift(projectile.Position, sprite, rocket.localScale.y)
                            : Vector3.zero;
                    }
                    if (IsCopterBody(projectile.Definition.ProjectileId)
                        && projectileObject.transform.childCount > 0)
                    {
                        // The copter art faces right: it mirrors with the direction of travel.
                        var body = projectileObject.transform.GetChild(0);
                        var facing = projectile.Velocity.x < -0.05f ? -1f : projectile.Velocity.x > 0.05f ? 1f : Mathf.Sign(body.localScale.x);
                        body.localScale = new Vector3(Mathf.Abs(body.localScale.x) * facing, body.localScale.y, body.localScale.z);
                        if (projectile.Definition.ProjectileId == "projectile.weapon.bomber")
                        {
                            for (var i = 0; i < body.childCount; i++)
                                body.GetChild(i).gameObject.SetActive(i < _simulation.BomberBombsRemaining);
                        }
                        else if (body.childCount == 2)
                        {
                            var claw = body.GetChild(0);
                            var cable = body.GetChild(1).GetComponent<LineRenderer>();
                            // The existing cargo follows the controlled craft at its simulation anchor.
                            // Raise the rendered hull so the claw can visibly hang above the cargo.
                            var carrying = projectile.Definition.ProjectileId == "projectile.weapon.ufo-carrier"
                                && _simulation.CopterHasCargo;
                            var hullOffset = carrying ? .63f : 0f;
                            body.localPosition = Vector3.Lerp(body.localPosition, Vector3.up * hullOffset,
                                1f - Mathf.Exp(-16f * Time.deltaTime));
                            var clawY = carrying ? (.27f - body.localPosition.y) / body.localScale.y : -4.7f;
                            claw.localPosition = new Vector3(0f, Mathf.Min(-3.7f, clawY));
                            cable.SetPosition(1, claw.localPosition + Vector3.up * .85f);
                        }
                    }
                    else if (projectile.Definition.ProjectileId == "projectile.weapon.bomber.bomb"
                        || projectile.Definition.ProjectileId == GuardianDeployProjectileId)
                    {
                        // Keeps its pose (the bomb vertical, the thrown guardian upright); nothing to rotate.
                    }
                    else if (projectileObject.transform.childCount > 0
                        && projectile.Velocity.sqrMagnitude > 0.01f
                        && ResolveWeaponFromProjectileId(projectile.Definition.ProjectileId)?.WeaponId is not
                            ("weapon.fpv-drone" or "weapon.titanium-disc"))
                    {
                        var artOffset = ResolveProjectileArtRotationOffset(
                            ResolveWeaponFromProjectileId(projectile.Definition.ProjectileId));
                        projectileObject.transform.GetChild(0).rotation = Quaternion.Euler(0f, 0f,
                            Mathf.Atan2(projectile.Velocity.y, projectile.Velocity.x) * Mathf.Rad2Deg + artOffset);
                    }
                    if (_projectileTrails.TryGetValue(projectile.Id, out var trail))
                        trail.Trail.Follow(trail.Body.TransformPoint(trail.Nozzle), !projectile.IsSkyHookArming
                            && !projectile.IsRestingFuse && !projectile.IsAttachedToUnit
                            && projectile.Velocity.sqrMagnitude > .04f, confined: projectile.IsTraversingTerrain);
                }
            }

            var activeIds = new HashSet<int>(_simulation.Projectiles.Select(projectile => projectile.Id));
            foreach (var projectileId in _projectileVisuals.Keys.Where(id => !activeIds.Contains(id)).ToArray())
            {
                var visual = _projectileVisuals[projectileId];
                _projectileVisuals.Remove(projectileId);
                FinishProjectileFlightTrail(projectileId);
                _arenaObjects.Remove(visual);
                Destroy(visual);
            }
        }
    }
}
