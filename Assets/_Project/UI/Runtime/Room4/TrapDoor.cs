using System.Collections;
using KnownIssues.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace KnownIssues.UI.Room4
{
    /// <summary>
    /// A floor panel that swings down into a shaft when the player steps on it. Room 4 pairs it with a
    /// fake Game Over: the fall is safe, and the corridor below continues the level.
    /// The trigger sits on this object; the panel turns around <see cref="hinge"/>.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class TrapDoor : MonoBehaviour
    {
        [SerializeField] Transform hinge;
        [SerializeField] float openAngle = 95f;
        [SerializeField, Min(0f)] float dropDelay = 0.15f;
        [SerializeField, Min(0.05f)] float swingSeconds = 0.25f;
        [SerializeField, Min(0.5f)] float closeAfter = 3f;
        [SerializeField] AudioClip clunkClip;
        [SerializeField] AudioMixerGroup mixerGroup;

        Quaternion closedRotation;
        AudioSource source;
        Coroutine running;

        public void Configure(Transform hingeTransform, AudioMixerGroup group = null, AudioClip clip = null)
        {
            hinge = hingeTransform;
            mixerGroup = group;
            if (clip != null)
            {
                clunkClip = clip;
            }
        }

        void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            closedRotation = hinge != null ? hinge.localRotation : Quaternion.identity;
            source = gameObject.AddComponent<AudioSource>();
            source.outputAudioMixerGroup = mixerGroup;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.maxDistance = 25f;
        }

        void OnEnable() => GameEvents.PlayerRespawned += CloseNow;

        void OnDisable() => GameEvents.PlayerRespawned -= CloseNow;

        void OnTriggerEnter(Collider other)
        {
            if (running == null && hinge != null && other.GetComponent<PlayerMotor>() != null)
            {
                running = StartCoroutine(Drop());
            }
        }

        IEnumerator Drop()
        {
            yield return new WaitForSeconds(dropDelay);
            source.PlayOneShot(clunkClip != null ? clunkClip : ProceduralClips.Clunk);
            yield return Swing(closedRotation, closedRotation * Quaternion.Euler(openAngle, 0f, 0f));
            yield return new WaitForSeconds(closeAfter);
            yield return Swing(hinge.localRotation, closedRotation);
            running = null;
        }

        IEnumerator Swing(Quaternion from, Quaternion to)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / swingSeconds)
            {
                hinge.localRotation = Quaternion.Slerp(from, to, t * t);
                yield return null;
            }

            hinge.localRotation = to;
        }

        void CloseNow()
        {
            if (running != null)
            {
                StopCoroutine(running);
                running = null;
            }

            if (hinge != null)
            {
                hinge.localRotation = closedRotation;
            }
        }
    }
}
