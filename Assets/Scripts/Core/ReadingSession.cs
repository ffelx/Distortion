using System;

namespace Distortion.Quest
{
    // Opening, reading, inspecting the margin and taking the item are independent.
    public sealed class ReadingSession
    {
        private readonly QuestSession quest;
        private float elapsed;
        private float openingTimeLeft;
        public ReadingDefinition Document { get; }
        public int Index { get; private set; }
        public string Text => Document.pages[Index];
        public int Visible { get; private set; }
        public bool Complete => Visible == Text.Length;
        public bool CanTake => Document.hiddenItem != null && !quest.HasFlag(Document.claimedFlag)
            && !quest.HasItem(Document.hiddenItem.id);
        public string Thought { get; private set; }
        public bool HasMargin => !string.IsNullOrWhiteSpace(Document.marginNote);
        public bool CanInspectMargin => HasMargin && !quest.HasFlag(Document.marginFlag);

        // A legacy save may have finished the story but has never seen this annotation.
        public bool InspectMargin()
        {
            if (!CanInspectMargin || string.IsNullOrWhiteSpace(Document.marginFlag)) return false;
            openingTimeLeft = 0;
            Thought = Document.firstThought;
            quest.SetFlag(Document.marginFlag);
            return true;
        }

        public ReadingSession(QuestSession quest, ReadingDefinition document)
        {
            this.quest = quest ?? throw new ArgumentNullException(nameof(quest));
            Document = document != null ? document : throw new ArgumentNullException(nameof(document));
            OpenPage(0);
            // Do not introduce an annotation already inspected in a previous version.
            string openingFlag = Document.readFlag + ".introduced";
            if (!string.IsNullOrWhiteSpace(Document.openingThought) && !quest.HasFlag(openingFlag)
                && (!HasMargin || CanInspectMargin))
            {
                Thought = Document.openingThought;
                openingTimeLeft = 6f;
                quest.SetFlag(openingFlag);
            }
        }

        private void OpenPage(int page)
        {
            Index = page;
            elapsed = 0;
            Visible = quest.HasFlag(Document.readFlag) ? Text.Length : 0;
        }

        public void Tick(float delta)
        {
            if (delta <= 0) return;
            if (openingTimeLeft > 0)
            {
                openingTimeLeft -= delta;
                if (openingTimeLeft <= 0) Thought = null;
            }
            if (Complete) return;
            elapsed += delta;
            int count = (int)(elapsed / Math.Max(.001f, Document.secondsPerCharacter));
            if (count >= Text.Length) Reveal();
            else Visible = count;
        }

        public void Reveal()
        {
            if (Complete) return;
            Visible = Text.Length;
            if (Index != Document.pages.Length - 1 || quest.HasFlag(Document.readFlag)) return;
            if (!HasMargin)
            {
                openingTimeLeft = 0;
                Thought = Document.firstThought;
            }
            quest.SetFlag(Document.readFlag);
        }

        public string CloseReaction()
        {
            string flag = Document.readFlag + ".reacted";
            if (string.IsNullOrEmpty(Document.closeThought) || quest.HasFlag(flag)) return null;
            quest.SetFlag(flag);
            return Document.closeThought;
        }

        public void Turn(int direction)
        {
            if (direction == 1 && Complete && Index + 1 < Document.pages.Length) OpenPage(Index + 1);
            else if (direction == -1 && Index > 0) OpenPage(Index - 1);
        }

        public bool Take() => CanTake && quest.ClaimReadingItem(Document);
    }
}
