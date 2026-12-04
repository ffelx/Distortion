using UnityEngine;
using UnityEngine.UI;

namespace Distortion.Quest
{
    public enum QuestGlyphKind { Pause, Bag, Eye, Back, Forward, Close, Document, Object, Grip }

    [RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
    public sealed class QuestGlyph : MaskableGraphic
    {
        private QuestGlyphKind kind;
        public QuestGlyphKind Kind
        {
            get => kind;
            set { kind = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            switch (kind)
            {
                case QuestGlyphKind.Pause:
                    Stroke(mesh, 8, 5, 8, 19, 2);
                    Stroke(mesh, 16, 5, 16, 19, 2);
                    break;
                case QuestGlyphKind.Bag:
                    Path(mesh, new Vector2(4, 8), new Vector2(20, 8), new Vector2(21, 20),
                        new Vector2(3, 20), new Vector2(4, 8));
                    Path(mesh, new Vector2(8, 8), new Vector2(8, 5), new Vector2(10, 3),
                        new Vector2(14, 3), new Vector2(16, 5), new Vector2(16, 8));
                    Stroke(mesh, 4, 12, 20, 12);
                    break;
                case QuestGlyphKind.Eye:
                    Path(mesh, new Vector2(2, 12), new Vector2(5, 8), new Vector2(9, 6),
                        new Vector2(15, 6), new Vector2(19, 8), new Vector2(22, 12),
                        new Vector2(19, 16), new Vector2(15, 18), new Vector2(9, 18),
                        new Vector2(5, 16), new Vector2(2, 12));
                    Circle(mesh, 12, 12, 3.2f);
                    break;
                case QuestGlyphKind.Back:
                    Path(mesh, new Vector2(12, 5), new Vector2(5, 12), new Vector2(12, 19));
                    Stroke(mesh, 5, 12, 21, 12);
                    break;
                case QuestGlyphKind.Forward:
                    Path(mesh, new Vector2(12, 5), new Vector2(19, 12), new Vector2(12, 19));
                    Stroke(mesh, 3, 12, 19, 12);
                    break;
                case QuestGlyphKind.Close:
                    Stroke(mesh, 6, 6, 18, 18);
                    Stroke(mesh, 6, 18, 18, 6);
                    break;
                case QuestGlyphKind.Document:
                    Path(mesh, new Vector2(5, 3), new Vector2(15, 3), new Vector2(19, 7),
                        new Vector2(19, 21), new Vector2(5, 21), new Vector2(5, 3));
                    Path(mesh, new Vector2(15, 3), new Vector2(15, 7), new Vector2(19, 7));
                    Stroke(mesh, 8, 11, 16, 11);
                    Stroke(mesh, 8, 15, 16, 15);
                    break;
                case QuestGlyphKind.Grip:
                    for (int y = 5; y <= 19; y += 7)
                    {
                        Stroke(mesh, 8, y, 8, y + 1, 2.4f);
                        Stroke(mesh, 15, y, 15, y + 1, 2.4f);
                    }
                    break;
                default:
                    Path(mesh, new Vector2(12, 3), new Vector2(21, 8), new Vector2(21, 16),
                        new Vector2(12, 21), new Vector2(3, 16), new Vector2(3, 8), new Vector2(12, 3));
                    Path(mesh, new Vector2(3, 8), new Vector2(12, 13), new Vector2(21, 8));
                    Stroke(mesh, 12, 13, 12, 21);
                    break;
            }
        }

        private void Circle(VertexHelper mesh, float x, float y, float radius)
        {
            for (int n = 0; n < 12; n++)
            {
                float a = n * Mathf.PI * 2 / 12;
                float b = (n + 1) * Mathf.PI * 2 / 12;
                Stroke(mesh, x + Mathf.Cos(a) * radius, y + Mathf.Sin(a) * radius,
                    x + Mathf.Cos(b) * radius, y + Mathf.Sin(b) * radius);
            }
        }

        private void Path(VertexHelper mesh, params Vector2[] points)
        {
            for (int i = 1; i < points.Length; i++)
                Stroke(mesh, points[i - 1].x, points[i - 1].y, points[i].x, points[i].y);
        }

        private void Stroke(VertexHelper mesh, float x1, float y1, float x2, float y2, float thickness = 1.65f)
        {
            Rect r = rectTransform.rect;
            float scale = Mathf.Min(r.width, r.height) / 24f;
            Vector2 a = r.center + new Vector2(x1 - 12, 12 - y1) * scale;
            Vector2 b = r.center + new Vector2(x2 - 12, 12 - y2) * scale;
            Vector2 direction = (b - a).normalized;
            Vector2 normal = new Vector2(-direction.y, direction.x) * (thickness * scale / 2);
            int n = mesh.currentVertCount;
            mesh.AddVert(a - normal, color, Vector2.zero);
            mesh.AddVert(b - normal, color, Vector2.zero);
            mesh.AddVert(b + normal, color, Vector2.zero);
            mesh.AddVert(a + normal, color, Vector2.zero);
            mesh.AddTriangle(n, n + 1, n + 2);
            mesh.AddTriangle(n, n + 2, n + 3);
        }
    }
}
