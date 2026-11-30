using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.UI.Room4
{
    /// <summary>
    /// A "Report a bug" kiosk. Every report is closed as working as intended. In Room 4 it also gives
    /// the wrong interaction prompt somewhere to land.
    /// </summary>
    public sealed class BugReportKiosk : MonoBehaviour, IInteractable
    {
        static readonly string[] Replies =
        {
            "Bug report #4471 closed: working as intended.",
            "Bug report #4472 closed: cannot reproduce.",
            "Bug report #4473 closed: duplicate of #4471.",
            "Bug report #4474 closed: feature, not a bug."
        };

        [SerializeField] Transform promptAnchor;

        int next;

        public string Prompt => "Report a bug";
        public Transform PromptAnchor => promptAnchor != null ? promptAnchor : transform;

        public void Configure(Transform anchor) => promptAnchor = anchor;

        public void Interact()
        {
            Toasts.Show(Replies[next]);
            next = (next + 1) % Replies.Length;
        }
    }
}
