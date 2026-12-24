using System;
using UnityEngine;

namespace Distortion.Quest
{
    public enum Perception { Andrey, Dima }

    [Serializable]
    public sealed class HotspotPlacement
    {
        public HotspotDefinition hotspot;
        [Tooltip("Normalized image coordinates from top left. 0..1.")]
        public Vector2[] polygon = Array.Empty<Vector2>();
        [Tooltip("Higher values win when colliders overlap.")]
        public int priority;
        [Tooltip("Optional context gates, for example a clue visible only to Dima.")]
        public string requiredFlag;
        public string forbiddenFlag;
        public bool restrictPerception;
        public Perception perception;
    }

    [Serializable]
    public sealed class ArtworkVariant
    {
        public string additionalFlag;
        public string requiredFlag;
        public bool restrictPerception;
        public Perception perception;
        public Texture2D artwork;
    }

    [Serializable]
    public sealed class RoomLight
    {
        public string label;
        public Vector2 position;
        [Min(0.01f)] public float radius = 4f;
        [Range(1, 360)] public float angle = 360;
        public float rotation;
        [Min(0)] public float intensity = .35f;
        public Color andrey = Color.white;
        public Color dima = Color.white;
    }

    [Serializable]
    public sealed class ViewLink
    {
        public string label;
        public ViewDefinition destination;
    }

    [CreateAssetMenu(menuName = "Distortion/Quest/View", fileName = "View")]
    public sealed class ViewDefinition : ScriptableObject
    {
        public string id;
        public string title;
        public Texture2D background;
        [Tooltip("Optional detail drawn inside this view, in normalized top-left coordinates.")]
        public ViewDefinition detailView;
        public Vector2 detailCenter;
        public Vector2 detailSize;
        [Min(0)] public float openingSeconds;
        public AudioClip openingClip;
        public ArtworkVariant[] variants = Array.Empty<ArtworkVariant>();
        public HotspotPlacement[] hotspots = Array.Empty<HotspotPlacement>();
        public ViewLink[] links = Array.Empty<ViewLink>();
        [Range(0, 2)] public float ambientIntensity = .92f;
        public Color andreyAmbient = new Color(.94f, .96f, 1f);
        public Color dimaAmbient = new Color(1f, .94f, .84f);
        public RoomLight[] lights = Array.Empty<RoomLight>();
        [TextArea] public string idleHint;
        [TextArea] public string idleHintAfterClue;
    }
}
