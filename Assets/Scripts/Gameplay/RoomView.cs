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
        private SpriteRenderer artwork, detail, cover;
        private float fadeLeft, fadeDuration;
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
            fadeLeft = 0;
            cover = null;
            targets.Clear(); lookup.Clear(); lights.Clear();
            view = definition;
            root = new GameObject("View | " + view.title);
            root.transform.SetParent(parent, false);
            root.SetActive(false);
            artwork = NewChild("Background").AddComponent<SpriteRenderer>();
            if (litMaterial != null) artwork.sharedMaterial = litMaterial;

            detail = null;
            if (view.detailView != null)
            {
                detail = NewChild("Detail | " + view.detailView.title).AddComponent<SpriteRenderer>();
                detail.sharedMaterial = artwork.sharedMaterial;
                detail.sortingOrder = artwork.sortingOrder + 1;
                detail.transform.localPosition = ToWorld(view.detailCenter);
            }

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
                if (!string.IsNullOrEmpty(variant.additionalFlag) && !session.HasFlag(variant.additionalFlag)) continue;
                if (variant.restrictPerception && variant.perception != session.State.perception) continue;
                chosen = variant.artwork;
            }
            return chosen;
        }

        private void SetArtwork(SpriteRenderer layer, ViewDefinition source, QuestSession session, Vector2 size)
        {
            var texture = ResolveArtwork(source, session);
            if (texture == null) return;
            if (!sprites.TryGetValue(texture, out var sprite))
            {
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                sprites.Add(texture, sprite);
            }
            if (layer.sprite == sprite) return;
            // Loading an already open drawer and picking up a note must not replay the unlock.
            if (layer.sprite != null && layer.sprite.texture == source.background && source.openingSeconds > 0)
            {
                cover = NewChild("Closed drawer").AddComponent<SpriteRenderer>();
                cover.sharedMaterial = layer.sharedMaterial;
                cover.sprite = layer.sprite;
                cover.transform.localPosition = layer.transform.localPosition;
                cover.transform.localScale = layer.transform.localScale;
                cover.sortingOrder = layer.sortingOrder + 1;
                fadeLeft = fadeDuration = source.openingSeconds;
            }
            layer.sprite = sprite;
            layer.transform.localScale = new Vector3(Width * size.x * 100 / texture.width,
                Height * size.y * 100 / texture.height, 1);
        }

        public void Refresh(QuestSession session)
        {
            if (view == null) return;
            SetArtwork(artwork, view, session, Vector2.one);
            if (detail != null) SetArtwork(detail, view.detailView, session, view.detailSize);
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

        public void Tick(float deltaTime)
        {
            UpdateLighting(1 - Mathf.Exp(-deltaTime * 8f));
            if (cover == null) return;
            fadeLeft = Mathf.Max(0, fadeLeft - deltaTime);
            cover.color = new Color(1, 1, 1, fadeLeft / fadeDuration);
            if (fadeLeft <= 0)
            {
                Object.Destroy(cover.gameObject);
                cover = null;
            }
        }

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
            if (fadeLeft > 0 || view == null || layer < 0 || Mathf.Abs(world.x) > Width / 2 || Mathf.Abs(world.y) > Height / 2) return null;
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
