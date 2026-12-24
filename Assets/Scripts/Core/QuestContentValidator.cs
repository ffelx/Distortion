using System;
using System.Collections.Generic;
using UnityEngine;

namespace Distortion.Quest
{
    public static class QuestContentValidator
    {
        public static List<string> Validate(QuestDefinition chapter)
        {
            var errors = new List<string>();
            if (chapter == null) { errors.Add("Chapter asset is missing."); return errors; }
            if (string.IsNullOrWhiteSpace(chapter.chapterId)) errors.Add("Chapter has no stable id.");
            var views = chapter.views ?? Array.Empty<ViewDefinition>();
            var items = chapter.items ?? Array.Empty<ItemDefinition>();
            if (chapter.startView == null || !Array.Exists(views, v => v == chapter.startView))
                errors.Add("Start view is not registered in the chapter.");
            if (chapter.hintDelay <= 0) errors.Add("Hint delay must be > 0.");
            if (chapter.spriteLitMaterial == null) errors.Add("Chapter has no Sprite-Lit material.");
            var viewIds = new HashSet<string>();
            var itemIds = new HashSet<string>();
            var hotspots = new Dictionary<string, HotspotDefinition>();
            bool KnownItem(ItemDefinition item) => item != null && Array.Exists(items, i => i == item);
            bool KnownView(ViewDefinition view) => view != null && Array.Exists(views, v => v == view);

            foreach (var item in items)
            {
                if (item == null) { errors.Add("Null item in chapter."); continue; }
                if (string.IsNullOrWhiteSpace(item.id) || !itemIds.Add(item.id))
                    errors.Add("Invalid/duplicate item id: " + item.name);
                var document = item.document;
                if (document != null && (document.pages == null || document.pages.Length == 0 ||
                    Array.Exists(document.pages, string.IsNullOrWhiteSpace) || document.pageTitles == null ||
                    document.pageTitles.Length != document.pages.Length || document.secondsPerCharacter <= 0 ||
                    string.IsNullOrWhiteSpace(document.readFlag) || document.readFlag == document.inventoryOpenFlag))
                    errors.Add("Invalid inventory document: " + item.id);
                if (string.IsNullOrWhiteSpace(item.title)) errors.Add("Item has no title: " + item.id);
            }

            foreach (var view in views)
            {
                if (view == null) { errors.Add("Null view in chapter."); continue; }
                if (string.IsNullOrWhiteSpace(view.id) || !viewIds.Add(view.id)) errors.Add("Invalid/duplicate view id: " + view.name);
                if (view.background == null) errors.Add("Missing background: " + view.id);
                if (view.detailView != null && (!KnownView(view.detailView) || view.detailView == view ||
                    view.detailSize.x <= 0 || view.detailSize.y <= 0 ||
                    view.detailCenter.x - view.detailSize.x * .5f < 0 || view.detailCenter.y - view.detailSize.y * .5f < 0 ||
                    view.detailCenter.x + view.detailSize.x * .5f > 1 || view.detailCenter.y + view.detailSize.y * .5f > 1))
                    errors.Add("Invalid detail placement: " + view.id);
                foreach (var variant in view.variants ?? Array.Empty<ArtworkVariant>())
                    if (variant?.artwork == null || (string.IsNullOrEmpty(variant.requiredFlag) && !variant.restrictPerception))
                        errors.Add("Invalid artwork variant: " + view.id);
                foreach (var link in view.links ?? Array.Empty<ViewLink>())
                    if (link == null || !KnownView(link.destination) || string.IsNullOrEmpty(link.label))
                        errors.Add("Invalid view link: " + view.id);

                foreach (var placement in view.hotspots ?? Array.Empty<HotspotPlacement>())
                {
                    if (placement?.hotspot == null) { errors.Add("Null hotspot in " + view.id); continue; }
                    var h = placement.hotspot;
                    if (string.IsNullOrWhiteSpace(h.id))
                    {
                        errors.Add("Hotspot has no id: " + h.name);
                        continue;
                    }
                    if (placement.polygon == null || placement.polygon.Length < 3)
                        errors.Add("Too few vertices: " + view.id + " / " + h.id);
                    else
                    {
                        float area = 0;
                        for (int i = 0; i < placement.polygon.Length; i++)
                        {
                            var a = placement.polygon[i];
                            var b = placement.polygon[(i + 1) % placement.polygon.Length];
                            if (!(a.x >= 0 && a.x <= 1 && a.y >= 0 && a.y <= 1))
                                errors.Add("Vertex outside 0..1: " + view.id + " / " + h.id);
                            area += a.x * b.y - a.y * b.x;
                        }
                        if (Mathf.Abs(area) < .00001f) errors.Add("Degenerate polygon: " + view.id + " / " + h.id);
                    }

                    if (hotspots.TryGetValue(h.id, out var previous))
                    {
                        if (previous != h) errors.Add("Duplicate hotspot id across different assets: " + h.id);
                        continue;
                    }
                    hotspots.Add(h.id, h);
                    var states = h.states ?? Array.Empty<HotspotState>();
                    var stateIds = new HashSet<string>();
                    foreach (var state in states)
                    {
                        if (state == null || string.IsNullOrWhiteSpace(state.id) || !stateIds.Add(state.id))
                            errors.Add("Invalid/duplicate state in " + h.id);
                    }
                    if (!stateIds.Contains(h.initialState)) errors.Add("Missing initial state: " + h.id);
                    foreach (var state in states)
                    {
                        if (state == null) continue;
                        string key = h.id + " / " + state.id;
                        if (state.action != HotspotAction.Hidden && (string.IsNullOrWhiteSpace(state.title) || string.IsNullOrWhiteSpace(state.hover)))
                            errors.Add("Missing title or tooltip: " + key);
                        if (state.action == HotspotAction.Inspect && string.IsNullOrWhiteSpace(state.inspection))
                            errors.Add("Missing inspection text: " + key);
                        if (state.action == HotspotAction.Navigate && !KnownView(state.destination))
                            errors.Add("Unknown navigation destination: " + key);
                        if (state.action == HotspotAction.Board &&
                            (chapter.boardArtwork == null || string.IsNullOrWhiteSpace(chapter.boardPrompt) ||
                             chapter.boardQuestions == null ||
                             chapter.boardQuestions.Length != 4 || Array.Exists(chapter.boardQuestions, string.IsNullOrWhiteSpace)))
                            errors.Add("Board needs artwork and four questions: " + key);
                        if (state.action == HotspotAction.Read)
                        {
                            var doc = state.reading;
                            if (doc == null || doc.spread == null || doc.pages == null || doc.pages.Length == 0 ||
                                Array.Exists(doc.pages, string.IsNullOrWhiteSpace) ||
                                string.IsNullOrWhiteSpace(doc.readFlag) || doc.secondsPerCharacter <= 0)
                                errors.Add("Invalid reading: " + key);
                            if (doc != null && !string.IsNullOrWhiteSpace(doc.marginNote) &&
                                (string.IsNullOrWhiteSpace(doc.marginFlag) || string.IsNullOrWhiteSpace(doc.firstThought) ||
                                 doc.marginFlag == doc.readFlag || doc.marginFlag == doc.claimedFlag))
                                errors.Add("Invalid margin note: " + key);
                            if (doc != null && (doc.hiddenItem != null || !string.IsNullOrEmpty(doc.claimedFlag)) &&
                                (!KnownItem(doc.hiddenItem) || doc.hiddenItem.artwork == null ||
                                string.IsNullOrWhiteSpace(doc.claimedFlag) || doc.claimedFlag == doc.readFlag))
                                errors.Add("Invalid reading reward: " + key);
                        }
                        if (state.readOnPickup && (state.item == null || state.item.document == null ||
                            !string.IsNullOrEmpty(state.item.document.inventoryOpenFlag)))
                            errors.Add("Invalid automatic reading: " + key);
                        if (state.action == HotspotAction.Collect && (!KnownItem(state.item) || !stateIds.Contains(state.nextState)))
                            errors.Add("Invalid collection transition: " + key);
                        if (!string.IsNullOrEmpty(state.nextState) && !stateIds.Contains(state.nextState))
                            errors.Add("Unknown next state: " + key);
                        var transitionItems = new HashSet<string>();
                        foreach (var transition in state.transitions ?? Array.Empty<ItemTransition>())
                        {
                            if (transition == null || !KnownItem(transition.requiredItem) ||
                                !stateIds.Contains(transition.nextState) || (transition.reward != null && !KnownItem(transition.reward)))
                                errors.Add("Invalid item transition: " + key);
                            else if (!transitionItems.Add(transition.requiredItem.id))
                                errors.Add("Ambiguous item transition: " + key);
                        }
                    }
                }
            }
            var pairs = new HashSet<string>();
            foreach (var recipe in chapter.recipes ?? Array.Empty<ItemRecipe>())
            {
                if (recipe == null || !KnownItem(recipe.first) || !KnownItem(recipe.second) || !KnownItem(recipe.result)
                    || recipe.first == recipe.second)
                    errors.Add("Invalid inventory recipe.");
                else
                {
                    string key = string.CompareOrdinal(recipe.first.id, recipe.second.id) < 0
                        ? recipe.first.id + "|" + recipe.second.id : recipe.second.id + "|" + recipe.first.id;
                    if (!pairs.Add(key)) errors.Add("Ambiguous inventory recipe: " + key);
                }
            }
            return errors;
        }
    }
}
