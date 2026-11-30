using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KnownIssues.Core.Tests
{
    public sealed class SettingBindingTests
    {
        const float Tolerance = 1e-5f;

        GameObject host;
        RecordingKnob knob;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("Knob");
            knob = host.AddComponent<RecordingKnob>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(host);

        [Test]
        public void Slider_SendsTheRawValueToTheKnob()
        {
            SettingBinding binding = SettingBinding.Slider("Brightness", knob, 0.5f);

            Assert.That(binding.ToKnobValue(0.3f), Is.EqualTo(0.3f).Within(Tolerance));
        }

        [Test]
        public void InvertedSlider_SendsTheReversedValue()
        {
            SettingBinding binding = SettingBinding.Slider("Difficulty", knob, 0.5f, invert: true);

            Assert.That(binding.ToKnobValue(0.3f), Is.EqualTo(0.7f).Within(Tolerance));
        }

        [Test]
        public void Slider_ClampsRawValuesOutsideZeroToOne()
        {
            SettingBinding binding = SettingBinding.Slider("Brightness", knob, 0.5f);

            Assert.That(binding.ToKnobValue(1.5f), Is.EqualTo(1f));
            Assert.That(binding.ToKnobValue(-2f), Is.EqualTo(0f));
        }

        [Test]
        public void Toggle_OnSendsOneAndOffSendsZero()
        {
            SettingBinding binding = SettingBinding.Toggle("Subtitles", knob, false);

            Assert.That(binding.ToKnobValue(1f), Is.EqualTo(1f));
            Assert.That(binding.ToKnobValue(0f), Is.EqualTo(0f));
        }

        [Test]
        public void InvertedToggle_OnSendsZero()
        {
            SettingBinding binding = SettingBinding.Toggle("Show Hints", knob, true, invert: true);

            Assert.That(binding.ToKnobValue(1f), Is.EqualTo(0f));
            Assert.That(binding.DefaultRaw, Is.EqualTo(1f));
        }

        [Test]
        public void Dropdown_SendsTheValueOfTheChosenOption()
        {
            SettingBinding binding = SettingBinding.Dropdown("Difficulty", knob,
                new[] { "Easy", "Normal", "Hard" }, new[] { 1f, 0.5f, 0f }, 1);

            Assert.That(binding.ToKnobValue(0f), Is.EqualTo(1f));
            Assert.That(binding.ToKnobValue(1f), Is.EqualTo(0.5f));
            Assert.That(binding.ToKnobValue(2f), Is.EqualTo(0f));
        }

        [Test]
        public void Dropdown_ClampsIndicesOutsideTheOptionRange()
        {
            SettingBinding binding = SettingBinding.Dropdown("Language", knob,
                new[] { "English (US)", "English (UK)", "Filipino" }, new[] { 0f, 0.5f, 1f }, 0);

            Assert.That(binding.ToKnobValue(7f), Is.EqualTo(1f));
            Assert.That(binding.ToKnobValue(-3f), Is.EqualTo(0f));
        }

        [Test]
        public void Dropdown_KeepsItsOwnCopyOfTheOptions()
        {
            string[] options = { "A", "B" };
            float[] values = { 0f, 1f };
            SettingBinding binding = SettingBinding.Dropdown("Copy", knob, options, values, 0);

            options[0] = "Changed";
            values[1] = 0.25f;

            Assert.That(binding.Options[0], Is.EqualTo("A"));
            Assert.That(binding.ToKnobValue(1f), Is.EqualTo(1f));
        }

        [Test]
        public void ApplyWithFeedback_ChangesTheKnobAndRaisesSettingAppliedOnce()
        {
            SettingBinding binding = SettingBinding.Slider("Brightness", knob, 0.5f);
            int raised = 0;
            SettingKnob raisedKnob = null;
            float raisedValue = -1f;
            Action<SettingKnob, float> handler = (k, v) =>
            {
                raised++;
                raisedKnob = k;
                raisedValue = v;
            };

            GameEvents.SettingApplied += handler;
            try
            {
                binding.Apply(0.8f, true);
            }
            finally
            {
                GameEvents.SettingApplied -= handler;
            }

            Assert.That(knob.Value, Is.EqualTo(0.8f).Within(Tolerance));
            Assert.That(knob.LastChangeWasInstant, Is.False);
            Assert.That(raised, Is.EqualTo(1));
            Assert.That(raisedKnob, Is.SameAs(knob));
            Assert.That(raisedValue, Is.EqualTo(0.8f).Within(Tolerance));
        }

        [Test]
        public void ApplyWithoutFeedback_ChangesTheKnobInstantlyAndSilently()
        {
            SettingBinding binding = SettingBinding.Toggle("Subtitles", knob, false);
            int raised = 0;
            Action<SettingKnob, float> handler = (k, v) => raised++;

            GameEvents.SettingApplied += handler;
            try
            {
                binding.Apply(1f, false);
            }
            finally
            {
                GameEvents.SettingApplied -= handler;
            }

            Assert.That(knob.Value, Is.EqualTo(1f));
            Assert.That(knob.LastChangeWasInstant, Is.True);
            Assert.That(raised, Is.EqualTo(0));
        }

        [Test]
        public void Factories_RejectInvalidArguments()
        {
            Assert.Throws<ArgumentNullException>(() => SettingBinding.Slider("No target", null, 0.5f));
            Assert.Throws<ArgumentException>(() => SettingBinding.Slider("  ", knob, 0.5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => SettingBinding.Slider("Too high", knob, 2f));
            Assert.Throws<ArgumentException>(() => SettingBinding.Dropdown("Mismatch", knob, new[] { "A", "B" }, new[] { 0f }, 0));
            Assert.Throws<ArgumentException>(() => SettingBinding.Dropdown("Empty", knob, new string[0], new float[0], 0));
            Assert.Throws<ArgumentException>(() => SettingBinding.Dropdown("Out of range", knob, new[] { "A" }, new[] { 1.5f }, 0));
            Assert.Throws<ArgumentException>(() => SettingBinding.Dropdown("Bad default", knob, new[] { "A", "B" }, new[] { 0f, 1f }, 2));
        }

        [Test]
        public void ValidBinding_HasNoProblems()
        {
            SettingBinding binding = SettingBinding.Dropdown("Language", knob, new[] { "A", "B" }, new[] { 0f, 1f }, 1);

            Assert.That(binding.FindProblems().ToList(), Is.Empty);
        }

        [Test]
        public void InspectorDefaultBinding_ReportsTheMissingKnob()
        {
            var binding = new SettingBinding();

            Assert.That(binding.FindProblems().ToList(), Does.Contain("no target knob"));
        }

        [Test]
        public void Knob_RejectsNonFiniteValues()
        {
            Assert.Throws<ArgumentException>(() => knob.Set(float.NaN));
            Assert.Throws<ArgumentException>(() => knob.SetQuietly(float.PositiveInfinity));
            Assert.That(knob.ChangeCount, Is.EqualTo(0));
        }
    }
}
