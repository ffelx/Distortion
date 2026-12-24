using System;
using UnityEngine;
using UnityEngine.UI;
using static Distortion.Quest.QuestSkin;

namespace Distortion.Quest
{
    // Child of QuestUI's modal, in the existing 1280x720 reference canvas.
    public sealed class ReadingPanel
    {
        private readonly ReadingSession reading;
        private readonly Action onPickup;
        private readonly RectTransform root;
        private readonly CanvasGroup input;
        private readonly Text body, thought, caption, prompt;
        private readonly Button left, right, previous, next, margin;
        private readonly CanvasGroup toast;
        private RawImage reward;
        private float pickupTime;
        private int lastIndex = -1, lastVisible = -1;
        private static readonly Color Rust = new Color32(112, 54, 28, 255);

        public ReadingPanel(RectTransform parent, QuestSkin skin, ReadingSession reading, Action resume, Action onPickup)
        {
            this.reading = reading;
            this.onPickup = onPickup;
            root = parent;
            // Opening the book consumes the original mouse press, even when the UI
            // input module processes that press later in the same frame.
            input = root.gameObject.AddComponent<CanvasGroup>();
            input.blocksRaycasts = false;
            var doc = reading.Document;
            Picture(parent, "Binding", doc.spread, 140, 9, 1000, 607);
            if (doc.illustration != null)
                Picture(parent, "Plate", doc.illustration, 244, 65, 326, 326);

            skin.Label(parent, doc.heading, 684, 68, 374, 58, 33, Rust, true,
                TextAnchor.MiddleCenter, skin.Serif);
            Panel(parent, "Rule", 792, 139, 158, 1, new Color32(143, 97, 50, 155));
            body = skin.Label(parent, "", 681, 155, 380, 344, 26, Ink, false,
                TextAnchor.MiddleLeft, skin.Serif);
            body.lineSpacing = 1.15f;
            body.resizeTextForBestFit = true;
            body.resizeTextMinSize = 19;
            body.resizeTextMaxSize = 26;
            // All system feedback stays off the paper.
            caption = skin.Label(parent, "", 24, 618, 300, 80, 18, Muted, false, TextAnchor.MiddleCenter);
            prompt = skin.Label(parent, "", 340, 686, 572, 32, 18, Muted, false, TextAnchor.MiddleCenter);
            thought = skin.Label(parent, "", 340, 612, 572, 74, 22, Foreground, false,
                TextAnchor.MiddleCenter, skin.Serif, true);
            thought.fontStyle = FontStyle.Italic;
            thought.resizeTextForBestFit = true;
            thought.resizeTextMinSize = 18;
            thought.resizeTextMaxSize = 22;
            var notice = Panel(root, "Pickup notice", 18, 622, 306, 78, new Color32(11, 18, 28, 245));
            toast = notice.gameObject.AddComponent<CanvasGroup>();
            toast.blocksRaycasts = false;
            toast.interactable = false;
            if (doc.hiddenItem != null)
            {
                Picture(notice, "Item icon", doc.hiddenItem.artwork, 13, 26, 74, 25);
                skin.Label(notice, "В инвентаре", 99, 7, 199, 25, 16, Muted);
                skin.Label(notice, doc.hiddenItem.title, 99, 31, 199, 38, 20, Focus);
            }
            notice.gameObject.SetActive(false);

            left = Page("Left page", 165, 452, Take, 35, reading.HasMargin ? 364 : 550);
            right = Page("Right page", 650, 453, Reveal);
            if (reading.HasMargin)
            {
                var handwriting = skin.Label(parent, doc.marginNote, 202, 406, 408, 141, 40, PenInk,
                    false, TextAnchor.MiddleCenter, skin.Handwriting);
                handwriting.lineSpacing = .95f;
                handwriting.rectTransform.localRotation = Quaternion.Euler(0, 0, 3.5f);
                margin = Page("Margin note", 165, 452, InspectMargin, 399, 186);
                margin.gameObject.SetActive(reading.CanInspectMargin);
            }
            previous = skin.Button(parent, "Назад", 682, 509, 119, 44, () => Turn(-1), fontSize: 18);
            next = skin.Button(parent, "Дальше", 938, 509, 122, 44, () => Turn(1), fontSize: 18);
            previous.targetGraphic.color = next.targetGraphic.color = Rust;
            skin.Button(parent, "Закрыть", 935, 636, 196, 52, resume, QuestButtonStyle.Outlined,
                QuestGlyphKind.Close, fontSize: 21);
            Draw();
        }

        private Button Page(string label, float x, float width, Action action, float y = 35, float height = 550)
        {
            var area = Panel(root, label, x, y, width, height, TransparentHit, true);
            var b = area.gameObject.AddComponent<Button>();
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.targetGraphic = area.GetComponent<Image>();
            b.targetGraphic.color = Color.white;
            var c = b.colors;
            c.normalColor = c.selectedColor = new Color(1, 1, 1, .004f);
            c.highlightedColor = new Color(1, .82f, .41f, .065f);
            c.pressedColor = new Color(.42f, .21f, .04f, .09f);
            c.fadeDuration = 0;
            b.colors = c;
            b.onClick.AddListener(() => action());
            return b;
        }

        private static RawImage Picture(RectTransform parent, string name, Texture2D texture,
            float x, float y, float w, float h)
        {
            var image = AttachGraphic<RawImage>(Rect(parent, name, x, y, w, h));
            image.raycastTarget = false;
            image.texture = texture;
            return image;
        }

        public void Tick(float dt)
        {
            if (!input.blocksRaycasts && UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed != true)
                input.blocksRaycasts = true;
            reading.Tick(dt);
            Draw();
            if (reward == null || !toast.gameObject.activeSelf) return;
            pickupTime += dt;
            float t = Mathf.Clamp01(pickupTime / .56f);
            float fall = t * t;
            reward.rectTransform.anchoredPosition = Vector2.Lerp(new Vector2(410, -330), new Vector2(68, -661), fall);
            reward.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-19, 0, fall));
            reward.rectTransform.localScale = Vector3.one * Mathf.Lerp(1, .42f, fall);
            reward.color = new Color(1, 1, 1, Mathf.Clamp01(t * 7f) * Mathf.Clamp01((1 - t) * 7f));
            toast.alpha = Mathf.Clamp01((pickupTime - .42f) / .14f) * Mathf.Clamp01((3.1f - pickupTime) / .35f);
            if (pickupTime >= 3.1f)
            {
                toast.gameObject.SetActive(false);
                reward.gameObject.SetActive(false);
                UpdateHints();
            }
        }

        private void InspectMargin()
        {
            if (!reading.InspectMargin()) return;
            margin.gameObject.SetActive(false);
            UpdateHints();
        }

        private void UpdateHints()
        {
            caption.text = toast.gameObject.activeSelf ? "" : reading.CanTake ? reading.Document.pageHint
                : reading.CanInspectMargin ? "Осмотреть пометку на полях" : "";
            thought.text = reading.Thought ?? "";
            int count = reading.Document.pages.Length;
            bool hasThought = !string.IsNullOrEmpty(thought.text);
            prompt.rectTransform.anchoredPosition = new Vector2(340, hasThought ? -686 : -645);
            prompt.text = !reading.Complete ? "Пробел · показать весь текст"
                : count > 1 ? (reading.Index + 1) + " / " + count
                : reading.CanInspectMargin && reading.CanTake ? "Осмотреть пометку на полях" : "";
        }

        public void Reveal()
        {
            reading.Reveal();
            Draw();
        }

        private void Turn(int direction)
        {
            reading.Turn(direction);
            Draw();
        }

        private void Take()
        {
            if (!reading.Take()) return;
            left.gameObject.SetActive(false);
            var item = reading.Document.hiddenItem;
            reward = Picture(root, "Found item", item.artwork, 410, 330, 177, 59);
            reward.rectTransform.pivot = new Vector2(.5f, .5f);
            reward.color = Color.clear;
            toast.alpha = 0;
            toast.gameObject.SetActive(true);
            UpdateHints();
            onPickup?.Invoke();
        }

        private void Draw()
        {
            if (lastVisible == reading.Visible && lastIndex == reading.Index)
            {
                // A timed remark can expire even after the page is fully revealed.
                if (thought.text != (reading.Thought ?? "")) UpdateHints();
                return;
            }
            if (lastIndex != reading.Index)
            {
                lastIndex = reading.Index;
                left.gameObject.SetActive(reading.CanTake);
            }
            lastVisible = reading.Visible;
            // Keep future letters transparent so wrapping and vertical alignment stay fixed.
            string text = reading.Text;
            body.supportRichText = !text.Contains("<");
            body.text = reading.Complete ? text : body.supportRichText
                ? text.Substring(0, lastVisible) + "<color=#00000000>" + text.Substring(lastVisible) + "</color>"
                : text.Substring(0, lastVisible);
            UpdateHints();
            int count = reading.Document.pages.Length;
            right.gameObject.SetActive(!reading.Complete);
            previous.gameObject.SetActive(reading.Complete && reading.Index > 0);
            next.gameObject.SetActive(reading.Complete && reading.Index + 1 < count);
        }
    }
}
