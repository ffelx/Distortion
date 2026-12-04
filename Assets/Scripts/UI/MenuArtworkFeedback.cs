using UnityEngine;
using UnityEngine.UI;

namespace Distortion.Quest
{
    [RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
    public sealed class MenuArtworkFeedback : MaskableGraphic
    {
        private Texture2D artwork;
        private Vector2[] outline;
        private Rect buttonBounds;
        private Vector2 artworkSize;

        public override Texture mainTexture => artwork != null ? artwork : base.mainTexture;

        public void Configure(Texture2D texture, Rect bounds, Vector2 size, Vector2[] shape)
        {
            artwork = texture;
            buttonBounds = bounds;
            artworkSize = size;
            outline = new Vector2[shape.Length];
            Vector2 ratio = new Vector2(size.x / 1280f, size.y / 731f);
            for (int i = 0; i < shape.Length; i++) outline[i] = Vector2.Scale(shape[i], ratio);
            raycastTarget = false;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        private void Update()
        {
            Color tint = canvasRenderer.GetColor();
            float lift = Mathf.Lerp(.012f, .055f, Mathf.InverseLerp(.82f, 1f, tint.r)) * tint.a;
            if (!Mathf.Approximately(rectTransform.localScale.x, 1f + lift))
                rectTransform.localScale = Vector3.one * (1f + lift);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (artwork == null || outline == null || outline.Length < 3) return;
            Vector2 center = Vector2.zero;
            foreach (var point in outline) center += point;
            center /= outline.Length;
            int count = outline.Length;
            AddPoint(mesh, center, color);
            foreach (var point in outline) AddPoint(mesh, point, color);
            Color faded = color;
            faded.a = 0;
            foreach (var point in outline)
                AddPoint(mesh, point + (point - center).normalized * 10, faded);
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                mesh.AddTriangle(0, 1 + i, 1 + next);
                mesh.AddTriangle(1 + i, 1 + count + i, 1 + count + next);
                mesh.AddTriangle(1 + i, 1 + count + next, 1 + next);
            }
        }

        private void AddPoint(VertexHelper mesh, Vector2 pixel, Color tint)
        {
            Vector2 position = new Vector2(pixel.x - buttonBounds.center.x, buttonBounds.center.y - pixel.y);
            Vector2 uv = new Vector2(pixel.x / artworkSize.x, 1 - pixel.y / artworkSize.y);
            mesh.AddVert(position, tint, uv);
        }
    }
}
