using System;
using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>Sets the intensity of a group of lights.</summary>
    public sealed class LightKnob : SettingKnob
    {
        [SerializeField] Light[] lights = Array.Empty<Light>();
        [SerializeField, Min(0f)] float intensityAtZero = 0.1f;
        [SerializeField, Min(0f)] float intensityAtOne = 6f;

        protected override void OnValueChanged(float value01, bool instant)
        {
            float intensity = Mathf.Lerp(intensityAtZero, intensityAtOne, value01);
            foreach (Light lightSource in lights)
            {
                if (lightSource != null)
                {
                    lightSource.intensity = intensity;
                }
            }
        }

        internal void Configure(Light[] newLights, float atZero, float atOne)
        {
            lights = (Light[])(newLights ?? throw new ArgumentNullException(nameof(newLights))).Clone();
            intensityAtZero = Mathf.Max(0f, atZero);
            intensityAtOne = Mathf.Max(0f, atOne);
        }
    }
}
