using System.Collections.Generic;
using KnownIssues.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace KnownIssues.Feedback
{
    /// <summary>
    /// Listens to <see cref="GameEvents"/> and routes 3D audio and spark particle tells to the true
    /// target position of each changed <see cref="SettingKnob"/>.
    /// Uses pooled <see cref="AudioSource"/>s routed to mixer groups so real pauses muffle world sounds.
    /// </summary>
    public sealed class FeedbackRouter : MonoBehaviour
    {
        [Header("Mixer Routing")]
        [SerializeField] AudioMixerGroup worldGroup;
        [SerializeField] AudioMixerGroup sfxGroup;

        [Header("Default Assets")]
        [SerializeField] AudioClip defaultKnobClip;
        [SerializeField] AudioClip damageClip;
        [SerializeField] AudioClip respawnClip;
        [SerializeField] ParticleSystem defaultSparkPrefab;

        [Header("Pooling & Throttling")]
        [SerializeField, Min(0f)] float perKnobCooldown = 0.12f;
        [SerializeField, Min(1)] int audioPoolSize = 10;
        [SerializeField, Min(1)] int sparkPoolSize = 8;

        readonly Dictionary<SettingKnob, float> lastPlayedAt = new Dictionary<SettingKnob, float>();
        readonly Dictionary<ParticleSystem, ParticleSystem> customSparkCache = new Dictionary<ParticleSystem, ParticleSystem>();
        readonly List<AudioSource> audioPool = new List<AudioSource>();
        readonly List<ParticleSystem> sparkPool = new List<ParticleSystem>();

        int audioCursor;
        int sparkCursor;
        bool poolsBuilt;

        public int TotalKnobFeedbackCount { get; private set; }
        public SettingKnob LastFeedbackKnob { get; private set; }
        public Vector3 LastFeedbackPosition { get; private set; }

        void Awake()
        {
            EnsurePools();
        }

        void OnEnable()
        {
            GameEvents.SettingApplied += OnSettingApplied;
            GameEvents.PlayerDamaged += OnPlayerDamaged;
            GameEvents.PlayerRespawned += OnPlayerRespawned;
        }

        void OnDisable()
        {
            GameEvents.SettingApplied -= OnSettingApplied;
            GameEvents.PlayerDamaged -= OnPlayerDamaged;
            GameEvents.PlayerRespawned -= OnPlayerRespawned;
            lastPlayedAt.Clear();
        }

        void OnSettingApplied(SettingKnob knob, float value01)
        {
            if (knob == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (lastPlayedAt.TryGetValue(knob, out float previous) && now < previous + perKnobCooldown)
            {
                return;
            }

            lastPlayedAt[knob] = now;
            EnsurePools();

            KnobFeedback overrideFeedback = knob.GetComponent<KnobFeedback>();
            Vector3 position = ResolveFeedbackPosition(knob);
            AudioClip clip = overrideFeedback != null && overrideFeedback.Clip != null
                ? overrideFeedback.Clip
                : defaultKnobClip;

            Vector2 pitchRange = overrideFeedback != null ? overrideFeedback.PitchRange : new Vector2(0.85f, 1.3f);
            float pitch = Mathf.Lerp(pitchRange.x, pitchRange.y, Mathf.Clamp01(value01));
            float volume = overrideFeedback != null ? overrideFeedback.Volume : 0.85f;
            float spatialBlend = knob.AffectsPlayer || (overrideFeedback != null && overrideFeedback.Force2D) ? 0.25f : 1f;

            PlayPooledAudio(clip, worldGroup, position, volume, pitch, spatialBlend);

            int burstCount = overrideFeedback != null ? overrideFeedback.BurstCount : 18;
            ParticleSystem customPrefab = overrideFeedback != null ? overrideFeedback.BurstPrefab : null;
            EmitSparks(customPrefab, position, burstCount);

            TotalKnobFeedbackCount++;
            LastFeedbackKnob = knob;
            LastFeedbackPosition = position;
        }

        void OnPlayerDamaged(float amount, Vector3 sourcePosition)
        {
            EnsurePools();
            PlayPooledAudio(damageClip, sfxGroup != null ? sfxGroup : worldGroup, sourcePosition, 0.9f, 1f, 0.7f);
        }

        void OnPlayerRespawned()
        {
            EnsurePools();
            Vector3 pos = PlayerMotor.Active != null ? PlayerMotor.Active.transform.position : transform.position;
            PlayPooledAudio(respawnClip, sfxGroup != null ? sfxGroup : worldGroup, pos, 0.85f, 1f, 0.25f);
        }

        static Vector3 ResolveFeedbackPosition(SettingKnob knob)
        {
            if (knob.AffectsPlayer && PlayerMotor.Active != null && PlayerMotor.Active.Camera != null)
            {
                Transform cam = PlayerMotor.Active.Camera.transform;
                return cam.position + cam.forward * 1.1f - Vector3.up * 0.35f;
            }

            return knob.FeedbackPoint != null ? knob.FeedbackPoint.position : knob.transform.position;
        }

        void PlayPooledAudio(AudioClip clip, AudioMixerGroup group, Vector3 position, float volume, float pitch, float spatialBlend)
        {
            if (clip == null || audioPool.Count == 0)
            {
                return;
            }

            AudioSource source = audioPool[audioCursor];
            audioCursor = (audioCursor + 1) % audioPool.Count;

            source.transform.position = position;
            source.outputAudioMixerGroup = group;
            source.spatialBlend = spatialBlend;
            source.pitch = pitch;
            source.volume = volume;
            source.clip = clip;
            source.Play();
        }

        void EmitSparks(ParticleSystem customPrefab, Vector3 position, int burstCount)
        {
            ParticleSystem target = null;
            if (customPrefab != null)
            {
                if (!customSparkCache.TryGetValue(customPrefab, out target) || target == null)
                {
                    target = Instantiate(customPrefab, transform);
                    target.name = $"Pooled_{customPrefab.name}";
                    customSparkCache[customPrefab] = target;
                }
            }
            else if (sparkPool.Count > 0)
            {
                target = sparkPool[sparkCursor];
                sparkCursor = (sparkCursor + 1) % sparkPool.Count;
            }

            if (target == null)
            {
                return;
            }

            target.transform.position = position;
            target.Emit(burstCount);
        }

        void EnsurePools()
        {
            if (poolsBuilt)
            {
                return;
            }

            poolsBuilt = true;
            for (int i = 0; i < audioPoolSize; i++)
            {
                var go = new GameObject($"PooledAudio_{i}");
                go.transform.SetParent(transform, false);
                AudioSource source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 2f;
                source.maxDistance = 24f;
                source.dopplerLevel = 0f;
                audioPool.Add(source);
            }

            if (defaultSparkPrefab != null)
            {
                for (int i = 0; i < sparkPoolSize; i++)
                {
                    ParticleSystem ps = Instantiate(defaultSparkPrefab, transform);
                    ps.name = $"PooledSpark_{i}";
                    sparkPool.Add(ps);
                }
            }
        }

        internal void Configure(AudioMixerGroup world, AudioMixerGroup sfx, AudioClip knobClip,
            AudioClip dmgClip, AudioClip rspClip, ParticleSystem sparkPrefab, float cooldown = 0.12f)
        {
            worldGroup = world;
            sfxGroup = sfx;
            defaultKnobClip = knobClip;
            damageClip = dmgClip;
            respawnClip = rspClip;
            defaultSparkPrefab = sparkPrefab;
            perKnobCooldown = Mathf.Max(0f, cooldown);
        }
    }
}
