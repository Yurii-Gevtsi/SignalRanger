#if UNITY_EDITOR
using System.Collections;
using Game.App;
using Game.Core;
using Game.Core.Localization;
using Game.Core.Modes;
using Game.Data.Progression;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Infrastructure.Multiplayer
{
    internal sealed class EditorDuelBootstrap : MonoBehaviour
    {
        private const string MatchId = "editor-local-duel";
        private const string ArenaId = "arena.bones";
        private const string HostId = "editor-duel-host";
        private const string GuestId = "editor-duel-guest";
        private const string GuestDroidId = "droid.02";
        private const float StartupTimeoutSeconds = 90f;
        private static readonly string[] Weapons = { "weapon.granata" };
        private static readonly int[] Ranks = { 1 };
        private static readonly int[] Branches = { 0 };

        private NetworkManager _manager;
        private PvpSessionRole _role;
        private EditorDuelSession _session;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            if (EditorDuelScenario.IsActive)
            {
                SceneManager.sceneLoaded += Install;
            }
        }

        private static void Install(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != GameSceneNames.Boot)
            {
                return;
            }

            SceneManager.sceneLoaded -= Install;
            var manager = NetworkManager.Singleton;
            if (manager == null)
            {
                Debug.LogError("[Local PvP] BootScene requires an enabled NetworkManager with UnityTransport.");
                return;
            }

            var bootstrap = manager.gameObject.AddComponent<EditorDuelBootstrap>();
            bootstrap._manager = manager;
            bootstrap._role = EditorDuelScenario.Role.GetValueOrDefault();
        }

        private IEnumerator Start()
        {
            // A cold virtual editor can stall while it imports assets or loads BattleScene.
            _manager.NetworkConfig.ClientConnectionBufferTimeout = (int)StartupTimeoutSeconds;
            if (_manager.NetworkConfig.NetworkTransport is UnityTransport transport)
            {
                transport.DisconnectTimeoutMS = (int)(StartupTimeoutSeconds * 1000f);
            }

            _manager.OnClientConnectedCallback += OnClientConnected;
            var started = _role == PvpSessionRole.Host ? _manager.StartHost() : _manager.StartClient();
            if (!started)
            {
                Debug.LogError($"[Local PvP] {_role}: could not start Unity Transport.");
                yield break;
            }

            var deadline = Time.realtimeSinceStartup + StartupTimeoutSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (_session?.IsPeerBootReady == true)
                {
                    LoadBattle();
                    yield break;
                }

                yield return null;
            }

            Debug.LogError($"[Local PvP] {_role}: timed out waiting for the other editor to confirm boot readiness.");
            _manager.OnClientConnectedCallback -= OnClientConnected;
            if (_manager.IsListening)
            {
                _manager.Shutdown();
            }
        }

        private void OnDestroy()
        {
            if (_manager != null)
            {
                _manager.OnClientConnectedCallback -= OnClientConnected;
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            var host = _role == PvpSessionRole.Host;
            if (host ? clientId == _manager.LocalClientId : clientId != _manager.LocalClientId)
            {
                return;
            }

            _manager.OnClientConnectedCallback -= OnClientConnected;
            var senderId = host ? clientId : NetworkManager.ServerClientId;
            _session = new EditorDuelSession(_manager, senderId, _role, host ? GuestId : HostId);
            _session.SignalBootReady();
            Debug.Log($"[Local PvP] {_role}: connected, waiting for boot readiness.");
        }

        private void LoadBattle()
        {
            var host = _role == PvpSessionRole.Host;
            var localId = host ? HostId : GuestId;
            var opponentId = host ? GuestId : HostId;
            AppServices.AttachPvpSessionService(_session);

            var opponent = new PvpOpponentProfile(
                opponentId, GameText.OpponentTeam, 1, 0, new[] { ArenaId }, Weapons, Ranks, Branches,
                string.Empty, isBotBackfill: false,
                droidId: host ? GuestDroidId : DroidCatalog.StarterDroidId);
            GameSessionContext.ConfigurePvpMatch(
                AppServices.Content.ResolveArenaIndexById(ArenaId), ArenaId, MatchId, localId, opponent,
                string.Empty, Weapons, Ranks, Branches, 0);
            GameSessionContext.SelectLoadout(Weapons);
            GameSessionContext.SelectDroid(host ? DroidCatalog.StarterDroidId : GuestDroidId);
            Debug.Log($"[Local PvP] {_role}: both editors confirmed boot readiness, loading battle.");
            AppServices.SceneLoader.Load(GameSceneNames.Battle);
        }
    }
}
#endif
