using System.Text;
using TMPro;
using UnityEngine;

namespace Stellar.Mystery
{
    // The team's inventory has no change event yet; refresh only while this UI is visible.
    public sealed class MysteryInventoryView : MonoBehaviour
    {
        public TMP_Text itemList;
        private void LateUpdate()
        {
            if (itemList == null || Inventory.Instance == null) return;
            var text = new StringBuilder();
            foreach (Item item in Inventory.Instance.items)
            {
                if (item == null) continue;
                var entry = item.GetComponent<MysteryInventoryEntry>();
                if (entry == null || entry.definition == null) continue;
                text.AppendLine(entry.definition.displayName);
                text.AppendLine(entry.definition.description);
                text.AppendLine();
            }
            string value = text.Length == 0 ? "No clues collected yet." : text.ToString();
            if (itemList.text != value) itemList.text = value;
        }
    }
}
