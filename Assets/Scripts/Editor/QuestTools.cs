using System.Linq;
using Distortion.Quest;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Distortion.Editor
{
    public sealed class QuestTools : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        [MenuItem("Tools/Distortion/Validate Quest")]
        private static void ValidateMenu()
        {
            string[] problems = ValidateAll();
            if (problems.Length == 0)
            {
                Debug.Log("Distortion: все ассеты главы и параметры проекта прошли проверку.");
                EditorUtility.DisplayDialog("Distortion", "Ошибок данных не найдено.", "OK");
            }
            else
            {
                foreach (string error in problems) Debug.LogError(error);
                EditorUtility.DisplayDialog("Distortion", $"Найдено ошибок: {problems.Length}. Подробности в Console.", "OK");
            }
        }

        [MenuItem("Tools/Distortion/Reset Progress (Replay Intro)")]
        private static void ResetProgress()
        {
            if (!EditorUtility.DisplayDialog("Distortion", "Сбросить текущий прогресс и начать со вступления?\nСтарое сохранение будет архивировано.", "Сбросить", "Отмена"))
                return;
            if (new SaveRepository().ResetForNewGame(out _))
            {
                QuestLaunch.Mode = LaunchMode.Automatic;
                EditorUtility.DisplayDialog("Distortion", "Прогресс сброшен. Запустите MainMenu или Room в Play Mode.", "OK");
            }
            else
                EditorUtility.DisplayDialog("Distortion", "Не удалось сбросить прогресс. Подробности в Console.", "OK");
        }

        [MenuItem("Tools/Distortion/Reset Progress (Replay Intro)", true)]
        private static bool CanResetProgress() => !EditorApplication.isPlayingOrWillChangePlaymode;

        public void OnPreprocessBuild(BuildReport report)
        {
            string[] problems = ValidateAll();
            if (problems.Length > 0)
                throw new BuildFailedException("Distortion content validation:\n" + string.Join("\n", problems));
        }

        private static string[] ValidateAll()
        {
            var problems = AssetDatabase.FindAssets("t:QuestDefinition")
                .Select(guid => AssetDatabase.LoadAssetAtPath<QuestDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .SelectMany(QuestContentValidator.Validate).ToList();
            if (AssetDatabase.FindAssets("t:QuestDefinition").Length == 0) problems.Add("No quest chapter assets.");
            if (LayerMask.NameToLayer("Interactable") < 0) problems.Add("Missing Interactable layer.");
            if (!UnityEditorInternal.InternalEditorUtility.tags.Contains("Important")) problems.Add("Missing Important tag.");
            if (!(GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset))
                problems.Add("Default render pipeline must be the URP asset with a 2D renderer.");
            var light = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Light2DTemplate.prefab");
            if (light == null || light.GetComponent<Light2D>() == null) problems.Add("Missing Light2D template.");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0 || scenes[0] != "Assets/Scenes/MainMenu.unity")
                problems.Add("MainMenu must be the first build scene.");
            if (!scenes.Contains("Assets/Scenes/Room.unity")) problems.Add("Room scene is not enabled in build settings.");
            return problems.ToArray();
        }
    }
}
