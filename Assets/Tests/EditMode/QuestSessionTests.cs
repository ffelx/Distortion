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
            Assert.AreEqual(6, chapter.views.Length);
            Assert.IsNotNull(chapter.introLines);
            Assert.AreEqual(4, chapter.introLines.Length);
            Assert.True(chapter.introLines.All(line => !string.IsNullOrWhiteSpace(line)));
        }

        [TestCase("room.window_view")]
        [TestCase("room.door_view")]
        public void WardrobeAndBoardRemainAccessibleAcrossSave(string origin)
        {
            var session = new QuestSession(chapter);
            var room = chapter.FindView(origin);
            session.Navigate(room);
            var wardrobe = session.Interact(Hotspot(room, "room.wardrobe")).Destination;
            Assert.AreEqual("room.wardrobe_view", wardrobe.id);
            Assert.AreEqual(InteractionKind.Board, session.Interact(Hotspot(room, "room.board")).Kind);
            Assert.AreSame(room, session.CurrentView);
            Assert.NotNull(chapter.boardArtwork);
            Assert.AreEqual(4, chapter.boardQuestions.Distinct().Count());
            Assert.True(session.Navigate(wardrobe));
            Assert.AreEqual(InteractionKind.Board, session.Interact(Hotspot(wardrobe, "room.board")).Kind);
            var safe = Hotspot(wardrobe, "wardrobe.safe");
            Assert.AreEqual(InteractionKind.Inspect, session.Interact(safe).Kind);
            HotspotDefinition Hanger() => wardrobe.hotspots.Single(p =>
                p.hotspot.id == "wardrobe.hanger" && session.IsPlacementVisible(p)).hotspot;
            var gap = wardrobe.hotspots.Single(p => p.hotspot.id == "wardrobe.empty");
            Assert.True(session.IsPlacementVisible(gap));
            Assert.AreEqual("Погоди... А где вещи Димы? Он же всегда тут жил... Не мог же он съехать...",
                session.Resolve(gap.hotspot).hover);
            Assert.AreEqual(InteractionKind.Inspect, session.Interact(Hanger()).Kind);
            session.State.inventory.AddRange(new[] { "clue.note", "item.sweater" });
            Assert.AreEqual(InteractionKind.Inspect, session.Interact(Hanger()).Kind);
            Assert.True(session.HasItem("item.sweater"));
            Assert.AreEqual(InteractionKind.Rejected, session.Interact(Hanger(), "clue.note").Kind);
            Assert.False(session.HasFlag("HasSweaterHung"));
            var result = session.Interact(Hanger(), "item.sweater");
            Assert.AreEqual(InteractionKind.Applied, result.Kind);
            Assert.AreEqual("Повешу пока сюда", result.Message);
            session = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            Assert.True(session.HasFlag("HasSweaterHung"));
            CollectionAssert.AreEqual(new[] { "clue.note" }, session.Inventory);
            Assert.AreNotSame(wardrobe.background, wardrobe.variants.Single(v => session.HasFlag(v.requiredFlag)).artwork);
            Assert.False(session.IsPlacementVisible(gap));
            Assert.AreEqual("hung", session.Resolve(Hanger()).id);
            StringAssert.Contains("видел Диму", session.Interact(Hanger()).Message);
            Assert.AreEqual(InteractionKind.Inspect, session.Interact(Hanger()).Kind);
            Assert.AreEqual(InteractionKind.Inspect, session.Interact(safe).Kind);
            Assert.True(session.GoBack());
            Assert.AreSame(room, session.CurrentView);
        }

        [Test]
        public void BoardNotesSurviveSaveWithoutChangingStoryOrOldSaves()
        {
            var session = new QuestSession(chapter);
            var notes = session.BoardNotes;
            Assert.IsFalse(notes.CanUndo);
            notes.Begin(20, 10, false);
            notes.Move(240, 10);
            notes.BreakLine();
            notes.Move(400, 10);
            int row = 10 * ChalkDrawing.Width;
            Assert.AreEqual(255, notes[row + 120]);
            Assert.AreEqual(0, notes[row + 320]);
            Assert.AreEqual(255, notes[row + 400]);
            notes.Begin(120, 10, true);
            Assert.AreEqual(0, notes[row + 120]);
            notes.Undo();
            Assert.AreEqual(255, notes[row + 120]);
            notes.Redo();
            Assert.AreEqual(0, notes[row + 120]);
            notes.Clear();
            Assert.AreEqual(0, notes[row + 20]);
            notes.Undo();
            session.PrepareSave();
            var loaded = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            Assert.AreEqual(255, loaded.BoardNotes[row + 20]);
            Assert.AreEqual(0, loaded.BoardNotes[row + 120]);
            Assert.IsEmpty(loaded.State.flags);
            Assert.IsEmpty(loaded.Inventory);
            Assert.IsFalse(loaded.BoardNotes.CanUndo);
            Assert.AreEqual(0, new ChalkDrawing("chalk1:???")[0]);
            Assert.AreEqual(0, new QuestSession(chapter).BoardNotes[row + 20]);
        }

        [Test]
        public void ChalkClipsAtEdgesAndNewStrokeDiscardsRedo()
        {
            var pad = new ChalkDrawing();
            pad.Begin(0, 0, false);
            pad.Move(-5, 0);
            pad.Move(ChalkDrawing.Width - 1, ChalkDrawing.Height - 1);
            Assert.AreEqual(255, pad[0]);
            Assert.AreEqual(0, pad[ChalkDrawing.Width - 1]);
            Assert.AreEqual(255, pad[ChalkDrawing.Width * ChalkDrawing.Height - 1]);
            pad.Undo();
            Assert.AreEqual(0, pad[0]);
            pad.Begin(10, 10, false);
            Assert.False(pad.CanRedo);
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
                Assert.AreEqual("drawer.lock", Target(1370, 832));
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
            Assert.AreEqual("Почерк действительно похож… Совпадение?", combination.Message);
            Assert.AreEqual("Совпадение почерков", combination.Item.title);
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

        private static ReadingSession OpenStory(QuestSession session)
        {
            var result = session.Interact(Hotspot(session.CurrentView, "shelf.old_book"));
            Assert.AreEqual(InteractionKind.Read, result.Kind);
            Assert.IsNotNull(result.Reading);
            return new ReadingSession(session, result.Reading);
        }

        [TestCase("room.window_view")]
        [TestCase("room.door_view")]
        [TestCase("room.desk_view")]
        public void BookshelfIsReachableWithoutNoteAndBackReturnsToSource(string source)
        {
            var session = new QuestSession(chapter);
            session.FinishIntro();
            if (source != session.CurrentView.id) Assert.True(session.Navigate(chapter.FindView(source)));
            var placement = session.CurrentView.hotspots.Single(p => p.hotspot.id == "room.bookshelf");
            Assert.True(session.IsPlacementVisible(placement));
            var result = session.Interact(placement.hotspot);
            Assert.AreEqual(InteractionKind.Navigate, result.Kind);
            Assert.True(session.Navigate(result.Destination));
            Assert.AreEqual("room.shelf_view", session.CurrentView.id);
            session.TogglePerception();
            var reader = OpenStory(session);
            Assert.AreEqual(0, reader.Visible);
            Assert.True(reader.CanTake);
            Assert.True(session.GoBack());
            Assert.AreEqual(source, session.CurrentView.id);
            Assert.IsEmpty(session.Inventory);
        }

        [Test]
        public void ReadingAndMarginHaveIndependentSavedProgress()
        {
            var session = new QuestSession(chapter);
            session.Navigate(chapter.FindView("room.shelf_view"));
            var started = OpenStory(session);
            started.Tick(.031f);
            Assert.AreEqual(1, started.Visible);
            Assert.False(session.HasFlag("HasReadBook"));
            Assert.AreEqual("Это же любимая книга Димы. Он постоянно что-то писал на полях.", started.Thought);
            Assert.True(started.CanInspectMargin);
            var reader = OpenStory(session);
            Assert.IsNull(reader.Thought);
            Assert.AreEqual(0, reader.Visible);
            reader.Tick(20);
            Assert.True(reader.Complete);
            Assert.True(session.HasFlag("HasReadBook"));
            Assert.IsNull(reader.Thought);
            Assert.True(reader.InspectMargin());
            Assert.AreEqual("Странно... Этот почерк... Он же почти как мой. Дима всегда так писал?", reader.Thought);
            Assert.False(reader.InspectMargin());
            Assert.IsEmpty(session.Inventory);
            var restored = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            var again = OpenStory(restored);
            Assert.True(again.Complete);
            Assert.IsNull(again.Thought);
            Assert.False(again.CanInspectMargin);
            Assert.False(again.InspectMargin());
            Assert.True(again.Take(), "The key must still be available after reading and saving.");
            Assert.AreEqual("Маленький ключик", chapter.FindItem("item.small_key").title);
            Assert.True(restored.GoBack());
            Assert.AreEqual("room.window_view", restored.CurrentView.id);
        }

        [Test]
        public void OpeningRemarkExpiresAfterRevealWithoutInspectingOrTakingAnything()
        {
            var session = new QuestSession(chapter);
            session.Navigate(chapter.FindView("room.shelf_view"));
            var reader = OpenStory(session);
            reader.Reveal();
            reader.Tick(1);
            Assert.IsNotEmpty(reader.Thought);
            reader.Tick(6);
            Assert.IsNull(reader.Thought);
            Assert.True(reader.CanTake);
            Assert.True(reader.CanInspectMargin);
            Assert.IsEmpty(session.Inventory);
            var loaded = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            var again = OpenStory(loaded);
            Assert.IsNull(again.Thought);
            Assert.True(again.InspectMargin());
        }

        [Test]
        public void ImmediateMarginClickReplacesOpeningRemarkAndCancelsItsTimeout()
        {
            var session = new QuestSession(chapter);
            session.Navigate(chapter.FindView("room.shelf_view"));
            var reader = OpenStory(session);
            Assert.IsNotEmpty(reader.Thought);
            Assert.True(reader.InspectMargin());
            reader.Tick(10);
            Assert.AreEqual(reader.Document.firstThought, reader.Thought);
            Assert.False(reader.InspectMargin());
        }

        [Test]
        public void SaveWithInspectedMarginSkipsNewIntroduction()
        {
            var session = new QuestSession(chapter);
            session.Navigate(chapter.FindView("room.shelf_view"));
            session.SetFlag("book.margin.inspected");
            var reader = OpenStory(session);
            Assert.IsNull(reader.Thought);
            Assert.False(reader.CanInspectMargin);
            Assert.False(reader.Complete);
            Assert.True(reader.CanTake);
        }

        [Test]
        public void BookPickupIsAtomicAndCannotBeRepeatedEvenAfterUsingTheKey()
        {
            var session = new QuestSession(chapter);
            session.Navigate(chapter.FindView("room.shelf_view"));
            var reader = OpenStory(session);
            int notifications = 0;
            session.Changed += () => notifications++;
            Assert.True(reader.Take());
            Assert.False(reader.Take());
            Assert.AreEqual(1, notifications);
            Assert.False(session.HasFlag("HasReadBook"));
            Assert.True(session.HasFlag("book.small_key.taken"));
            CollectionAssert.AreEqual(new[] { "item.small_key" }, session.Inventory);

            var loaded = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            var after = OpenStory(loaded);
            Assert.False(after.CanTake);
            Assert.False(after.Take());
            after.Reveal();
            Assert.True(loaded.HasFlag("HasReadBook"));
            Assert.IsNull(after.Thought);
            Assert.True(after.InspectMargin());
            Assert.IsNotEmpty(after.Thought);
            Assert.True(loaded.GoBack());
            loaded.Navigate(chapter.FindView("room.desk_view"));
            Assert.AreEqual(InteractionKind.Rejected,
                loaded.Interact(Hotspot(loaded.CurrentView, "desk.tube"), "item.small_key").Kind);
            Assert.True(loaded.State.inventory.Remove("item.small_key"));
            loaded.Navigate(chapter.FindView("room.shelf_view"));
            Assert.False(OpenStory(loaded).Take());
            Assert.IsEmpty(loaded.Inventory);
        }

        [Test]
        public void MarginFirstDoesNotCollectKeyOrCompleteBook()
        {
            var session = new QuestSession(chapter);
            session.Navigate(chapter.FindView("room.shelf_view"));
            var reading = OpenStory(session);
            Assert.True(reading.InspectMargin());
            Assert.True(session.HasFlag("book.margin.inspected"));
            Assert.False(session.HasFlag("HasReadBook"));
            Assert.True(reading.CanTake);
            Assert.IsEmpty(session.Inventory);
            var loaded = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            var reopened = OpenStory(loaded);
            Assert.False(reopened.InspectMargin());
            reopened.Reveal();
            Assert.IsNull(reopened.Thought);
            Assert.True(reopened.Take());
            Assert.True(loaded.HasFlag("HasReadBook"));
        }

        [Test]
        public void PreviouslyReadBookStillHasNewMarginAndDoesNotDuplicateKey()
        {
            var session = new QuestSession(chapter);
            session.Navigate(chapter.FindView("room.shelf_view"));
            session.SetFlag("HasReadBook");
            session.SetFlag("book.small_key.taken");
            var reader = OpenStory(session);
            Assert.True(reader.Complete);
            Assert.True(reader.InspectMargin());
            Assert.False(reader.Take());
            Assert.False(OpenStory(session).InspectMargin());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DeskAndDrawerShareStateAcrossViewsAndSaves(bool noteFirst)
        {
            var session = new QuestSession(chapter);
            var desk = chapter.FindView("room.desk_view");
            var detail = chapter.FindView("room.nightstand_view");
            Assert.AreSame(detail, desk.detailView);
            Assert.AreEqual(new Vector2(.75f, .75f), desk.detailCenter);
            Assert.AreEqual(new Vector2(.5f, .5f), desk.detailSize);
            foreach (var placement in detail.hotspots)
            {
                var full = desk.hotspots.Single(p => p.hotspot.id == placement.hotspot.id);
                Assert.AreSame(placement.hotspot, full.hotspot);
                Assert.AreEqual(placement.polygon.Length, full.polygon.Length);
                for (int i = 0; i < full.polygon.Length; i++)
                    Assert.Less(Vector2.Distance(full.polygon[i], (placement.polygon[i] + Vector2.one) * .5f), .00001f);
            }
            session.Navigate(chapter.FindView("room.shelf_view"));
            Assert.True(OpenStory(session).Take());
            session.Navigate(desk);
            if (noteFirst) session.Interact(Hotspot(desk, "desk.note"));
            var lockArea = desk.hotspots.Single(p => p.hotspot.id == "drawer.lock");
            var handle = desk.hotspots.Single(p => p.hotspot.id == "room.nightstand");
            Assert.True(session.IsPlacementVisible(lockArea));
            Assert.False(session.IsPlacementVisible(handle));
            Assert.AreEqual(InteractionKind.Applied, session.Interact(lockArea.hotspot, "item.small_key").Kind);
            Assert.False(session.IsPlacementVisible(lockArea));
            Assert.True(session.IsPlacementVisible(handle));
            Assert.AreEqual(noteFirst, session.HasFlag(chapter.firstClueFlag));
            Assert.AreEqual(InteractionKind.Collected, session.Interact(Hotspot(desk, "drawer.sweater")).Kind);
            Assert.True(session.Navigate(session.Interact(handle.hotspot).Destination));
            Assert.AreSame(detail, session.CurrentView);
            Assert.AreEqual(InteractionKind.None, session.Interact(Hotspot(detail, "drawer.sweater")).Kind);
            Assert.AreEqual(InteractionKind.Read, session.Interact(Hotspot(detail, "drawer.letter")).Kind);
            var loaded = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            Assert.True(loaded.GoBack());
            Assert.AreSame(desk, loaded.CurrentView);
            Assert.False(loaded.IsPlacementVisible(lockArea));
            if (!noteFirst) Assert.AreEqual(InteractionKind.Collected, loaded.Interact(Hotspot(desk, "desk.note")).Kind);
            Assert.AreEqual(InteractionKind.Collected, loaded.Interact(Hotspot(desk, "drawer.diary")).Kind);
            Assert.True(loaded.HasItem("clue.note"));
            Assert.False(loaded.CanChooseSecretEnding);
            Assert.True(loaded.Navigate(detail));
            Assert.AreEqual(0, detail.hotspots.Count(loaded.IsPlacementVisible));
        }

        [TestCase("room.window_view", true)]
        [TestCase("room.door_view", false)]
        public void NightstandRequiresBookKeyAndBothPickups(string origin, bool letterFirst)
        {
            var session = new QuestSession(chapter);
            if (session.CurrentView.id != origin) session.Navigate(chapter.FindView(origin));
            var target = session.Interact(Hotspot(session.CurrentView, "room.nightstand"));
            Assert.AreEqual(InteractionKind.Navigate, target.Kind);
            var view = target.Destination;
            Assert.AreEqual("room.nightstand_view", view.id);
            Assert.AreEqual(.3f, view.openingSeconds);
            Assert.IsNotNull(view.openingClip);
            Assert.True(session.Navigate(view));
            var drawer = Hotspot(view, "drawer.lock");
            var sweater = Hotspot(view, "drawer.sweater");
            var letter = Hotspot(view, "drawer.letter");
            var diary = Hotspot(view, "drawer.diary");
            Assert.AreEqual("Заперто. Нужен ключ", session.Interact(drawer).Message);
            Assert.AreEqual(1, view.hotspots.Count(session.IsPlacementVisible));
            foreach (var hidden in new[] { sweater, letter, diary })
                Assert.AreEqual(InteractionKind.None, session.Interact(hidden).Kind);
            Assert.True(session.GoBack());
            Assert.AreEqual(origin, session.CurrentView.id);
            session.Navigate(chapter.FindView("room.desk_view"));
            session.Interact(Hotspot(session.CurrentView, "desk.note"));
            session.Navigate(chapter.FindView("room.shelf_view"));
            Assert.True(OpenStory(session).Take());
            session.Navigate(view);
            Assert.AreEqual(InteractionKind.Rejected, session.Interact(drawer, "clue.note").Kind);
            Assert.False(session.HasFlag("drawer.open"));
            Assert.AreEqual(InteractionKind.Applied, session.Interact(drawer, "item.small_key").Kind);
            Assert.False(session.HasItem("item.small_key"));
            Assert.True(session.HasItem("clue.note"));
            Assert.True(session.HasFlag("drawer.open"));
            Assert.AreEqual(2, view.hotspots.Count(session.IsPlacementVisible));
            Assert.AreEqual(InteractionKind.None, session.Interact(drawer).Kind);
            var first = session.Interact(letterFirst ? letter : sweater);
            Assert.IsNull(session.Resolve(diary));
            Assert.AreEqual(InteractionKind.None, session.Interact(diary).Kind);
            if (!letterFirst)
            {
                var wardrobe = chapter.FindView("room.wardrobe_view");
                Assert.True(session.Navigate(wardrobe));
                var hanger = wardrobe.hotspots.Single(p => p.hotspot.id == "wardrobe.hanger" && session.IsPlacementVisible(p));
                Assert.AreEqual(InteractionKind.Applied, session.Interact(hanger.hotspot, "item.sweater").Kind);
                Assert.True(session.GoBack());
                Assert.True(session.HasFlag("drawer.sweater.taken"));
                Assert.False(session.HasItem("item.sweater"));
            }
            session = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            Assert.AreEqual(1, view.hotspots.Count(session.IsPlacementVisible));
            var second = session.Interact(letterFirst ? sweater : letter);
            var envelope = letterFirst ? first : second;
            Assert.AreEqual("Чей это свитер? Не мой...", (letterFirst ? second : first).Message);
            Assert.AreEqual(InteractionKind.Read, envelope.Kind);
            Assert.True(session.HasItem("item.mother_letter"));
            var mother = new ReadingSession(session, envelope.Reading);
            Assert.True(mother.Text.Contains("P.S."));
            Assert.AreEqual("Мама... Я так давно ей не звонил...", mother.CloseReaction());
            var reread = session.OpenInventoryDocument("item.mother_letter");
            Assert.IsNull(reread.CloseReaction());
            reread.Reveal();
            Assert.True(session.HasFlag("letter.finished"));
            Assert.IsNull(session.OpenInventoryDocument("item.diary"));
            Assert.AreEqual(1, view.hotspots.Count(session.IsPlacementVisible));
            Assert.AreEqual(InteractionKind.None, session.Interact(letter).Kind);
            Assert.AreEqual(InteractionKind.None, session.Interact(sweater).Kind);
            var found = session.Interact(diary);
            Assert.AreEqual(InteractionKind.Collected, found.Kind);
            Assert.AreEqual("Что это? Дневник... но почерк Димы. Или мой?", found.Message);
            Assert.IsNull(found.Reading);
            Assert.AreEqual(0, view.hotspots.Count(session.IsPlacementVisible));
            Assert.AreEqual(InteractionKind.None, session.Interact(diary).Kind);
            Assert.False(session.CanChooseSecretEnding);
            session.Navigate(chapter.FindView("room.shelf_view"));
            Assert.False(OpenStory(session).Take());
            Assert.True(session.GoBack());
            var loaded = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(session.State)));
            Assert.False(loaded.CanChooseSecretEnding);
            Assert.AreEqual(0, view.hotspots.Count(loaded.IsPlacementVisible));
            var journal = loaded.OpenInventoryDocument("item.diary");
            Assert.NotNull(journal);
            Assert.True(loaded.CanChooseSecretEnding);
            Assert.False(loaded.HasFlag("diary.finished"));
            Assert.IsNull(journal.Thought);
            Assert.True(found.Item.handwritten);
            CollectionAssert.AreEqual(new[] { "14 сентября.", "3 октября.", "Вчера." }, journal.Document.pageTitles);
            journal.Tick(.031f);
            Assert.AreEqual(1, journal.Visible);
            journal.Turn(1);
            Assert.AreEqual(0, journal.Index);
            journal.Reveal();
            journal.Turn(1);
            journal.Reveal();
            Assert.IsNull(journal.Thought);
            journal.Turn(1);
            journal.Reveal();
            Assert.True(loaded.HasFlag("diary.finished"));
            StringAssert.Contains("я его придумал?", journal.Thought);
            var saved = new QuestSession(chapter, JsonUtility.FromJson<QuestState>(JsonUtility.ToJson(loaded.State)));
            Assert.True(saved.CanChooseSecretEnding);
            var again = saved.OpenInventoryDocument("item.diary");
            Assert.True(again.Complete);
            Assert.IsNull(again.Thought);
        }

        [Test]
        public void HandwritingFontCoversAllCluesAndMargin()
        {
            var font = Resources.Load<Font>("QuestHand");
            Assert.IsNotNull(font);
            var session = new QuestSession(chapter);
            session.Navigate(chapter.FindView("room.shelf_view"));
            var doc = OpenStory(session).Document;
            string samples = doc.marginNote;
            Assert.IsNotEmpty(samples);
            foreach (var id in new[] { "clue.note", "clue.handwriting_sample", "clue.handwriting_comparison" })
            {
                var item = chapter.FindItem(id);
                Assert.True(item.handwritten, id);
                samples += item.readableText;
            }
            Assert.False(chapter.FindItem("item.small_key").handwritten);
            foreach (var ch in samples.Distinct().Where(ch => !char.IsWhiteSpace(ch)))
                Assert.True(font.HasCharacter(ch), "Missing glyph " + ch);
        }

        [Test]
        public void LongerReadingCanTurnPagesAndHasNoMandatoryReward()
        {
            var session = new QuestSession(chapter);
            var doc = New<ReadingDefinition>();
            doc.pages = new[] { "Один", "Два" };
            doc.readFlag = "test.read";
            var reader = new ReadingSession(session, doc);
            Assert.False(reader.Take());
            reader.Turn(1);
            Assert.AreEqual(0, reader.Index);
            reader.Reveal();
            Assert.False(session.HasFlag(doc.readFlag));
            reader.Turn(1);
            Assert.AreEqual("Два", reader.Text);
            Assert.AreEqual(0, reader.Visible);
            reader.Reveal();
            Assert.True(session.HasFlag(doc.readFlag));
            reader.Turn(-1);
            Assert.True(reader.Complete);
            Assert.AreEqual("Один", reader.Text);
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
