using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stellar.Mystery
{
    // Session-only progress survives scene changes; this is not a disk save system.
    public sealed class MysteryProgress : MonoBehaviour
    {
        private static MysteryProgress instance;
        private readonly HashSet<string> flags = new HashSet<string>();
        private readonly HashSet<string> completed = new HashSet<string>();
        public event Action Changed;

        public static MysteryProgress Current
        {
            get
            {
                if (instance == null)
                    instance = new GameObject("Mystery Progress").AddComponent<MysteryProgress>();
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public bool HasFlag(string flag) => !string.IsNullOrWhiteSpace(flag) && flags.Contains(flag);
        public bool IsComplete(string eventId) => completed.Contains(eventId);

        public bool HasAll(string[] required)
        {
            if (required == null) return true;
            foreach (string flag in required)
                if (!HasFlag(flag)) return false;
            return true;
        }

        // Can also be called by a puzzle script or a UnityEvent in the Inspector.
        public void SetFlag(string flag)
        {
            if (!string.IsNullOrWhiteSpace(flag) && flags.Add(flag)) Changed?.Invoke();
        }

        public void Complete(string eventId, string[] grantedFlags)
        {
            if (!string.IsNullOrWhiteSpace(eventId)) completed.Add(eventId);
            if (grantedFlags != null)
                foreach (string flag in grantedFlags)
                    if (!string.IsNullOrWhiteSpace(flag)) flags.Add(flag);
            Changed?.Invoke();
        }
    }
}
