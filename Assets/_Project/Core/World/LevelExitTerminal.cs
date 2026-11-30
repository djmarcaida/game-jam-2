using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// Interactable terminal at the true end of Room 5 that completes the level once.
    /// </summary>
    public sealed class LevelExitTerminal : MonoBehaviour, IInteractable
    {
        [SerializeField] string prompt = "Shut down build";
        [SerializeField] Transform promptAnchor;

        bool completed;

        public string Prompt => prompt;
        public Transform PromptAnchor => promptAnchor != null ? promptAnchor : transform;

        public void Interact()
        {
            if (completed)
            {
                return;
            }

            completed = true;
            GameEvents.RaiseLevelCompleted();
        }

        internal void Configure(string promptText, Transform anchor)
        {
            prompt = string.IsNullOrWhiteSpace(promptText) ? "Shut down build" : promptText;
            promptAnchor = anchor;
        }
    }
}
