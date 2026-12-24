using System;
using System.Collections.Generic;

namespace Distortion.Quest
{
    [Serializable]
    public sealed class ObjectState
    {
        public string hotspotId;
        public string stateId;
    }

    [Serializable]
    public sealed class QuestState
    {
        public int version = 1;
        public string chapterId;
        public bool introSeen;
        public string viewId;
        public string boardSketch;
        public Perception perception;
        public List<string> inventory = new();
        public List<string> flags = new();
        public List<ObjectState> objects = new();
        public List<string> backStack = new();
    }
}
