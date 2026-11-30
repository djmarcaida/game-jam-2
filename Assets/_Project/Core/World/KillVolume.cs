using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>Respawns the player instantly. Put one under every gap and pit.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class KillVolume : MonoBehaviour
    {
        void Reset() => GetComponent<Collider>().isTrigger = true;

        void Awake() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (other.TryGetComponent(out PlayerIntegrity integrity))
            {
                integrity.Kill();
            }
        }
    }
}
