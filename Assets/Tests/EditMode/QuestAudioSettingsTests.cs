using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Distortion.Quest.Tests
{
    public sealed class QuestAudioSettingsTests
    {
        [Test]
        public void DefaultProfileHasFiveSeparateImportedClips()
        {
            var settings = AssetDatabase.LoadAssetAtPath<QuestAudioSettings>("Assets/Resources/AudioSettings.asset");
            Assert.NotNull(settings);
            AudioClip[] clips = { settings.room, settings.clock, settings.lamp, settings.click, settings.paper };
            foreach (var clip in clips)
            {
                Assert.NotNull(clip);
                Assert.Greater(clip.length, 0f);
            }
            Assert.AreEqual(5, clips.Distinct().Count());
            Assert.AreEqual(settings, QuestAudioSettings.LoadDefault());
        }

        [Test]
        public void ChangingOneVolumeDoesNotChangeOtherChannels()
        {
            var settings = ScriptableObject.CreateInstance<QuestAudioSettings>();
            try
            {
                settings.roomVolume = .2f;
                settings.clockVolume = .4f;
                settings.lampVolume = .6f;
                settings.clickVolume = .8f;
                settings.paperVolume = 1f;
                Assert.AreEqual(.2f, settings.ConfiguredVolume(QuestAudioChannel.Room));
                Assert.AreEqual(.4f, settings.ConfiguredVolume(QuestAudioChannel.Clock));
                Assert.AreEqual(.6f, settings.ConfiguredVolume(QuestAudioChannel.Lamp));
                Assert.AreEqual(.8f, settings.ConfiguredVolume(QuestAudioChannel.Click));
                Assert.AreEqual(1f, settings.ConfiguredVolume(QuestAudioChannel.Paper));
                settings.clockVolume = 0;
                Assert.AreEqual(0f, settings.ConfiguredVolume(QuestAudioChannel.Clock));
                Assert.AreEqual(.6f, settings.ConfiguredVolume(QuestAudioChannel.Lamp));
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void SavedVolumesStayWithinAudioSourceRange()
        {
            var settings = ScriptableObject.CreateInstance<QuestAudioSettings>();
            try
            {
                settings.roomVolume = -1;
                settings.lampVolume = 2;
                Assert.AreEqual(0f, settings.ConfiguredVolume(QuestAudioChannel.Room));
                Assert.AreEqual(1f, settings.ConfiguredVolume(QuestAudioChannel.Lamp));
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void EditorSoloIsNotPartOfTheSavedProfile()
        {
            var settings = ScriptableObject.CreateInstance<QuestAudioSettings>();
            try
            {
                QuestAudioSettings.SoloChannel = QuestAudioChannel.Lamp;
                Assert.AreEqual(settings.roomVolume, settings.ConfiguredVolume(QuestAudioChannel.Room));
                Assert.False(EditorJsonUtility.ToJson(settings).Contains("SoloChannel"));
            }
            finally
            {
                QuestAudioSettings.SoloChannel = QuestAudioChannel.All;
                Object.DestroyImmediate(settings);
            }
        }
    }
}
