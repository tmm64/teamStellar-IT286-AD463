using UnityEngine;

namespace Stellar.Mystery
{
    // An asset describes an item independently of the scene object you pick up.
    [CreateAssetMenu(menuName = "Stellar/Mystery Item")]
    public sealed class MysteryItem : ScriptableObject
    {
        public string id = "brass-key";
        public string displayName = "Brass key";
        [TextArea(2, 6)] public string description;
    }
}
