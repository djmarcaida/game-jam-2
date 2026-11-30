using UnityEngine;

namespace KnownIssues.Feedback
{
    /// <summary>
    /// Optional per-knob feedback overrides placed alongside a <see cref="Core.SettingKnob"/> so
    /// <see cref="FeedbackRouter"/> plays that target's specific clip and spark effect.
    /// </summary>
    public sealed class KnobFeedback : MonoBehaviour
    {
        [SerializeField] AudioClip clip;
        [SerializeField] ParticleSystem burstPrefab;
        [SerializeField] Vector2 pitchRange = new Vector2(0.85f, 1.3f);
        [SerializeField, Range(0f, 1f)] float volume = 0.85f;
        [SerializeField, Min(1)] int burstCount = 18;
        [SerializeField] bool force2D;

        public AudioClip Clip => clip;
        public ParticleSystem BurstPrefab => burstPrefab;
        public Vector2 PitchRange => pitchRange;
        public float Volume => volume;
        public int BurstCount => burstCount;
        public bool Force2D => force2D;

        internal void Configure(AudioClip newClip, ParticleSystem newBurst, Vector2 newPitchRange,
            float newVolume, int newBurstCount, bool newForce2D)
        {
            clip = newClip;
            burstPrefab = newBurst;
            pitchRange = newPitchRange;
            volume = Mathf.Clamp01(newVolume);
            burstCount = Mathf.Max(1, newBurstCount);
            force2D = newForce2D;
        }
    }
}
