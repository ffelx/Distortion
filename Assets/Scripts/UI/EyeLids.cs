using UnityEngine;
using UnityEngine.UI;

namespace Distortion.Quest
{
    [RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
    public sealed class EyeLids : RawImage
    {
        private const int Width = 384, Height = 216;
        private float opening;
        private Texture2D mask;
        private Color32[] pixels;

        public float Opening
        {
            get => opening;
            set
            {
                float next = Mathf.Clamp01(value);
                if (mask != null && Mathf.Approximately(opening, next)) return;
                opening = next;
                RefreshMask();
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            RefreshMask();
        }

        private void RefreshMask()
        {
            if (mask == null)
            {
                mask = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                mask.name = "Awakening | eyelid alpha";
                mask.wrapMode = TextureWrapMode.Clamp;
                mask.filterMode = FilterMode.Bilinear;
                pixels = new Color32[Width * Height];
                texture = mask;
                color = Color.white;
            }

            float radius = Mathf.Lerp(Width * .37f, Width * 1.04f, opening);
            float height = Height * .78f * opening;
            const float feather = 8f;
            for (int x = 0; x < Width; x++)
            {
                float u = (x + .5f - Width * .5f) / radius;
                float arc = Mathf.Sqrt(Mathf.Max(0, 1 - u * u));
                float upper = Height * .5f + height * arc * 1.08f;
                float lower = Height * .5f - height * arc * .93f;
                for (int y = 0; y < Height; y++)
                {
                    float distance = Mathf.Min(y + .5f - lower, upper - y - .5f);
                    float inside = Mathf.Clamp01(distance / feather);
                    float alpha = opening >= .999f ? 0 : 1 - inside * inside * (3 - 2 * inside);
                    pixels[y * Width + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(alpha * 255));
                }
            }
            mask.SetPixels32(pixels);
            mask.Apply(false, false);
        }

        protected override void OnDestroy()
        {
            if (mask != null)
            {
                if (Application.isPlaying) Destroy(mask);
                else DestroyImmediate(mask);
            }
            base.OnDestroy();
        }
    }
}
