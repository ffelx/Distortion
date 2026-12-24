using UnityEngine;

namespace Distortion.Quest
{
    public enum QuestAudioChannel { All, Room, Clock, Lamp, Click, Paper }

    [CreateAssetMenu(menuName = "Distortion/Quest/Audio Settings", fileName = "AudioSettings")]
    public sealed class QuestAudioSettings : ScriptableObject
    {
        public AudioClip room;
        [Range(0, 1)] public float roomVolume = .34f;
        public AudioClip clock;
        [Range(0, 1)] public float clockVolume = .34f;
        public AudioClip lamp;
        [Range(0, 1)] public float lampVolume = .34f;
        public AudioClip click;
        [Range(0, 1)] public float clickVolume = .65f;
        public AudioClip paper;
        [Range(0, 1)] public float paperVolume = .65f;

        public static QuestAudioSettings LoadDefault() => Resources.Load<QuestAudioSettings>("AudioSettings");

        public AudioClip GetClip(QuestAudioChannel channel) => channel switch
        {
            QuestAudioChannel.Room => room,
            QuestAudioChannel.Clock => clock,
            QuestAudioChannel.Lamp => lamp,
            QuestAudioChannel.Click => click,
            QuestAudioChannel.Paper => paper,
            _ => null
        };

        public float ConfiguredVolume(QuestAudioChannel channel) => Mathf.Clamp01(channel switch
        {
            QuestAudioChannel.Room => roomVolume,
            QuestAudioChannel.Clock => clockVolume,
            QuestAudioChannel.Lamp => lampVolume,
            QuestAudioChannel.Click => clickVolume,
            QuestAudioChannel.Paper => paperVolume,
            _ => 0f
        });

        public float GetVolume(QuestAudioChannel channel)
        {
#if UNITY_EDITOR
            if (Application.isPlaying && SoloChannel != QuestAudioChannel.All && SoloChannel != channel)
                return 0;
#endif
            return ConfiguredVolume(channel);
        }

#if UNITY_EDITOR
        public static QuestAudioChannel SoloChannel { get; set; } = QuestAudioChannel.All;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSolo() => SoloChannel = QuestAudioChannel.All;
#endif
    }
}
