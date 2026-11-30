using UnityEngine;

namespace KnownIssues.UI
{
    /// <summary>
    /// Stand-in sounds generated in code, so the honest audio tells work before P4's sound packs arrive.
    /// Every component that uses one also has a clip slot; an assigned clip always wins.
    /// </summary>
    public static class ProceduralClips
    {
        const int SampleRate = 44100;

        static AudioClip chime;
        static AudioClip footstep;
        static AudioClip hum;
        static AudioClip clunk;

        /// <summary>Two rising bell tones: the sound of a real system screen.</summary>
        public static AudioClip Chime => chime != null ? chime : chime = Build("Chime", 0.9f, (t, _) =>
        {
            float a = Bell(t, 880f, 0f) * 0.5f;
            float b = Bell(t, 1318.5f, 0.12f) * 0.5f;
            return a + b;
        });

        /// <summary>A short mechanical thump for bot footsteps.</summary>
        public static AudioClip Footstep => footstep != null ? footstep : footstep = Build("Footstep", 0.16f, (t, rng) =>
        {
            float env = Mathf.Exp(-t * 38f);
            float thump = Mathf.Sin(2f * Mathf.PI * 70f * t) * 0.8f;
            float click = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 120f) * 0.6f;
            return (thump * env + click) * 0.9f;
        });

        /// <summary>A loopable low hum for exits and machinery.</summary>
        public static AudioClip Hum => hum != null ? hum : hum = Build("Hum", 1f, (t, _) =>
        {
            // Whole-number frequencies over a 1 s clip loop without a click.
            return (Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.35f
                    + Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.15f
                    + Mathf.Sin(2f * Mathf.PI * 331f * t) * 0.06f)
                   * (0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 3f * t));
        });

        /// <summary>A heavy clunk for trap doors.</summary>
        public static AudioClip Clunk => clunk != null ? clunk : clunk = Build("Clunk", 0.4f, (t, rng) =>
        {
            float env = Mathf.Exp(-t * 14f);
            float body = Mathf.Sin(2f * Mathf.PI * 55f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 97f * t);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 40f);
            return (body * 0.5f + noise * 0.5f) * env;
        });

        static float Bell(float t, float freq, float delay)
        {
            float local = t - delay;
            if (local < 0f)
            {
                return 0f;
            }

            float env = Mathf.Exp(-local * 5f) * Mathf.Clamp01(local * 200f);
            return (Mathf.Sin(2f * Mathf.PI * freq * local) + 0.3f * Mathf.Sin(2f * Mathf.PI * freq * 2.01f * local)) * env;
        }

        static AudioClip Build(string name, float seconds, System.Func<float, System.Random, float> sample)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < count; i++)
            {
                data[i] = Mathf.Clamp(sample(i / (float)SampleRate, rng), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create($"P3_{name}", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            chime = null;
            footstep = null;
            hum = null;
            clunk = null;
        }
    }
}
