using System;
using System.Collections.Generic;

namespace Distortion.Quest
{
    public enum InteractionKind { None, Inspect, Navigate, Collected, Applied, Rejected, Read, Board }

    public readonly struct InteractionResult
    {
        public readonly InteractionKind Kind;
        public readonly string Title;
        public readonly string Message;
        public readonly ItemDefinition Item;
        public readonly ViewDefinition Destination;
        public readonly ReadingDefinition Reading;

        public InteractionResult(InteractionKind kind, string title = "", string message = "",
            ItemDefinition item = null, ViewDefinition destination = null, ReadingDefinition reading = null)
        {
            Kind = kind; Title = title; Message = message; Item = item; Destination = destination; Reading = reading;
        }
    }

    public sealed class QuestSession
    {
        public QuestDefinition Definition { get; }
        public QuestState State { get; }
        public event Action Changed;
        public ViewDefinition CurrentView => Definition.FindView(State.viewId) ?? Definition.startView;
        public bool CanGoBack => State.backStack.Count > 0;
        public IReadOnlyList<string> Inventory => State.inventory;

        public QuestSession(QuestDefinition definition, QuestState loaded = null)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            State = loaded != null && loaded.version == 1 && loaded.chapterId == definition.chapterId
                ? loaded : new QuestState { chapterId = definition.chapterId, viewId = definition.startView.id };
            State.inventory ??= new List<string>();
            State.flags ??= new List<string>();
            State.objects ??= new List<ObjectState>();
            State.backStack ??= new List<string>();
            State.inventory.RemoveAll(id => definition.FindItem(id) == null);
            Deduplicate(State.inventory);
            State.flags.RemoveAll(string.IsNullOrWhiteSpace);
            Deduplicate(State.flags);
            State.objects.RemoveAll(s => s == null || string.IsNullOrEmpty(s.hotspotId) || string.IsNullOrEmpty(s.stateId));
            State.backStack.RemoveAll(id => definition.FindView(id) == null);
            if (definition.FindView(State.viewId) == null)
                State.viewId = definition.startView.id;
            if (!Enum.IsDefined(typeof(Perception), State.perception)) State.perception = Perception.Andrey;
        }

        private static void Deduplicate(List<string> ids)
        {
            var seen = new HashSet<string>();
            ids.RemoveAll(id => !seen.Add(id));
        }

        public bool HasItem(string id) => !string.IsNullOrEmpty(id) && State.inventory.Contains(id);
        public bool HasFlag(string id) => !string.IsNullOrEmpty(id) && State.flags.Contains(id);

        private void AddFlag(string id)
        {
            if (!string.IsNullOrEmpty(id) && !HasFlag(id)) State.flags.Add(id);
        }

        public void SetFlag(string id)
        {
            if (string.IsNullOrEmpty(id) || HasFlag(id)) return;
            AddFlag(id);
            Changed?.Invoke();
        }

        public void FinishIntro()
        {
            if (State.introSeen) return;
            State.introSeen = true;
            Changed?.Invoke();
        }

        public void TogglePerception()
        {
            if (!Definition.enablePerception) return;
            State.perception = State.perception == Perception.Andrey ? Perception.Dima : Perception.Andrey;
            Changed?.Invoke();
        }

        public bool Navigate(ViewDefinition destination)
        {
            if (destination == null || Definition.FindView(destination.id) == null || destination.id == State.viewId) return false;
            State.backStack.Add(State.viewId);
            State.viewId = destination.id;
            Changed?.Invoke();
            return true;
        }

        public bool GoBack()
        {
            if (!CanGoBack) return false;
            int last = State.backStack.Count - 1;
            State.viewId = State.backStack[last];
            State.backStack.RemoveAt(last);
            Changed?.Invoke();
            return true;
        }

        public HotspotState Resolve(HotspotDefinition hotspot)
        {
            if (hotspot == null) return null;
            foreach (var flag in hotspot.requiredFlags ?? Array.Empty<string>())
                if (!HasFlag(flag)) return null;
            var states = hotspot.states ?? Array.Empty<HotspotState>();
            var record = State.objects.Find(s => s.hotspotId == hotspot.id);
            if (record != null)
            {
                var explicitState = Array.Find(states, s => s != null && s.id == record.stateId);
                if (explicitState != null) return explicitState;
            }
            return Array.Find(states, s => s != null
                    && (!string.IsNullOrEmpty(s.enterWhenFlag) || s.enterForPerception)
                    && (string.IsNullOrEmpty(s.enterWhenFlag) || HasFlag(s.enterWhenFlag))
                    && (!s.enterForPerception || s.perception == State.perception))
                ?? Array.Find(states, s => s != null && s.id == hotspot.initialState);
        }

        public bool IsPlacementVisible(HotspotPlacement placement)
        {
            if (placement?.hotspot == null) return false;
            if (!string.IsNullOrEmpty(placement.requiredFlag) && !HasFlag(placement.requiredFlag)) return false;
            if (HasFlag(placement.forbiddenFlag)) return false;
            if (placement.restrictPerception && placement.perception != State.perception) return false;
            var state = Resolve(placement.hotspot);
            return state != null && state.action != HotspotAction.Hidden;
        }

        private bool ValidState(HotspotDefinition hotspot, string stateId) =>
            !string.IsNullOrEmpty(stateId) && Array.Exists(hotspot.states, s => s != null && s.id == stateId);

        private void Enter(HotspotDefinition hotspot, string stateId)
        {
            if (!ValidState(hotspot, stateId)) return;
            var record = State.objects.Find(s => s.hotspotId == hotspot.id);
            if (record == null) State.objects.Add(new ObjectState { hotspotId = hotspot.id, stateId = stateId });
            else record.stateId = stateId;
        }

        private bool AddItem(ItemDefinition item)
        {
            if (item == null || Definition.FindItem(item.id) == null || HasItem(item.id)) return false;
            State.inventory.Add(item.id);
            return true;
        }

        internal bool ClaimReadingItem(ReadingDefinition document)
        {
            if (string.IsNullOrWhiteSpace(document.claimedFlag) || HasFlag(document.claimedFlag)
                || !AddItem(document.hiddenItem)) return false;
            AddFlag(document.claimedFlag);
            Changed?.Invoke();
            return true;
        }

        // A pickup preview or automatic inventory selection must not unlock the ending.
        public ReadingSession OpenInventoryDocument(string id)
        {
            if (!HasItem(id)) return null;
            var item = Definition.FindItem(id);
            if (item == null || item.document == null) return null;
            var document = item.document;
            var reading = new ReadingSession(this, document);
            if (!string.IsNullOrEmpty(document.inventoryOpenFlag))
                SetFlag(document.inventoryOpenFlag);
            return reading;
        }

        public bool CanChooseSecretEnding => HasFlag("HasReadDiary");

        private ChalkDrawing drawing;
        public ChalkDrawing BoardNotes => drawing ??= new ChalkDrawing(State.boardSketch);

        public void PrepareSave()
        {
            if (drawing != null && drawing.Dirty) State.boardSketch = drawing.Encode();
        }

        public InteractionResult Interact(HotspotDefinition hotspot, string selectedItem = null)
        {
            var state = Resolve(hotspot);
            if (state == null || state.action == HotspotAction.Hidden) return default;

            if (state.action == HotspotAction.Board)
                return new InteractionResult(InteractionKind.Board, state.title);
            if (!string.IsNullOrEmpty(selectedItem))
            {
                if (!HasItem(selectedItem)) return new InteractionResult(InteractionKind.Rejected, state.title, "Этот предмет уже недоступен.");
                var transition = Array.Find(state.transitions ?? Array.Empty<ItemTransition>(),
                    t => t?.requiredItem != null && t.requiredItem.id == selectedItem);
                if (transition == null && state.action == HotspotAction.Navigate)
                    return new InteractionResult(InteractionKind.Navigate, state.title, destination: state.destination);
                if (transition == null || !ValidState(hotspot, transition.nextState))
                    return new InteractionResult(InteractionKind.Rejected, state.title, "Кажется, этот предмет здесь не поможет.");
                if (transition.consumeItem) State.inventory.Remove(selectedItem);
                AddItem(transition.reward);
                AddFlag(transition.setFlag);
                Enter(hotspot, transition.nextState);
                Changed?.Invoke();
                return new InteractionResult(InteractionKind.Applied, state.title, transition.feedback, transition.reward);
            }

            switch (state.action)
            {
                case HotspotAction.Read:
                    var doc = state.reading;
                    if (doc == null || doc.pages == null || doc.pages.Length == 0 ||
                        Array.Exists(doc.pages, string.IsNullOrWhiteSpace))
                        return new InteractionResult(InteractionKind.Rejected, state.title, "Не получается разобрать текст.");
                    return new InteractionResult(InteractionKind.Read, state.title, reading: doc);
                case HotspotAction.Navigate:
                    return new InteractionResult(InteractionKind.Navigate, state.title, destination: state.destination);
                case HotspotAction.Collect:
                    if (state.item == null || !ValidState(hotspot, state.nextState))
                        return new InteractionResult(InteractionKind.Rejected, state.title, "Не получается взять предмет.");
                    bool added = AddItem(state.item);
                    Enter(hotspot, state.nextState);
                    AddFlag(state.setFlag);
                    Changed?.Invoke();
                    if (added && state.readOnPickup && state.item.document != null)
                        return new InteractionResult(InteractionKind.Read, state.item.title, item: state.item,
                            reading: state.item.document);
                    return added ? new InteractionResult(InteractionKind.Collected, state.item.title, state.item.description, state.item)
                        : default;
                case HotspotAction.Inspect:
                    if (ValidState(hotspot, state.nextState) || (!string.IsNullOrEmpty(state.setFlag) && !HasFlag(state.setFlag)))
                    {
                        Enter(hotspot, state.nextState);
                        AddFlag(state.setFlag);
                        Changed?.Invoke();
                    }
                    return new InteractionResult(InteractionKind.Inspect, state.title, state.inspection);
                default:
                    return default;
            }
        }

        public InteractionResult Combine(string firstId, string secondId)
        {
            if (firstId == secondId || !HasItem(firstId) || !HasItem(secondId))
                return new InteractionResult(InteractionKind.Rejected, message: "Выберите два разных предмета.");
            foreach (var recipe in Definition.recipes ?? Array.Empty<ItemRecipe>())
            {
                if (recipe?.first == null || recipe.second == null || recipe.result == null) continue;
                bool match = (recipe.first.id == firstId && recipe.second.id == secondId)
                    || (recipe.first.id == secondId && recipe.second.id == firstId);
                if (!match) continue;
                if (HasItem(recipe.result.id))
                    return new InteractionResult(InteractionKind.Rejected, message: "Эти предметы уже были объединены.");
                if (!AddItem(recipe.result))
                    return new InteractionResult(InteractionKind.Rejected, message: "Не удалось объединить предметы.");
                if (recipe.consumeFirst) State.inventory.Remove(recipe.first.id);
                if (recipe.consumeSecond) State.inventory.Remove(recipe.second.id);
                AddFlag(recipe.setFlag);
                Changed?.Invoke();
                return new InteractionResult(InteractionKind.Applied, recipe.result.title, recipe.feedback, recipe.result);
            }
            return new InteractionResult(InteractionKind.Rejected, message: "Эти предметы не сочетаются.");
        }
    }
}
