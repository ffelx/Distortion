using System;
using UnityEngine;

namespace Distortion.Quest
{
    public sealed class QuestAudio : IDisposable
    {
        private readonly GameObject root;
        private readonly AudioSource room, clock, lamp, paper;
        private readonly QuestAudioSettings settings;
        private readonly AudioClip legacyAmbient, legacyClick, legacyPickup;
        private static AudioSource clickSource;
        private bool started;

        public QuestAudio(GameObject owner, QuestDefinition data)
        {
            settings = data.audioSettings != null ? data.audioSettings : QuestAudioSettings.LoadDefault();
            legacyAmbient = data.ambientClip;
            legacyClick = data.clickClip != null ? data.clickClip : UiAudioSettings.DefaultClick();
            legacyPickup = data.pickupClip;
            if (settings == null)
                Debug.LogWarning("Не найден AudioSettings.asset; используются старые звуковые настройки.", owner);

            root = new GameObject("Quest Audio");
            root.transform.SetParent(owner.transform, false);
            room = CreateSource(root.transform, "Room tone", true);
            clock = CreateSource(root.transform, "Clock", true);
            lamp = CreateSource(root.transform, "Lamp", true);
            paper = CreateSource(root.transform, "Paper pickup", false);
            Tick();
        }

        public void Start()
        {
            started = true;
            Tick();
        }

        public void Tick()
        {
            UpdateLoop(room, QuestAudioChannel.Room);
            UpdateLoop(clock, QuestAudioChannel.Clock);
            UpdateLoop(lamp, QuestAudioChannel.Lamp);
            paper.volume = Volume(QuestAudioChannel.Paper);
            if (clickSource != null)
                clickSource.volume = Volume(QuestAudioChannel.Click);
        }

        private void UpdateLoop(AudioSource source, QuestAudioChannel channel)
        {
            AudioClip clip = Clip(channel);
            if (source.clip != clip)
            {
                source.Stop();
                source.clip = clip;
            }
            source.volume = Volume(channel);
            if (started && clip != null && !source.isPlaying)
                source.Play();
        }

        private AudioClip Clip(QuestAudioChannel channel)
        {
            if (settings != null) return settings.GetClip(channel);
            return channel switch
            {
                QuestAudioChannel.Room => legacyAmbient,
                QuestAudioChannel.Click => legacyClick,
                QuestAudioChannel.Paper => legacyPickup,
                _ => null
            };
        }

        private float Volume(QuestAudioChannel channel)
        {
            if (settings != null) return settings.GetVolume(channel);
            return channel switch
            {
                QuestAudioChannel.Room => .85f,
                QuestAudioChannel.Click or QuestAudioChannel.Paper => .65f,
                _ => 0f
            };
        }

        public void PlayObject(AudioClip clip)
        {
            if (clip != null) PlayClick(clip, Volume(QuestAudioChannel.Click));
        }

        public void Click(bool collect = false)
        {
            if (collect)
            {
                AudioClip clip = Clip(QuestAudioChannel.Paper);
                paper.volume = Volume(QuestAudioChannel.Paper);
                if (clip != null && paper.volume > 0) paper.PlayOneShot(clip);
            }
            else PlayClick(Clip(QuestAudioChannel.Click), Volume(QuestAudioChannel.Click));
        }

        public static void PlayClick(AudioClip clip, float volume)
        {
            if (!Application.isPlaying) return;
            volume = Mathf.Clamp01(volume);
            if (clickSource != null) clickSource.volume = volume;
            if (clip == null || volume <= 0) return;
            if (clickSource == null)
            {
                var obj = new GameObject("Click Audio", typeof(AudioSource));
                UnityEngine.Object.DontDestroyOnLoad(obj);
                clickSource = obj.GetComponent<AudioSource>();
                Configure(clickSource, false);
            }
            clickSource.volume = volume;
            clickSource.PlayOneShot(clip);
        }

        public void SetPerception(Perception perception)
        {
            float pitch = perception == Perception.Dima ? .94f : 1f;
            room.pitch = clock.pitch = lamp.pitch = pitch;
        }

        private static AudioSource CreateSource(Transform parent, string name, bool loop)
        {
            var obj = new GameObject(name, typeof(AudioSource));
            obj.transform.SetParent(parent, false);
            var source = obj.GetComponent<AudioSource>();
            Configure(source, loop);
            return source;
        }

        private static void Configure(AudioSource source, bool loop)
        {
            source.spatialBlend = 0;
            source.playOnAwake = false;
            source.loop = loop;
        }

#if UNITY_EDITOR
        public static void PlayPreview(AudioClip clip, float volume)
        {
            if (!Application.isPlaying || clip == null || volume <= 0) return;
            var obj = new GameObject("Audio preview", typeof(AudioSource));
            var source = obj.GetComponent<AudioSource>();
            Configure(source, false);
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume);
            source.Play();
            UnityEngine.Object.Destroy(obj, clip.length + .1f);
        }
#endif

        public void Dispose()
        {
            if (root == null) return;
            foreach (var source in root.GetComponentsInChildren<AudioSource>())
                source.Stop();
            UnityEngine.Object.Destroy(root);
        }
    }
}
