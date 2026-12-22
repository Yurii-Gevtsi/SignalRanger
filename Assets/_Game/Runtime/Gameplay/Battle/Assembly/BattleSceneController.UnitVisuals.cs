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
        private BattleUnitView CreateUnitView(BattleUnitState state)
        {
            var bodyHeight = ArchetypeFor(state.TeamId).BodyHeight;
            var unitObject = new GameObject(state.UnitId);
            unitObject.transform.position = state.Position;

            if (state.TeamId == BattleTeamId.Opponent && GameSessionContext.IsSalvageEncounter)
            {
                var frames = Resources.LoadAll<Sprite>("Visuals/Characters/Salvage/Walk")
                    .OrderBy(frame => frame.name, System.StringComparer.Ordinal).ToArray();
                if (frames.Length > 0)
                {
                    return CreateBossView(unitObject, bodyHeight, frames, true);
                }
            }

            var opponentSkin = state.TeamId == BattleTeamId.Opponent && GameSessionContext.IsQuarryMinerEncounter
                ? "quarry_miner"
                : state.TeamId == BattleTeamId.Opponent && GameSessionContext.IsHunterEncounter
                    ? "hunter" : GetSigmaFighterSkin(state);
            if (state.TeamId == BattleTeamId.Player || state.Species == "robot" || GameSessionContext.SelectedBattleMode == BattleMode.Pvp || opponentSkin != null)
            {
                var id = state.TeamId == BattleTeamId.Player ? state.Species ?? GameSessionContext.SelectedDroidId :
                    state.Species ?? GameSessionContext.SelectedPvpOpponent?.DroidId;
                string skinId = opponentSkin ?? RoundFighterRig.PlayableId(id);
                var (helmet, body) = state.TeamId == BattleTeamId.Player
                    ? PortalHeadwearVisuals.Resolve(PortalHeadwearVisuals.EquippedSet(_equippedGear), skinId)
                    : default;
                var fighter = RoundFighterRig.Create(unitObject.transform, skinId, bodyHeight,
                    headwear: helmet, helmetedBody: body);
                if (state.TeamId == BattleTeamId.Player || skinId is "robot" or "alien")
                    fighter.EnableCombatExpressions(skinId, state.TeamId == BattleTeamId.Opponent ? CombatExpressionMode.DamageOnly : _adminTestBattle
                        ? CombatExpressionMode.RaidPreview : CombatExpressionMode.Ambient);
                if (state.TeamId == BattleTeamId.Player)
                    PortalEquipmentVisuals.Apply(fighter, _equippedGear);
                fighter.transform.localPosition = Vector3.down * (bodyHeight * .5f);
                fighter.BindBattleGround(_battleTerrain.TryFindVisibleSoleSurface);
                var modularView = unitObject.AddComponent<BattleUnitView>();
                modularView.SetPreserveSpriteColor(true);
                modularView.SetArtFacing(1);
                modularView.SetVisualRoot(fighter.transform);
                if (opponentSkin == null)
                {
                    modularView.SetHealthLabelPositionY(_adminTestBattle ? .95f : 1.3f);
                    modularView.SetHealthLabelScale(_adminTestBattle ? .08f : .15f);
                }
                return modularView;
            }

            if (state.TeamId == BattleTeamId.Opponent && GameSessionContext.SelectedBattleMode == BattleMode.Bosses &&
                LoadSpriteResource(GameSessionContext.BossDroidRig) is Sprite illustratedBoss)
                return CreateBossView(unitObject, bodyHeight, new[] { illustratedBoss }, false);

            var rigPrefab = GetUnitRigPrefab(state.TeamId);
            var skin = rigPrefab != null ? null : GetUnitSkin(state.TeamId);
            GameObject rigInstance = null;
            if (rigPrefab != null)
            {
                rigInstance = Object.Instantiate(rigPrefab, unitObject.transform);
                rigInstance.name = "Rig Visual";
                var spriteOffset = _visualTheme != null ? _visualTheme.UnitSpriteOffset : Vector2.zero;
                var spriteScale = _visualTheme != null ? _visualTheme.UnitSpriteScale : Vector2.one;
                rigInstance.transform.localPosition = new Vector3(spriteOffset.x, spriteOffset.y, 0f);
                rigInstance.transform.localScale = new Vector3(spriteScale.x, spriteScale.y, 1f);
                ApplyKnownRigLayoutOverrides(rigInstance.transform, state.TeamId);
            }
            else if (skin == null)
            {
                var bodyObject = new GameObject("Body Visual");
                bodyObject.transform.SetParent(unitObject.transform);
                bodyObject.transform.localScale = new Vector3(0.72f, bodyHeight, 1f);

                var renderer = bodyObject.AddComponent<SpriteRenderer>();
                renderer.sprite = _circleSprite;
                renderer.sortingOrder = 20;
            }
            else
            {
                var bodyObject = new GameObject("Body Visual");
                bodyObject.transform.SetParent(unitObject.transform);
                var spriteOffset = _visualTheme != null ? _visualTheme.UnitSpriteOffset : Vector2.zero;
                var spriteScale = _visualTheme != null ? _visualTheme.UnitSpriteScale : Vector2.one;
                bodyObject.transform.localPosition = new Vector3(spriteOffset.x, spriteOffset.y, 0f);
                bodyObject.transform.localScale = new Vector3(spriteScale.x, spriteScale.y, 1f);

                var renderer = bodyObject.AddComponent<SpriteRenderer>();
                renderer.sprite = skin;
                renderer.color = Color.white;
                renderer.sortingOrder = 20;
            }

            var view = unitObject.AddComponent<BattleUnitView>();
            view.SetPreserveSpriteColor(skin != null || rigInstance != null);
            if ((skin != null || rigInstance != null) && _visualTheme != null)
            {
                view.SetArtFacing(UsesPlayerArt(state.TeamId)
                    ? _visualTheme.PlayerSkinFacingDirectionX
                    : _visualTheme.OpponentSkinFacingDirectionX);
            }

            if (rigInstance != null)
            {
                view.SetVisualRoot(rigInstance.transform);
            }

            if (UsesPlayerArt(state.TeamId))
            {
                view.SetHealthLabelPositionY(1.3f);
                view.SetHealthLabelScale(0.15f);
            }

            return view;
        }

        private static BattleUnitView CreateBossView(GameObject unitObject, float bodyHeight, Sprite[] frames, bool salvage)
        {
            var body = new GameObject("Body Visual");
            body.transform.SetParent(unitObject.transform, false);
            body.transform.localScale = salvage ? Vector3.one : Vector3.one * (bodyHeight / frames[0].bounds.size.y);
            var renderer = body.AddComponent<SpriteRenderer>();
            renderer.sprite = frames[0];
            renderer.sortingOrder = 20;

            var view = unitObject.AddComponent<BattleUnitView>();
            view.SetTrackFrames(renderer, frames);
            view.SetPreserveSpriteColor(true);
            view.SetArtFacing(1);
            // The open fork sits left of centre, just below the middle of the hull.
            if (salvage) view.SetWeaponPresentation(Vector2.one, new Vector2(0.114f, -0.007f), 0f);
            else view.SetWeaponPresentation(Vector2.one * 0.60f, new Vector2(-0.03f, -0.055f) * bodyHeight, 0f);
            return view;
        }

        private void ApplyKnownRigLayoutOverrides(Transform rigRoot, BattleTeamId teamId)
        {
            if (rigRoot == null || _visualTheme == null)
            {
                return;
            }

            var resourcePath = UsesPlayerArt(teamId)
                ? _visualTheme.PlayerRigResourcePath
                : _visualTheme.OpponentRigResourcePath;
            if (resourcePath != DroidRigResourcePath)
            {
                return;
            }

            var body = rigRoot.Find("Body");
            if (body == null)
            {
                return;
            }

            var position = body.localPosition;
            body.localPosition = new Vector3(position.x, DroidBodyLocalY, position.z);
        }

        private void UpdateRopeVisual()
        {
            if (_ropeLine == null || _simulation == null || !_simulation.HasPlayerRopeTraversal)
            {
                if (_ropeLine != null) _ropeLine.enabled = false;
                if (_ropeHookVisual != null) _ropeHookVisual.SetActive(false);
                return;
            }

            var presenter = GetPresenter(BattleTeamId.Player);
            if (presenter == null)
            {
                return;
            }

            var hookPosition = _simulation.RopeHookPosition;
            _ropeLine.enabled = true;
            presenter.SetWeaponAim(hookPosition - (Vector2)presenter.View.transform.position);
            _ropeLine.SetPosition(0, presenter.View.WeaponMuzzlePosition);
            _ropeLine.SetPosition(1, hookPosition);
            if (_ropeHookVisual == null)
            {
                _ropeHookVisual = new GameObject("Rope Hook");
                _arenaObjects.Add(_ropeHookVisual);
                _ropeHookVisual.AddComponent<SpriteRenderer>();
                var renderer = _ropeHookVisual.GetComponent<SpriteRenderer>();
                renderer.sortingOrder = 32;
                _ropeHookVisual.transform.localScale = Vector3.one * 0.045f;
            }

            var hookRenderer = _ropeHookVisual.GetComponent<SpriteRenderer>();
            var hookSprite = LoadWeaponIconSprite(RopeHookSpriteId);
            if (hookRenderer != null && hookSprite != null && hookRenderer.sprite != hookSprite)
            {
                hookRenderer.sprite = hookSprite;
            }

            _ropeHookVisual.SetActive(true);
            _ropeHookVisual.transform.position = hookPosition;
            var hookDirection = _simulation.RopeHookDirection;
            if (hookDirection.sqrMagnitude > 0.0001f)
            {
                _ropeHookVisual.transform.rotation = Quaternion.Euler(0f, 0f,
                    Mathf.Atan2(hookDirection.y, hookDirection.x) * Mathf.Rad2Deg);
            }
        }

        private void UpdateElectricHarpoonVisual()
        {
            if (_electricHarpoonLine == null || _simulation == null || !_simulation.HasPlayerElectricHarpoon)
            {
                UpdateHarpoonFlightTrail(false, Vector2.zero);
                if (_electricHarpoonLine != null) _electricHarpoonLine.enabled = false;
                if (_electricHarpoonExtraLine != null) _electricHarpoonExtraLine.enabled = false;
                if (_electricHarpoonHookVisual != null) _electricHarpoonHookVisual.SetActive(false);
                return;
            }

            var presenter = GetPresenter(BattleTeamId.Player);
            if (presenter == null)
            {
                return;
            }

            var hookPosition = _simulation.ElectricHarpoonHookPosition;
            UpdateHarpoonFlightTrail(!_simulation.IsPlayerElectricHarpoonAttached, hookPosition);
            _electricHarpoonLine.enabled = true;
            _electricHarpoonLine.SetPosition(0, presenter.View.WeaponMuzzlePosition);
            _electricHarpoonLine.SetPosition(1, hookPosition);
            var extraTargets = _simulation.ElectricHarpoonExtraTargets;
            if (_electricHarpoonExtraLine != null)
            {
                // The double grab holds a second droid on its own taut rope.
                _electricHarpoonExtraLine.enabled = extraTargets.Count > 0;
                if (extraTargets.Count > 0)
                {
                    _electricHarpoonExtraLine.SetPosition(0, presenter.View.WeaponMuzzlePosition);
                    _electricHarpoonExtraLine.SetPosition(1, extraTargets[0]);
                }
            }
            if (_electricHarpoonHookVisual == null)
            {
                _electricHarpoonHookVisual = new GameObject("Electric Harpoon Hook");
                _arenaObjects.Add(_electricHarpoonHookVisual);
                _electricHarpoonHookVisual.AddComponent<SpriteRenderer>();
                var renderer = _electricHarpoonHookVisual.GetComponent<SpriteRenderer>();
                renderer.sortingOrder = 33;
                _electricHarpoonHookVisual.transform.localScale = Vector3.one * 0.045f;
            }

            var hookRenderer = _electricHarpoonHookVisual.GetComponent<SpriteRenderer>();
            var evolvedHarpoonId = _weaponsById.TryGetValue("weapon.electric-harpoon", out var harpoon)
                ? ResolveEvolvedIconId(harpoon.IconId, harpoon, _playerProgression)
                : "electric_harpoon";
            var hookSprite = LoadHarpoonPart(evolvedHarpoonId, head: true);
            if (hookRenderer != null && hookSprite != null && hookRenderer.sprite != hookSprite)
            {
                hookRenderer.sprite = hookSprite;
                hookRenderer.transform.localScale = Vector3.one * (.30f / hookSprite.bounds.size.x);
            }

            _electricHarpoonHookVisual.SetActive(true);
            _electricHarpoonHookVisual.transform.position = hookPosition;
            var hookDirection = _simulation.ElectricHarpoonDirection;
            if (hookDirection.sqrMagnitude > 0.0001f)
            {
                _electricHarpoonHookVisual.transform.rotation = Quaternion.Euler(0f, 0f,
                    Mathf.Atan2(hookDirection.y, hookDirection.x) * Mathf.Rad2Deg - 17f);
            }
        }

        private Sprite LoadHarpoonPart(string icon, bool head)
        {
            var key = icon + (head ? "#barb" : "#launcher");
            if (_spriteResourceCache.TryGetValue(key, out var cached)) return cached;
            var whole = LoadWeaponIconSprite(icon);
            if (!whole) return null;
            var tex = whole.texture;
            var upgraded = icon == "electric_harpoon_5A";
            var split = Mathf.Round(tex.width * (upgraded ? .755f : .50f));
            var area = head
                ? Rect.MinMaxRect(split, tex.height * (upgraded ? .39f : .46f),
                    tex.width * (upgraded ? .984f : .741f), tex.height * (upgraded ? .90f : .785f))
                : new Rect(0f, 0f, split, tex.height);
            var pivot = head ? new Vector2(.5f, .5f) : new Vector2(tex.width * .5f / split, .5f);
            var part = Sprite.Create(tex, area, pivot, whole.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            part.name = key;
            _spriteResourceCache.Add(key, part);
            return part;
        }

        private SpriteRenderer _salvageLarvaRenderer;
        private bool _showingLarvaIntake;

        private void BuildSalvageLarvaView()
        {
            var item = new GameObject("Salvage Larva");
            _arenaObjects.Add(item);
            _salvageLarvaRenderer = item.AddComponent<SpriteRenderer>();
            _salvageLarvaRenderer.sprite = Resources.Load<Sprite>("Visuals/Characters/Salvage/tangerine");
            _salvageLarvaRenderer.sortingOrder = 18;
            _salvageLarvaRenderer.enabled = false;
            _showingLarvaIntake = false;
            _simulation.LarvaEaten += (from, to) => StartCoroutine(ShowLarvaIntake(from, to));
        }

        private IEnumerator ShowLarvaIntake(Vector2 from, Vector2 to)
        {
            _showingLarvaIntake = true;
            for (var elapsed = 0f; elapsed < 0.18f; elapsed += Time.deltaTime)
            {
                var fraction = elapsed / 0.18f;
                _salvageLarvaRenderer.transform.position = Vector2.Lerp(from, to, fraction);
                _salvageLarvaRenderer.transform.localScale = Vector3.one * (1f - fraction);
                yield return null;
            }
            _salvageLarvaRenderer.transform.localScale = Vector3.one;
            _salvageLarvaRenderer.enabled = false;
            _showingLarvaIntake = false;
            SpawnImpactFlash(to, new Color(1f, 0.48f, 0.13f, 0.85f), 0.5f);
        }

        private void RefreshUnitViews()
        {
            if (_salvageLarvaRenderer != null && !_showingLarvaIntake)
            {
                var position = _simulation?.SalvageLarva;
                _salvageLarvaRenderer.enabled = position.HasValue;
                if (position.HasValue) _salvageLarvaRenderer.transform.position = position.Value;
            }
            foreach (var presenter in _unitPresenters)
            {
                if (presenter.State.IsDefeated) PresentDefeat(presenter);
                var isJumping = _unitMotors.TryGetValue(presenter.State.UnitId, out var motor)
                    && (motor.IsJumping || motor.IsHovering);
                var jumpTrailScale = isJumping ? motor.JumpTrailScale : 0f;
                presenter.View.SetAirborne(motor != null && !presenter.State.IsDefeated && (isJumping || !motor.IsStable));
                presenter.View.SetBackflip(motor != null && motor.IsJumping && !presenter.State.IsDefeated
                    ? motor.BackflipStartFacing : 0, motor?.JumpProgress ?? 0f);
                presenter.Refresh(presenter.State.UnitId == _battleState.Turn.ActiveUnitId, isJumping, jumpTrailScale,
                    isGrounded: motor != null && motor.IsStable);
                if (presenter.State.Species == "alien")
                {
                    bool grip = _simulation.IsClimbing && presenter.State.UnitId == _battleState.Turn.ActiveUnitId;
                    presenter.View.SetWallPose(grip ? BattleSimulation.ClimbDuration - _simulation.ClimbRemaining : -1,
                        presenter.State.FallingFromWall);
                }
                presenter.View.SetBattleFooting(motor != null && motor.IsStable && !isJumping && !presenter.State.IsDefeated,
                    motor != null ? motor.Position.y - motor.Profile.HalfHeight : 0f);
                if (presenter.View.HasTracks && motor != null)
                {
                    var profile = motor.Profile;
                    var centre = motor.Position;
                    var feet = centre.y - profile.HalfHeight;
                    var span = profile.HalfWidth;
                    var angle = 0f;
                    var offset = 0f;
                    // Sample both ends of the tread on the same destructible grid as the motor.
                    if (motor.IsStable
                        && _battleTerrain.Grid.TryFindSurfaceBelow(centre.x - span, feet + profile.WalkStepHeight, profile.WalkStepHeight * 2f, out var left)
                        && _battleTerrain.Grid.TryFindSurfaceBelow(centre.x + span, feet + profile.WalkStepHeight, profile.WalkStepHeight * 2f, out var right))
                    {
                        angle = Mathf.Atan2(right - left, 2f * span) * Mathf.Rad2Deg;
                        offset = (left + right) * 0.5f - feet;
                    }
                    presenter.View.SetTrackFooting(angle, offset, profile.HalfHeight);
                }
                var chilled = !presenter.State.IsDefeated && _simulation.IsUnitChilled(presenter.State.UnitId);
                var frozen = !presenter.State.IsDefeated && _simulation.IsUnitFrozen(presenter.State.UnitId);
                float incline = 0;
                if ((frozen || chilled) && motor != null && motor.IsStable)
                {
                    var p = motor.BodyBounds;
                    if (_battleTerrain.Grid.TryFindSurfaceBelow(p.center.x-p.width*.3f,p.yMin+.35f,.7f,out var l)
                        && _battleTerrain.Grid.TryFindSurfaceBelow(p.center.x+p.width*.3f,p.yMin+.35f,.7f,out var r))
                        incline = Mathf.Atan2(r-l, p.width*.6f) * Mathf.Rad2Deg;
                }
                presenter.View.SetFrost(chilled, frozen, motor?.BodyBounds.yMin ?? 0, motor?.BodyBounds.height ?? 0, incline);
                presenter.View.SetExposure(!presenter.State.IsDefeated && _simulation.IsUnitPoisoned(presenter.State.UnitId),
                    !presenter.State.IsDefeated && _simulation.HasElectricalContactVisual(presenter.State.UnitId));
                presenter.SetRepairJammerActive(_simulation.IsUnitRepairJammed(presenter.State.UnitId));
                presenter.SetVirusActive(_simulation.IsUnitInfected(presenter.State.UnitId));
                var selected = presenter.State.TeamId == BattleTeamId.Player && _playerWeaponSelected
                    ? _inventory?.Selected?.WeaponId : null;
                var active = presenter.State.UnitId == _battleState.Turn.ActiveUnitId && !presenter.State.IsDefeated;
                var armed = _simulation.IsUnitSelfDestructing(presenter.State.UnitId);
                var belt = active && selected == "weapon.self-destruct" || armed;
                var flame = active && (selected == "weapon.fire-gun" || _simulation.IsPlayerEmittingFireStream)
                    && presenter.State.TeamId == BattleTeamId.Player;
                var boost = active && (_simulation.HasPlayerBoost || selected == "weapon.boost");
                presenter.View.SetWeaponWearables(
                    flame ? LoadWeaponIconSprite("fire_gun_pack") : boost ? LoadWeaponIconSprite("boost_turbine") : null,
                    belt ? LoadWeaponIconSprite("self_destruct_front") : null, flame,
                    boost && _simulation.HasPlayerBoost
                        ? LoadCenteredTextureSprite(RocketTrailResourcePath, "Rocket Exhaust Trail") : null,
                    boost && !flame ? LoadWeaponIconSprite("boost_control") : null);
                presenter.SetSelfDestructActive(armed);
            }
        }

        private void PresentDefeat(BattleUnitPresenter presenter, bool ringOut = false)
        {
            var position = presenter.State.Position;
            float halfHeight = _unitMotors.TryGetValue(presenter.State.UnitId, out var motor)
                ? motor.Profile.HalfHeight : .48f;
            presenter.View.ShowDefeat(_battleTerrain, position - Vector2.up * halfHeight,
                presenter.State.FacingDirectionX, ringOut, _aimLine.sharedMaterial);
        }

        private BattleUnitPresenter GetActivePresenter()
        {
            return _unitPresenters.FirstOrDefault(presenter => presenter.State.UnitId == _battleState.Turn.ActiveUnitId);
        }

        private BattleUnitPresenter GetPresenter(BattleTeamId teamId)
        {
            if (_battleState?.Turn.ActiveTeam == teamId)
            {
                var active = _unitPresenters.FirstOrDefault(presenter => presenter.State.UnitId == _battleState.Turn.ActiveUnitId);
                if (active != null) return active;
            }
            return _unitPresenters.FirstOrDefault(presenter => presenter.State.TeamId == teamId && !presenter.State.IsDefeated);
        }

        private Sprite GetUnitSkin(BattleTeamId teamId)
        {
            if (_visualTheme == null)
            {
                return null;
            }

            var resourcePath = UsesPlayerArt(teamId)
                ? _visualTheme.PlayerSkinResourcePath
                : _visualTheme.OpponentSkinResourcePath;
            return LoadSpriteResource(resourcePath);
        }

        private string GetSigmaFighterSkin(BattleUnitState unit)
        {
            var teamId = unit.TeamId;
            if (teamId != BattleTeamId.Opponent) return null;
            if (_adminTestBattle) return null;
            if (_weaponAuditRange) return "sigma/scout";

            var mode = GameSessionContext.SelectedBattleMode;
            if (mode != BattleMode.Raid
                && (mode != BattleMode.Story || string.IsNullOrEmpty(GameSessionContext.SelectedMissionId)))
            {
                return null;
            }

            int grade = GameSessionContext.SelectedAiDifficulty;
            if (mode == BattleMode.Raid && unit.UnitId.StartsWith("raid.", System.StringComparison.Ordinal)
                && int.TryParse(unit.UnitId.Substring(unit.UnitId.LastIndexOf('.')+1),out int index))
                grade = GameSessionContext.SelectedRaid.ClassAt(index);
            return grade switch
            {
                0 => "sigma/scout",
                2 => "sigma/heavy",
                _ => "sigma/assault"
            };
        }

        private GameObject GetUnitRigPrefab(BattleTeamId teamId)
        {
            if (_visualTheme == null)
            {
                return null;
            }

            var mode = GameSessionContext.SelectedBattleMode;
            if (teamId == BattleTeamId.Opponent && mode == BattleMode.Bosses && !string.IsNullOrEmpty(GameSessionContext.BossDroidRig))
                return Resources.Load<GameObject>(GameSessionContext.BossDroidRig);

            var resourcePath = UsesPlayerArt(teamId)
                ? _visualTheme.PlayerRigResourcePath
                : _visualTheme.OpponentRigResourcePath;
            if (string.IsNullOrWhiteSpace(resourcePath))
            {
                return null;
            }

            return Resources.Load<GameObject>(resourcePath);
        }

        private static bool UsesPlayerArt(BattleTeamId teamId)
        {
            return teamId == BattleTeamId.Player
                || GameSessionContext.SelectedBattleMode == BattleMode.Pvp
                && GameSessionContext.SelectedPvpOpponent is { IsBotBackfill: false };
        }

        private Sprite LoadSpriteResource(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath))
            {
                return null;
            }

            if (_spriteResourceCache.TryGetValue(resourcePath, out var cached))
            {
                return cached;
            }

            var sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                var texture = Resources.Load<Texture2D>(resourcePath);
                if (texture != null)
                {
                    sprite = Sprite.Create(
                        texture,
                        new Rect(0f, 0f, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f),
                        100f);
                }
            }

            if (sprite != null)
            {
                _spriteResourceCache.Add(resourcePath, sprite);
            }

            return sprite;
        }

        /// <summary>The turn transfer art above the ally chosen to receive the turn, while the choice is open.</summary>
        private void UpdateTurnTransferMarker()
        {
            var targetId = _simulation != null ? _simulation.TurnTransferTargetUnitId : string.Empty;
            var target = string.IsNullOrEmpty(targetId)
                ? null
                : _unitPresenters.FirstOrDefault(presenter => presenter.State.UnitId == targetId);
            if (target == null)
            {
                if (_turnTransferMarker != null)
                {
                    _turnTransferMarker.SetActive(false);
                }

                return;
            }

            if (_turnTransferMarker == null)
            {
                var sprite = LoadWeaponIconSprite("turn_transfer");
                if (sprite == null)
                {
                    return;
                }

                _turnTransferMarker = new GameObject("Turn Transfer Marker");
                var renderer = _turnTransferMarker.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = 35;
                _turnTransferMarker.transform.localScale = Vector3.one * (TurnTransferMarkerWorldWidth / Mathf.Max(0.001f, sprite.bounds.size.x));
                _arenaObjects.Add(_turnTransferMarker);
            }

            _turnTransferMarker.SetActive(true);
            _turnTransferMarker.transform.position = new Vector3(target.State.Position.x, target.State.Position.y + 1.05f, 0f);
        }

        private Sprite LoadWeaponIconSprite(string iconId)
        {
            if (string.IsNullOrWhiteSpace(iconId))
            {
                return null;
            }

            var resourcePath = $"UI/Weapons/{iconId}";
            if (_spriteResourceCache.TryGetValue(resourcePath, out var cached))
            {
                return cached;
            }

            var texture = Resources.Load<Texture2D>(resourcePath);
            if (texture == null)
            {
                return null;
            }

            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);
            sprite.name = $"{iconId} Battle Mount";
            _spriteResourceCache.Add(resourcePath, sprite);
            return sprite;
        }

        private Sprite LoadCenteredTextureSprite(string resourcePath, string spriteName)
        {
            if (string.IsNullOrWhiteSpace(resourcePath))
            {
                return null;
            }

            var cacheKey = resourcePath + "#center-pivot";
            if (_spriteResourceCache.TryGetValue(cacheKey, out var cached))
            {
                return cached;
            }

            var texture = Resources.Load<Texture2D>(resourcePath);
            if (texture == null)
            {
                return null;
            }

            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);
            sprite.name = spriteName;
            _spriteResourceCache.Add(cacheKey, sprite);
            return sprite;
        }

        private Sprite LoadTopPivotTextureSprite(string resourcePath, string spriteName)
        {
            if (string.IsNullOrWhiteSpace(resourcePath))
            {
                return null;
            }

            var cacheKey = resourcePath + "#top-pivot";
            if (_spriteResourceCache.TryGetValue(cacheKey, out var cached))
            {
                return cached;
            }

            var texture = Resources.Load<Texture2D>(resourcePath);
            if (texture == null)
            {
                return null;
            }

            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 1f),
                100f,
                0,
                // The imported texture already has alpha. A tight mesh prevents
                // transparent canvas pixels from being submitted by the renderer,
                // which was the source of the black rectangular beam in-game.
                SpriteMeshType.Tight);
            sprite.name = spriteName;
            _spriteResourceCache.Add(cacheKey, sprite);
            return sprite;
        }

        private Sprite GetTopPivotSolidSprite()
        {
            if (_topPivotSolidSprite != null)
            {
                return _topPivotSolidSprite;
            }

            _topPivotSolidSprite = Sprite.Create(
                Texture2D.whiteTexture,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 1f),
                1f,
                0,
                SpriteMeshType.FullRect);
            _topPivotSolidSprite.name = "Support Drop Beam Core";
            return _topPivotSolidSprite;
        }

        private void BuildSprites()
        {
            _boxSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            _circleSprite = CreateCircleSprite(64);
        }

        private static Sprite CreateCircleSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            var center = (size - 1) * 0.5f;
            var radius = center - 1f;

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = x - center;
                    var dy = y - center;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy);
                    var alpha = Mathf.Clamp01(radius + 0.5f - distance);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
