using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace KnownIssues.Feedback.EditorTools
{
    /// <summary>
    /// Generates clean, deterministic 16-bit PCM WAV files for P4 audio cues so the entire audio
    /// pipeline (3D spatialization, mixer low-pass snapshot, pitch scaling, footsteps) works out of the box.
    /// </summary>
    internal static class P4WavGenerator
    {
        public const string ClipsFolder = "Assets/_Project/Feedback/Audio/Clips";
        const int SampleRate = 44100;

        public static void GenerateAll()
        {
            EnsureFolder(ClipsFolder);

            WriteClip("SFX_KnobSpark_Default.wav", 0.16f, t =>
                Envelope(t, 0.005f, 0.155f) * (0.45f * Sin(t, 920f - 420f * t) + 0.35f * Noise(t, 11) + 0.2f * Sin(t, 1840f)));

            WriteClip("SFX_KnobLight_Hum.wav", 0.22f, t =>
                Envelope(t, 0.01f, 0.21f) * (0.55f * Sin(t, 120f) + 0.25f * Sin(t, 240f) + 0.15f * Sin(t, 60f)));

            WriteClip("SFX_KnobBridge_Servo.wav", 0.28f, t =>
                Envelope(t, 0.01f, 0.27f) * (0.5f * Square(t, 180f + 160f * t) + 0.25f * Noise(t, 23)));

            WriteClip("SFX_KnobJump_Chirp.wav", 0.20f, t =>
                Envelope(t, 0.005f, 0.195f) * (0.65f * Sin(t, 360f + 980f * (t / 0.2f))));

            WriteClip("SFX_KnobFov_Whoosh.wav", 0.24f, t =>
                Envelope(t, 0.03f, 0.21f) * (0.45f * Noise(t, 37) + 0.35f * Sin(t, 440f - 200f * t)));

            WriteClip("SFX_KnobVent_Burst.wav", 0.25f, t =>
                Envelope(t, 0.015f, 0.235f) * (0.6f * Noise(t, 53) + 0.2f * Sin(t, 220f)));

            WriteClip("SFX_RealPause_Chime.wav", 0.55f, t =>
            {
                float env = Envelope(t, 0.01f, 0.54f);
                float tone1 = Sin(t, 523.25f) * (t < 0.22f ? 1f : 0.45f);
                float tone2 = t >= 0.11f ? Sin(t - 0.11f, 659.25f) * 0.65f : 0f;
                float tone3 = t >= 0.22f ? Sin(t - 0.22f, 783.99f) * 0.7f : 0f;
                return env * 0.45f * (tone1 + tone2 + tone3);
            });

            WriteClip("SFX_Menu_Open.wav", 0.09f, t =>
                Envelope(t, 0.004f, 0.086f) * 0.5f * Square(t, 540f + 220f * (t / 0.09f)));

            WriteClip("SFX_Menu_Close.wav", 0.09f, t =>
                Envelope(t, 0.004f, 0.086f) * 0.5f * Square(t, 640f - 260f * (t / 0.09f)));

            WriteClip("SFX_Player_Damage.wav", 0.24f, t =>
                Envelope(t, 0.004f, 0.236f) * (0.55f * Square(t, 140f - 90f * (t / 0.24f)) + 0.4f * Noise(t, 71)));

            WriteClip("SFX_Player_Respawn.wav", 0.35f, t =>
                Envelope(t, 0.01f, 0.34f) * (0.5f * Sin(t, 280f + 420f * (t / 0.35f)) + 0.25f * Sin(t, 560f)));

            WriteClip("SFX_Level_Complete.wav", 0.8f, t =>
            {
                float env = Envelope(t, 0.015f, 0.785f);
                float c = Sin(t, 523.25f) * 0.4f;
                float e = t > 0.12f ? Sin(t - 0.12f, 659.25f) * 0.4f : 0f;
                float g = t > 0.24f ? Sin(t - 0.24f, 783.99f) * 0.45f : 0f;
                float c2 = t > 0.36f ? Sin(t - 0.36f, 1046.5f) * 0.55f : 0f;
                return env * (c + e + g + c2);
            });

            // Seamless looping hum (integer cycles over 2.0s)
            WriteClip("Loop_Ambient_Hum.wav", 2.0f, t =>
                0.28f * Sin(t, 60f) + 0.16f * Sin(t, 120f) + 0.08f * Sin(t, 180f) + 0.03f * Noise(t, 89));

            WriteClip("Loop_Steam_Hiss.wav", 1.5f, t =>
                0.55f * Noise(t, 97) + 0.12f * Sin(t, 110f));

            // 2 footsteps per 1.0s loop
            WriteClip("Loop_Bot_Footsteps.wav", 1.0f, t =>
            {
                float phase = t % 0.5f;
                float stepEnv = phase < 0.09f ? Mathf.Sin(phase / 0.09f * Mathf.PI) : 0f;
                return stepEnv * (0.65f * Sin(phase, 110f - 40f * (phase / 0.09f)) + 0.35f * Noise(phase, 103));
            });

            WriteClip("SFX_Door_Open.wav", 0.42f, t =>
                Envelope(t, 0.02f, 0.40f) * (0.45f * Sin(t, 150f + 120f * (t / 0.42f)) + 0.25f * Noise(t, 131)));

            WriteClip("SFX_Door_Close.wav", 0.38f, t =>
                Envelope(t, 0.015f, 0.365f) * (0.45f * Sin(t, 220f - 130f * (t / 0.38f)) + 0.25f * Noise(t, 149)));

            WriteClip("Loop_Exit_Beacon.wav", 1.0f, t =>
                (0.55f + 0.45f * Sin(t, 2f)) * (0.4f * Sin(t, 440f) + 0.25f * Sin(t, 880f)));

            // Seamless 8.0s retro synth music loop (integer cycles per 2s chord bar)
            WriteClip("Loop_Background_Music.wav", 8.0f, t =>
            {
                int bar = Mathf.Clamp((int)(t / 2f), 0, 3);
                float root = bar switch
                {
                    0 => 130.81f, // C3
                    1 => 110.00f, // A2
                    2 => 87.31f,  // F2
                    _ => 98.00f   // G2
                };
                float barTime = t % 2f;
                float padEnv = Mathf.Sin(Mathf.Clamp01(barTime / 2f) * Mathf.PI);
                float pad = 0.22f * padEnv * (Sin(t, root) + 0.6f * Sin(t, root * 1.5f) + 0.4f * Sin(t, root * 2f));

                float step = t % 0.5f;
                float arpEnv = Mathf.Exp(-step * 7f) * Mathf.Clamp01(step * 40f);
                int noteIdx = ((int)(t / 0.5f)) % 4;
                float arpMult = noteIdx switch { 0 => 2f, 1 => 2.5f, 2 => 3f, _ => 4f };
                float arp = 0.14f * arpEnv * Sin(t, root * arpMult);

                return pad + arp;
            });
        }

        static void WriteClip(string fileName, float durationSeconds, Func<float, float> sampleFn)
        {
            string assetPath = $"{ClipsFolder}/{fileName}";
            string fullPath = Path.GetFullPath(assetPath);
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(durationSeconds * SampleRate));

            using var stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
            using var writer = new BinaryWriter(stream);

            int dataBytes = sampleCount * 2;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataBytes);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // Mono
            writer.Write(SampleRate);
            writer.Write(SampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataBytes);

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / SampleRate;
                float v = Mathf.Clamp(sampleFn(t), -0.95f, 0.95f);
                writer.Write((short)Mathf.RoundToInt(v * 32767f));
            }
        }

        static float Sin(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Square(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t) >= 0f ? 1f : -1f;

        static float Noise(float t, int seed)
        {
            uint x = (uint)(Mathf.RoundToInt(t * SampleRate) * 747796405 + seed * 2891336453u);
            x = ((x >> ((int)((x >> 28) + 4))) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x / (float)uint.MaxValue) * 2f - 1f;
        }

        static float Envelope(float t, float attack, float release)
        {
            if (t < attack)
            {
                return attack > 0f ? Mathf.Clamp01(t / attack) : 1f;
            }

            float rem = Mathf.Max(0f, release - (t - attack));
            return release > 0f ? Mathf.Clamp01(rem / release) : 0f;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
