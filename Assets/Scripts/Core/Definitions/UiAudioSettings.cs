using UnityEngine;

namespace Distortion.Quest
{
    [CreateAssetMenu(menuName = "Distortion/Quest/UI Audio", fileName = "UiAudio")]
    public sealed class UiAudioSettings : ScriptableObject
    {
        public AudioClip click;

        public static AudioClip DefaultClick()
        {
            var settings = Resources.Load<UiAudioSettings>("UiAudio");
            return settings != null ? settings.click : null;
        }
    }
}
