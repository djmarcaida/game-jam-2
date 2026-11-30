using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.Feedback
{
    /// <summary>
    /// Steam vent hazard/puzzle element. Driven 0..1 by <see cref="VentKnob"/>: scales particle emission,
    /// 3D hiss audio, and launches <see cref="PlayerMotor"/> upward once above the activation threshold.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class SteamVent : MonoBehaviour
    {
        [SerializeField] ParticleSystem steamParticles;
        [SerializeField] AudioSource hissSource;
        [SerializeField, Range(0f, 1f)] float activationThreshold = 0.45f;
        [SerializeField, Min(0f)] float minLiftSpeed = 4.5f;
        [SerializeField, Min(0f)] float maxLiftSpeed = 7.4f;
        [SerializeField, Min(0f)] float maxEmissionRate = 60f;
        [SerializeField, Min(0f)] float maxParticleSpeed = 5.5f;

        public float Strength { get; private set; }
        public bool IsLifting => Strength >= activationThreshold;

        void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        public void SetStrength(float value01, bool instant)
        {
            Strength = Mathf.Clamp01(value01);

            if (steamParticles != null)
            {
                ParticleSystem.EmissionModule emission = steamParticles.emission;
                emission.rateOverTime = Mathf.Lerp(4f, maxEmissionRate, Strength);

                ParticleSystem.MainModule main = steamParticles.main;
                main.startSpeed = Mathf.Lerp(0.8f, maxParticleSpeed, Strength);

                if (instant && !steamParticles.isPlaying)
                {
                    steamParticles.Play();
                }
            }

            if (hissSource != null)
            {
                hissSource.volume = Mathf.Lerp(0.05f, 0.9f, Strength);
                hissSource.pitch = Mathf.Lerp(0.7f, 1.35f, Strength);
                if (Strength > 0.02f && hissSource.clip != null)
                {
                    if (!hissSource.isPlaying)
                    {
                        hissSource.Play();
                    }
                }
                else if (hissSource.isPlaying)
                {
                    hissSource.Stop();
                }
            }
        }

        void OnTriggerStay(Collider other)
        {
            if (!IsLifting)
            {
                return;
            }

            if (other.TryGetComponent(out PlayerMotor motor))
            {
                float t = Mathf.InverseLerp(activationThreshold, 1f, Strength);
                motor.Launch(Mathf.Lerp(minLiftSpeed, maxLiftSpeed, t));
            }
        }

        internal void Configure(ParticleSystem particles, AudioSource hiss, float threshold = 0.45f,
            float minLift = 4.5f, float maxLift = 7.4f)
        {
            steamParticles = particles;
            hissSource = hiss;
            activationThreshold = Mathf.Clamp01(threshold);
            minLiftSpeed = Mathf.Max(0f, minLift);
            maxLiftSpeed = Mathf.Max(minLiftSpeed, maxLift);
        }
    }
}
