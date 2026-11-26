using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Distortion.Quest
{
    public sealed class RoomView
    {
        public const float Width = 16;
        public const float Height = 9;
        public const string InteractableLayer = "Interactable";
        public const string ImportantTag = "Important";
        public static Vector2 ToWorld(Vector2 normalized) => new((normalized.x - .5f) * Width, (.5f - normalized.y) * Height);

        private sealed class Target
        {
            public HotspotPlacement Placement;
            public PolygonCollider2D Collider;
        }

        private readonly Transform parent;
        private readonly int layer;
        private readonly Material litMaterial;
        private readonly bool ownsMaterial;
        private readonly Light2D lightPrefab;
        private readonly Dictionary<Texture2D, Sprite> sprites = new();
        private readonly List<Target> targets = new();
        private readonly Dictionary<Collider2D, Target> lookup = new();
        private readonly List<Collider2D> hitResults = new();
        private readonly List<(RoomLight data, Light2D lamp)> lights = new();
        private GameObject root;
        private SpriteRenderer artwork;
        private Light2D global;
        private ViewDefinition view;
        private Color ambientTarget;
        private Perception lightPerception;

        public RoomView(Transform parent, Material material, Light2D lightPrefab)
        {
            this.parent = parent;
            this.lightPrefab = lightPrefab;
            layer = LayerMask.NameToLayer(InteractableLayer);
            if (layer < 0) Debug.LogError("Create the Interactable layer in Project Settings > Tags and Layers.");
            litMaterial = material;
            if (litMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
                if (shader != null) { litMaterial = new Material(shader); ownsMaterial = true; }
                else Debug.LogWarning("QuestSpriteLit material is missing; using the default sprite material.");
            }
        }

        public void Show(ViewDefinition definition, QuestSession session)
        {
            if (root != null)
            {
                root.SetActive(false);
                Object.Destroy(root);
            }
            targets.Clear(); lookup.Clear(); lights.Clear();
            view = definition;
            root = new GameObject("View | " + view.title);
            root.transform.SetParent(parent, false);
            root.SetActive(false);
            artwork = NewChild("Background").AddComponent<SpriteRenderer>();
            if (litMaterial != null) artwork.sharedMaterial = litMaterial;

            global = NewLight("Ambient light");
            global.lightType = Light2D.LightType.Global;
            global.intensity = view.ambientIntensity;

            foreach (var config in view.lights)
            {
                if (config == null) continue;
                var light = NewLight(config.label);
                light.transform.localPosition = ToWorld(config.position);
                light.transform.localRotation = Quaternion.Euler(0, 0, config.rotation);
                light.lightType = Light2D.LightType.Point;
                light.pointLightOuterRadius = config.radius;
                light.pointLightInnerRadius = config.radius * .09f;
                light.pointLightOuterAngle = config.angle;
                light.pointLightInnerAngle = config.angle * .75f;
                light.intensity = config.intensity;
                lights.Add((config, light));
            }

            foreach (var placement in view.hotspots)
            {
                if (placement?.hotspot == null || placement.polygon == null || placement.polygon.Length < 3) continue;
                var obj = NewChild("Hotspot | " + placement.hotspot.id);
                obj.layer = layer >= 0 ? layer : 0;
                var collider = obj.AddComponent<PolygonCollider2D>();
                collider.isTrigger = true;
                var points = new Vector2[placement.polygon.Length];
                for (int i = 0; i < points.Length; i++) points[i] = ToWorld(placement.polygon[i]);
                collider.pathCount = 1;
                collider.SetPath(0, points);
                var target = new Target { Placement = placement, Collider = collider };
                targets.Add(target);
                lookup.Add(collider, target);
            }
            Refresh(session);
            UpdateLighting(1);
            root.SetActive(true);
            Physics2D.SyncTransforms();
        }

        private Light2D NewLight(string name)
        {
            if (lightPrefab == null) return NewChild(name).AddComponent<Light2D>();
            var light = Object.Instantiate(lightPrefab, root.transform, false);
            light.gameObject.name = name;
            return light;
        }

        private GameObject NewChild(string name)
        {
            var result = new GameObject(name);
            result.transform.SetParent(root.transform, false);
            return result;
        }

        public static Texture2D ResolveArtwork(ViewDefinition view, QuestSession session)
        {
            var chosen = view.background;
            foreach (var variant in view.variants)
            {
                if (variant?.artwork == null) continue;
                if (!string.IsNullOrEmpty(variant.requiredFlag) && !session.HasFlag(variant.requiredFlag)) continue;
                if (variant.restrictPerception && variant.perception != session.State.perception) continue;
                chosen = variant.artwork;
            }
            return chosen;
        }

        public void Refresh(QuestSession session)
        {
            if (view == null) return;
            var selected = ResolveArtwork(view, session);
            if (selected != null)
            {
                if (!sprites.TryGetValue(selected, out var sprite))
                {
                    sprite = Sprite.Create(selected, new Rect(0, 0, selected.width, selected.height),
                        new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                    sprites.Add(selected, sprite);
                }
                artwork.sprite = sprite;
                artwork.transform.localScale = new Vector3(Width * 100 / selected.width, Height * 100 / selected.height, 1);
            }
            bool alternate = session.State.perception == Perception.Dima;
            lightPerception = session.State.perception;
            ambientTarget = alternate ? view.dimaAmbient : view.andreyAmbient;

            foreach (var target in targets)
            {
                var state = session.Resolve(target.Placement.hotspot);
                target.Collider.enabled = session.IsPlacementVisible(target.Placement);
                target.Collider.gameObject.tag = state != null && state.important ? ImportantTag : "Untagged";
            }
            Physics2D.SyncTransforms();
        }

        public void Tick(float deltaTime) => UpdateLighting(1 - Mathf.Exp(-deltaTime * 8f));

        private void UpdateLighting(float blend)
        {
            if (global == null) return;
            global.color = Color.Lerp(global.color, ambientTarget, blend);
            bool alternate = lightPerception == Perception.Dima;
            foreach (var light in lights)
                light.lamp.color = Color.Lerp(light.lamp.color, alternate ? light.data.dima : light.data.andrey, blend);
        }

        public HotspotPlacement Hit(Vector2 world, out bool important)
        {
            important = false;
            if (view == null || layer < 0 || Mathf.Abs(world.x) > Width / 2 || Mathf.Abs(world.y) > Height / 2) return null;
            Target best = null;
            hitResults.Clear();
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(1 << layer);
            Physics2D.OverlapPoint(world, filter, hitResults);
            foreach (var collider in hitResults)
                if (lookup.TryGetValue(collider, out var target) && (best == null || target.Placement.priority > best.Placement.priority))
                    best = target;
            if (best == null) return null;
            important = best.Collider.CompareTag(ImportantTag);
            return best.Placement;
        }

        public void Dispose()
        {
            foreach (var sprite in sprites.Values) Object.Destroy(sprite);
            sprites.Clear();
            if (root != null) Object.Destroy(root);
            if (litMaterial != null && ownsMaterial) Object.Destroy(litMaterial);
        }
    }
}
