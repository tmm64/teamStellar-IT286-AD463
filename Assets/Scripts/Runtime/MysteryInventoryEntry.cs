using System.Collections.Generic;

namespace Stellar.Mystery
{
    // Kept in the original filename so you can replace it in place.
    // This is a helper, not a component: do not attach it to a GameObject.
    public static class MysteryInventoryBridge
    {
        public static bool IsReady =>
            Database.Instance != null && Database.Instance.items != null;

        public static bool Has(Item item)
        {
            if (item == null || !IsReady) return false;

            List<Item> ownedItems = Database.Instance.items.playerItems;
            if (ownedItems == null) return false;

            // Compare IDs so two assets with the same ID cannot be awarded twice.
            // Ignore empty slots in the list instead of calling GetComponent.
            foreach (Item ownedItem in ownedItems)
            {
                if (ownedItem != null && ownedItem.itemID == item.itemID)
                    return true;
            }
            return false;
        }

        public static bool TryAdd(Item item)
        {
            if (item == null || !IsReady) return false;
            if (Has(item)) return true;

            // Unity assets normally have a list, but handle an uninitialized one too.
            if (Database.Instance.items.playerItems == null)
                Database.Instance.items.playerItems = new List<Item>();

            Database.AddItem(item);
            return Has(item);
        }
    }
}
