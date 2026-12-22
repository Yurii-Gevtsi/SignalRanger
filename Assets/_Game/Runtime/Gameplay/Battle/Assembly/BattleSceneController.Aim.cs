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
        private const int BallisticMarkerCount = 10;
        private const float BallisticMarkerSize = 0.18f;
        private const float MinimumMarkerViewportWidth = .016f;
        private const float MaxBallisticPreviewLength = 9f;
        private Sprite _aimBulletSprite;
        private Sprite _aimRocketSprite;

        private void BuildAimRenderers()
        {
            _aimLine = CreateLine("Aim Line", 0.08f, Color.white);
            _trajectoryLine = CreateLine("Trajectory Preview", 0.035f, new Color(1f, 1f, 1f, 0.55f));
            _ropeLine = CreateLine("Rope Tether", 0.028f, new Color(0.88f, 0.82f, 0.68f, 1f));
            _ropeLine.sortingOrder = 31;
            _electricHarpoonLine = CreateLine("Electric Harpoon Tether", 0.035f, new Color(0.16f, 0.85f, 1f, 1f));
            _electricHarpoonLine.sortingOrder = 32;
            _electricHarpoonExtraLine = CreateLine("Electric Harpoon Second Tether", 0.035f, new Color(0.16f, 0.85f, 1f, 1f));
            _electricHarpoonExtraLine.sortingOrder = 32;
            _electricHarpoonExtraLine.enabled = false;
            BuildTrajectoryDots();
        }

        private void BuildTrajectoryDots()
        {
            _aimBulletSprite = CreateAimMarkerSprite(new Vector2[]
            {
                new(6, 13), new(10, 9), new(40, 9), new(51, 13), new(59, 20),
                new(59, 24), new(51, 31), new(40, 35), new(10, 35), new(6, 31)
            });
            _aimRocketSprite = CreateAimMarkerSprite(new Vector2[]
            {
                new(7, 5), new(24, 10), new(38, 10), new(50, 14), new(60, 22),
                new(50, 30), new(38, 34), new(24, 34), new(7, 39), new(12, 22)
            });
            EnsureTrajectoryDotCapacity(MaxTrajectoryDotCount);
        }

        private static Sprite CreateAimMarkerSprite(Vector2[] outline)
        {
            const int width = 64;
            const int height = 44;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var point = new Vector2(x + 0.5f, y + 0.5f);
                var distanceSquared = float.PositiveInfinity;
                var inside = false;
                for (var i = 0; i < outline.Length; i++)
                {
                    var start = outline[i];
                    var end = outline[(i + 1) % outline.Length];
                    var edge = end - start;
                    var projection = Mathf.Clamp01(Vector2.Dot(point - start, edge) / edge.sqrMagnitude);
                    distanceSquared = Mathf.Min(distanceSquared, (point - start - edge * projection).sqrMagnitude);
                    if ((start.y > point.y) != (end.y > point.y)
                        && point.x < start.x + edge.x * (point.y - start.y) / edge.y)
                        inside = !inside;
                }

                var distance = Mathf.Sqrt(distanceSquared) * (inside ? 1f : -1f);
                var color = Color.Lerp(new Color(0.13f, 0.18f, 0.24f), Color.white, Mathf.Clamp01(distance - 3f));
                color.a = Mathf.Clamp01(0.5f + distance);
                pixels[y * width + x] = color;
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * 0.5f, width);
        }

        private void EnsureTrajectoryDotCapacity(int requiredCount)
        {
            requiredCount = Mathf.Clamp(requiredCount, 0, MaxTrajectoryDotCount);
            for (var i = _trajectoryDots.Count; i < requiredCount; i++)
            {
                var dotObject = new GameObject($"Trajectory Dot {i + 1}");
                var renderer = dotObject.AddComponent<SpriteRenderer>();
                // Keep the trajectory visible beyond the fighter without covering the item in its paw.
                renderer.sortingOrder = 19;
                renderer.color = Color.clear;
                renderer.enabled = false;
                _trajectoryDots.Add(renderer);
            }
        }

        private void EndAimDrag()
        {
            if (!_aimDragActive) return;
            _hud?.SetAimTouchPosition(null);
            _aimDragActive = false;
        }

        private void UpdateAim()
        {
            if (_firstBattleGuide != null && _firstBattleGuide.IsActive && !_firstBattleGuide.AllowsAimInput)
            {
                EndAimDrag();
                return;
            }

            if (!_playerWeaponSelected)
            {
                EndAimDrag();
                return;
            }

            if (_inventory?.Selected?.WeaponId == "weapon.titanium-barrier")
            {
                EndAimDrag();
                UpdateTitaniumBarrierPlacement();
                return;
            }

            if (BattleSimulation.IsMarkedStrikeWeapon(_inventory?.Selected))
            {
                EndAimDrag();
                UpdateOrbitalTargetInput();
                return;
            }

            if (!BattleSimulation.RequiresAim(_inventory?.Selected))
            {
                EndAimDrag();
                _aimDragHadValidPull = false;
                return;
            }

            if (TryGetPinchDistance(out _))
            {
                EndAimDrag();
                return;
            }

            var activePresenter = GetActivePresenter();
            if (activePresenter == null)
            {
                EndAimDrag();
                return;
            }

            if (!TryReadPointer(out var pressed, out var pressStarted, out var released, out var screenPosition, out var pointerOverUi))
            {
                EndAimDrag();
                return;
            }

            var origin = (Vector2)activePresenter.View.FirePoint.position;

            // Both shots launch opposite the pull. The direct joystick can follow the finger
            // across the screen while the ballistic anchor also measures shot power.
            if (pressStarted && !pointerOverUi)
            {
                _aimDragActive = true;
                _aimDragHadValidPull = false;
                _aimAnchorScreen = screenPosition;
                _directOrbitRadius = 0f;
                _previousAimPointerScreen = screenPosition;
            }

            if (_aimDragActive && pressed)
            {
                _lastAimTouchFrame = Time.frameCount;
                _hud?.SetAimTouchPosition(screenPosition);
                var shortSide = Mathf.Max(1, Mathf.Min(_camera.pixelWidth, _camera.pixelHeight));
                var straightShot = _inventory.Selected.GravityScale == 0f;
                var drag = straightShot
                    ? AimCalculator.ReadDirectDrag(screenPosition, _previousAimPointerScreen, ref _aimAnchorScreen,
                        ref _directOrbitRadius, shortSide)
                    : (screenPosition - _aimAnchorScreen) / shortSide;
                var candidate = AimCalculator.TrackScreenDrag(origin, drag, _aimSettings, _aimState,
                    _aimDragHadValidPull, straightShot, Time.unscaledDeltaTime,
                    (screenPosition - _previousAimPointerScreen) / shortSide);
                _previousAimPointerScreen = screenPosition;
                // A fresh tap leaves an already committed aim in place.
                if (candidate.HasInput || !_aimState.HasInput)
                    _aimState = candidate;
                _aimDragHadValidPull = candidate.HasInput;

                FaceUnitTowardAim(activePresenter);

                if (_aimState.HasInput && !_aimHadInput)
                {
                    ReportTutorial(BattleTutorialBridge.AimStarted);
                    EmitFeedback(BattleFeedbackEventType.AimStarted);
                }

                _aimHadInput = _aimState.HasInput;
                return;
            }

            if (_aimDragActive)
            {
                // Freeze the pulled aim so the arc stays on screen for review;
                // the player fires it with the Fire button.
                EndAimDrag();
                if (released) _firstBattleGuide?.ObserveAimState(_aimState.HasInput);
            }
        }

        private void UpdateOrbitalTargetInput()
        {
            if (!TryReadPointer(out _, out var pressStarted, out _, out var screenPosition, out var pointerOverUi)
                || !pressStarted || pointerOverUi)
            {
                return;
            }

            var isSecondTap = Time.unscaledTime - _orbitalLastTapTime <= OrbitalTargetDoubleTapSeconds
                && (screenPosition - _orbitalLastTapScreenPosition).sqrMagnitude
                    <= OrbitalTargetDoubleTapDistancePixels * OrbitalTargetDoubleTapDistancePixels;
            _orbitalLastTapTime = Time.unscaledTime;
            _orbitalLastTapScreenPosition = screenPosition;
            if (!isSecondTap || _simulation == null)
            {
                return;
            }

            var target = ScreenToWorld(screenPosition);
            if (_simulation.TrySetOrbitalTarget(target))
            {
                ShowOrbitalTargetMarker(target);
            }
        }

        private void ShowOrbitalTargetMarker(Vector2 point)
        {
            ClearOrbitalTargetMarker(clearSimulation: false);
            if (_circleSprite == null)
            {
                return;
            }

            _orbitalTargetMarkerVisual = new GameObject("Orbital Strike Marker");
            _arenaObjects.Add(_orbitalTargetMarkerVisual);
            _orbitalTargetMarkerVisual.transform.position = point;
            // The same red "×" glyph the modal close buttons use, not a plus sign.
            foreach (var rotation in new[] { 45f, -45f })
            {
                var arm = new GameObject("Cross Arm");
                arm.transform.SetParent(_orbitalTargetMarkerVisual.transform, false);
                arm.transform.localScale = new Vector3(0.34f, 0.055f, 1f);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
                var renderer = arm.AddComponent<SpriteRenderer>();
                renderer.sprite = _circleSprite;
                renderer.color = OrbitalMarkerColor;
                renderer.sortingOrder = 34;
            }
        }

        private static bool ShouldClearOrbitalTargetMarkerOnTurnAdvanced(TurnAdvanceReason reason)
        {
            return reason == TurnAdvanceReason.PlayerTimerExpired;
        }

        private void ClearOrbitalTargetMarker(bool clearSimulation = true)
        {
            _orbitalLastTapTime = -10f;
            if (clearSimulation)
            {
                _simulation?.ClearOrbitalTarget();
            }
            if (_orbitalTargetMarkerVisual == null)
            {
                return;
            }

            _arenaObjects.Remove(_orbitalTargetMarkerVisual);
            Destroy(_orbitalTargetMarkerVisual);
            _orbitalTargetMarkerVisual = null;
        }

        private void FaceUnitTowardAim(BattleUnitPresenter presenter)
        {
            if (presenter == null || !_aimState.HasInput)
            {
                return;
            }

            presenter.View.SetWeaponMountAimLocked(true);
            if (Mathf.Abs(_aimState.Direction.x) >= 0.01f)
            {
                presenter.SetFacing(_aimState.Direction.x > 0f ? 1 : -1);
            }

            presenter.SetWeaponAim(_aimState.Direction);
            var origin = presenter.View.WeaponMuzzlePosition;
            // Projectile effects add their muzzle offset at launch. The stream starts directly at the supplied origin.
            if (_inventory?.Selected?.WeaponId is not ("weapon.fire-gun" or "weapon.bur" or "weapon.rope" or "weapon.electric-harpoon"))
                origin -= _aimState.Direction * ProjectileMuzzleOffset;
            _aimState = new AimState(
                origin,
                _aimState.Direction,
                _aimState.Power,
                true);
        }

        private void ApplyAimSettingsForActiveTeam()
        {
            var activeInventory = _simulation.ActiveInventory;
            var weapon = activeInventory?.Selected ?? _inventory.Selected;
            _aimSettings = weapon.CreateAimSettings(_baseAimSettings);
        }

        private void DrawAim()
        {
            _aimLine.enabled = false;
        }

        private void DrawTrajectoryPreview()
        {
            if (!_aimState.HasInput)
            {
                HideTrajectoryPreview();
                return;
            }

            var activePresenter = GetActivePresenter();
            if (activePresenter == null)
            {
                HideTrajectoryPreview();
                return;
            }

            if (_inventory.Selected.Role == WeaponRole.DefensiveTool)
            {
                HideTrajectoryPreview();
                return;
            }

            if (_inventory.Selected.Role == WeaponRole.ShortRangeBurst
                && _inventory.Selected.WeaponId != "weapon.bur"
                && _inventory.Selected.WeaponId != "weapon.fire-gun")
            {
                HideTrajectoryPreview();
                return;
            }

            if (_inventory.Selected.Role == WeaponRole.CoverTool)
            {
                DrawCoverPlacementPreview(_aimState.Origin);
                return;
            }

            if (IsInstantUtility(_inventory.Selected.Role))
            {
                HideTrajectoryPreview();
                return;
            }

            DrawBallisticTrajectory(_aimState.Origin, _inventory.Selected);
        }

        private static bool IsInstantUtility(WeaponRole role)
        {
            return role == WeaponRole.CoverTool
                || role == WeaponRole.DefensiveTool;
        }

        private void DrawBallisticTrajectory(Vector2 firePoint, WeaponDefinition weapon)
        {
            _trajectoryLine.enabled = false;

            if (weapon?.WeaponId == "weapon.rail-rifle")
            {
                DrawRailRifleLaser(firePoint, weapon);
                return;
            }

            var fixedPower = Mathf.Approximately(_aimSettings.MinPower, _aimSettings.MaxPower);
            var power01 = fixedPower
                ? 1f
                : Mathf.InverseLerp(_aimSettings.MinPower, _aimSettings.MaxPower, _aimState.Power);
            var gravity = AimAcceleration(weapon);
            var velocity = _aimState.Direction * _aimState.Power;
            if (gravity.sqrMagnitude > 0f)
            {
                DrawBallisticMarkers(firePoint, weapon, power01, gravity, velocity);
                return;
            }

            var isRope = weapon.WeaponId == "weapon.rope";
            var previewLength = ResolveTrajectoryPreviewLength(weapon,
                isRope ? MinTrajectoryPreviewLength : Mathf.Lerp(MinTrajectoryPreviewLength, MaxTrajectoryPreviewLength, power01));
            if (GetActivePresenter()?.State.Species == "raccoon") previewLength *= 1.2f;
            var previewEndTime = previewLength / Mathf.Max(_aimState.Power, 0.01f);
            if (fixedPower) previewEndTime = Mathf.Max(previewEndTime, 0.34f);

            Vector2? trajectoryEndPoint = null;
            var intervals = IsLongDirectWeapon(weapon) ? 9f : Mathf.Lerp(7f, 13f, power01);
            if (isRope)
            {
                if (_simulation.TryGetRopePreviewEnd(weapon, _aimState, out var contact))
                {
                    trajectoryEndPoint = contact;
                    previewLength = Vector2.Distance(firePoint, contact);
                    previewEndTime = previewLength / _aimState.Power;
                }
                intervals = Mathf.Clamp(previewLength / 0.25f, 1f, MaxTrajectoryDotCount - 1);
            }

            var activeDotCount = Mathf.CeilToInt(intervals) + 1;
            EnsureTrajectoryDotCapacity(activeDotCount);
            for (var i = 0; i < _trajectoryDots.Count; i++)
            {
                var dot = _trajectoryDots[i];
                if (i >= activeDotCount)
                {
                    dot.enabled = false;
                    continue;
                }

                // The fractional interval lets a new dot grow in at the tip without
                // redistributing the dots that were visible on the preceding frame.
                var t01 = Mathf.Min(i / intervals, 1f);
                var time01 = Mathf.Pow(t01, 0.86f);
                var time = previewEndTime * time01;
                var point = GetTrajectoryPreviewPointAtTime(firePoint, weapon, time);
                if (trajectoryEndPoint.HasValue && i == activeDotCount - 1)
                {
                    point = trajectoryEndPoint.Value;
                }

                var nextTime = previewEndTime * Mathf.Pow(Mathf.Min(t01 + 1f / intervals, 1f), 0.86f);
                var previousTime = previewEndTime * Mathf.Pow(Mathf.Max(t01 - 1f / intervals, 0f), 0.86f);
                var timeSpacing = (nextTime - previousTime) / (i == 0 || t01 == 1f ? 1f : 2f);
                var localSpacing = timeSpacing * _aimState.Power;
                var scale = Mathf.Lerp(0.115f, 0.23f, power01) * Mathf.Lerp(1f, 0.76f, t01);
                scale = Mathf.Min(VisibleTrajectoryMarkerSize(scale), 0.85f * localSpacing);

                var alpha = trajectoryEndPoint.HasValue ? 1f : Mathf.Clamp01(intervals + 1f - i);
                SetTrajectoryMarker(dot, _aimBulletSprite, point, velocity, scale, alpha);
            }
        }

        private void DrawBallisticMarkers(Vector2 firePoint, WeaponDefinition weapon, float power01,
            Vector2 gravity, Vector2 velocity)
        {
            var length = ResolveTrajectoryPreviewLength(weapon,
                Mathf.Lerp(MinTrajectoryPreviewLength, MaxBallisticPreviewLength, power01));
            if (GetActivePresenter()?.State.Species == "raccoon") length *= 1.2f;
            var timeLimit = Mathf.Min(1f, 2f * velocity.magnitude / Mathf.Abs(gravity.y));
            var endTime = FindBallisticPreviewEndTime(firePoint, weapon, length, timeLimit);

            EnsureTrajectoryDotCapacity(BallisticMarkerCount);
            for (var i = 0; i < _trajectoryDots.Count; i++)
            {
                var marker = _trajectoryDots[i];
                if (i >= BallisticMarkerCount)
                {
                    marker.enabled = false;
                    continue;
                }

                var time = endTime * (i + 1) / BallisticMarkerCount;
                var point = GetTrajectoryPreviewPointAtTime(firePoint, weapon, time);
                var previous = GetTrajectoryPreviewPointAtTime(firePoint, weapon, endTime * i / BallisticMarkerCount);
                var size = Mathf.Min(VisibleTrajectoryMarkerSize(BallisticMarkerSize), Vector2.Distance(previous, point) * .85f);
                SetTrajectoryMarker(marker, _aimRocketSprite, point, velocity + gravity * time, size, 1f);
            }
        }

        private float VisibleTrajectoryMarkerSize(float worldSize)
            => _camera ? Mathf.Max(worldSize, _camera.orthographicSize * (2f * MinimumMarkerViewportWidth)) : worldSize;

        private static void SetTrajectoryMarker(SpriteRenderer marker, Sprite sprite, Vector2 point,
            Vector2 direction, float size, float alpha)
        {
            marker.enabled = true;
            marker.sprite = sprite;
            marker.transform.position = new Vector3(point.x, point.y, -0.18f);
            marker.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            marker.transform.localScale = new Vector3(size, size, 1f);
            marker.color = new Color(1f, 1f, 1f, alpha);
        }

        private float ResolveTrajectoryPreviewLength(WeaponDefinition weapon, float baseLength)
        {
            if (weapon?.WeaponId != "weapon.granata"
                && weapon?.WeaponId != "weapon.impulse"
                && weapon?.WeaponId != "weapon.titanium-disc"
                && weapon?.WeaponId != "weapon.rope")
            {
                return baseLength;
            }

            var aimUpgrades = _playerProgression?.ResolveUpgradeCount(
                weapon.WeaponId, WeaponUpgradePath.Aim) ?? 0;
            return baseLength * WeaponUpgradeChoiceResolver.ResolveAimPreviewMultiplier(aimUpgrades);
        }

        private static bool IsLongDirectWeapon(WeaponDefinition weapon)
        {
            return weapon?.WeaponId == "weapon.blaster-caset"
                || weapon?.WeaponId == "weapon.emp";
        }

        private Vector2 TraceRailLaserEnd(Vector2 start, Vector2 direction)
        {
            var grid = _battleTerrain?.Grid;
            if (grid == null || direction.sqrMagnitude < 0.0001f)
            {
                return start + direction * MaxTrajectoryPreviewLength;
            }

            direction = direction.normalized;
            var step = Mathf.Max(0.02f, Mathf.Min(grid.CellSize.x, grid.CellSize.y));
            var point = start;
            for (var i = 0; i < 20000; i++)
            {
                var next = point + direction * step;
                if (next.x < grid.WorldMinX || next.x > grid.WorldMaxX || next.y < grid.WorldMinY || next.y > grid.WorldMaxY
                    || grid.IsSolidWorld(next))
                {
                    return point;
                }

                point = next;
            }

            return point;
        }

        private void DrawRailRifleLaser(Vector2 firePoint, WeaponDefinition weapon)
        {
            HideTrajectoryDots();
            var muzzle = firePoint + _aimState.Direction * ProjectileMuzzleOffset;
            // A sniper laser: the line runs straight on until it meets ground or leaves the arena.
            var endPoint = TraceRailLaserEnd(muzzle, _aimState.Direction);

            var laserColor = new Color(1f, 0.12f, 0.12f, 0.95f);
            _trajectoryLine.startColor = laserColor;
            _trajectoryLine.endColor = laserColor;
            _trajectoryLine.startWidth = 0.024f;
            _trajectoryLine.endWidth = 0.024f;
            _trajectoryLine.positionCount = 2;
            _trajectoryLine.SetPosition(0, muzzle);
            _trajectoryLine.SetPosition(1, endPoint);
            _trajectoryLine.enabled = true;
        }

        private float FindBallisticPreviewEndTime(Vector2 firePoint, WeaponDefinition weapon, float targetLength, float timeLimit)
        {
            const float sampleStepTime = 0.018f;
            var grid = _battleTerrain?.Grid;

            var distance = 0f;
            var previous = GetTrajectoryPreviewPointAtTime(firePoint, weapon, 0f);
            var previousTime = 0f;
            var samples = Mathf.CeilToInt(timeLimit / sampleStepTime);
            for (var i = 1; i <= samples; i++)
            {
                var t = Mathf.Min(i * sampleStepTime, timeLimit);
                var current = GetTrajectoryPreviewPointAtTime(firePoint, weapon, t);
                var stepLength = Vector2.Distance(previous, current);
                var endFraction = stepLength > 0f ? Mathf.Clamp01((targetLength - distance) / stepLength) : 1f;
                var end = Vector2.Lerp(previous, current, endFraction);
                if (stepLength > 0f && grid != null && grid.Raycast(previous, end, out var contact))
                {
                    // Keep the guide in front of nearby terrain without marking the landing point.
                    var contactFraction = Vector2.Distance(previous, contact) / stepLength;
                    return 0.9f * Mathf.Lerp(previousTime, t, contactFraction);
                }

                if (endFraction < 1f)
                    return Mathf.Lerp(previousTime, t, endFraction);

                distance += stepLength;
                previous = current;
                previousTime = t;
            }

            return timeLimit;
        }

        private Vector2 AimAcceleration(WeaponDefinition weapon) =>
            BattleWind.FlightAcceleration(_simulation?.ProjectileGravity ?? Physics2D.gravity, weapon.GravityScale,
                _battleState?.Wind?.ForAim(weapon.WeaponId) ?? 0f);

        private Vector2 GetTrajectoryPreviewPointAtTime(Vector2 firePoint, WeaponDefinition weapon, float time)
        {
            var start = weapon.WeaponId == "weapon.rope" ? firePoint : firePoint + _aimState.Direction * ProjectileMuzzleOffset;
            var velocity = _aimState.Direction * _aimState.Power;
            var gravity = AimAcceleration(weapon);
            if ((_battleState?.Wind != null || _battleState?.Gravity.Active == true) && weapon.GravityScale > 0f)
                return BattleWind.PreviewPoint(start, velocity, gravity, time, SimulationTickSeconds);
            return start + velocity * time + 0.5f * gravity * (time * time);
        }

        private void DrawCoverPlacementPreview(Vector2 firePoint)
        {
            HideTrajectoryDots();
            if (_inventory.Selected?.WeaponId == "weapon.titanium-barrier")
            {
                _trajectoryLine.enabled = false;
                DrawTitaniumBarrierPlacementPreview(GetCoverPlacementPoint(firePoint));
                return;
            }

            _trajectoryLine.enabled = true;
            var placementColor = new Color(0.35f, 0.85f, 1f, 0.65f);
            _trajectoryLine.startColor = placementColor;
            _trajectoryLine.endColor = placementColor;
            _trajectoryLine.startWidth = 0.035f;
            _trajectoryLine.endWidth = 0.035f;
            _trajectoryLine.positionCount = 2;
            _trajectoryLine.SetPosition(0, firePoint);
            _trajectoryLine.SetPosition(1, GetCoverPlacementPoint(firePoint));
        }

        private bool IsTitaniumBarrierPlacementActive()
        {
            return _playerWeaponSelected
                && _inventory?.Selected?.WeaponId == "weapon.titanium-barrier"
                && _simulation != null
                && _battleState.Turn.ActiveTeam == BattleTeamId.Player
                && !_simulation.IsAttackCommitted;
        }

        private void UpdateTitaniumBarrierPlacement()
        {
            if (!IsTitaniumBarrierPlacementActive())
            {
                HideTrajectoryPreview();
                return;
            }
            var presenter = GetActivePresenter();
            if (presenter == null)
            {
                return;
            }

            if (!_barrierPlacementInitialized)
            {
                var facing = presenter.State.FacingDirectionX >= 0 ? 1f : -1f;
                var point = (Vector2)presenter.View.FirePoint.position + new Vector2(facing * 0.58f, 1.02f);
                for (var attempt = 0; attempt < 5 && _battleTerrain?.Grid.IsSolidWorld(point) == true; attempt++)
                {
                    point += Vector2.up * 0.35f;
                }

                SetTitaniumBarrierPlacement(point, Vector2.right);
                _barrierPlacementInitialized = true;
            }

            var pointNow = GetCoverPlacementPoint(_aimState.Origin);
            var move = new Vector2(_controlledUiHorizontalInput, -_ropeVerticalInput);
            if (move.sqrMagnitude > 0.01f)
            {
                // 50% faster than the former 1.65 (owner decision 2026-10-09). The preview does not slide into ground
                // or into a beam already placed, unless it is already stuck in one and moving out.
                var candidate = pointNow + move.normalized * (2.5f * Time.deltaTime);
                if (IsTitaniumBarrierPreviewClear(candidate, _aimState.Direction)
                    || !IsTitaniumBarrierPreviewClear(pointNow, _aimState.Direction))
                {
                    SetTitaniumBarrierPlacement(candidate, _aimState.Direction);
                    pointNow = candidate;
                }
            }

            // Two touches own resizing; neither finger may rotate the same preview.
            SetTitaniumBarrierPlacement(pointNow, _aimState.Direction);
            if (TryGetPinchDistance(out _)) return;
            if (!TryReadPointer(out var pressed, out _, out _, out var screenPosition, out var pointerOverUi)
                || !pressed || pointerOverUi)
            {
                return;
            }

            var direction = ScreenToWorld(screenPosition) - pointNow;
            if (direction.sqrMagnitude > 0.04f)
            {
                SetTitaniumBarrierPlacement(pointNow, direction.normalized);
            }
        }

        /// <summary>The beam's shape at this spot overlaps neither ground nor a beam placed before (both are solid cells).</summary>
        private bool IsTitaniumBarrierPreviewClear(Vector2 center, Vector2 direction)
        {
            var grid = _battleTerrain?.Grid;
            if (grid == null || _simulation == null)
            {
                return true;
            }

            var axisX = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
            var axisY = new Vector2(-axisX.y, axisX.x);
            var size = TitaniumBarrierRules.Size(_barrierPlacementScale) * 0.8f;
            for (var i = 0; i <= 8; i++)
            {
                for (var j = 0; j <= 2; j++)
                {
                    var point = center + axisX * ((i / 8f - 0.5f) * size.x) + axisY * ((j / 2f - 0.5f) * size.y);
                    if (grid.IsSolidWorld(point))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void SetTitaniumBarrierPlacement(Vector2 point, Vector2 direction)
        {
            var normalizedDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
            _aimState = new AimState(
                point,
                normalizedDirection,
                _barrierPlacementScale,
                true);
            DrawTitaniumBarrierPlacementPreview(point);
        }

        private void HideTrajectoryPreview()
        {
            _trajectoryLine.enabled = false;
            HideTrajectoryDots();
            if (_barrierPlacementPreview != null)
            {
                _barrierPlacementPreview.SetActive(false);
            }
        }

        private void DrawTitaniumBarrierPlacementPreview(Vector2 point)
        {
            if (_barrierPlacementPreview == null)
            {
                _barrierPlacementPreview = new GameObject("Titanium Beam Placement Preview");
                _arenaObjects.Add(_barrierPlacementPreview);
                var renderer = _barrierPlacementPreview.AddComponent<SpriteRenderer>();
                renderer.sprite = LoadWeaponIconSprite("titanium_barrier");
                renderer.color = Color.white;
                renderer.sortingOrder = 29;
            }

            _barrierPlacementPreview.SetActive(true);
            _barrierPlacementPreview.transform.position = point;
            // Red where the beam cannot stand (in ground or over another beam).
            _barrierPlacementPreview.GetComponent<SpriteRenderer>().color =
                IsTitaniumBarrierPreviewClear(point, _aimState.Direction) ? Color.white : new Color(1f, 0.35f, 0.35f, 0.85f);
            var previewSprite = _barrierPlacementPreview.GetComponent<SpriteRenderer>().sprite;
            var size = TitaniumBarrierRules.Size(_barrierPlacementScale);
            _barrierPlacementPreview.transform.localScale = new Vector3(size.x / previewSprite.bounds.size.x,
                size.y / previewSprite.bounds.size.y, 1f);
            _barrierPlacementPreview.transform.rotation = Quaternion.Euler(
                0f,
                0f,
                Mathf.Atan2(_aimState.Direction.y, _aimState.Direction.x) * Mathf.Rad2Deg);
        }

        private void HideTrajectoryDots()
        {
            for (var i = 0; i < _trajectoryDots.Count; i++)
            {
                _trajectoryDots[i].enabled = false;
            }
        }

        private Vector2 GetCoverPlacementPoint(Vector2 firePoint)
        {
            if (_inventory?.Selected?.WeaponId == TitaniumBarrierRules.WeaponId) return _aimState.Origin;
            var power01 = Mathf.InverseLerp(_aimSettings.MinPower, _aimSettings.MaxPower, _aimState.Power);
            var placementDistance = Mathf.Lerp(1.25f, 3.1f, power01);
            return firePoint + _aimState.Direction.normalized * placementDistance;
        }

        private LineRenderer CreateLine(string objectName, float width, Color color)
        {
            var lineObject = new GameObject(objectName);
            var line = lineObject.AddComponent<LineRenderer>();
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = color;
            line.endColor = color;
            line.startWidth = width;
            line.endWidth = width;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.sortingOrder = 50;
            line.enabled = false;
            return line;
        }

        private void CancelAim()
        {
            if (!IsBattleReady() || _simulation.Result.IsFinished || HasProjectilesInFlight || HasActiveMotion || HasActiveWeaponEffect)
            {
                return;
            }

            ResetAimState();
            _status = GameText.AimReset();
        }

        private void ResetAimState()
        {
            _aimState = new AimState(Vector2.zero, Vector2.right, _aimSettings.MinPower, false);
            EndAimDrag();
            _aimDragHadValidPull = false;
            _aimHadInput = false;
            if (_aimLine != null)
            {
                _aimLine.enabled = false;
            }

            HideTrajectoryPreview();
            RefreshPlayerWeaponVisual();
        }
    }
}
