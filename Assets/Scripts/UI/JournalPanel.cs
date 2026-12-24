using System;
using UnityEngine;
using UnityEngine.UI;
using static Distortion.Quest.QuestSkin;

namespace Distortion.Quest
{
    // Single sheets share the book's typewriter and save logic, but have no key or margin.
    public sealed class JournalPanel
    {
        public ReadingSession Reading { get; }
        private readonly Text title, pageNumber, body, reaction, prompt;
        private readonly Button back, next;
        private readonly CanvasGroup input;
        private int lastPage = -1, lastVisible = -1;

        public JournalPanel(RectTransform parent, QuestSkin skin, ReadingSession reading, ItemDefinition item, Action close)
        {
            Reading = reading;
            input = parent.gameObject.AddComponent<CanvasGroup>();
            input.blocksRaycasts = false;
            bool diary = item.handwritten;
            Color accent = new Color32(107, 54, 33, 255);
            var rule = new Color32(111, 76, 49, 100);
            var sheet = Rect(parent, "Reading sheet", 165, 24, 950, 548);
            Panel(sheet, "Shadow", 6, 9, 947, 546, new Color(0, 0, 0, .45f));
            if (diary)
            {
                Panel(sheet, "Leather", -16, -6, 970, 559, new Color32(69, 34, 24, 255));
                Panel(sheet, "Binding", -12, 1, 9, 544, new Color32(105, 53, 35, 255));
                Panel(sheet, "Page edges", -3, 0, 948, 550, new Color32(164, 133, 92, 255));
            }
            var paper = AttachGraphic<RawImage>(Rect(sheet, "Paper", 0, 0, 950, 548));
            paper.texture = skin.Paper;
            paper.raycastTarget = false;
            if (diary)
            {
                Panel(sheet, "Bookmark", 854, -6, 24, 82, new Color32(122, 41, 32, 255));
                Panel(sheet, "Ribbon seam", 858, -6, 1, 82, new Color32(189, 103, 73, 190));
            }
            title = skin.Label(sheet, "", 60, 46, 540, 68, diary ? 43 : 32, diary ? PenInk : accent,
                false, TextAnchor.MiddleLeft, diary ? skin.Handwriting : skin.Serif);
            pageNumber = skin.Label(sheet, "", 600, 67, diary ? 226 : 290, 33, 19, accent, false, TextAnchor.MiddleRight);
            Panel(sheet, "Top rule", 60, 117, 830, 1, rule);
            body = skin.Label(sheet, "", 60, 128, 830, 348, diary ? 37 : 22, diary ? PenInk : Ink,
                false, TextAnchor.UpperLeft, diary ? skin.Handwriting : skin.Serif);
            body.lineSpacing = diary ? 1.06f : 1f;
            body.resizeTextForBestFit = true;
            body.resizeTextMinSize = diary ? 27 : 18;
            body.resizeTextMaxSize = diary ? 37 : 22;
            body.supportRichText = true;
            var reveal = Panel(sheet, "Reveal text", 12, 28, 926, 446, TransparentHit, true).gameObject.AddComponent<Button>();
            reveal.navigation = new Navigation { mode = Navigation.Mode.None };
            reveal.transition = Selectable.Transition.None;
            reveal.onClick.AddListener(Reveal);
            Panel(sheet, "Bottom rule", 60, 478, 830, 1, rule);
            back = skin.Button(sheet, "Назад", 42, 483, 142, 48, () => Turn(-1), fontSize: 20);
            next = skin.Button(sheet, "Дальше", 760, 483, 152, 48, () => Turn(1), fontSize: 20);
            foreach (var button in new[] { back, next })
            {
                button.targetGraphic.color = accent;
                var colors = button.colors;
                colors.highlightedColor = new Color(.72f, .72f, .72f, 1);
                button.colors = colors;
            }
            prompt = skin.Label(sheet, "", 192, 484, 566, 46, 18, Ink, false, TextAnchor.MiddleCenter);
            reaction = skin.Label(parent, "", 140, 586, 780, 118, 22, Foreground,
                false, TextAnchor.MiddleCenter, skin.Serif, true);
            reaction.fontStyle = FontStyle.Italic;
            reaction.resizeTextForBestFit = true;
            reaction.resizeTextMinSize = 18;
            reaction.resizeTextMaxSize = 22;
            skin.Button(parent, "Закрыть", 935, 622, 196, 52, close, QuestButtonStyle.Outlined,
                QuestGlyphKind.Close, fontSize: 21);
            Draw();
        }

        public void Tick(float dt)
        {
            if (!input.blocksRaycasts && UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed != true)
                input.blocksRaycasts = true;
            Reading.Tick(dt);
            Draw();
        }

        public void Reveal() { Reading.Reveal(); Draw(); }
        private void Turn(int direction) { Reading.Turn(direction); Draw(); }

        private void Draw()
        {
            if (lastPage == Reading.Index && lastVisible == Reading.Visible) return;
            var doc = Reading.Document;
            int count = doc.pages.Length;
            lastPage = Reading.Index;
            lastVisible = Reading.Visible;
            title.text = doc.pageTitles[lastPage];
            pageNumber.text = count > 1 ? doc.heading + "   ·   " + (lastPage + 1) + " / " + count : doc.heading;
            string text = Reading.Text;
            body.text = Reading.Complete ? text : text.Substring(0, lastVisible)
                + "<color=#00000000>" + text.Substring(lastVisible) + "</color>";
            back.gameObject.SetActive(lastPage > 0);
            next.gameObject.SetActive(Reading.Complete && lastPage + 1 < count);
            prompt.text = Reading.Complete ? "" : "Пробел · показать весь текст";
            reaction.text = Reading.Complete && lastPage == count - 1 ? Reading.Thought ?? "" : "";
        }
    }
}
