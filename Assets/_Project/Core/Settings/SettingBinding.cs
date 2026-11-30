using System;
using System.Collections.Generic;
using UnityEngine;

namespace KnownIssues.Core
{
    /// <summary>
    /// One row in a room's Settings menu: the label the player sees (which may lie), the control it uses,
    /// and the knob it really drives.
    ///
    /// The menu works in "raw" values: a slider sends 0..1, a toggle sends 0 or 1, a dropdown sends the
    /// option index. <see cref="ToKnobValue"/> turns a raw value into the 0..1 value the knob receives.
    /// </summary>
    [Serializable]
    public sealed class SettingBinding
    {
        [Tooltip("What the menu shows. This is where the lie goes.")]
        [SerializeField] string label = "Brightness";

        [SerializeField] SettingControl control = SettingControl.Slider;

        [Tooltip("Slider: sends 1 - value. Toggle: On sends 0 and Off sends 1.")]
        [SerializeField] bool invertValue;

        [Tooltip("Dropdown only: the text of each option, top to bottom.")]
        [SerializeField] string[] options = Array.Empty<string>();

        [Tooltip("Dropdown only: the knob value (0 to 1) each option really sends. Same length as Options.")]
        [SerializeField] float[] optionValues = Array.Empty<float>();

        [Tooltip("Starting raw value. Slider 0 to 1, Toggle 0 or 1, Dropdown the option index.")]
        [SerializeField] float defaultRaw = 0.5f;

        [Tooltip("The knob this setting really drives.")]
        [SerializeField] SettingKnob target;

        [Tooltip("Design note only: does the label tell the truth? Never shown in game.")]
        [SerializeField] bool honest;

        /// <summary>Unity's serializer needs a parameterless constructor. Code should use the factory methods.</summary>
        public SettingBinding()
        {
        }

        SettingBinding(string label, SettingControl control, SettingKnob target, float defaultRaw, bool invertValue,
            string[] options, float[] optionValues, bool honest)
        {
            this.label = label;
            this.control = control;
            this.target = target;
            this.defaultRaw = defaultRaw;
            this.invertValue = invertValue;
            this.options = options;
            this.optionValues = optionValues;
            this.honest = honest;
        }

        public string Label => label;
        public SettingControl Control => control;
        public SettingKnob Target => target;
        public float DefaultRaw => defaultRaw;
        public bool IsHonest => honest;

        /// <summary>Dropdown option texts. Empty for sliders and toggles.</summary>
        public IReadOnlyList<string> Options => Array.AsReadOnly(options ?? Array.Empty<string>());

        public static SettingBinding Slider(string label, SettingKnob target, float defaultValue, bool invert = false, bool honest = false)
        {
            RequireLabelAndTarget(label, target);
            if (defaultValue < 0f || defaultValue > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(defaultValue), defaultValue, "Slider default must be between 0 and 1.");
            }

            return new SettingBinding(label, SettingControl.Slider, target, defaultValue, invert,
                Array.Empty<string>(), Array.Empty<float>(), honest);
        }

        public static SettingBinding Toggle(string label, SettingKnob target, bool defaultOn, bool invert = false, bool honest = false)
        {
            RequireLabelAndTarget(label, target);
            return new SettingBinding(label, SettingControl.Toggle, target, defaultOn ? 1f : 0f, invert,
                Array.Empty<string>(), Array.Empty<float>(), honest);
        }

        public static SettingBinding Dropdown(string label, SettingKnob target, IReadOnlyList<string> options,
            IReadOnlyList<float> optionValues, int defaultIndex, bool honest = false)
        {
            RequireLabelAndTarget(label, target);
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            if (optionValues == null)
            {
                throw new ArgumentNullException(nameof(optionValues));
            }

            // Copy before validating so the caller cannot change the data between the check and the use.
            string[] optionCopy = new string[options.Count];
            float[] valueCopy = new float[optionValues.Count];
            for (int i = 0; i < optionCopy.Length; i++)
            {
                optionCopy[i] = options[i];
            }

            for (int i = 0; i < valueCopy.Length; i++)
            {
                valueCopy[i] = optionValues[i];
            }

            string problem = FindDropdownProblem(optionCopy, valueCopy, defaultIndex);
            if (problem.Length > 0)
            {
                throw new ArgumentException($"Dropdown '{label}': {problem}");
            }

            return new SettingBinding(label, SettingControl.Dropdown, target, defaultIndex, false, optionCopy, valueCopy, honest);
        }

        /// <summary>Turns a raw menu value into the 0..1 value the knob receives.</summary>
        public float ToKnobValue(float raw)
        {
            if (float.IsNaN(raw) || float.IsInfinity(raw))
            {
                throw new ArgumentException($"Setting '{label}' got a non-finite value {raw}.", nameof(raw));
            }

            switch (control)
            {
                case SettingControl.Slider:
                {
                    float value = Mathf.Clamp01(raw);
                    return invertValue ? 1f - value : value;
                }
                case SettingControl.Toggle:
                {
                    float value = raw >= 0.5f ? 1f : 0f;
                    return invertValue ? 1f - value : value;
                }
                case SettingControl.Dropdown:
                {
                    if (optionValues == null || optionValues.Length == 0)
                    {
                        throw new InvalidOperationException($"Dropdown '{label}' has no option values.");
                    }

                    int index = Mathf.Clamp(Mathf.RoundToInt(raw), 0, optionValues.Length - 1);
                    return Mathf.Clamp01(optionValues[index]);
                }
                default:
                    throw new InvalidOperationException($"Setting '{label}' has an unknown control {control}.");
            }
        }

        /// <summary>Sends a raw menu value to the knob, with or without feedback.</summary>
        public void Apply(float raw, bool withFeedback)
        {
            if (target == null)
            {
                throw new InvalidOperationException($"Setting '{label}' has no target knob.");
            }

            float value = ToKnobValue(raw);
            if (withFeedback)
            {
                target.Set(value);
            }
            else
            {
                target.SetQuietly(value);
            }
        }

        /// <summary>Configuration mistakes in an inspector-authored binding. Empty when the binding is valid.</summary>
        public IEnumerable<string> FindProblems()
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                yield return "label is empty";
            }

            if (target == null)
            {
                yield return "no target knob";
            }

            switch (control)
            {
                case SettingControl.Slider when defaultRaw < 0f || defaultRaw > 1f:
                    yield return $"slider default {defaultRaw} is outside 0..1";
                    break;
                case SettingControl.Dropdown:
                {
                    string problem = FindDropdownProblem(options, optionValues, Mathf.RoundToInt(defaultRaw));
                    if (problem.Length > 0)
                    {
                        yield return problem;
                    }

                    break;
                }
            }
        }

        static void RequireLabelAndTarget(string label, SettingKnob target)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                throw new ArgumentException("Setting label must not be empty.", nameof(label));
            }

            if (target == null)
            {
                throw new ArgumentNullException(nameof(target), $"Setting '{label}' needs a target knob.");
            }
        }

        static string FindDropdownProblem(string[] options, float[] optionValues, int defaultIndex)
        {
            int optionCount = options?.Length ?? 0;
            int valueCount = optionValues?.Length ?? 0;
            if (optionCount == 0)
            {
                return "needs at least one option";
            }

            if (optionCount != valueCount)
            {
                return $"has {optionCount} options but {valueCount} option values";
            }

            for (int i = 0; i < valueCount; i++)
            {
                if (optionValues[i] < 0f || optionValues[i] > 1f)
                {
                    return $"option value {optionValues[i]} at index {i} is outside 0..1";
                }
            }

            if (defaultIndex < 0 || defaultIndex >= optionCount)
            {
                return $"default index {defaultIndex} is outside 0..{optionCount - 1}";
            }

            return "";
        }
    }
}
