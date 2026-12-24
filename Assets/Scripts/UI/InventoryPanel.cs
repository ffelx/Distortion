using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static Distortion.Quest.QuestSkin;

namespace Distortion.Quest
{
    public sealed class InventoryPanel
    {
        private const float ItemCardWidth = 328, ItemCardHeight = 68;
        private static readonly Color Card = new Color32(38, 36, 34, 255);
        private static readonly Color Frame = new Color32(81, 74, 65, 255);
        private static readonly Color ActiveFrame = new Color32(159, 130, 94, 255);
        private static readonly Color DropColor = new Color32(185, 153, 113, 255);
        private readonly QuestSkin skin;
        private readonly Action close;
        private readonly Action dropSound;
        private readonly Action<string> useItem;
        private readonly Func<string, string, InteractionResult> compare;
        private readonly InventoryWorkspace workspace = new();
        private readonly List<DropTarget> targets = new();
        private QuestSession session;
        private RectTransform root, dragPreview;
        private ScrollRect scroll;
        private float scrollPosition = 1;
        private string held, feedback, dragged;
        private int dragPointer;
        private Vector2 dragGrabOffset;
        private bool submitting;

        private enum DropKind { Item, Slot, CompareTab }

        private sealed class DropTarget
        {
            public RectTransform rect;
            public Image image;
            public Color idle;
            public DropKind kind;
            public string item;
            public int slot;
        }

        public InventoryPanel(QuestSkin skin, Action close, Action<string> useItem,
            Func<string, string, InteractionResult> compare, Action dropSound = null)
        {
            this.skin = skin;
            this.close = close;
            this.useItem = useItem;
            this.compare = compare;
            this.dropSound = dropSound;
        }

        public void Open(RectTransform parent, QuestSession current, string heldId)
        {
            root = parent;
            session = current;
            held = heldId;
            workspace.Reconcile(session.HasItem);
            workspace.Switch(InventoryTab.Items);
            if (session.HasItem(heldId)) workspace.Choose(heldId);
            else if (workspace.Inspected == null && session.Inventory.Count > 0) workspace.Choose(session.Inventory[0]);
            feedback = "";
            Render();
        }

        public void Refresh(QuestSession current, string heldId)
        {
            session = current;
            held = heldId;
            if (root == null || submitting) return;
            workspace.Reconcile(session.HasItem);
            Render();
        }

        public void Close()
        {
            CancelDrag();
            targets.Clear();
            if (scroll != null && scroll.vertical) scrollPosition = scroll.verticalNormalizedPosition;
            scroll = null;
            root = null;
            feedback = "";
        }

        public bool CancelDrag()
        {
            bool active = dragged != null;
            if (!active && dragPreview == null) return false;
            if (dragPreview != null)
            {
                dragPreview.gameObject.SetActive(false);
                Object.Destroy(dragPreview.gameObject);
                dragPreview = null;
            }
            dragged = null;
            foreach (var target in targets)
                if (target.image != null) target.image.color = target.idle;
            return active;
        }

        private void SwitchTab(InventoryTab tab)
        {
            if (workspace.Tab == tab) return;
            workspace.Switch(tab);
            feedback = "";
            Render();
        }

        private void Choose(string id)
        {
            if (!session.HasItem(id)) return;
            workspace.Choose(id);
            if (workspace.Tab == InventoryTab.Items && session.Definition.FindItem(id).document != null)
            {
                useItem(id);
                return;
            }
            feedback = "";
            Render();
        }

        private void Submit()
        {
            if (submitting || !workspace.CanCompare || !session.HasItem(workspace.First) ||
                !session.HasItem(workspace.Second)) return;
            InteractionResult result;
            submitting = true;
            try { result = compare(workspace.First, workspace.Second); }
            finally { submitting = false; }
            if (root == null) return;
            workspace.Reconcile(session.HasItem);
            if (result.Kind == InteractionKind.Applied && result.Item != null)
            {
                workspace.Reset(result.Item.id);
                feedback = result.Message;
                if (session.Inventory.Count > 5)
                {
                    scroll = null;
                    scrollPosition = 0;
                }
            }
            else feedback = string.IsNullOrWhiteSpace(result.Message) ? "Не удалось сопоставить предметы." : result.Message;
            Render();
        }

        private void Render()
        {
            if (root == null || session == null) return;
            CancelDrag();
            if (scroll != null && scroll.vertical) scrollPosition = scroll.verticalNormalizedPosition;
            targets.Clear();
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject child = root.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
            var panel = Panel(root, "Inventory", 60, 34, 1160, 652, Surface, true);
            skin.Label(panel, "Инвентарь", 29, 17, 310, 58, 38, Foreground, false, TextAnchor.MiddleLeft, skin.Serif);
            Tab(panel, "Предметы", InventoryTab.Items, 372, 174);
            var comparisonTab = Tab(panel, "Сопоставление", InventoryTab.Compare, 556, 226);
            if (workspace.Tab == InventoryTab.Items) RegisterTarget(comparisonTab, DropKind.CompareTab);
            skin.Button(panel, "", 1083, 21, 51, 49, close, QuestButtonStyle.Quiet, QuestGlyphKind.Close);
            RenderList(panel);

            var details = Rect(panel, "Workspace", 396, 105, 734, 524);
            if (workspace.Tab == InventoryTab.Compare)
            {
                RenderComparison(details);
                if (!string.IsNullOrWhiteSpace(feedback))
                    FitLabel(details, feedback, 0, 474, 734, 50, 21, Focus, false, TextAnchor.MiddleLeft, 18);
            }
            else RenderInspection(details);
            Canvas.ForceUpdateCanvases();
            if (scroll != null && scroll.vertical) scroll.verticalNormalizedPosition = Mathf.Clamp01(scrollPosition);
        }

        private Button Tab(RectTransform parent, string title, InventoryTab tab, float x, float width)
        {
            bool active = workspace.Tab == tab;
            return skin.Button(parent, title, x, 24, width, 48, () => SwitchTab(tab),
                active ? QuestButtonStyle.SelectedRow : QuestButtonStyle.Quiet, fontSize: 24);
        }

        private void RenderList(RectTransform panel)
        {
            skin.Label(panel, "Найденное", 31, 98, 328, 32, 21, Muted);
            const float rowHeight = ItemCardHeight + 7, viewHeight = 443;
            var list = Panel(panel, "Items", 29, 137, 340, viewHeight, TransparentHit, true);
            list.gameObject.AddComponent<RectMask2D>();
            var content = Rect(list, "Inventory contents", 0, 0, 340,
                Mathf.Max(viewHeight, session.Inventory.Count * rowHeight + 4));
            scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = list;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = session.Inventory.Count * rowHeight + 4 > viewHeight;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 38;
            if (session.Inventory.Count == 0)
                skin.Label(content, "Здесь будут найденные предметы.", 12, 45, 313, 85, 23, Muted, false, TextAnchor.MiddleCenter);
            for (int i = 0; i < session.Inventory.Count; i++)
            {
                var item = session.Definition.FindItem(session.Inventory[i]);
                if (item == null) continue;
                bool selected = workspace.Tab == InventoryTab.Items ? workspace.Inspected == item.id
                    : workspace.First == item.id || workspace.Second == item.id;
                var row = skin.Button(content, "", 0, 2 + i * rowHeight, ItemCardWidth, ItemCardHeight,
                    () => Choose(item.id), selected ? QuestButtonStyle.SelectedRow : QuestButtonStyle.Row);
                row.gameObject.name = item.title;
                row.GetComponent<Image>().color = selected ? Selected : Card;
                RenderCardContents((RectTransform)row.transform, item);
                BindDrag(row.gameObject, item.id);
                RegisterTarget(row, DropKind.Item, item.id);
            }
            if (scroll.vertical) AddScrollbar(panel, scroll, 373, 137, viewHeight);
            if (session.Inventory.Count > 1 && workspace.Tab == InventoryTab.Items)
                FitLabel(panel, "Перетащи предмет на другой", 31, 581, 338, 40,
                    18, Muted, false, TextAnchor.MiddleLeft, 17);
        }

        private void RenderCardContents(RectTransform rect, ItemDefinition item)
        {
            string annotation = workspace.Tab == InventoryTab.Compare
                ? workspace.First == item.id ? "Слева" : workspace.Second == item.id ? "Справа" : ""
                : held == item.id ? "В руках" : "";
            if (item.artwork != null && string.IsNullOrWhiteSpace(item.readableText))
                Preview(rect, item, 9, 14, 37, 40, 18);
            else skin.Glyph(rect, Glyph(item), 14, 21, 26, Foreground);
            FitLabel(rect, item.title, 52, annotation.Length == 0 ? 0 : 2, 240,
                annotation.Length == 0 ? ItemCardHeight : 43, 22, Foreground, false, TextAnchor.MiddleLeft, 18);
            if (annotation.Length > 0) skin.Label(rect, annotation, 52, 45, 230, 20, 17, Focus);
            skin.Glyph(rect, QuestGlyphKind.Grip, 297, 23, 18, Muted);
        }

        private void RenderInspection(RectTransform details)
        {
            var item = session.Definition.FindItem(workspace.Inspected);
            if (item == null)
            {
                skin.Label(details, "Выбери предмет слева, чтобы осмотреть его.", 58, 165, 618, 120, 27, Muted,
                    false, TextAnchor.MiddleCenter);
                return;
            }
            FitLabel(details, item.title, 0, 0, 734, 54, 31, Foreground, true, TextAnchor.MiddleLeft, 23);
            // Show the reaction on successful comparison, then the clue description on reinspection.
            string description = string.IsNullOrWhiteSpace(feedback) ? item.description : feedback;
            if (!string.IsNullOrWhiteSpace(item.readableText) || item.artwork != null)
            {
                Preview(details, item, 0, 63, 710, 235, 32);
                FitLabel(details, description, 0, 317, 710, 102, 24, Foreground, false, TextAnchor.UpperLeft, 19);
            }
            else
            {
                skin.Glyph(details, Glyph(item), 0, 83, 86, Muted);
                FitLabel(details, description, 0, 183, 710, 222, 26, Foreground, false, TextAnchor.UpperLeft, 19);
            }
            skin.Button(details, item.document != null ? "Прочитать" : held == item.id ? "Убрать из рук" : "Взять в руки", 0, 420, 248, 49,
                () => useItem(item.id), QuestButtonStyle.Primary, fontSize: 22);
        }

        private void RenderComparison(RectTransform details)
        {
            skin.Label(details, "Положи рядом два предмета, которые могут быть связаны.", 0, 0, 734, 43,
                22, Foreground);
            Slot(details, 0, 0);
            Slot(details, 1, 374);
            var confirm = skin.Button(details, "Сопоставить", 0, 420, 257, 49, Submit, QuestButtonStyle.Primary, fontSize: 23);
            confirm.interactable = workspace.CanCompare;
            skin.Button(details, "Очистить", 279, 420, 152, 49, () =>
            {
                workspace.Clear(0);
                workspace.Clear(1);
                workspace.Focus(0);
                feedback = "";
                Render();
            }, QuestButtonStyle.Quiet, fontSize: 21).interactable = workspace.First != null || workspace.Second != null;
        }

        private void Slot(RectTransform details, int slot, float x)
        {
            const float width = 360, height = 349;
            var item = session.Definition.FindItem(workspace.At(slot));
            var button = skin.Button(details, "", x, 53, width, height, () =>
            {
                workspace.Focus(slot);
                feedback = "";
                Render();
            }, QuestButtonStyle.Outlined);
            var rect = (RectTransform)button.transform;
            button.gameObject.name = slot == 0 ? "Left comparison" : "Right comparison";
            button.GetComponent<Image>().color = workspace.ActiveSlot == slot ? ActiveFrame : Frame;
            skin.Label(rect, slot == 0 ? "Первый предмет" : "Второй предмет", 16, 10, 274, 27, 18, Muted);
            if (item == null)
            {
                skin.Label(rect, "+", 130, 97, 100, 79, 45, Muted, false, TextAnchor.MiddleCenter);
                skin.Label(rect, "Перетащи сюда", 32, 179, 296, 62, 23, Muted,
                    false, TextAnchor.MiddleCenter);
            }
            else
            {
                skin.Button(rect, "", 311, 7, 42, 38, () =>
                {
                    workspace.Clear(slot);
                    feedback = "";
                    Render();
                }, QuestButtonStyle.Quiet, QuestGlyphKind.Close);
                FitLabel(rect, item.title, 16, 43, 328, 51, 23, Foreground, true, TextAnchor.MiddleLeft, 18);
                if (!string.IsNullOrWhiteSpace(item.readableText) || item.artwork != null)
                {
                    Preview(rect, item, 15, 99, 330, 157, 23);
                    FitLabel(rect, item.description, 16, 270, 328, 70, 19, Muted, false, TextAnchor.UpperLeft, 16);
                }
                else
                {
                    skin.Glyph(rect, Glyph(item), 145, 105, 70, Foreground);
                    FitLabel(rect, item.description, 16, 192, 328, 138, 23, Foreground, false, TextAnchor.UpperLeft, 18);
                }
                BindDrag(button.gameObject, item.id);
            }
            RegisterTarget(button, DropKind.Slot, slot: slot);
        }

        private void Preview(RectTransform parent, ItemDefinition item, float x, float y, float w, float h, int fontSize)
        {
            if (!string.IsNullOrWhiteSpace(item.readableText))
                skin.Document(parent, item.readableText, x, y, w, h, fontSize, item.handwritten);
            else if (item.artwork != null)
            {
                var texture = item.artwork;
                float scale = Mathf.Min(w / texture.width, h / texture.height);
                float width = texture.width * scale, height = texture.height * scale;
                var raw = AttachGraphic<RawImage>(Rect(parent, "Object image", x + (w - width) / 2,
                    y + (h - height) / 2, width, height));
                raw.texture = texture;
                raw.raycastTarget = false;
            }
        }

        private static QuestGlyphKind Glyph(ItemDefinition item) => string.IsNullOrWhiteSpace(item.readableText)
            ? QuestGlyphKind.Object : QuestGlyphKind.Document;

        private Text FitLabel(RectTransform parent, string text, float x, float y, float w, float h, int size,
            Color color, bool bold, TextAnchor alignment, int minimum)
        {
            var label = skin.Label(parent, text, x, y, w, h, size, color, bold, alignment);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minimum;
            label.resizeTextMaxSize = size;
            return label;
        }

        private void RegisterTarget(Button button, DropKind kind, string item = null, int slot = -1)
        {
            var image = button.GetComponent<Image>();
            targets.Add(new DropTarget { rect = (RectTransform)button.transform, image = image,
                idle = image.color, kind = kind, item = item, slot = slot });
        }

        private void BindDrag(GameObject source, string id)
        {
            var sourceRect = (RectTransform)source.transform;
            source.AddComponent<InventoryDragSource>().Bind(id,
                (item, pointer) => BeginDrag(item, pointer, sourceRect), MoveDrag, EndDrag);
        }

        private void BeginDrag(string id, PointerEventData pointer, RectTransform source)
        {
            if (root == null || dragged != null || !session.HasItem(id)) return;
            var item = session.Definition.FindItem(id);
            dragged = id;
            dragPointer = pointer.pointerId;
            dragGrabOffset = new Vector2(ItemCardWidth / 2, ItemCardHeight / 2);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(source, pointer.pressPosition,
                pointer.pressEventCamera, out Vector2 grabbedAt))
            {
                Rect bounds = source.rect;
                dragGrabOffset = new Vector2(
                    Mathf.InverseLerp(bounds.xMin, bounds.xMax, grabbedAt.x) * ItemCardWidth,
                    Mathf.InverseLerp(bounds.yMax, bounds.yMin, grabbedAt.y) * ItemCardHeight);
            }
            dragPreview = Panel(root, "Dragged item", 0, 0, ItemCardWidth, ItemCardHeight, Selected);
            var group = dragPreview.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = .94f;
            RenderCardContents(dragPreview, item);
            MoveDrag(id, pointer);
        }

        private void MoveDrag(string id, PointerEventData pointer)
        {
            if (dragged != id || dragPointer != pointer.pointerId || root == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, pointer.position, pointer.pressEventCamera,
                out Vector2 position) && dragPreview != null)
            {
                Rect bounds = root.rect;
                float x = position.x - bounds.xMin - dragGrabOffset.x;
                float y = bounds.yMax - position.y - dragGrabOffset.y;
                dragPreview.anchoredPosition = new Vector2(x, -y);
            }
            var target = TargetAt(pointer);
            foreach (var entry in targets)
                if (entry.image != null) entry.image.color = entry == target
                    ? (entry.kind == DropKind.Slot ? DropColor : new Color32(92, 75, 58, 255)) : entry.idle;
        }

        private DropTarget TargetAt(PointerEventData pointer)
        {
            var hit = pointer.pointerCurrentRaycast.gameObject;
            if (hit == null) return null;
            foreach (var target in targets)
            {
                if (target.rect == null || (target.kind == DropKind.Item && target.item == dragged)) continue;
                if (hit.transform.IsChildOf(target.rect)) return target;
            }
            return null;
        }

        private void EndDrag(string id, PointerEventData pointer)
        {
            if (dragged != id || dragPointer != pointer.pointerId) return;
            var target = TargetAt(pointer);
            CancelDrag();
            if (target == null || !session.HasItem(id)) return;
            switch (target.kind)
            {
                case DropKind.Item:
                    if (!session.HasItem(target.item)) return;
                    workspace.StagePair(id, target.item);
                    break;
                case DropKind.Slot:
                    workspace.Place(id, target.slot);
                    break;
                case DropKind.CompareTab:
                    workspace.Switch(InventoryTab.Compare);
                    workspace.Place(id, workspace.ActiveSlot);
                    break;
            }
            feedback = "";
            dropSound?.Invoke();
            Render();
        }

        private static void AddScrollbar(RectTransform parent, ScrollRect scroll, float x, float y, float h)
        {
            var track = Panel(parent, "Scroll track", x, y, 7, h, new Color32(39, 37, 34, 255), true);
            var slide = Rect(track, "Sliding area", 0, 0, 7, h);
            Stretch(slide);
            var thumb = Panel(slide, "Thumb", 0, 0, 7, 60, new Color32(150, 143, 130, 255), true);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = thumb;
            bar.targetGraphic = thumb.GetComponent<Image>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }
    }
}
