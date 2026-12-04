using System;

namespace Distortion.Quest
{
    public enum InventoryTab { Items, Compare }

    public sealed class InventoryWorkspace
    {
        public InventoryTab Tab { get; private set; }
        public string Inspected { get; private set; }
        public string First { get; private set; }
        public string Second { get; private set; }
        public int ActiveSlot { get; private set; }
        public bool CanCompare => First != null && Second != null && First != Second;

        public void Reset(string item = null)
        {
            Tab = InventoryTab.Items;
            Inspected = item;
            First = Second = null;
            ActiveSlot = 0;
        }

        public void Switch(InventoryTab tab) => Tab = tab;

        public void Choose(string item)
        {
            if (string.IsNullOrEmpty(item)) return;
            if (Tab == InventoryTab.Items)
            {
                Inspected = item;
                return;
            }
            if (item == First) Focus(Second == null ? 1 : 0);
            else if (item == Second) Focus(First == null ? 0 : 1);
            else Place(item, ActiveSlot);
        }

        public void Focus(int slot)
        {
            if (slot == 0 || slot == 1) ActiveSlot = slot;
        }

        public string At(int slot) => slot == 0 ? First : slot == 1 ? Second : null;

        public void Clear(int slot)
        {
            if (slot == 0) First = null;
            else if (slot == 1) Second = null;
            else return;
            ActiveSlot = slot;
        }

        public void Place(string item, int slot)
        {
            if (string.IsNullOrEmpty(item) || (slot != 0 && slot != 1)) return;
            Tab = InventoryTab.Compare;
            if (slot == 0)
            {
                if (Second == item) Second = First;
                First = item;
            }
            else
            {
                if (First == item) First = Second;
                Second = item;
            }
            ActiveSlot = First == null ? 0 : Second == null ? 1 : slot;
        }

        public void StagePair(string first, string second)
        {
            if (string.IsNullOrEmpty(first) || string.IsNullOrEmpty(second) || first == second) return;
            First = first;
            Second = second;
            Tab = InventoryTab.Compare;
            ActiveSlot = 1;
        }

        public void Reconcile(Func<string, bool> hasItem)
        {
            if (Inspected != null && !hasItem(Inspected)) Inspected = null;
            if (First != null && !hasItem(First)) Clear(0);
            if (Second != null && !hasItem(Second)) Clear(1);
        }
    }
}
