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
    public enum ModalKind { None, Inventory, Inspection, Pause, Reading, Board, BoardZoom }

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
        private readonly RectTransform intro;
        private readonly Text introText;
        private readonly Image transitionImage;
        private readonly EyeLids eyes;
        private readonly InventoryPanel inventoryPanel;
        private RectTransform modal;
        private ReadingPanel reader;
        private JournalPanel journal;
        private float hintTarget, hintHold;
        private bool dismissThoughtOnInput;
        private bool hudAllowed = true;
        private readonly Action resume, exitMenu;
        private readonly Action<ViewDefinition> navigate;
        private QuestSession session;
        private string held;

        public ModalKind Modal { get; private set; }
        public bool HasModal => Modal != ModalKind.None;

        public QuestUI(QuestDefinition data, Action toggleInventory, Action togglePerception, Action goBack,
            Action clearSelection, Action pause, Action resume, Action<string> applyItem, Action exitMenu, Action skipIntro,
            Action<ViewDefinition> navigate, Func<string, string, InteractionResult> compare, Action buttonSound = null)
        {
            skin = new QuestSkin(buttonSound);
            this.resume = resume;
            this.exitMenu = exitMenu;
            this.navigate = navigate;
            inventoryPanel = new InventoryPanel(skin, resume, applyItem, compare, buttonSound);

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
            skin.Button(story, "Пропустить вступление", 970, 650, 283, 46, skipIntro,
                QuestButtonStyle.Quiet, fontSize: 19, align: TextAnchor.MiddleRight);
            intro.gameObject.SetActive(false);
        }

        public void Refresh(QuestSession current, string heldId)
        {
            session = current;
            held = heldId;
            var view = session.CurrentView;
            // Leave all of the drawer contents visible during the reaction to the letter.
            ((RectTransform)hintGroup.transform).anchoredPosition =
                new Vector2(view.detailView != null ? 24 : 248, -536);
            inventoryLabel.text = $"Инвентарь ({session.Inventory.Count})";
            perceptionLabel.text = session.State.perception == Perception.Andrey ? "Взгляд Андрея" : "Взгляд Димы";
            backButton.gameObject.SetActive(session.CanGoBack);
            var item = session.Definition.FindItem(heldId);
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
            if (Modal == ModalKind.Inventory) inventoryPanel.Refresh(session, held);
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
            if (!Application.isFocused) inventoryPanel.CancelDrag();
            else
            {
                reader?.Tick(dt);
                journal?.Tick(dt);
            }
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

        public void ShowReading(ReadingDefinition document, Action onPickup)
        {
            BeginModal(ModalKind.Reading, .78f);
            reader = new ReadingPanel(modal, skin, new ReadingSession(session, document), resume, onPickup);
        }

        public void ShowJournal(ReadingSession reading, ItemDefinition item)
        {
            if (reading == null) return;
            BeginModal(ModalKind.Reading, .81f);
            journal = new JournalPanel(modal, skin, reading, item, resume);
        }

        public void RevealReading()
        {
            reader?.Reveal();
            journal?.Reveal();
        }

        public void ShowInspection(string title, string description, ItemDefinition item = null, bool collected = false)
        {
            bool document = item != null && !string.IsNullOrWhiteSpace(item.readableText);
            bool art = item != null && item.artwork != null;
            BeginModal(ModalKind.Inspection, document || art ? .82f : .04f);
            if (document || art)
            {
                skin.Label(modal, title, 240, 84, 800, 62, 31, Foreground, false,
                    TextAnchor.MiddleCenter, skin.Serif);
                if (document) skin.Document(modal, item.readableText, 335, 165, 610, 273, 35, item.handwritten);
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

            const float padding = 42, buttonWidth = 196, buttonHeight = 48, textGap = 40;
            float textWidth = StageW - padding * 2 - buttonWidth - textGap;
            var panel = Panel(modal, "Examination", 0, StageH - 120, StageW, 120,
                new Color32(9, 14, 20, 255), true);
            skin.Label(panel, title, padding, 15, textWidth, 32, 24, Foreground);
            var detail = skin.Label(panel, description, padding, 49, textWidth, 112, 21,
                new Color32(174, 181, 190, 255), false, TextAnchor.UpperLeft);
            float bodyHeight = Mathf.Clamp(Mathf.Ceil(detail.preferredHeight), 29, 112);
            detail.rectTransform.sizeDelta = new Vector2(textWidth, bodyHeight);
            detail.resizeTextForBestFit = true;
            detail.resizeTextMinSize = 18;
            detail.resizeTextMaxSize = 21;
            float panelHeight = Mathf.Max(116, 49 + bodyHeight + 20);
            panel.sizeDelta = new Vector2(StageW, panelHeight);
            panel.anchoredPosition = new Vector2(0, -(StageH - panelHeight));
            skin.Button(panel, "Закрыть", StageW - padding - buttonWidth, (panelHeight - buttonHeight) / 2,
                buttonWidth, buttonHeight, resume, QuestButtonStyle.Outlined, fontSize: 20);
        }

        public void ShowBoard(bool zoom = false)
        {
            var data = session.Definition;
            if (data.boardArtwork == null || data.boardQuestions == null || data.boardQuestions.Length != 4)
            {
                Think("Не получается разобрать задачи.");
                return;
            }
            BeginModal(zoom ? ModalKind.BoardZoom : ModalKind.Board, zoom ? .94f : .70f);
            float width = zoom ? 1236 : 900;
            float height = width * data.boardArtwork.height / data.boardArtwork.width;
            var board = Rect(modal, "Chalkboard", (StageW - width) / 2, (StageH - height) / 2, width, height);
            var art = AttachGraphic<RawImage>(board);
            art.texture = data.boardArtwork;
            art.raycastTarget = false;
            var chalk = new Color32(238, 237, 223, 251);
            var ochre = new Color32(231, 196, 137, 255);
            var rule = new Color32(230, 224, 202, 55);
            float left = zoom ? 60 : 54;
            float textWidth = zoom ? 523 : 790;
            float first = zoom ? 256 : 166;
            float row = zoom ? 78 : 59;
            var prompt = skin.Label(board, data.boardPrompt, left, zoom ? 42 : 26, textWidth,
                zoom ? 197 : 131, zoom ? 34 : 29, chalk, customFont: skin.Handwriting);
            prompt.lineSpacing = 1;
            prompt.resizeTextForBestFit = true;
            prompt.resizeTextMinSize = zoom ? 29 : 25;
            prompt.resizeTextMaxSize = zoom ? 34 : 29;
            Panel(board, "Chalk rule", left, first - 3, textWidth, 1, rule);
            for (int i = 0; i < data.boardQuestions.Length; i++)
            {
                float y = first + i * row;
                skin.Label(board, (i + 1) + ".", left, y, 49, row, zoom ? 42 : 33,
                    ochre, customFont: skin.Handwriting);
                skin.Label(board, data.boardQuestions[i], left + 54, y, textWidth - 54, row, zoom ? 39 : 31,
                    chalk, customFont: skin.Handwriting);
            }
            if (zoom)
            {
                Panel(board, "Divider", 615, 55, 1, 510, rule);
                skin.Label(board, "Черновик", 649, 39, 290, 61, 38, ochre, customFont: skin.Handwriting);
                skin.Label(board, "ПКМ — ластик", 937, 43, 242, 56, 18, Muted, alignment: TextAnchor.MiddleRight);
                Panel(board, "Drawing surface", 649, 104, 530, 420, new Color32(9, 13, 18, 68));
                Panel(board, "Tools rule", 649, 524, 530, 1, rule);
                BoardSketchpad.Mount(board, skin, session.BoardNotes);
            }
            else
            {
                skin.Button(board, "", 0, 0, width, height, () => ShowBoard(true));
                skin.Button(modal, "Приблизить и открыть черновик", 395, 602, 490, 54,
                    () => ShowBoard(true), QuestButtonStyle.Outlined, fontSize: 21);
            }
            skin.Button(modal, zoom ? "К доске" : "Назад", 22, zoom ? 1 : 18, 174, 46, resume,
                QuestButtonStyle.Overlay, QuestGlyphKind.Back, align: TextAnchor.MiddleLeft);
        }

        public void ShowInventory()
        {
            BeginModal(ModalKind.Inventory, .73f);
            selection.gameObject.SetActive(false);
            inventoryPanel.Open(modal, session, held);
        }

        public bool CancelInventoryDrag() => Modal == ModalKind.Inventory && inventoryPanel.CancelDrag();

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
            string reaction = journal?.Reading.CloseReaction();
            journal = null;
            reader = null;
            if (Modal == ModalKind.Inventory) inventoryPanel.Close();
            if (modal != null)
            {
                modal.gameObject.SetActive(false);
                Object.Destroy(modal.gameObject);
            }
            modal = null;
            Modal = ModalKind.None;
            hud.gameObject.SetActive(hudAllowed);
            if (!string.IsNullOrEmpty(reaction)) Think(reaction);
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
            inventoryPanel.Close();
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
