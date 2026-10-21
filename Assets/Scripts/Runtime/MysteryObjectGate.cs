using UnityEngine;

namespace Stellar.Mystery
{
    // Keep this controller active, OUTSIDE the object it turns on and off.
    public sealed class MysteryObjectGate : MonoBehaviour
    {
        public GameObject target;
        public string[] requiredFlags;
        [Tooltip("Optional: hide the target after this event completes (e.g. a collected key).")]
        public string hideWhenEventComplete;
        private MysteryProgress progress;

        private void OnEnable()
        {
            progress = MysteryProgress.Current;
            progress.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() { if (progress != null) progress.Changed -= Refresh; }

        private void Refresh()
        {
            if (target == null) return;
            if (target == gameObject || transform.IsChildOf(target.transform))
            {
                Debug.LogError("Place MysteryObjectGate outside its target hierarchy so it stays active.", this);
                return;
            }
            bool visible = progress.HasAll(requiredFlags) &&
                (string.IsNullOrWhiteSpace(hideWhenEventComplete) || !progress.IsComplete(hideWhenEventComplete));
            target.SetActive(visible);
        }
    }
}
