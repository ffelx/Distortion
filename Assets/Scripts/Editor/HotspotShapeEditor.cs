using System;
using System.Linq;
using Distortion.Quest;
using UnityEditor;
using UnityEngine;

namespace Distortion.Editor
{
    [CustomEditor(typeof(ViewDefinition))]
    public sealed class ViewDefinitionInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            if (GUILayout.Button("Редактор интерактивных зон"))
                HotspotShapeEditor.Open((ViewDefinition)target);
            DrawDefaultInspector();
        }
    }

    public sealed class HotspotShapeEditor : EditorWindow
    {
        private ViewDefinition view;
        private int selected, vertex, drag = -1, preview;
        private HotspotDefinition newHotspot;

        [MenuItem("Tools/Distortion/Hotspot Editor")]
        public static void OpenMenu() => Open(Selection.activeObject as ViewDefinition);

        public static void Open(ViewDefinition asset)
        {
            var window = GetWindow<HotspotShapeEditor>("Hotspot Editor");
            if (asset != null) window.view = asset;
            window.minSize = new Vector2(630, 460);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            view = (ViewDefinition)EditorGUILayout.ObjectField("Ракурс", view, typeof(ViewDefinition), false);
            if (EditorGUI.EndChangeCheck()) { selected = vertex = preview = 0; drag = -1; }
            if (view == null) { EditorGUILayout.HelpBox("Выберите ассет ViewDefinition.", MessageType.Info); return; }
            view.hotspots ??= Array.Empty<HotspotPlacement>();
            var variants = view.variants ?? Array.Empty<ArtworkVariant>();
            string[] artNames = new[] { "Основной фон" }.Concat(variants.Select(v => v?.artwork != null
                ? v.artwork.name : "(без изображения)")).ToArray();
            preview = EditorGUILayout.Popup("Предпросмотр", Mathf.Clamp(preview, 0, artNames.Length - 1), artNames);
            var artwork = preview == 0 ? view.background : variants[preview - 1]?.artwork;
            if (artwork == null) { EditorGUILayout.HelpBox("Назначьте фон.", MessageType.Warning); return; }
            var placements = view.hotspots;
            if (placements.Length > 0)
            {
                string[] names = placements.Select((p, i) => $"{i + 1}. {p?.hotspot?.id ?? "Без объекта"}").ToArray();
                int next = EditorGUILayout.Popup("Зона", Mathf.Clamp(selected, 0, placements.Length - 1), names);
                if (next != selected) { selected = next; vertex = 0; drag = -1; }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                newHotspot = (HotspotDefinition)EditorGUILayout.ObjectField(newHotspot, typeof(HotspotDefinition), false);
                using (new EditorGUI.DisabledScope(newHotspot == null))
                    if (GUILayout.Button("Добавить зону", GUILayout.Width(145)))
                    {
                        Undo.RecordObject(view, "Add hotspot placement");
                        view.hotspots = placements.Concat(new[] { new HotspotPlacement
                        {
                            hotspot = newHotspot,
                            polygon = new[] { new Vector2(.4f, .4f), new Vector2(.6f, .4f), new Vector2(.6f, .6f), new Vector2(.4f, .6f) }
                        }}).ToArray();
                        selected = view.hotspots.Length - 1;
                        vertex = 0;
                        Save();
                        Repaint();
                        return;
                    }
            }
            EditorGUILayout.HelpBox("Перетаскивайте вершины выбранной зоны на изображении. Координаты сохранены в ассете. Приоритет задаётся в Inspector.", MessageType.Info);

            Rect outer = GUILayoutUtility.GetRect(100, Mathf.Max(160, position.height - 175), GUILayout.ExpandWidth(true));
            float w = Mathf.Min(outer.width, outer.height * 16 / 9);
            float h = w * 9 / 16;
            Rect imageRect = new Rect(outer.center.x - w / 2, outer.y, w, h);
            GUI.DrawTexture(imageRect, artwork, ScaleMode.StretchToFill);
            Handles.BeginGUI();
            for (int i = 0; i < placements.Length; i++)
            {
                var p = placements[i];
                if (p?.polygon == null || p.polygon.Length < 3) continue;
                var points = p.polygon.Select(pt => (Vector3)Position(pt, imageRect)).ToList();
                points.Add(points[0]);
                Handles.color = i == selected ? new Color(1f, .73f, .24f) : new Color(.35f, .78f, .94f, .75f);
                Handles.DrawAAPolyLine(i == selected ? 3f : 2f, points.ToArray());
                Vector3 center = points.Take(points.Count - 1).Aggregate(Vector3.zero, (sum, v) => sum + v) / p.polygon.Length;
                Handles.Label(center, p.hotspot != null ? p.hotspot.id : "hotspot");
                if (i == selected)
                {
                    for (int n = 0; n < p.polygon.Length; n++)
                    {
                        Handles.color = n == vertex ? Color.white : new Color(1, .73f, .24f);
                        Handles.DrawSolidDisc(points[n], Vector3.forward, 5);
                    }
                }
            }
            Handles.EndGUI();

            if (placements.Length == 0 || selected < 0 || selected >= placements.Length) return;
            var shape = placements[selected];
            if (shape?.polygon == null || shape.polygon.Length == 0) return;
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && imageRect.Contains(e.mousePosition))
            {
                int nearest = -1;
                float d = 14;
                for (int n = 0; n < shape.polygon.Length; n++)
                {
                    float dist = Vector2.Distance(e.mousePosition, Position(shape.polygon[n], imageRect));
                    if (dist < d) { d = dist; nearest = n; }
                }
                if (nearest >= 0)
                {
                    vertex = drag = nearest;
                    Undo.RecordObject(view, "Move hotspot vertex");
                    e.Use();
                    Repaint();
                }
            }
            if (e.type == EventType.MouseDrag && drag >= 0)
            {
                shape.polygon[drag] = new Vector2(Mathf.Clamp01((e.mousePosition.x - imageRect.x) / imageRect.width),
                    Mathf.Clamp01((e.mousePosition.y - imageRect.y) / imageRect.height));
                EditorUtility.SetDirty(view);
                e.Use();
                Repaint();
            }
            if (e.type == EventType.MouseUp && drag >= 0)
            {
                drag = -1;
                Save();
                e.Use();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Добавить вершину"))
                {
                    Undo.RecordObject(view, "Add hotspot vertex");
                    vertex = Mathf.Clamp(vertex, 0, shape.polygon.Length - 1);
                    var list = shape.polygon.ToList();
                    list.Insert(vertex + 1, (list[vertex] + list[(vertex + 1) % list.Count]) * .5f);
                    shape.polygon = list.ToArray();
                    vertex++;
                    Save();
                }
                using (new EditorGUI.DisabledScope(shape.polygon.Length <= 3))
                    if (GUILayout.Button("Удалить вершину"))
                    {
                        Undo.RecordObject(view, "Remove hotspot vertex");
                        var list = shape.polygon.ToList();
                        list.RemoveAt(Mathf.Clamp(vertex, 0, list.Count - 1));
                        shape.polygon = list.ToArray();
                        vertex = 0;
                        Save();
                    }
                if (GUILayout.Button("Сохранить")) Save();
            }
        }

        private static Vector2 Position(Vector2 normalized, Rect r) =>
            new Vector2(r.x + normalized.x * r.width, r.y + normalized.y * r.height);

        private void Save()
        {
            EditorUtility.SetDirty(view);
            AssetDatabase.SaveAssets();
            Repaint();
        }
    }
}
