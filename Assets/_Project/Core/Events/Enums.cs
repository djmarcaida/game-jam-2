using System;

namespace KnownIssues.Core
{
    /// <summary>The fake screens the UI can show while the world keeps running.</summary>
    public enum FakeScreenType
    {
        Pause,
        GameOver,
        Loading,
        Victory
    }

    /// <summary>
    /// UI conventions a room breaks (Patch 2.0). Combine flags in the RoomController inspector.
    /// The UI and the settings menu read them from RoomController.Current.
    /// </summary>
    [Flags]
    public enum ConventionBreak
    {
        None = 0,
        InvertedToggles = 1 << 0,
        InvertedIntegrityBar = 1 << 1,
        SwappedColors = 1 << 2,
        WrongInteractPrompt = 1 << 3,
        InvertedMenuNavigation = 1 << 4
    }

    /// <summary>The control a setting shows in the Settings menu.</summary>
    public enum SettingControl
    {
        Slider,
        Toggle,
        Dropdown
    }
}
