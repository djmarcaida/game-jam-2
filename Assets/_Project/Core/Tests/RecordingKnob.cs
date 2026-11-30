namespace KnownIssues.Core.Tests
{
    /// <summary>A real knob that remembers how it was last changed.</summary>
    internal sealed class RecordingKnob : SettingKnob
    {
        public int ChangeCount { get; private set; }
        public bool LastChangeWasInstant { get; private set; }

        protected override void OnValueChanged(float value01, bool instant)
        {
            ChangeCount++;
            LastChangeWasInstant = instant;
        }
    }
}
