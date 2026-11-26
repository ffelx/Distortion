using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Distortion
{
    public static class MainMenuControllerEditor
    {
        private const string BuildCommand = "Tools/Distortion/Build Main Menu";

        [MenuItem(BuildCommand)]
        private static void BuildMainMenu()
        {
            Scene scene = SceneManager.GetActiveScene();
            MainMenuController prototype = FindMenu(scene);
            if (prototype == null || !prototype.HasBackground)
            {
                EditorUtility.DisplayDialog("Distortion", "В сцене нужен Main Menu Controller с назначенным фоном.", "OK");
                return;
            }

            if (prototype.HasEditableInterface)
            {
                EditorUtility.DisplayDialog("Distortion", "Меню уже собрано. Его объекты находятся в Canvas.", "OK");
                return;
            }

            GameObject canvas = prototype.CreateEditableInterface();
            if (canvas != null)
                Selection.activeGameObject = canvas;
        }

        [MenuItem(BuildCommand, true)]
        private static bool CanBuildMainMenu()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode
                && PrefabStageUtility.GetCurrentPrefabStage() == null
                && SceneManager.GetActiveScene().name == "MainMenu";
        }

        private static MainMenuController FindMenu(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent<MainMenuController>(out var prototype))
                    return prototype;
            }

            return null;
        }
    }
}
