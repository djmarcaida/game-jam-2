using UnityEngine;

namespace KnownIssues.UI.Room4
{
    /// <summary>A looping 3D hum, such as the exit's. Uses a generated hum until P4 assigns a clip.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class HumSource : MonoBehaviour
    {
        void Awake()
        {
            AudioSource source = GetComponent<AudioSource>();
            if (source.clip == null)
            {
                source.clip = ProceduralClips.Hum;
            }

            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = 30f;
            source.dopplerLevel = 0f;
            if (!source.isPlaying)
            {
                source.Play();
            }
        }
    }
}
