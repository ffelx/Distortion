using UnityEngine;

namespace Distortion.Quest
{
    public sealed class QuestCursor
    {
        private Texture2D inspect;
        private Texture2D take;
        private Texture2D travel;
        private Texture2D current;

        public void Show(HotspotAction? action, bool hasSelection)
        {
            Texture2D next = null;
            if (action.HasValue)
            {
                if (hasSelection || action == HotspotAction.Collect) next = take ??= Build(1);
                else if (action == HotspotAction.Navigate) next = travel ??= Build(2);
                else next = inspect ??= Build(0);
            }
            if (next == current) return;
            current = next;
            Cursor.SetCursor(next, next == null ? Vector2.zero : new Vector2(12, 12), CursorMode.Auto);
        }

        private static Texture2D Build(int type)
        {
            var image = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[1024];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    Vector2 p = new(x, 31 - y);
                    float d;
                    if (type == 0)
                        d = Mathf.Min(Mathf.Abs(Vector2.Distance(p, new Vector2(12, 12)) - 8), Segment(p, new Vector2(18, 18), new Vector2(27, 27)));
                    else if (type == 1)
                    {
                        d = Mathf.Min(Segment(p, new Vector2(12, 4), new Vector2(12, 20)),
                            Segment(p, new Vector2(7, 14), new Vector2(12, 20)));
                        d = Mathf.Min(d, Segment(p, new Vector2(17, 14), new Vector2(12, 20)));
                        d = Mathf.Min(d, Segment(p, new Vector2(5, 25), new Vector2(20, 25)));
                    }
                    else
                    {
                        d = Segment(p, new Vector2(5, 12), new Vector2(25, 12));
                        d = Mathf.Min(d, Segment(p, new Vector2(25, 12), new Vector2(17, 4)));
                        d = Mathf.Min(d, Segment(p, new Vector2(25, 12), new Vector2(17, 20)));
                    }
                    if (d < 1.5f) pixels[y * 32 + x] = new Color(.94f, .92f, .88f, 1);
                    else if (d < 2.6f) pixels[y * 32 + x] = new Color(.04f, .03f, .02f, .9f);
                }
            image.SetPixels(pixels);
            image.Apply();
            return image;
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            return Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude));
        }

        public void Dispose()
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            if (inspect != null) Object.Destroy(inspect);
            if (take != null) Object.Destroy(take);
            if (travel != null) Object.Destroy(travel);
        }
    }
}
