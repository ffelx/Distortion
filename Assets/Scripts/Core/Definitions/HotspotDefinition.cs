using System;
using UnityEngine;

namespace Distortion.Quest
{
    public enum HotspotAction { Inspect, Navigate, Collect, Hidden, Read, Board }

    [Serializable]
    public sealed class ItemTransition
    {
        public ItemDefinition requiredItem;
        public string nextState;
        public bool consumeItem;
        public ItemDefinition reward;
        public string setFlag;
        [TextArea] public string feedback;
    }

    [Serializable]
    public sealed class HotspotState
    {
        public string id = "initial";
        public string enterWhenFlag;
        public bool enterForPerception;
        public Perception perception;
        public string title;
        [TextArea] public string hover;
        [TextArea(2, 6)] public string inspection;
        public HotspotAction action;
        public bool important;
        public ViewDefinition destination;
        public ItemDefinition item;
        public bool readOnPickup;
        public string nextState;
        public string setFlag;
        public ReadingDefinition reading;
        public ItemTransition[] transitions = Array.Empty<ItemTransition>();
    }

    [CreateAssetMenu(menuName = "Distortion/Quest/Hotspot", fileName = "Hotspot")]
    public sealed class HotspotDefinition : ScriptableObject
    {
        public string id;
        public string[] requiredFlags = Array.Empty<string>();
        public string initialState = "initial";
        public HotspotState[] states = Array.Empty<HotspotState>();
    }
}
