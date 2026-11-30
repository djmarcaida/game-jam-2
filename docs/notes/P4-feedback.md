# P4: Audio, Particles & Room v1.1 (notes for the deck)

Package P4 implements the sensory feedback layer (`Assets/_Project/Feedback`, namespace `KnownIssues.Feedback`) and Room 2 (`Room_v1_1`, **"v1.1 Relabelled"**). Because the UI lies about setting labels, audio and particles serve as the game's honest channels.

## Audio & Particle Architecture

1. **`FeedbackRouter`** (`Assets/_Project/Feedback/Runtime/FeedbackRouter.cs`):
   - Subscribes to `GameEvents.SettingApplied`, `GameEvents.PlayerDamaged`, and `GameEvents.PlayerRespawned`.
   - Uses pooled `AudioSource`s routed to `MainAudioMixer`'s `World` and `SFX` groups (never `AudioSource.PlayClipAtPoint`, which would bypass mixer snapshots) and pooled `ParticleSystem` bursts (`FX_KnobSparks.prefab`).
   - Throttles per `SettingKnob` using `Time.unscaledTime` (`perKnobCooldown = 0.12s`) so dragging a slider pulses cleanly without spamming while switching knobs responds immediately.
   - Reads optional `KnobFeedback` overrides for custom audio clips, pitch ranges (scaled by `value01`), and particle prefabs.
   - For `AffectsPlayer` knobs (`PlayerJumpKnob`, `PlayerFovKnob`), spawns sparks slightly ahead of the player camera so the player clearly sees them in first-person.

2. **`PauseAudioController` & `MainAudioMixer.mixer`**:
   - Mixer groups under `Master`: `Music`, `World`, `SFX` (each with a Lowpass effect) and `UI` (unmuffled).
   - Snapshots:
     - `Normal`: `22000 Hz`, `0 dB` on `World` / `Music` / `SFX`.
     - `Paused`: `650 Hz` low-pass cutoff, `-10 dB` on `World` / `Music` / `SFX`; `UI` stays at `0 dB`.
   - Only `GameEvents.RealPauseChanged` transitions to `Paused` and plays `SFX_RealPause_Chime` on `UI`. Fake screens never trigger it.

3. **Steam Vent (`SteamVent` & `VentKnob`)**:
   - Trigger volume (`SteamVent.prefab`) that scales rising steam particles and 3D hiss audio continuously from `0..1`, and calls `PlayerMotor.Launch(...)` once above the `0.45` threshold to lift the player onto Room 2's `2.85 m` high platform.

## Room 2 (`v1.1 Relabelled`) Puzzle

- Patch Note: Changes `"Settings labels rewritten for clarity."` / Known issues `"Some labels describe a different setting."`
- Convention Break: `ConventionBreak.InvertedToggles` (the `"Subtitles"` toggle shows the opposite state).
- Bindings:
  - `Brightness` (Slider) → `PlayerJumpKnob` (`SFX_KnobJump_Chirp`)
  - `Subtitles` (Toggle, inverted display) → Drawbridge `TransformKnob` (`SFX_KnobBridge_Servo`)
  - `Master Volume` (Slider) → `VentKnob` (`SFX_KnobVent_Burst`)
  - `Field of View` (Slider, honest) → `PlayerFovKnob` (`SFX_KnobFov_Whoosh`)

## Integration Hooks for Teammates (After Checkpoint 1)

- **P1 (`Main.unity` & Rooms 1/5)**: Drop `Assets/_Project/Feedback/Prefabs/FeedbackSystems.prefab` into `Main.unity`. Optional `KnobFeedback` clips (`SFX_KnobLight_Hum.wav`, `SFX_Door_Open.wav`) are ready in `Assets/_Project/Feedback/Audio/Clips/`.
- **P2 (`Bot.prefab` & `Door`)**: Assign `Loop_Bot_Footsteps.wav` (routed to `World` mixer group) to `Bot.prefab/Footsteps`, attach `FX_BotTrail.prefab` under `TrailAnchor`, and assign `SFX_Door_Open.wav` / `SFX_Door_Close.wav` to Room 3's `Door`.
- **P3 (`Fake Screens` & `Room 4`)**: Attach `FX_FakeScreenGlitch.prefab` in front of `PlayerMotor.Active.Camera` (`localPosition = (0, 0, 0.55f)`) while fake screens are active, and use `Loop_Exit_Beacon.wav` (`World` mixer group) for Room 4's audio-guided Loading beat.

## Code Snippet: Throttled 3D Knob Tell (`FeedbackRouter.cs`)

```csharp
void OnSettingApplied(SettingKnob knob, float value01)
{
    float now = Time.unscaledTime;
    if (lastPlayedAt.TryGetValue(knob, out float previous) && now < previous + perKnobCooldown)
        return;

    lastPlayedAt[knob] = now;
    Vector3 position = ResolveFeedbackPosition(knob);
    PlayPooledAudio(clip, worldGroup, position, volume, pitch, spatialBlend);
    EmitSparks(customPrefab, position, burstCount);
}
```
