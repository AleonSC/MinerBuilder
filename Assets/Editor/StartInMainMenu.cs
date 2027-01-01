using UnityEditor;
using UnityEditor.SceneManagement;

namespace MinerBuilder.Editor
{
    /// <summary>Makes Play start in the main menu, like the finished game, whichever scene is open.</summary>
    [InitializeOnLoad]
    static class StartInMainMenu
    {
        const string ScenePath = "Assets/Scenes/MainMenu.unity";

        // The scene can't be looked up yet while scripts are still loading.
        static StartInMainMenu() => EditorApplication.delayCall += () =>
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
    }
}
