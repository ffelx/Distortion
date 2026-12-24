using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Distortion.Quest.Tests
{
    public sealed class QuestSessionTests
    {
        private QuestDefinition chapter;
        private readonly List<ScriptableObject> owned = new();

        [SetUp]
        public void SetUp()
        {
            chapter = AssetDatabase.LoadAssetAtPath<QuestDefinition>(
                "Assets/Data/Chapters/Chapter01.asset");
            Assert.IsNotNull(chapter, "Chapter01.asset must import.");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in owned) Object.DestroyImmediate(obj);
            owned.Clear();
        }

        private T New<T>() where T : ScriptableObject
        {
            var item = ScriptableObject.CreateInstance<T>();
            owned.Add(item);
            return item;
        }

        private static HotspotDefinition Hotspot(ViewDefinition view, string id) =>
            view.hotspots.Single(p => p.hotspot.id == id).hotspot;

        [Test]
        public void ShippedChapterHasValidReferencesAndContent()
        {
            CollectionAssert.IsEmpty(QuestContentValidator.Validate(chapter));
            Assert.AreEqual(45, chapter.hintDelay);
            Assert.AreEqual(3, chapter.views.Length);
            Assert.IsNotNull(chapter.introLines);
            Assert.AreEqual(4, chapter.introLines.Length);
            Assert.True(chapter.introLines.All(line => !string.IsNullOrWhiteSpace(line)));
        }

        [Test]
        public void AwakeningTimelineStartsBlackPeeksBlinksAndOpens()
        {
            var start = AwakeningSequence.Evaluate(0);
            Assert.That(start.Opening, Is.EqualTo(0f).Within(.001f));
            Assert.That(start.Darkness, Is.EqualTo(1f).Within(.001f));
            Assert.That(AwakeningSequence.Evaluate(.12f).Opening, Is.EqualTo(0f));
            var peek = AwakeningSequence.Evaluate(.35f);
            var blink = AwakeningSequence.Evaluate(.48f);
            var waking = AwakeningSequence.Evaluate(.75f);
            Assert.That(peek.Opening, Is.InRange(.22f, .32f));
            Assert.Less(blink.Opening, peek.Opening);
            Assert.Greater(blink.Darkness, peek.Darkness);
            Assert.Greater(waking.Opening, blink.Opening);
            var end = AwakeningSequence.Evaluate(1);
            Assert.That(end.Opening, Is.EqualTo(1f).Within(.001f));
            Assert.That(end.Darkness, Is.EqualTo(0f).Within(.001f));
        }

        [Test]
        public void RuntimeGraphicsHaveCanvasRendererInsideClippedInventory()
        {
            Type FindType(string name) => AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(name, false)).FirstOrDefault(type => type != null);
            var skin = FindType("Distortion.Quest.QuestSkin");
            var glyphType = FindType("Distortion.Quest.QuestGlyph");
            var eyesType = FindType("Distortion.Quest.EyeLids");
            var maskType = FindType("UnityEngine.UI.RectMask2D");
            Assert.NotNull(skin);
            Assert.NotNull(glyphType);
            Assert.NotNull(eyesType);
            Assert.NotNull(maskType);
            var attach = skin.GetMethod("AttachGraphic");
            Assert.NotNull(attach);

            var root = new GameObject("Test canvas", typeof(RectTransform), typeof(Canvas));
            root.SetActive(false);
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var viewport = new GameObject("Clipped viewport", typeof(RectTransform));
                viewport.transform.SetParent(root.transform, false);
                viewport.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 200);
                viewport.AddComponent(maskType);
                foreach (var type in new[] { glyphType, eyesType })
                {
                    var target = new GameObject(type.Name, typeof(RectTransform));
                    target.transform.SetParent(viewport.transform, false);
                    var rect = target.GetComponent<RectTransform>();
                    rect.sizeDelta = new Vector2(32, 32);
                    var graphic = (Component)attach.MakeGenericMethod(type).Invoke(null, new object[] { rect });
                    Assert.NotNull(graphic);
                    Assert.NotNull(target.GetComponent<CanvasRenderer>(), type.Name);
                    if (type == glyphType)
                    {
                        var kind = type.GetProperty("Kind");
                        kind.SetValue(graphic, Enum.Parse(kind.PropertyType, "Document"));
                    }
                }
                root.SetActive(true);
                Canvas.ForceUpdateCanvases();
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void DefaultUiClickHasAnImportedAudioClip()
        {
            var settings = AssetDatabase.LoadAssetAtPath<UiAudioSettings>("Assets/Resources/UiAudio.asset");
            Assert.NotNull(settings);
            Assert.NotNull(settings.click);
            Assert.Greater(settings.click.length, 0f);
        }

        [Test]
        public void SkinButtonPlaysFeedbackOnceBeforeItsAction()
        {
            Type FindType(string name) => AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(name, false)).FirstOrDefault(type => type != null);
            var skinType = FindType("Distortion.Quest.QuestSkin");
            var styleType = FindType("Distortion.Quest.QuestButtonStyle");
            Assert.NotNull(skinType);
            Assert.NotNull(styleType);

            var calls = new List<string>();
            var root = new GameObject("Test canvas", typeof(RectTransform), typeof(Canvas));
            var skin = (IDisposable)Activator.CreateInstance(skinType,
                new object[] { (Action)(() => calls.Add("sound")) });
            try
            {
                var button = skinType.GetMethod("Button").Invoke(skin, new object[]
                {
                    root.GetComponent<RectTransform>(), "Test", 0f, 0f, 160f, 48f,
                    (Action)(() => calls.Add("action")), Enum.Parse(styleType, "Quiet"),
                    null, false, 22, TextAnchor.MiddleCenter
                });
                var onClick = (UnityEngine.Events.UnityEvent)button.GetType().GetProperty("onClick").GetValue(button);
                onClick.Invoke();
                CollectionAssert.AreEqual(new[] { "sound", "action" }, calls);
            }
            finally
            {
                skin.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NavigateToDeskCollectReadReturnAndPreventDuplicate()
        {
            var session = new QuestSession(chapter);
            Assert.False(session.State.introSeen);
            Assert.AreEqual("room.window_view", session.CurrentView.id);
            session.FinishIntro();

            var table = Hotspot(session.CurrentView, "room.table");
            Assert.True(session.Resolve(table).important);
            var nav = session.Interact(table);
            Assert.AreEqual(InteractionKind.Navigate, nav.Kind);
            Assert.True(session.Navigate(nav.Destination));
            Assert.AreEqual("room.desk_view", session.CurrentView.id);

            var note = Hotspot(session.CurrentView, "desk.note");
            var result = session.Interact(note);
            Assert.AreEqual(InteractionKind.Collected, result.Kind);
            Assert.AreEqual("clue.note", result.Item.id);
            StringAssert.Contains("Не сдавай экзамен. Это не то, чем кажется", result.Item.readableText.Replace("\n", " "));
            Assert.True(session.HasFlag("clue.note.collected"));
            Assert.AreEqual(1, session.Inventory.Count);
            Assert.AreEqual(HotspotAction.Hidden, session.Resolve(note).action);
            Assert.AreEqual(InteractionKind.None, session.Interact(note).Kind);
            Assert.AreEqual(1, session.Inventory.Count);
            Assert.True(session.GoBack());
            Assert.AreEqual("room.window_view", session.CurrentView.id);
            Assert.False(session.Resolve(table).important);
            Assert.False(session.CanGoBack);
        }

        [Test]
        public void SaveRoundTripKeepsClueFlagsLocationHistoryAndPerception()
        {
            var session = new QuestSession(chapter);
            session.FinishIntro();
            session.Navigate(chapter.FindView("room.door_view"));
            session.Navigate(chapter.FindView("room.desk_view"));
            session.Interact(Hotspot(session.CurrentView, "desk.note"));
            session.TogglePerception();
            var json = JsonUtility.ToJson(session.State);
            var loaded = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(json));
            Assert.True(loaded.State.introSeen);
            Assert.True(loaded.HasItem("clue.note"));
            Assert.AreEqual(Perception.Dima, loaded.State.perception);
            Assert.AreEqual("room.desk_view", loaded.CurrentView.id);
            Assert.AreEqual(HotspotAction.Hidden, loaded.Resolve(Hotspot(loaded.CurrentView, "desk.note")).action);
            Assert.True(loaded.GoBack());
            Assert.AreEqual("room.door_view", loaded.CurrentView.id);
            Assert.True(loaded.GoBack());
            Assert.AreEqual("room.window_view", loaded.CurrentView.id);
        }

        [Test]
        public void PencilCaseIsOnlyForInspectionAndCannotConsumeClues()
        {
            var session = new QuestSession(chapter);
            Assert.True(session.Navigate(chapter.FindView("room.desk_view")));
            var tube = Hotspot(session.CurrentView, "desk.tube");
            Assert.IsNull(chapter.FindItem("item.tube_key"));
            Assert.AreEqual(1, tube.states.Length);
            Assert.IsEmpty(session.Resolve(tube).transitions);
            Assert.False(session.Resolve(tube).important);
            var inspection = session.Interact(tube);
            Assert.AreEqual(InteractionKind.Inspect, inspection.Kind);
            Assert.IsNotEmpty(inspection.Message);
            Assert.IsEmpty(session.Inventory);

            session.Interact(Hotspot(session.CurrentView, "desk.note"));
            Assert.AreEqual(InteractionKind.Rejected, session.Interact(tube, "clue.note").Kind);
            CollectionAssert.AreEqual(new[] { "clue.note" }, session.Inventory);
            Assert.AreEqual(InteractionKind.Inspect, session.Interact(tube).Kind);
            Assert.False(session.HasFlag("desk.tube.opened"));
        }

        [Test]
        public void DeskArtworkAndTargetsMatchBeforeAndAfterPickup()
        {
            var session = new QuestSession(chapter);
            var view = chapter.FindView("room.desk_view");
            Assert.True(session.Navigate(view));
            var collected = view.variants.Single(v => v.requiredFlag == chapter.firstClueFlag);
            Assert.False(collected.restrictPerception);
            Assert.AreNotSame(view.background, collected.artwork);
            Assert.AreEqual(view.background.width, collected.artwork.width);
            Assert.AreEqual(view.background.height, collected.artwork.height);

            // Sample the same normalized polygons as RoomView, in source-image coordinates.
            var probe = new GameObject("Desk click probe");
            try
            {
                var collider = probe.AddComponent<PolygonCollider2D>();
                Vector2 World(Vector2 uv) => new Vector2((uv.x - .5f) * 16f, (.5f - uv.y) * 9f);
                string Target(float x, float y)
                {
                    string found = null;
                    foreach (var placement in view.hotspots.Where(session.IsPlacementVisible))
                    {
                        collider.points = placement.polygon.Select(World).ToArray();
                        Physics2D.SyncTransforms();
                        if (!collider.OverlapPoint(World(new Vector2(x / 1792f, y / 1024f)))) continue;
                        Assert.IsNull(found, "Overlapping desk objects");
                        found = placement.hotspot.id;
                    }
                    return found;
                }

                Assert.AreEqual("desk.tube", Target(504, 561));
                Assert.AreEqual("desk.mug", Target(705, 518));
                Assert.AreEqual("desk.mug", Target(774, 512));
                Assert.AreEqual("desk.note", Target(468, 672));
                Assert.IsNull(Target(812, 632));
                Assert.IsNull(Target(1370, 832));
                Assert.IsFalse(session.HasFlag(collected.requiredFlag));
                session.Interact(Hotspot(view, "desk.note"));
                Assert.IsTrue(session.HasFlag(collected.requiredFlag));
                Assert.IsNull(Target(468, 672));
                Assert.AreEqual("desk.notebook", Target(812, 632));
                session.TogglePerception();
                Assert.AreEqual("desk.notebook", Target(812, 632));
                Assert.IsNull(Target(468, 672));
            }
            finally { Object.DestroyImmediate(probe); }
        }

        [Test]
        public void CombinationWorksInEitherOrderAndUsesDataRecipe()
        {
            var config = New<QuestDefinition>();
            config.chapterId = "test";
            config.startView = chapter.startView;
            config.views = chapter.views;
            var first = New<ItemDefinition>(); first.id = "first";
            var second = New<ItemDefinition>(); second.id = "second";
            var result = New<ItemDefinition>(); result.id = "result";
            config.items = new[] { first, second, result };
            config.recipes = new[] { new ItemRecipe { first = first, second = second, result = result,
                consumeFirst = true, consumeSecond = false, setFlag = "recipe.done", feedback = "OK" } };
            var session = new QuestSession(config);
            session.State.inventory.AddRange(new[] { first.id, second.id });
            Assert.AreEqual(InteractionKind.Rejected, session.Combine(first.id, first.id).Kind);
            var combination = session.Combine(second.id, first.id);
            Assert.AreEqual(InteractionKind.Applied, combination.Kind);
            Assert.False(session.HasItem(first.id));
            Assert.True(session.HasItem(second.id));
            Assert.True(session.HasItem(result.id));
            Assert.True(session.HasFlag("recipe.done"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChapterHandwritingComparisonCanBeCompletedAndSaved(bool useNoteOnNotebook)
        {
            var session = new QuestSession(chapter);
            Assert.True(session.Navigate(chapter.FindView("room.desk_view")));
            var notebook = session.CurrentView.hotspots.Single(p => p.hotspot.id == "desk.notebook");
            Assert.False(session.IsPlacementVisible(notebook));

            Assert.AreEqual(InteractionKind.Collected, session.Interact(Hotspot(session.CurrentView, "desk.note")).Kind);
            Assert.True(session.IsPlacementVisible(notebook));
            var sample = session.Interact(notebook.hotspot, useNoteOnNotebook ? "clue.note" : null);
            Assert.AreEqual(useNoteOnNotebook ? InteractionKind.Applied : InteractionKind.Collected, sample.Kind);
            Assert.True(session.HasItem("clue.handwriting_sample"));
            Assert.AreEqual("sampled", session.Resolve(notebook.hotspot).id);
            Assert.AreEqual(InteractionKind.Inspect, session.Interact(notebook.hotspot).Kind);
            Assert.AreEqual(2, session.Inventory.Count);

            var combination = useNoteOnNotebook
                ? session.Combine("clue.handwriting_sample", "clue.note")
                : session.Combine("clue.note", "clue.handwriting_sample");
            Assert.AreEqual(InteractionKind.Applied, combination.Kind);
            Assert.AreEqual("clue.handwriting_comparison", combination.Item.id);
            Assert.True(session.HasItem("clue.note"));
            Assert.True(session.HasItem("clue.handwriting_sample"));
            Assert.True(session.HasFlag("clue.handwriting.compared"));
            Assert.AreEqual(InteractionKind.Rejected, session.Combine("clue.note", "clue.handwriting_sample").Kind);
            Assert.AreEqual(3, session.Inventory.Count);

            var loaded = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            Assert.True(loaded.HasItem("clue.handwriting_comparison"));
            Assert.True(loaded.HasFlag("clue.handwriting.compared"));
            Assert.AreEqual("sampled", loaded.Resolve(notebook.hotspot).id);
        }

        [Test]
        public void ContextGateSupportsFuturePerceptionSpecificClues()
        {
            var session = new QuestSession(chapter);
            var p = new HotspotPlacement
            {
                hotspot = Hotspot(chapter.FindView("room.desk_view"), "desk.note"),
                restrictPerception = true,
                perception = Perception.Dima,
                requiredFlag = "glasses.found",
                forbiddenFlag = "clue.note.collected"
            };
            Assert.False(session.IsPlacementVisible(p));
            session.TogglePerception();
            Assert.False(session.IsPlacementVisible(p));
            session.SetFlag("glasses.found");
            Assert.True(session.IsPlacementVisible(p));
            session.SetFlag("clue.note.collected");
            Assert.False(session.IsPlacementVisible(p));
        }

        [Test]
        public void SaveRepositoryUsesBackupWhenPrimaryIsInvalid()
        {
            string directory = Path.Combine(Path.GetTempPath(), "distortion-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "state.json");
            try
            {
                var repository = new SaveRepository(path);
                var session = new QuestSession(chapter);
                session.FinishIntro();
                Assert.True(repository.Save(session.State));
                session.Navigate(chapter.FindView("room.desk_view"));
                Assert.True(repository.Save(session.State));
                Assert.AreEqual("room.desk_view", repository.Load(chapter.chapterId).viewId);
                File.WriteAllText(path, "{}");
                Assert.AreEqual("room.window_view", repository.Load(chapter.chapterId).viewId);
                Assert.IsNull(repository.Load("unknown-chapter"));
            }
            finally { Directory.Delete(directory, true); }
        }

        [Test]
        public void NewGameArchivesPrimaryAndBackupAndReplaysIntroWithoutClues()
        {
            string directory = Path.Combine(Path.GetTempPath(), "distortion-reset-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "state.json");
            try
            {
                var repository = new SaveRepository(path);
                var session = new QuestSession(chapter);
                session.FinishIntro();
                session.Navigate(chapter.FindView("room.desk_view"));
                session.Interact(Hotspot(session.CurrentView, "desk.note"));
                session.TogglePerception();
                Assert.True(repository.Save(session.State));
                Assert.True(repository.Save(session.State));
                Assert.True(File.Exists(path + ".bak"));
                Assert.True(repository.Load(chapter.chapterId).introSeen);
                CollectionAssert.Contains(repository.Load().inventory, "clue.note");

                Assert.True(repository.ResetForNewGame(out string archive));
                Assert.NotNull(archive);
                Assert.False(File.Exists(path));
                Assert.False(File.Exists(path + ".bak"));
                Assert.True(File.Exists(Path.Combine(archive, "state.json")));
                Assert.True(File.Exists(Path.Combine(archive, "state.json.bak")));
                Assert.IsNull(repository.Load(chapter.chapterId));

                var restarted = new QuestSession(chapter, repository.Load(chapter.chapterId));
                Assert.False(restarted.State.introSeen);
                Assert.AreEqual(chapter.startView, restarted.CurrentView);
                Assert.AreEqual(Perception.Andrey, restarted.State.perception);
                Assert.False(restarted.HasFlag("clue.note.collected"));
                Assert.False(restarted.HasItem("clue.note"));
                Assert.AreEqual(0, restarted.Inventory.Count);
                Assert.True(repository.Save(restarted.State));
                Assert.False(repository.Load(chapter.chapterId).introSeen);
            }
            finally { Directory.Delete(directory, true); }
        }

        [Test]
        public void InvalidSavedIdsAreSanitized()
        {
            var session = new QuestSession(chapter, new QuestState
            {
                chapterId = chapter.chapterId,
                viewId = "removed-view",
                inventory = new List<string> { "clue.note", "removed-item", "clue.note" },
                backStack = new List<string> { "removed-view" },
                flags = new List<string> { "test", "test", "" }
            });
            Assert.AreEqual(chapter.startView, session.CurrentView);
            CollectionAssert.AreEqual(new[] { "clue.note" }, session.Inventory);
            CollectionAssert.AreEqual(new[] { "test" }, session.State.flags);
            Assert.False(session.CanGoBack);
        }
    }
}
