using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Stellar.Mystery
{
    public sealed class MysteryDialogue : MonoBehaviour
    {
        [Tooltip("A CHILD panel. Keep the GameObject with this component active.")]
        public GameObject panel;
        public TMP_Text bodyText;
        public Inventory inventory;
        [Tooltip("Player movement, mouse look, and Chronolocket components. Do not include this component or the interactor.")]
        public Behaviour[] pauseWhileReading;
        public bool IsOpen { get; private set; }
        private string[] lines;
        private int lineIndex;
        private Action<bool> finished;
        private readonly List<Behaviour> paused = new List<Behaviour>();

        private void Awake() { if (panel != null) panel.SetActive(false); }

        public bool Show(string[] text, Action<bool> onFinished)
        {
            if (IsOpen || !isActiveAndEnabled) return false;
            if (panel == null || bodyText == null || panel == gameObject || transform.IsChildOf(panel.transform))
            {
                Debug.LogError("MysteryDialogue needs a text field and a separate child panel.", this);
                return false;
            }
            lines = text != null && text.Length > 0 ? text : new[] { "..." };
            lineIndex = 0;
            finished = onFinished;
            IsOpen = true;
            if (pauseWhileReading != null)
                foreach (Behaviour behaviour in pauseWhileReading) Pause(behaviour);
            Pause(inventory);
            panel.SetActive(true);
            bodyText.text = lines[0];
            return true;
        }

        private void Pause(Behaviour behaviour)
        {
            if (behaviour == null || behaviour == this || behaviour is MysteryInteractor || !behaviour.enabled) return;
            paused.Add(behaviour);
            behaviour.enabled = false;
        }

        public void Advance()
        {
            if (!IsOpen) return;
            if (++lineIndex < lines.Length) bodyText.text = lines[lineIndex];
            else Finish(true);
        }

        private void Finish(bool readToEnd)
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (panel != null) panel.SetActive(false);
            foreach (Behaviour behaviour in paused)
                if (behaviour != null) behaviour.enabled = true;
            paused.Clear();
            Action<bool> callback = finished;
            finished = null;
            callback?.Invoke(readToEnd);
        }

        private void OnDisable() { Finish(false); }
    }
}
