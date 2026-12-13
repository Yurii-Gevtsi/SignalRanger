namespace Game.Core.Modes
{
    // Only the tagged Multiplayer Play Mode scenario opts into the local fixture.
    public static class EditorDuelScenario
    {
#if UNITY_EDITOR
        // Player tags survive returning the main toolbar to the Default scenario.
        private const string DuelScenarioGuid = "16319f3550e04ce7b9ff42b2b9898c86";
        private static PvpSessionRole? _playModeRole;
        private static bool _resolved;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlayModeRole()
        {
            _resolved = false;
            _playModeRole = null;
        }
#endif

        public static PvpSessionRole? Role
        {
            get
            {
#if UNITY_EDITOR
                if (!_resolved)
                {
                    _playModeRole = ResolveRole();
                    _resolved = true;
                }
                return _playModeRole;
#else
                return null;
#endif
            }
        }

#if UNITY_EDITOR
        private static PvpSessionRole? ResolveRole()
        {
            // The clone inherits its slot tag. The scenario selector belongs to the main editor.
            var main = Unity.Multiplayer.PlayMode.CurrentPlayer.IsMainEditor;
            if (main)
            {
                var scenario = Unity.PlayMode.Editor.PlayModeScenarioManager.ActiveScenario;
                if (scenario == null || UnityEditor.AssetDatabase.AssetPathToGUID(
                        UnityEditor.AssetDatabase.GetAssetPath(scenario)) != DuelScenarioGuid)
                    return null;
            }
            foreach (var tag in Unity.Multiplayer.PlayMode.CurrentPlayer.Tags)
            {
                if (main && tag == "LocalDuelHost")
                    return PvpSessionRole.Host;
                if (!main && tag == "LocalDuelGuest")
                    return PvpSessionRole.Guest;
            }
            return null;
        }
#endif

        public static bool IsActive => Role.HasValue;
    }
}
