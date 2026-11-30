# P1: Core, Settings System & Level Integration (notes for the deck)

Package P1 owns the shared runtime architecture (`Assets/_Project/Core`, assembly `KnownIssues.Core`), the retro desktop `SettingsMenu`, Room 1 (`v1.0 Fresh Install`), Room 5 (`v2.0 Known Issues: None`), and full-level integration in `Main.unity`.

## Settings Architecture (Slide 5)

```mermaid
flowchart LR
    Menu["SettingsMenu\n(lying label + control)"] -->|"ChangeSetting(i, raw)"| Room["RoomController\n(per-room state & breaks)"]
    Room -->|"Apply(raw, withFeedback: true)"| Binding["SettingBinding\n(ToKnobValue -> 0..1)"]
    Binding -->|"Set(value01)"| Knob["SettingKnob\n(Light / Jump / Bridge / Vent / Bot)"]
    Knob -->|"RaiseSettingApplied(knob, v)"| Events["GameEvents\n(static event hub)"]
    Events --> Router["FeedbackRouter (P4)\n3D sound + sparks at FeedbackPoint"]
```

- **Why packages never collide**: `Bots` (P2), `UI` (P3), and `Feedback` (P4) depend only on `KnownIssues.Core` and communicate strictly through `GameEvents`, `SettingKnob`, `IInteractable`, and `IDamageable`.
- **Live-world Settings**: `SettingsMenu` never calls `PauseService`. `CoreUIInputConfigurator` isolates `InputSystemUIInputModule` to Arrow keys / D-pad and `Enter`, leaving `WASD` and `Space` free so the player can walk and jump while reconfiguring a room.
- **In-menu convention breaks**:
  - `InvertedToggles`: flips the visual checkmark and `ON`/`OFF` badge inside `SettingsMenu` without double-inverting `SettingBinding.ToKnobValue`.
  - `InvertedMenuNavigation`: wires `Navigation.Mode.Explicit` on every row with `selectOnUp` and `selectOnDown` swapped, while keeping `Left`/`Right` free for sliders.
  - **Confirmshaming Reset (`Room 5`)**: `"Reset to Default"` opens a modal highlighting `"Keep my progress"` over a small grey `"Reset"` button; confirming calls `RoomController.ResetToDefaults()`, which drives `resetTriggerKnob.Set(1f)` to slide open the Room 5 exit door with 3D sound and sparks.

## Code Snippet: `SettingBinding` to `SettingKnob` to `GameEvents`

```csharp
// SettingBinding.cs: maps lying menu controls (Slider, Toggle, Dropdown) to 0..1
public void Apply(float raw, bool withFeedback)
{
    float value = ToKnobValue(raw);
    if (withFeedback)
        target.Set(value);        // raises GameEvents.SettingApplied(target, value)
    else
        target.SetQuietly(value); // silent default setup on room start
}

// SettingKnob.cs: applies the real world effect and announces the honest 3D tell
public void Set(float value01)
{
    Value = Validate(value01);
    OnValueChanged(Value, instant: false);
    GameEvents.RaiseSettingApplied(this, Value);
}
```

## Level Integration (`Main.unity`)

All five room prefabs share the `14 m × 5 m` doorway contract at local `z = 0` and are chained contiguously along `+Z` by `LevelIntegrator`:
- `Room_v1_0` (`0..18 m`): Honest tutorial — dark floating platforms (`Brightness`) + `1.75 m` ledge (`Jump Height`).
- `Room_v1_1` (`18..36 m`): Lying labels + `InvertedToggles` — drawbridge, jump step, and steam vent.
- `Room_v1_2` (`36..54 m`): Reversed values + inverted/swapped Integrity bar — NavMesh bots, alcove link, pressure plate.
- `Room_v1_3` (`54..116 m`): Fake Pause, Fake Game Over shaft, Fake Loading hall + wrong `[E]` prompt + inverted menu nav.
- `Room_v2_0` (`116..142 m`): All 5 convention breaks + closing-in NavMesh bots + confirmshaming Reset door → fake Victory credits corridor → real shutdown terminal.
