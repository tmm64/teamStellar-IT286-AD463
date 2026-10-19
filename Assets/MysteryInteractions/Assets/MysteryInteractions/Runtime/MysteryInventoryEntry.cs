using UnityEngine;

namespace Stellar.Mystery
{
    // Stored beside the team's Item component, underneath their persistent Inventory.
    public sealed class MysteryInventoryEntry : MonoBehaviour
    {
        public MysteryItem definition;
    }

    public static class MysteryInventoryBridge
    {
        public static bool Has(MysteryItem definition)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.id) || Inventory.Instance == null)
                return false;
            foreach (Item item in Inventory.Instance.items)
            {
                if (item == null) continue;
                var entry = item.GetComponent<MysteryInventoryEntry>();
                if (entry != null && entry.definition != null && entry.definition.id == definition.id)
                    return true;
            }
            return false;
        }

        public static bool TryAdd(MysteryItem definition)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.id) || Inventory.Instance == null)
                return false;
            if (Has(definition)) return true;

            // Never store the scene pickup itself: it would be lost on a scene change.
            var record = new GameObject("Collected: " + definition.displayName);
            record.SetActive(false);
            record.transform.SetParent(Inventory.Instance.transform, false);
            record.AddComponent<MysteryInventoryEntry>().definition = definition;
            Inventory.Instance.items.Add(record.AddComponent<Item>());
            return true;
        }
    }
}
