using UnityEngine;

namespace KnownIssues.UI
{
    /// <summary>
    /// Marks an object the interaction prompt may wrongly appear over in rooms with the
    /// WrongInteractPrompt convention break. Put it on props near real interactables.
    /// </summary>
    public sealed class PromptDecoy : MonoBehaviour
    {
        [SerializeField] Transform anchor;

        public Transform Anchor => anchor != null ? anchor : transform;
    }
}
