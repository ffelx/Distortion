using UnityEngine;

namespace Distortion.Quest
{
    [CreateAssetMenu(menuName = "Distortion/Quest/Item", fileName = "Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        public string id;
        public string title;
        [TextArea(2, 6)] public string description;
        [TextArea(2, 6)] public string readableText;
        public Texture2D artwork;
        public bool handwritten;
        public ReadingDefinition document;
    }
}
