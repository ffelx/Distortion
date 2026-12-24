using Distortion.Quest;
using UnityEditor;
using UnityEngine;

namespace Distortion.Editor
{
    [CustomEditor(typeof(QuestAudioSettings))]
    public sealed class QuestAudioSettingsEditor : UnityEditor.Editor
    {
        private static readonly string[] Channels =
        {
            "Все звуки", "Ночная комната", "Часы", "Гул лампы", "Щелчок", "Шорох бумаги"
        };

        [MenuItem("Tools/Distortion/Audio Settings")]
        private static void OpenSettings()
        {
            var settings = QuestAudioSettings.LoadDefault();
            if (settings == null)
            {
                Debug.LogWarning("Не найден Assets/Resources/AudioSettings.asset");
                return;
            }
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        public override void OnInspectorGUI()
        {
            var settings = (QuestAudioSettings)target;
            serializedObject.Update();
            bool playing = EditorApplication.isPlaying;
            EditorGUILayout.LabelField("Соло действует в Play Mode; громкость сохраняется в ассете.", EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUI.DisabledScope(!playing))
            {
                int current = playing ? (int)QuestAudioSettings.SoloChannel : 0;
                int next = EditorGUILayout.Popup("Слушать отдельно", current, Channels);
                if (playing) QuestAudioSettings.SoloChannel = (QuestAudioChannel)next;
            }
            EditorGUILayout.Space(4);
            DrawChannel("Ночная комната", nameof(settings.room), nameof(settings.roomVolume));
            DrawChannel("Часы", nameof(settings.clock), nameof(settings.clockVolume));
            DrawChannel("Гул лампы", nameof(settings.lamp), nameof(settings.lampVolume));
            DrawChannel("Щелчок / кнопки", nameof(settings.click), nameof(settings.clickVolume));
            DrawChannel("Шорох бумаги", nameof(settings.paper), nameof(settings.paperVolume));
            serializedObject.ApplyModifiedProperties();

            using (new EditorGUI.DisabledScope(!playing))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Проверить щелчок"))
                    QuestAudio.PlayPreview(settings.click, settings.ConfiguredVolume(QuestAudioChannel.Click));
                if (GUILayout.Button("Проверить бумагу"))
                    QuestAudio.PlayPreview(settings.paper, settings.ConfiguredVolume(QuestAudioChannel.Paper));
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("Сохранить настройки"))
                AssetDatabase.SaveAssetIfDirty(settings);
        }

        private void DrawChannel(string label, string clipName, string volumeName)
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty(clipName), new GUIContent("Запись"));
            var volume = serializedObject.FindProperty(volumeName);
            EditorGUI.BeginChangeCheck();
            int percent = EditorGUILayout.IntSlider("Громкость, %", Mathf.RoundToInt(volume.floatValue * 100), 0, 100);
            if (EditorGUI.EndChangeCheck()) volume.floatValue = percent / 100f;
            EditorGUILayout.Space(4);
        }
    }
}
