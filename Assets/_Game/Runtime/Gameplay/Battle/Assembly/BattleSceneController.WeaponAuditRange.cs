using Game.Core;
using Game.Gameplay.Battle.Domain;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Gameplay.Battle.Assembly
{
    public sealed partial class BattleSceneController
    {
        private static bool _openWeaponAuditRange;
        private bool _weaponAuditRange;
        private bool _adminTestBattle;
        private const int AdminTestHealth = 10_000_000;
        private bool _auditWeaponNeedsRearming;
        public bool IsWeaponAuditRange => _weaponAuditRange;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static void OpenWeaponAuditRange()
        {
            GameSessionContext.ConfigureWeaponAuditRange();
            GameSessionContext.SelectArena(0, string.Empty);
            _openWeaponAuditRange = true;
            if (!SceneLoadingBridge.TryLoad(GameSceneNames.Battle))
                SceneManager.LoadScene(GameSceneNames.Battle);
        }

        public bool TrySelectAuditWeapon(string weaponId)
        {
            if (!_weaponAuditRange || _inventory == null) return false;
            for (var index = 0; index < _inventory.Count; index++)
            {
                if (_inventory.Weapons[index].WeaponId != weaponId) continue;
                OnHudWeaponSelected(index);
                return _playerWeaponSelected && _inventory.SelectedIndex == index;
            }
            return false;
        }

        public bool TryPositionAuditUnit(string unitId, Vector2 position)
        {
            if (!_weaponAuditRange || !_unitMotors.TryGetValue(unitId, out var motor)) return false;
            var unit = _battleState.GetUnit(unitId);
            motor.Teleport(position);
            unit.MoveTo(position);
            unit.EnableRangeRecovery();
            RefreshUnitViews();
            return true;
        }
#endif

        private BattleUnitState[] CreateAuditPlayerSquad(BattleUnitState player)
        {
            var point = ResolveUnitLandingPosition(player.Position + Vector2.left * 3f, BattleTeamId.Player);
            // The allied slot gives the turn-transfer tool a valid recipient in the test raid.
            var ally = new BattleUnitState("player.range.ally", BattleTeamId.Player, point, _playerArchetype.MaxHealth,
                species: GameSessionContext.AdminRaidPartner, healthOverride: player.MaxHealth);
            ally.EnableRangeRecovery();
            if (_adminTestBattle && player.Species is not ("alien" or "robot"))
            {
                var spawn = ResolveUnitLandingPosition(player.Position + Vector2.right * 3f, BattleTeamId.Player);
                var alien = new BattleUnitState("player.range.alien", BattleTeamId.Player, spawn, _playerArchetype.MaxHealth,
                    species: "alien", healthOverride: player.MaxHealth);
                alien.EnableRangeRecovery();
                return new[] { player, ally, alien };
            }
            return new[] { player, ally };
        }

#if UNITY_EDITOR
        private const string AuditMenuPending = "Game.OpenWeaponAuditRange";

        [UnityEditor.MenuItem("Tools/Game/Weapon Audit Range")]
        private static void LaunchAuditRangeFromEditor()
        {
            if (UnityEditor.EditorApplication.isPlaying && SceneManager.GetActiveScene().name != GameSceneNames.Boot)
            {
                OpenWeaponAuditRange();
                return;
            }
            UnityEditor.SessionState.SetBool(AuditMenuPending, true);
            UnityEditor.EditorApplication.isPlaying = true;
        }

        [UnityEditor.InitializeOnLoadMethod]
        private static void RegisterAuditRangeLaunch()
        {
            UnityEditor.EditorApplication.update -= CheckAuditRangeLaunch;
            UnityEditor.EditorApplication.update += CheckAuditRangeLaunch;
        }

        private static void CheckAuditRangeLaunch()
        {
            if (!UnityEditor.SessionState.GetBool(AuditMenuPending, false)) return;
            if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            {
                UnityEditor.SessionState.EraseBool(AuditMenuPending);
                return;
            }
            // Boot owns an asynchronous menu transition. Other initialized scenes,
            // including a directly opened development scene, can enter the range immediately.
            var scene = SceneManager.GetActiveScene();
            if (!Application.isPlaying || !scene.isLoaded || scene.name == GameSceneNames.Boot) return;
            UnityEditor.SessionState.EraseBool(AuditMenuPending);
            OpenWeaponAuditRange();
        }

        [UnityEditor.MenuItem("Tools/Game/Advance Weapon Audit Turn")]
        private static void AdvanceAuditTurn()
        {
            var controller = FindAnyObjectByType<BattleSceneController>();
            if (controller != null && controller._weaponAuditRange && !controller._adminTestBattle && controller.CanUseLocalTurnControls())
                controller._simulation.EndActiveTurn();
        }
#endif
    }
}
