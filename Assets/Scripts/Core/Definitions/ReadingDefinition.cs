using System;
using UnityEngine;

namespace Distortion.Quest
{
    [CreateAssetMenu(menuName = "Distortion/Quest/Reading", fileName = "Reading")]
    public sealed class ReadingDefinition : ScriptableObject
    {
        public Texture2D spread;
        public Texture2D illustration;
        public string heading;
        [TextArea(4, 14)] public string[] pages = Array.Empty<string>();
        public string readFlag;
        public string[] pageTitles = Array.Empty<string>();
        public string inventoryOpenFlag;
        [TextArea] public string closeThought;
        [TextArea] public string openingThought;
        [TextArea] public string marginNote;
        public string marginFlag;
        [TextArea] public string firstThought;
        [Min(.001f)] public float secondsPerCharacter = .03f;
        // Optional hidden item on the left-hand page. The claim survives spending the item.
        public ItemDefinition hiddenItem;
        public string claimedFlag;
        public string pageHint;
    }
}
