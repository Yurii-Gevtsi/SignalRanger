using Game.App;
using Game.Core;
using UnityEditor;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    internal static class HunterArenaPlaytest
    {
        private const string MenuPath = "Game/Playtest/Hunter Arena";

        [MenuItem(MenuPath, true)]
        private static bool CanStart() =>
            EditorApplication.isPlaying && SceneManager.GetActiveScene().name == GameSceneNames.Menu;

        [MenuItem(MenuPath)]
        private static void Start()
        {
            AppServices.Session.SelectTrainingSkirmish();
            GameSessionContext.SelectArena(0, "arena.hunter");
            SceneManager.LoadScene(GameSceneNames.Battle);
        }
    }
}
