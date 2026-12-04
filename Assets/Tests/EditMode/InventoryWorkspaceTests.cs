using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Distortion.Quest.Tests
{
    public sealed class InventoryWorkspaceTests
    {
        [Test]
        public void BrowsingDoesNotFillComparisonSlots()
        {
            var workspace = new InventoryWorkspace();
            workspace.Reset("note");
            workspace.Choose("sample");
            workspace.Choose("key");
            Assert.AreEqual(InventoryTab.Items, workspace.Tab);
            Assert.AreEqual("key", workspace.Inspected);
            Assert.IsNull(workspace.First);
            Assert.IsNull(workspace.Second);
            Assert.False(workspace.CanCompare);
        }

        [Test]
        public void ClickAlternativeFillsTwoSlotsAndCannotDuplicateAnItem()
        {
            var workspace = new InventoryWorkspace();
            workspace.Reset("note");
            workspace.Switch(InventoryTab.Compare);
            workspace.Choose("note");
            workspace.Choose("note");
            Assert.AreEqual("note", workspace.First);
            Assert.IsNull(workspace.Second);
            Assert.False(workspace.CanCompare);

            Assert.AreEqual(1, workspace.ActiveSlot);
            workspace.Choose("sample");
            Assert.True(workspace.CanCompare);
            Assert.AreEqual("sample", workspace.Second);
        }

        [Test]
        public void ClickingDifferentItemFillsEmptySlotAutomatically()
        {
            var workspace = new InventoryWorkspace();
            workspace.Switch(InventoryTab.Compare);
            workspace.Choose("note");
            Assert.AreEqual(1, workspace.ActiveSlot);
            workspace.Choose("sample");
            Assert.True(workspace.CanCompare);
            Assert.AreEqual("note", workspace.First);
            Assert.AreEqual("sample", workspace.Second);
        }

        [Test]
        public void DirectDropStagesPairButDoesNotResolveIt()
        {
            var workspace = new InventoryWorkspace();
            workspace.Reset("key");
            workspace.StagePair("note", "sample");
            Assert.AreEqual(InventoryTab.Compare, workspace.Tab);
            Assert.True(workspace.CanCompare);
            Assert.AreEqual("key", workspace.Inspected);
            workspace.StagePair("note", "note");
            Assert.AreEqual("sample", workspace.Second);
        }

        [Test]
        public void TabSwitchPreservesStagedPairAndStillAllowsBrowsing()
        {
            var workspace = new InventoryWorkspace();
            workspace.StagePair("note", "sample");
            workspace.Switch(InventoryTab.Items);
            workspace.Choose("key");
            workspace.Switch(InventoryTab.Compare);
            Assert.AreEqual("key", workspace.Inspected);
            Assert.AreEqual("note", workspace.First);
            Assert.AreEqual("sample", workspace.Second);
        }

        [Test]
        public void DragBetweenOccupiedSlotsSwapsWithoutCreatingDuplicates()
        {
            var workspace = new InventoryWorkspace();
            workspace.StagePair("note", "sample");
            workspace.Place("note", 1);
            Assert.AreEqual("sample", workspace.First);
            Assert.AreEqual("note", workspace.Second);
            workspace.Clear(0);
            workspace.Place("note", 0);
            Assert.AreEqual("note", workspace.First);
            Assert.IsNull(workspace.Second);
            Assert.False(workspace.CanCompare);
        }

        [Test]
        public void RemovedInventoryItemIsClearedWithoutDiscardingRemainingSlot()
        {
            var workspace = new InventoryWorkspace();
            workspace.Reset("note");
            workspace.StagePair("note", "sample");
            workspace.Reconcile(id => id == "sample");
            Assert.IsNull(workspace.Inspected);
            Assert.IsNull(workspace.First);
            Assert.AreEqual("sample", workspace.Second);
            Assert.False(workspace.CanCompare);
        }

        [Test]
        public void ChapterComparisonOnlyChangesSessionAfterExplicitCommit()
        {
            var chapter = AssetDatabase.LoadAssetAtPath<QuestDefinition>("Assets/Data/Chapters/Chapter01.asset");
            Assert.IsNotNull(chapter);
            var session = new QuestSession(chapter);
            const string note = "clue.note", sample = "clue.handwriting_sample", resultId = "clue.handwriting_comparison";
            session.State.inventory.AddRange(new[] { note, sample });
            var workspace = new InventoryWorkspace();
            workspace.Reset(note);
            workspace.Choose(sample);
            workspace.StagePair(note, sample);
            Assert.AreEqual(2, session.Inventory.Count);
            Assert.False(session.HasFlag("clue.handwriting.compared"));

            var result = session.Combine(workspace.First, workspace.Second);
            Assert.AreEqual(InteractionKind.Applied, result.Kind);
            Assert.AreEqual(resultId, result.Item.id);
            workspace.Reset(result.Item.id);
            Assert.AreEqual(InventoryTab.Items, workspace.Tab);
            Assert.AreEqual(resultId, workspace.Inspected);
            Assert.False(workspace.CanCompare);
            Assert.AreEqual(3, session.Inventory.Count);
            Assert.True(session.Inventory.Contains(note));
            Assert.True(session.Inventory.Contains(sample));
            var loaded = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            Assert.True(loaded.HasItem(resultId));
            Assert.True(loaded.HasFlag("clue.handwriting.compared"));
        }
    }
}
