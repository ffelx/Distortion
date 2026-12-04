using System;
using UnityEngine;

namespace Distortion.Quest
{
    public sealed class QuestAudio : IDisposable
    {
        private readonly AudioSource ambient;
        private readonly AudioSource effects;
        private readonly AudioClip click;
        private readonly AudioClip pickup;
        private readonly AudioClip generatedAmbient, generatedClick, generatedPickup;
        private static AudioSource clickSource;
        private const float EffectVolume = .65f;
        private const int Rate = 22050;

        public QuestAudio(GameObject owner, QuestDefinition data)
        {
            ambient = owner.AddComponent<AudioSource>();
            ambient.spatialBlend = 0;
            ambient.loop = true;
            ambient.playOnAwake = false;
            ambient.volume = .85f;
            effects = owner.AddComponent<AudioSource>();
            effects.spatialBlend = 0;
            effects.playOnAwake = false;
            effects.volume = EffectVolume;
            ambient.clip = data.ambientClip != null ? data.ambientClip : (generatedAmbient = CreateAmbient());
            var configuredClick = data.clickClip != null ? data.clickClip : UiAudioSettings.DefaultClick();
            click = configuredClick != null ? configuredClick : (generatedClick = CreateEffect(false));
            pickup = data.pickupClip != null ? data.pickupClip : (generatedPickup = CreateEffect(true));
        }

        public void Start() { if (!ambient.isPlaying) ambient.Play(); }
        public void Click(bool collect = false)
        {
            if (collect) effects.PlayOneShot(pickup);
            else PlayClick(click);
        }

        public static void PlayClick(AudioClip clip)
        {
            if (clip == null || !Application.isPlaying) return;
            if (clickSource == null)
            {
                var root = new GameObject("Click Audio", typeof(AudioSource));
                UnityEngine.Object.DontDestroyOnLoad(root);
                clickSource = root.GetComponent<AudioSource>();
                clickSource.playOnAwake = false;
                clickSource.spatialBlend = 0;
                clickSource.volume = EffectVolume;
            }
            clickSource.PlayOneShot(clip);
        }

        public void SetPerception(Perception perception) => ambient.pitch = perception == Perception.Dima ? .94f : 1f;

        private static AudioClip CreateAmbient()
        {
            const int seconds = 16;
            float[] samples = new float[Rate * seconds];
            var random = new System.Random(1202);
            float wind = 0, hiss = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(random.NextDouble() * 2 - 1);
                wind = Mathf.Lerp(wind, noise, .006f);
                hiss = Mathf.Lerp(hiss, noise, .06f);
                float gust = .6f + .25f * Mathf.Sin(t * Mathf.PI / 4) + .15f * Mathf.Sin(t * Mathf.PI / 2);
                float hum = Mathf.Sin(t * 50 * 2 * Mathf.PI) * .013f + Mathf.Sin(t * 100 * 2 * Mathf.PI) * .005f;
                float tickT = t % 1f;
                float tick = tickT < .055f ? Mathf.Exp(-tickT * 110) * (Mathf.Sin(tickT * 2 * Mathf.PI * 1450) * .052f + noise * .028f) : 0;
                float edge = Mathf.Clamp01(Mathf.Min(t, seconds - t) * 4);
                samples[i] = (wind * .48f + hiss * .032f) * gust * edge + hum + tick;
            }
            return Create("Night | wind, clock and lamp", samples);
        }

        private static AudioClip CreateEffect(bool paper)
        {
            int length = (int)(Rate * (paper ? .28f : .12f));
            var random = new System.Random(paper ? 77 : 34);
            float[] values = new float[length];
            float low = 0;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(random.NextDouble() * 2 - 1);
                low = Mathf.Lerp(low, noise, paper ? .18f : .5f);
                float envelope = Mathf.Min(1, t * 200) * Mathf.Exp(-t * (paper ? 15 : 65));
                values[i] = envelope * (paper ? (noise - low) * .14f + low * .19f
                    : Mathf.Sin(t * 850 * 2 * Mathf.PI) * .075f + low * .13f);
            }
            return Create(paper ? "Paper rustle" : "Quiet click", values);
        }

        private static AudioClip Create(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void Dispose()
        {
            if (ambient != null) ambient.Stop();
            foreach (var clip in new[] { generatedAmbient, generatedClick, generatedPickup })
                if (clip != null) UnityEngine.Object.Destroy(clip);
        }
    }
}
