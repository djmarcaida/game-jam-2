using KnownIssues.Core;
using UnityEngine;
using UnityEngine.Events;

namespace KnownIssues.UI
{
    /// <summary>
    /// Trigger volume that raises a fake screen when the player walks in, and fires
    /// <see cref="onTriggered"/> so the room can react (wake a bot, drop a floor panel).
    /// Re-arms when the player respawns, so a beat can be replayed.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class FakeScreenTrigger : MonoBehaviour
    {
        [SerializeField] FakeScreenType screen = FakeScreenType.Pause;
        [SerializeField] bool once = true;
        [SerializeField] bool rearmOnRespawn = true;
        [SerializeField] UnityEvent onTriggered = new UnityEvent();

        bool fired;

        public UnityEvent OnTriggered => onTriggered;

        public void Configure(FakeScreenType type, bool onlyOnce, bool rearm)
        {
            screen = type;
            once = onlyOnce;
            rearmOnRespawn = rearm;
        }

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void Awake() => GetComponent<Collider>().isTrigger = true;

        void OnEnable() => GameEvents.PlayerRespawned += OnRespawned;

        void OnDisable() => GameEvents.PlayerRespawned -= OnRespawned;

        void OnRespawned()
        {
            if (rearmOnRespawn)
            {
                fired = false;
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if ((once && fired) || other.GetComponent<PlayerMotor>() == null)
            {
                return;
            }

            fired = true;
            GameEvents.RaiseFakeScreenRequested(screen);
            onTriggered.Invoke();
        }
    }
}
