using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Object = UnityEngine.Object;
using static Distortion.Quest.QuestSkin;

namespace Distortion.Quest
{
    public enum ModalKind { None, Inventory, Inspection, Pause }

    public sealed class QuestUI
    {
        private const float StageW = 1280, StageH = 720;
        private readonly QuestSkin skin;
        private readonly RectTransform canvas, stage, hud;
        private readonly GameObject canvasObject, createdEventSystem;
        private readonly GraphicRaycaster raycaster;
        private readonly List<RaycastResult> uiHits = new();
        private readonly Text inventoryLabel, perceptionLabel, selectedLabel, hintText;
        private readonly RectTransform selection, linkArea;
        private readonly Button backButton;
        private readonly RectTransform tooltip;
        private readonly Text tooltipTitle, tooltipBody;
        private readonly CanvasGroup hintGroup;
        private readonly RectTransform intro, introContinue;
        private readonly Text introText;
        private readonly Image transitionImage;
        private readonly EyeLids eyes;
        private RectTransform modal;
        private ScrollRect inventoryScroll;
        private float savedScroll = 1;
        private string feedback = "";
        private float hintTarget, hintHold;
        private bool dismissThoughtOnInput;
        private bool hudAllowed = true;
        private readonly Action clearSelection, resume, applySelected, exitMenu;
        private readonly Action<ViewDefinition> navigate;
        private readonly Action<string> chooseItem;
        private QuestSession session;
        private string selected;

        public ModalKind Modal { get; private set; }
        public bool HasModal => Modal != ModalKind.None;

        public QuestUI(QuestDefinition data, Action toggleInventory, Action togglePerception, Action goBack,
            Action clearSelection, Action pause, Action resume, Action applySelected, Action exitMenu, Action skipIntro,
            Action<ViewDefinition> navigate, Action<string> chooseItem, Action buttonSound = null)
        {
            skin = new QuestSkin(buttonSound);
            this.clearSelection = clearSelection;
            this.resume = resume;
            this.applySelected = applySelected;
            this.exitMenu = exitMenu;
            this.navigate = navigate;
            this.chooseItem = chooseItem;

            if (EventSystem.current == null)
                createdEventSystem = new GameObject("Quest EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            canvasObject = new GameObject("Quest UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            raycaster = canvasObject.GetComponent<GraphicRaycaster>();
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(StageW, StageH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas = (RectTransform)canvasObject.transform;
            stage = Rect(canvas, "16:9 stage", 0, 0, StageW, StageH);
            Center(stage);
            hud = Rect(stage, "Room controls", 0, 0, StageW, StageH);
            skin.TopShade(hud, StageW, 155, .64f);

            skin.Button(hud, "Меню", 23, 19, 145, 48, pause, QuestButtonStyle.Overlay,
                QuestGlyphKind.Pause, align: TextAnchor.MiddleLeft);
            backButton = skin.Button(hud, "Назад", 23, 74, 145, 48, goBack, QuestButtonStyle.Overlay,
                QuestGlyphKind.Back, align: TextAnchor.MiddleLeft);

            var inventory = skin.Button(hud, "Инвентарь (0)", 1020, 19, 234, 48, toggleInventory,
                QuestButtonStyle.Overlay, QuestGlyphKind.Bag, align: TextAnchor.MiddleLeft);
            inventoryLabel = inventory.GetComponentInChildren<Text>();
            var perspective = skin.Button(hud, "Взгляд Андрея", 1020, 74, 234, 48, togglePerception,
                QuestButtonStyle.Overlay, QuestGlyphKind.Eye, fontSize: 21, align: TextAnchor.MiddleLeft);
            perceptionLabel = perspective.GetComponentInChildren<Text>();
            perspective.gameObject.SetActive(data.enablePerception);

            selection = Rect(hud, "Active item", 921, 129, 333, 80);
            skin.SoftBackground(selection, -10, -7, 353, 94, .93f);
            skin.Label(selection, "В руках", 13, 5, 260, 22, 17, Muted);
            selectedLabel = skin.Label(selection, "", 13, 27, 265, 47, 21, Foreground, true);
            skin.Button(selection, "", 281, 17, 48, 44, clearSelection, QuestButtonStyle.Quiet, QuestGlyphKind.Close);
            selection.gameObject.SetActive(false);

            linkArea = Rect(hud, "View links", 834, 646, 420, 52);
            var hint = Rect(hud, "Andrey thought", 248, 536, 784, 114);
            skin.SoftBackground(hint, 0, 0, 784, 114, .91f);
            hintText = skin.Label(hint, "", 36, 16, 712, 82, 26, Foreground, false,
                TextAnchor.MiddleCenter, skin.Serif, true);
            hintText.fontStyle = FontStyle.Italic;
            hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0;
            hintGroup.blocksRaycasts = false;
            hintGroup.interactable = false;

            tooltip = Panel(stage, "Hover tooltip", 0, 0, 378, 112, new Color32(18, 17, 17, 240));
            tooltipTitle = skin.Label(tooltip, "", 16, 11, 346, 30, 23, Foreground, true);
            tooltipBody = skin.Label(tooltip, "", 16, 47, 346, 85, 21, Foreground, false, TextAnchor.UpperLeft);
            tooltip.gameObject.SetActive(false);

            transitionImage = Panel(stage, "Transition fade", 0, 0, StageW, StageH, Color.black, true).GetComponent<Image>();
            transitionImage.gameObject.SetActive(false);
            eyes = AttachGraphic<EyeLids>(Rect(stage, "Opening eyes", 0, 0, StageW, StageH));
            eyes.raycastTarget = false;
            eyes.gameObject.SetActive(false);

            intro = Panel(canvas, "Prologue", 0, 0, StageW, StageH, Color.black, true);
            Stretch(intro);
            var story = Rect(intro, "Story", 0, 0, StageW, StageH);
            Center(story);
            introText = skin.Label(story, "", 225, 235, 830, 270, 37, Foreground,
                false, TextAnchor.UpperLeft, skin.Serif);
            introText.lineSpacing = 1.34f;
            introContinue = Rect(story, "Continue story (click anywhere)", 225, 493, 130, 46);
            skin.Label(introContinue, "Далее", 0, 0, 79, 46, 23, Muted);
            skin.Glyph(introContinue, QuestGlyphKind.Forward, 81, 11, 24, Muted);
            introContinue.gameObject.SetActive(false);
            skin.Button(story, "Пропустить вступление", 970, 650, 283, 46, skipIntro,
                QuestButtonStyle.Quiet, fontSize: 19, align: TextAnchor.MiddleRight);
            intro.gameObject.SetActive(false);
        }

        public void Refresh(QuestSession current, string selectionId, string inventoryFeedback = null)
        {
            session = current;
            selected = selectionId;
            if (inventoryFeedback != null) feedback = inventoryFeedback;
            var view = session.CurrentView;
            inventoryLabel.text = $"Инвентарь ({session.Inventory.Count})";
            perceptionLabel.text = session.State.perception == Perception.Andrey ? "Взгляд Андрея" : "Взгляд Димы";
            backButton.gameObject.SetActive(session.CanGoBack);
            var item = session.Definition.FindItem(selectionId);
            selection.gameObject.SetActive(item != null && session.HasItem(item.id) && Modal != ModalKind.Inventory);
            if (item != null) selectedLabel.text = item.title;

            ClearChildren(linkArea);
            var links = view.links ?? Array.Empty<ViewLink>();
            for (int i = 0; i < links.Length; i++)
            {
                var link = links[i];
                if (link?.destination == null) continue;
                float w = Mathf.Min(196, (420 - (links.Length - 1) * 10) / links.Length);
                float x = 420 - (links.Length - i) * w - (links.Length - i - 1) * 10;
                skin.SoftBackground(linkArea, x - 10, -8, w + 20, 68, .66f);
                skin.Button(linkArea, link.label, x, 0, w, 52, () => navigate(link.destination),
                    QuestButtonStyle.Overlay, QuestGlyphKind.Forward, true, align: TextAnchor.MiddleRight);
            }
            if (Modal == ModalKind.Inventory) RenderInventory();
        }

        public void SetHud(bool visible)
        {
            hudAllowed = visible;
            hud.gameObject.SetActive(visible && !HasModal);
        }

        public void ShowTip(string title, string body, Vector2 screen)
        {
            tooltip.gameObject.SetActive(true);
            tooltipTitle.text = title;
            tooltipBody.text = body;
            float bodyHeight = Mathf.Clamp(Mathf.Ceil(tooltipBody.preferredHeight), 31, 150);
            tooltipBody.rectTransform.sizeDelta = new Vector2(346, bodyHeight);
            float height = 47 + bodyHeight + 15;
            tooltip.sizeDelta = new Vector2(378, height);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(stage, screen, null, out Vector2 local);
            float x = local.x + StageW / 2 + 27;
            float y = StageH / 2 - local.y + 24;
            if (x + 378 > StageW - 12) x = local.x + StageW / 2 - 405;
            if (y + height > StageH - 12) y = StageH / 2 - local.y - height - 18;
            tooltip.anchoredPosition = new Vector2(Mathf.Clamp(x, 12, StageW - 390),
                -Mathf.Clamp(y, 12, StageH - height - 12));
        }

        public void HideTip() => tooltip.gameObject.SetActive(false);

        public void Think(string text, float seconds = 5.5f, bool dismissOnActivity = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            hintText.text = text;
            hintHold = seconds;
            hintTarget = 1;
            dismissThoughtOnInput = dismissOnActivity;
        }

        public void HideThought(bool force = false)
        {
            if (!force && !dismissThoughtOnInput) return;
            hintTarget = 0;
            hintHold = 0;
        }

        public void Tick(float dt)
        {
            if (hintHold > 0)
            {
                hintHold -= dt;
                if (hintHold <= 0) hintTarget = 0;
            }
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, hintTarget, dt * 1.8f);
        }

        public void ShowIntro(string line, int visible)
        {
            line ??= "";
            visible = Mathf.Clamp(visible, 0, line.Length);
            intro.gameObject.SetActive(true);
            bool rich = !line.Contains("<");
            introText.supportRichText = rich;
            introText.text = visible == line.Length ? line : rich
                ? line.Substring(0, visible) + "<color=#00000000>" + line.Substring(visible) + "</color>"
                : line.Substring(0, visible);
            introContinue.gameObject.SetActive(visible == line.Length);
        }

        public void EndIntro() => intro.gameObject.SetActive(false);
        public void Fade(float alpha)
        {
            transitionImage.gameObject.SetActive(alpha > .001f);
            transitionImage.color = new Color(0, 0, 0, alpha);
        }
        public void OpenEyes(float amount)
        {
            if (amount >= .999f)
            {
                eyes.gameObject.SetActive(false);
                return;
            }
            eyes.gameObject.SetActive(true);
            eyes.Opening = amount;
        }

        public void ShowInspection(string title, string description, ItemDefinition item = null, bool collected = false)
        {
            bool document = item != null && !string.IsNullOrWhiteSpace(item.readableText);
            bool art = item != null && item.artwork != null;
            BeginModal(ModalKind.Inspection, document || art ? .82f : .38f);
            if (document || art)
            {
                skin.Label(modal, title, 240, 84, 800, 62, 31, Foreground, false,
                    TextAnchor.MiddleCenter, skin.Serif);
                if (document) skin.Document(modal, item.readableText, 335, 165, 610, 273, 35);
                else AspectImage(modal, item.artwork, 335, 165, 610, 273);
                var body = skin.Label(modal, description, 245, 464, 790, 102, 23, Foreground,
                    false, TextAnchor.MiddleCenter);
                body.resizeTextForBestFit = true;
                body.resizeTextMinSize = 18;
                body.resizeTextMaxSize = 23;
                skin.Button(modal, collected ? "Убрать в инвентарь" : "Закрыть", 485, 589, 310, 52, resume,
                    QuestButtonStyle.Primary);
                return;
            }

            var panel = Panel(modal, "Examination", 190, 449, 900, 211, new Color32(23, 22, 21, 245), true);
            skin.Label(panel, title, 28, 16, 844, 44, 29, Foreground, true);
            var detail = skin.Label(panel, description, 28, 66, 844, 91, 25, Foreground, false,
                TextAnchor.UpperLeft);
            detail.resizeTextForBestFit = true;
            detail.resizeTextMinSize = 19;
            detail.resizeTextMaxSize = 25;
            skin.Button(panel, "Закрыть", 687, 155, 185, 42, resume, QuestButtonStyle.Quiet,
                QuestGlyphKind.Forward, true, align: TextAnchor.MiddleRight);
        }

        public void ShowInventory()
        {
            feedback = "";
            savedScroll = 1;
            BeginModal(ModalKind.Inventory, .73f);
            selection.gameObject.SetActive(false);
            RenderInventory();
        }

        private void RenderInventory()
        {
            if (modal == null || session == null) return;
            if (inventoryScroll != null) savedScroll = inventoryScroll.verticalNormalizedPosition;
            ClearChildren(modal);
            var panel = Panel(modal, "Inventory", 140, 65, 1000, 590, Surface, true);
            skin.Label(panel, "Инвентарь", 36, 25, 850, 56, 38, Foreground, false, TextAnchor.MiddleLeft, skin.Serif);
            skin.Button(panel, "", 934, 22, 48, 48, resume, QuestButtonStyle.Quiet, QuestGlyphKind.Close);
            if (session.Inventory.Count == 0)
            {
                inventoryScroll = null;
                skin.Label(panel, "Пока ничего нет.", 190, 236, 620, 72, 27, Muted, false,
                    TextAnchor.MiddleCenter);
                return;
            }

            const float rowHeight = 68, viewHeight = 410;
            var listPane = Panel(panel, "Items", 36, 100, 344, viewHeight, TransparentHit, true);
            listPane.gameObject.AddComponent<RectMask2D>();
            var content = Rect(listPane, "Inventory contents", 0, 0, 344,
                Mathf.Max(viewHeight, session.Inventory.Count * rowHeight + 12));
            inventoryScroll = listPane.gameObject.AddComponent<ScrollRect>();
            inventoryScroll.viewport = listPane;
            inventoryScroll.content = content;
            inventoryScroll.horizontal = false;
            inventoryScroll.vertical = session.Inventory.Count * rowHeight + 12 > viewHeight;
            inventoryScroll.movementType = ScrollRect.MovementType.Clamped;
            inventoryScroll.scrollSensitivity = 38;
            for (int i = 0; i < session.Inventory.Count; i++)
            {
                var item = session.Definition.FindItem(session.Inventory[i]);
                if (item == null) continue;
                var glyph = string.IsNullOrWhiteSpace(item.readableText) ? QuestGlyphKind.Object : QuestGlyphKind.Document;
                skin.Button(content, item.title, 5, 6 + i * rowHeight, 328, rowHeight - 4,
                    () => chooseItem(item.id), selected == item.id ? QuestButtonStyle.SelectedRow : QuestButtonStyle.Row,
                    glyph, fontSize: 22, align: TextAnchor.MiddleLeft);
            }
            if (inventoryScroll.vertical) AddScrollbar(panel, inventoryScroll, 370, 103, viewHeight - 6);

            var details = Rect(panel, "Item detail", 421, 103, 538, 407);
            var chosen = session.Definition.FindItem(selected);
            if (chosen == null)
            {
                if (session.Inventory.Count > 0)
                    skin.Label(details, "Выбери предмет, чтобы осмотреть его.", 30, 115, 478, 139, 25, Muted,
                        false, TextAnchor.MiddleCenter);
            }
            else
            {
                skin.Label(details, chosen.title, 0, 0, 538, 47, 28, Foreground, true);
                if (!string.IsNullOrWhiteSpace(chosen.readableText))
                {
                    skin.Document(details, chosen.readableText, 1, 57, 529, 187, 30);
                    var desc = skin.Label(details, chosen.description, 0, 260, 538, 90, 22, Foreground,
                        false, TextAnchor.UpperLeft);
                    desc.resizeTextForBestFit = true;
                    desc.resizeTextMinSize = 18;
                    desc.resizeTextMaxSize = 22;
                }
                else if (chosen.artwork != null)
                {
                    AspectImage(details, chosen.artwork, 0, 54, 538, 190);
                    skin.Label(details, chosen.description, 0, 259, 538, 94, 22, Foreground,
                        false, TextAnchor.UpperLeft);
                }
                else skin.Label(details, chosen.description, 0, 58, 538, 279, 24, Foreground, false, TextAnchor.UpperLeft);
                skin.Button(details, "Взять в руки", 0, 359, 264, 48, applySelected, QuestButtonStyle.Primary,
                    fontSize: 22);
                skin.Button(details, "Снять выбор", 283, 359, 223, 48, clearSelection, QuestButtonStyle.Quiet,
                    fontSize: 21);
            }

            string note = feedback;
            if (string.IsNullOrWhiteSpace(note) && chosen != null && session.Inventory.Count > 1)
                note = "Выбери ещё один предмет, чтобы соединить их.";
            if (!string.IsNullOrWhiteSpace(note))
                skin.Label(panel, note, 36, 532, 920, 42, 20,
                    string.IsNullOrWhiteSpace(feedback) ? Muted : Focus);
            Canvas.ForceUpdateCanvases();
            if (inventoryScroll.vertical) inventoryScroll.verticalNormalizedPosition = Mathf.Clamp01(savedScroll);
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

        public void ShowPause(bool saveOk)
        {
            BeginModal(ModalKind.Pause, .85f);
            skin.Label(modal, "Пауза", 390, 178, 500, 80, 48, Foreground, false,
                TextAnchor.MiddleCenter, skin.Serif);
            skin.Button(modal, "Продолжить", 490, 304, 300, 56, resume, QuestButtonStyle.Primary, fontSize: 25);
            skin.Button(modal, "В главное меню", 490, 383, 300, 52, exitMenu, QuestButtonStyle.Quiet, fontSize: 24);
            skin.Label(modal, saveOk ? "Прогресс сохранён." : "Не удалось сохранить прогресс.",
                300, 516, 680, 45, 20, saveOk ? Muted : Focus, false, TextAnchor.MiddleCenter);
            skin.Label(modal, "I — инвентарь      Esc — пауза", 300, 627, 680, 40, 18, Muted,
                false, TextAnchor.MiddleCenter);
        }

        private void BeginModal(ModalKind kind, float darkness)
        {
            CloseModal();
            HideTip();
            modal = Panel(stage, kind.ToString(), 0, 0, StageW, StageH,
                new Color(0, 0, 0, darkness), true);
            Modal = kind;
            hud.gameObject.SetActive(false);
        }

        public void CloseModal()
        {
            if (modal != null)
            {
                modal.gameObject.SetActive(false);
                Object.Destroy(modal.gameObject);
            }
            inventoryScroll = null;
            modal = null;
            Modal = ModalKind.None;
            hud.gameObject.SetActive(hudAllowed);
        }

        public bool PointerOverUI(Vector2 position)
        {
            if (EventSystem.current == null) return false;
            uiHits.Clear();
            raycaster.Raycast(new PointerEventData(EventSystem.current) { position = position }, uiHits);
            return uiHits.Count > 0;
        }

        public void Dispose()
        {
            if (canvasObject != null) Object.Destroy(canvasObject);
            if (createdEventSystem != null) Object.Destroy(createdEventSystem);
            skin.Dispose();
        }

        private static void Center(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
        }

        private static void AspectImage(RectTransform parent, Texture2D image, float x, float y, float w, float h)
        {
            float scale = Mathf.Min(w / image.width, h / image.height);
            float fittedW = image.width * scale, fittedH = image.height * scale;
            var raw = AttachGraphic<RawImage>(Rect(parent, "Object image", x + (w - fittedW) / 2,
                y + (h - fittedH) / 2, fittedW, fittedH));
            raw.texture = image;
            raw.raycastTarget = false;
        }

        private static void ClearChildren(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
        }
    }
}
