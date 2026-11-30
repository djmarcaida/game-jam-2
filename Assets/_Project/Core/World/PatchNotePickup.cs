using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// A pedestal that shows its room's patch note. The UI (P3) listens to
    /// <see cref="GameEvents.PatchNoteOpened"/>, shows the card and uses PauseService for a real pause.
    /// Must sit inside a room prefab.
    /// </summary>
    public sealed class PatchNotePickup : MonoBehaviour, IInteractable
    {
        [SerializeField] string prompt = "Read patch notes";
        [SerializeField] Transform promptAnchor;

        RoomController room;

        public string Prompt => prompt;
        public Transform PromptAnchor => promptAnchor != null ? promptAnchor : transform;

        public void Interact()
        {
            if (room == null)
            {
                return;
            }

            GameEvents.RaisePatchNoteOpened(room.PatchNote);
            if (room.PatchNote.UnlocksSettings)
            {
                GameEvents.RaiseSettingsUnlocked();
            }
        }

        void Awake()
        {
            room = GetComponentInParent<RoomController>();
            if (room == null)
            {
                Debug.LogError($"{name}: PatchNotePickup must be inside a room with a RoomController.", this);
            }
        }
    }
}
