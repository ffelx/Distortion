using System;
using UnityEngine;

namespace Distortion.Quest
{
    [Serializable]
    public sealed class ItemRecipe
    {
        public ItemDefinition first;
        public ItemDefinition second;
        public ItemDefinition result;
        public bool consumeFirst = true;
        public bool consumeSecond = true;
        public string setFlag;
        [TextArea] public string feedback;
    }

    [CreateAssetMenu(menuName = "Distortion/Quest/Chapter", fileName = "Chapter")]
    public sealed class QuestDefinition : ScriptableObject
    {
        public string chapterId = "chapter.one";
        public string chapterTitle = "Ночь перед экзаменом";
        [TextArea(2, 5)] public string[] introLines = Array.Empty<string>();
        [TextArea] public string awakeningThought;
        public ViewDefinition startView;
        public ViewDefinition[] views = Array.Empty<ViewDefinition>();
        public Texture2D boardArtwork;
        [TextArea] public string boardPrompt;
        [TextArea] public string[] boardQuestions = Array.Empty<string>();
        public ItemDefinition[] items = Array.Empty<ItemDefinition>();
        public ItemRecipe[] recipes = Array.Empty<ItemRecipe>();
        [Min(1)] public float hintDelay = 45;
        public string firstClueFlag;
        public bool enablePerception = true;
        public AnimationCurve shakeEnvelope = AnimationCurve.EaseInOut(0, 1, 1, 0);
        [Min(0)] public float shakeAmplitude = .035f;
        [Min(.05f)] public float shakeDuration = .65f;
        [Header("Rendering")]
        public Material spriteLitMaterial;
        [Header("Audio (optional chapter settings)")]
        public QuestAudioSettings audioSettings;
        [HideInInspector] public AudioClip ambientClip;
        [HideInInspector] public AudioClip clickClip;
        [HideInInspector] public AudioClip pickupClip;

        public ViewDefinition FindView(string id) => Array.Find(views ?? Array.Empty<ViewDefinition>(), v => v != null && v.id == id);
        public ItemDefinition FindItem(string id) => Array.Find(items ?? Array.Empty<ItemDefinition>(), i => i != null && i.id == id);
    }
}
