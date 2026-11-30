using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.UI
{
    /// <summary>Shows a toast when the player walks into this trigger.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class ToastTrigger : MonoBehaviour
    {
        [SerializeField, TextArea] string message = "Everything is working as intended.";
        [SerializeField] bool once = true;

        bool fired;

        public void Configure(string text, bool onlyOnce)
        {
            message = text;
            once = onlyOnce;
        }

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void Awake() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if ((once && fired) || other.GetComponent<PlayerMotor>() == null)
            {
                return;
            }

            fired = true;
            Toasts.Show(message);
        }
    }
}
