using System.Text;
using TMPro;
using UnityEngine;

namespace Stellar.Mystery
{
    // Updates the original demo's Collected Clues list from the team's database.
    // The team's separate selected-item panel still needs its own selection logic.
    public sealed class MysteryInventoryView : MonoBehaviour
    {
        public TMP_Text itemList;

        private void LateUpdate()
        {
            if (itemList == null) return;
            if (!MysteryInventoryBridge.IsReady)
            {
                itemList.text = "Inventory unavailable: assign the Database's Items asset.";
                return;
            }

            var text = new StringBuilder();
            var ownedItems = Database.Instance.items.playerItems;
            if (ownedItems != null)
            {
                foreach (Item item in ownedItems)
                {
                    if (item == null) continue;
                    text.AppendLine(item.itemName);
                    text.AppendLine(item.itemDescription);
                    text.AppendLine();
                }
            }
            string value = text.Length == 0 ? "No clues collected yet." : text.ToString();
            if (itemList.text != value) itemList.text = value;
        }
    }
}
