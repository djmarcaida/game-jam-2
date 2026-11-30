# Working as Intended: game plan

Game Jam 2, theme "Adversarial Interfaces". Submission is due 11:59 PM on 30 November 2026.

Unity 6000.6.0f1 with URP. Everyone must open the project with exactly this version.

## Getting started

1. Install Unity 6000.6.0f1 from Unity Hub if you do not have it.
2. Clone `https://github.com/djmarcaida/game-jam-2` and open the folder in Unity Hub with 6000.6.0f1. The first import takes a few minutes.
3. Open your sandbox scene in `Assets/_Project/Scenes/Sandbox/` and press Play. You spawn in your room's placeholder: open Settings with Esc or Tab and try Brightness, Jump Height and Subtitles.
4. Create your branch (see Git workflow) and start on your package.

## The game

Working as Intended is a first-person puzzle game set inside a buggy piece of software whose interface misleads the player. Each room is a new version of the build. To get through a room, the player opens the Settings menu, which never pauses the game, and works out what each setting really does, because the labels lie and change with every update. "Brightness" might set your jump height, and "Subtitles" might extend a bridge. The truth leaks through other channels: every change plays the sound of the thing it actually affected, from where that thing is, and makes it spark. Patrol bots guard the rooms, and hidden settings control their speed and route, so the player has to configure them out of the way or onto a pressure plate. Between rooms the game's own screens lie as well: a pause that does not pause, a Game Over you can walk away from, and a victory screen that is not the end.

## How we read the theme

The brief asks what happens when the UI is the player's enemy. We read "enemy" as an unreliable narrator. The interface never attacks the player; it tells them things that are not true, and the player has to learn when to stop believing it. The title is the interface's own excuse: whatever it does to the player, its toasts report that everything is working as intended.

The UI lies on four layers, and the level introduces them one at a time:

| Layer | What lies | Where it first appears |
| --- | --- | --- |
| Labels | Settings names describe a different effect | v1.1 |
| Conventions | HUD habits break: toggles show the wrong state, the Integrity bar fills when you are hurt, green means danger | v1.1 onward |
| Screens | Fake Pause, Game Over, Loading and Victory screens while the world keeps running | v1.3 |
| Messages | Patch-note "Changes" lists and toast notifications | throughout |

The lies are learnable and escalate. Version 1.0 is completely honest so the player trusts the UI, and each later version lies more often and more subtly. Every lie has a tell the player can learn, so a careful player can always find the truth.

Our groupmate's tutorial idea survives in a changed form. New settings are unlocked by picking up patch-note cards, the game's version of tutorials, but the cards are part of the deception: their "Changes" list can lie.

### Rules of the lies

These four rules are the game's honest channels. Every room must respect them, because they are what make the puzzles fair.

1. Labels lie, but sound and sparks do not. When a setting changes something, that thing plays a sound from its own position in 3D space and emits particles.
2. In patch notes, the "Changes" list may lie, but the "Known issues" list is always true. It is the one part of the patch notes the player can always trust.
3. Real system screens freeze the world, muffle the audio and play a chime. Fake screens do none of that: the world keeps sounding, and glitch particles crawl along the screen edges.
4. Bots never lie. Their footsteps, speed and route are always real, whatever the settings menu claims.

## Core loop

```
enter room -> read the patch notes (Changes may lie, Known issues never do)
   -> see the obstacle -> open Settings (Esc/Tab, the game keeps running)
   -> change a setting -> hear and see what really changed
   -> configure the room, steer or avoid the bots -> exit door
   -> transition (sometimes a fake screen) -> next version
```

## The level

The level is one scene, `Main.unity`, holding five rooms in a line. Each room is a prefab owned by one person.

| Room | Version | Owner | New lie | Convention break |
| --- | --- | --- | --- | --- |
| 1 | v1.0 Fresh Install | P1 | none (honest) | none |
| 2 | v1.1 Relabelled | P4 | setting labels | toggles show the opposite state |
| 3 | v1.2 Security Update | P2 | reversed values | Integrity bar fills when hurt, green means danger |
| 4 | v1.3 Stability Patch | P3 | fake screens | `[E]` prompt on the wrong object, inverted menu navigation |
| 5 | v2.0 Known Issues: None | P1 | everything at once | all of the above |

### Room 1, v1.0 Fresh Install (P1)

The player spawns in a dim room next to a patch-note pedestal. Its card reads "Added: Settings menu (Esc)" with no known issues. Reading the card is a real system screen (the world freezes, audio muffles, a chime plays), and closing it unlocks the Settings menu.

The room is too dark to see a path of floating platforms, and the exit ledge is too high to jump onto. Both settings are honest: Brightness raises the lights and Jump Height raises the jump. The room teaches the player that every change makes the affected thing hum and spark. A toast reads "Everything is working as intended", which is true here and only here; the same toast returns in later rooms while the UI lies.

### Room 2, v1.1 Relabelled (P4)

Patch notes: Changes "Settings labels rewritten for clarity." Known issues "Some labels describe a different setting."

The room has a gap with a retracted bridge and a high platform above a steam vent. The menu shows four settings:

| Label shown | What it really does |
| --- | --- |
| Brightness | jump height |
| Subtitles (On/Off) | extends or retracts the bridge |
| Master Volume | steam vent strength (the vent lifts the player) |
| Field of View | field of view (honest) |

Toggles display the opposite of their state. The only way to tell which label moved what is the sound and sparks from the bridge, the vent and the player.

### Room 3, v1.2 Security Update (P2)

Patch notes: Changes "Security bots added for your protection. Difficulty: Easy makes bots slower." Known issues "Difficulty labels may be reversed. Bots follow regional settings."

The exit door opens only while something heavy stands on a pressure plate inside a fenced alcove that bots can enter and the player cannot. Two or three bots patrol the room, and contact drains Integrity.

| Label shown | What it really does |
| --- | --- |
| Difficulty (Easy/Normal/Hard) | bot speed, reversed: Easy is the fastest |
| Language (English US/English UK/Filipino) | which patrol route the bots follow; one route parks a bot on the plate |
| Show Hints (On/Off) | bot sight range (optional, on the cut list) |

The Integrity bar fills as the player loses integrity, and its colours swap so green means danger. The solution is to pick the Language that parks a bot on the plate, set Difficulty to Hard (which really makes the bots slowest), and slip through the open door.

### Room 4, v1.3 Stability Patch (P3)

Patch notes: Changes "Fixed a bug where the game paused on its own." Known issues "The game may pause on its own. Game Over may be shown in error."

The room is three short beats built around fake screens:

1. Fake pause. Halfway down a corridor a PAUSED screen appears. The world keeps running: a bot's footsteps come closer and glitch particles crawl at the edges. Movement still works, and the player has to keep walking to the safe zone.
2. Fake Game Over. A floor panel drops into a shaft and "GAME OVER, Retry?" appears while the player falls. They land safely in the corridor below. Pressing Retry is the trap: it respawns them at the room start. Walking forward through the overlay continues the level.
3. Fake loading. A mostly opaque "Loading v1.4..." screen covers a short corridor with a bot in it. The player has to move by ear, using the bot's footsteps and the hum of the exit.

The `[E]` interaction prompt appears over the wrong object, and keyboard navigation in the menus is inverted (Up moves down).

### Room 5, v2.0 Known Issues: None (P1, with pieces from everyone)

Patch notes: Changes "All known issues fixed." Known issues "Reset to Default does more than it says."

Every convention break is active and the bots slowly close in. The Settings menu now has a "Reset to Default" button guarded by a confirmshaming dialog: "Reset? You will lose all your progress." The large highlighted button is "Keep my progress"; the small grey one is "Reset". Pressing Reset opens the exit door, with sound and sparks at the door as the tell.

Through the door, a "YOU WIN, thanks for playing" credits screen rolls. It is fake: the world keeps sounding and the edges glitch. The player walks through the credits corridor to the real exit terminal, which shows the real end screen (world frozen, chime) and returns to the main menu.

### Main menu (P3)

Start, Settings and Quit, fully usable with the keyboard. Quit opens an "Are you sure?" dialog whose Yes and No buttons swap places when hovered.

## How we meet the requirements

| Requirement | How |
| --- | --- |
| The game is 3D | First-person 3D rooms |
| At least one playable level | One level of five rooms in `Main.unity` |
| Unity Registry packages only | URP, Input System, AI Navigation, ProBuilder, uGUI and TextMeshPro, Timeline |
| Asset Store limits | Only environment models, textures, skyboxes, UI kits, fonts, audio and particle packs. No scripts, no character packs, no DOTween, no Starter Assets |
| UI in line with the theme | Lying settings menu, convention-breaking HUD, fake screens, patch notes, toasts, hostile main menu |
| Animations | Animator-driven menu panels (open, close, glitch), sliding toasts, patch-note cards, doors, bots |
| Particles, essential | Sparks show what a setting really changed, which is the main way to decode lying labels. Glitch particles separate fake screens from real ones. Steam vents are part of the Room 2 puzzle |
| Navigation, essential | NavMesh bots are both the threat and the puzzle tool: settings change their speed and route, and a bot must hold the pressure plate. As a safety net in case "Navigation" meant menu navigation, every menu is fully keyboard-navigable, and Room 4 inverts menu navigation as a lie |
| Audio, essential | Each setting change plays from its real target in 3D. Real screens muffle audio through a mixer snapshot and fake ones do not. The fake Loading beat is solved by ear |

All three features are built to be essential. In the deck we present Audio and Navigation as Core Features 1 and 2 and Particles as a third, unless Particles turns out stronger by the evening.

## Architecture

### Folder ownership

```
Assets/
  _Project/
    Core/        P1  events, player, integrity, rooms, settings bindings, settings menu
      Editor/        ScaffoldBuilder (menu: Working as Intended > Create Missing Scaffold Assets)
      Tests/         binding tests and sandbox smoke tests (Test Runner, PlayMode tab)
    Bots/        P2  bot AI, bot knobs, pressure plate, door
    UI/          P3  HUD, fake screens, patch-note cards, toasts, main menu
    Feedback/    P4  audio routing, mixer, particle feedback, vents
    Rooms/
      Room_v1_0/ P1
      Room_v1_1/ P4
      Room_v1_2/ P2
      Room_v1_3/ P3
      Room_v2_0/ P1
    Scenes/
      Main.unity     P1 only
      Sandbox/       Sandbox_P1_Core, Sandbox_P2_Bots, Sandbox_P3_UI, Sandbox_P4_Feedback
    Shared/      materials and the Player and GameSystems prefabs (ask P1 before changing)
  ThirdParty/    Asset Store imports, one folder per pack
```

Only P1 edits `Main.unity` and `Core/`. Everyone else works in their own sandbox scene and ships prefabs. Unity scenes merge badly, so this rule is what lets four people work on one project in one day. If you need a change in Core, ask P1 in the group chat.

The code namespace is `KnownIssues`, the project's working title. It stays that way so nobody's code breaks; only the game's visible name is Working as Intended.

Core is its own assembly (`KnownIssues.Core.asmdef`). Scripts in Bots, UI and Feedback can use it with no setup. If P1 makes Core depend on another package, P1 adds that package's assembly to the asmdef's references.

### Room prefab layout

Every room prefab follows the same layout so P1 can chain them in `Main.unity` without edits:

- Rooms are 14 m wide and 5 m tall, and as long as they need to be. The placeholders are 18 m long.
- The floor is at y = 0 and the room runs along +Z from its local origin.
- Each room builds its own entry wall at z = 0, with a doorway 3 m wide and 3.5 m tall centred on x = 0. The far end stays open: the next room's entry wall closes it, and `Main.unity` caps both ends of the level.
- The room root has a `RoomController` with a trigger BoxCollider covering the room, a respawn point just inside the entry, and the room's settings list.
- Put a `KillVolume` under every gap.

Each placeholder room already contains a working example of the contract: two lights driven by `LightKnob` (Brightness, honest), a `PlayerJumpKnob` (Jump Height, honest), a drawbridge over a pit driven by `TransformKnob` (Subtitles, a lie), a step that needs a higher jump, and a patch-note pedestal. Replace or reuse these pieces when you build your room.

### Shared contracts (provided by the scaffold in `Core/`)

The scaffold ships these so all four packages can be built in parallel from the first hour.

| Type | Purpose |
| --- | --- |
| `GameEvents` | Static events every package uses to talk without direct references: `RoomEntered`, `SettingApplied`, `IntegrityChanged`, `PlayerDamaged`, `PlayerRespawned`, `FakeScreenRequested`, `RealPauseChanged`, `PatchNoteOpened`, `SettingsUnlocked`, `SettingsMenuToggled`, `InteractTargetChanged`, `LevelCompleted` |
| `SettingKnob` | Base class for anything in the world a setting can secretly control. Subclasses implement `OnValueChanged(float value01)`. Setting a knob raises `SettingApplied`, which Feedback uses to play sound and particles at the knob's feedback point |
| `SettingBinding` | One row in a room's settings list: the label shown (which may lie), the control type (slider, toggle, dropdown), dropdown options and their values, the default, and the knob it really drives |
| `RoomController` | Version string, accent colour, patch note, settings list, convention breaks, respawn point. Applies its defaults and raises `RoomEntered` when the player walks in |
| `ConventionBreak` | Flags: `InvertedToggles`, `InvertedIntegrityBar`, `SwappedColors`, `WrongInteractPrompt`, `InvertedMenuNavigation` |
| `PatchNote` | Version, title, `changes` (may lie), `knownIssues` (always true), and whether reading it unlocks the Settings menu |
| `PlayerMotor` | First-person controller with public `JumpHeight`, `MoveSpeed`, `GravityScale`, `FieldOfView` so knobs can change them |
| `PlayerIntegrity` | Integrity, `IDamageable.Damage(amount, sourcePosition)`, respawn at the current room's respawn point with settings kept |
| `PlayerInteractor`, `IInteractable` | Look-at interaction on E, with a prompt anchor so the UI can place (or misplace) the prompt |
| `PauseService` | The only way to really pause. Sets time scale and raises `RealPauseChanged` so Feedback can muffle audio |
| `GameInput` | Input System actions defined in code: Move, Look, Jump, Interact, ToggleSettings |
| Sample knobs | `LightKnob`, `PlayerJumpKnob`, `PlayerFovKnob`, `TransformKnob` (moves an object between two poses, for bridges, platforms and doors) |
| `SettingsMenu` | A working but plain overlay that lists the current room's settings. P1 restyles it and adds the lies |

## Work packages

Packages are ordered from heaviest to lightest. Each owner also builds one room.

### P1: Core, settings menu and integration (heaviest)

Owner: the strongest Unity programmer. Everyone depends on this package, so P1 merges small pieces early instead of one big merge late.

Deliverables:

- [ ] Final settings overlay styled to the retro desktop look: window frame, title bar, sliders, toggles and dropdowns, opened with Esc or Tab and never pausing the game
- [ ] Label lies per room from `SettingBinding`, plus the toggle-inversion and inverted-navigation convention breaks inside the menu
- [ ] Reset to Default button and the confirmshaming dialog for Room 5
- [ ] Menu input: the default UI Navigate action also listens to WASD, so walking with the menu open moves the selection. Give the EventSystem a UI action map that navigates with the arrow keys only
- [ ] Respawn polish, kill volumes under every gap, checkpoint per room
- [ ] Room 1 and Room 5 prefabs
- [ ] `Main.unity`: all five rooms chained, lighting, post-processing, build settings
- [ ] Windows build in `Build/` by 9:30 PM

Done when a new player can finish Room 1 without being told anything and every setting in every room drives the right knob.

### P2: Bots and Navigation (you)

Owner: you. This package needs only the Core contracts, so it can be built from start to finish in `Sandbox_P2`.

Deliverables:

- [ ] `BotController` on a `NavMeshAgent` with Patrol, Chase and Return states. Chase starts when the player is inside the sight range with a clear line of sight. Contact calls `IDamageable.Damage` on the player and pushes the bot back to Patrol
- [ ] `BotRoute`: waypoint sets, each a list of transforms; a route can end in a "park" point where the bot stops and stays
- [ ] `BotSpeedKnob : SettingKnob` (value 0 to 1 maps to agent speed for every bot in the room) and `BotRouteKnob : SettingKnob` (value picks the route by index)
- [ ] Optional `BotSightKnob : SettingKnob` for Show Hints
- [ ] `PressurePlate` (trigger that counts bots and the player and raises an event) and `Door` (Animator-driven open and close)
- [ ] `NavMeshSurface` baked inside the Room 3 prefab, and a `NavMeshLink` on any bridge bots must cross
- [ ] Hooks for P4: an `AudioSource` on the bot for footsteps (pitch follows speed) and an empty child transform for a trail particle
- [ ] Room 3 prefab, including the patch note text above and the settings list with the dropdown values
- [ ] A short note in `docs/notes/P2-bots.md` for the deck: the state diagram, how the route knob works, and one code snippet

Done when the Room 3 puzzle can be solved only by picking the right Language and Difficulty, and the bots read clearly as a threat.

### P3: HUD, fake screens and patch notes

Owner: the most UI-minded member.

Deliverables:

- [ ] HUD in the retro desktop style: Integrity bar, version label (for example "v1.2"), interaction prompt, toast notifications that slide in
- [ ] Convention breaks on the HUD: inverted Integrity bar, swapped colours, wrong interaction prompt
- [ ] Patch-note card UI opened by `PatchNoteOpened`; reading a card uses `PauseService` for a real pause
- [ ] Fake screens for Pause, Game Over, Loading and Victory, raised by `FakeScreenRequested`, each with an Animator open, close and glitch. Real versions of the end screen use `PauseService`
- [ ] `FakeScreenTrigger` volumes for the Room 4 beats
- [ ] Main menu with the swapping Quit dialog; every menu navigable with the keyboard and a first-selected button
- [ ] Room 4 prefab
- [ ] A short note in `docs/notes/P3-ui.md` for the deck

Done when a fake screen and its real counterpart look identical and only the rules of the lies tell them apart.

### P4: Audio, particles, deck and README (lightest code, owns the deck)

Owner: the member who will write the slide deck. The code load is the lightest so there is time for the deck from 5 PM onward.

Deliverables:

- [ ] `FeedbackRouter`: listens to `SettingApplied` and plays a sound and a particle burst at the knob's feedback point, throttled so dragging a slider does not spam
- [ ] `KnobFeedback` component to give a specific knob its own clip and particle effect
- [ ] Audio mixer with Music, SFX and World groups and a "Paused" snapshot (low-pass and lower volume) applied on `RealPauseChanged`. Fake screens never touch the mixer
- [ ] Glitch-edge particle effect for fake screens, given to P3 as a prefab
- [ ] Steam vent (particles plus an upward force volume) with `VentKnob : SettingKnob`
- [ ] Sound sourcing from free Asset Store audio packs: UI clicks, knob hums, footsteps, chime, ambient hum, music
- [ ] Room 2 prefab
- [ ] The slide deck and README (see below)

Done when the Room 2 puzzle can be solved with the labels hidden, by sound and particles alone.

## Prompts for vibe coding

Paste your package's prompt into your AI tool together with this file.

Common context for every prompt:

> This is a Unity 6000.6.0f1 URP project called Working as Intended (code namespace `KnownIssues`): a first-person puzzle game where the UI misleads the player. Read `docs/PLAN.md` first. The shared contracts are in `Assets/_Project/Core` (namespace `KnownIssues.Core`). Do not edit anything in `Core` or `Main.unity`. Use only Unity Registry packages and write all code yourself: no Asset Store scripts and no DOTween. Use uGUI with TextMeshPro for UI, never `OnGUI`. Use URP shaders (`Universal Render Pipeline/Lit`). Keep classes small, fields private with `[SerializeField]`, and talk to other packages only through `GameEvents`, `SettingKnob` and `IDamageable`.

P2 prompt:

> I own package P2, Bots and Navigation, in `Assets/_Project/Bots` and `Assets/_Project/Rooms/Room_v1_2`, namespace `KnownIssues.Bots`. Build the deliverables listed under P2 in `docs/PLAN.md`, testing in `Assets/_Project/Scenes/Sandbox/Sandbox_P2_Bots.unity`. Bots use `NavMeshAgent` with a `NavMeshSurface` from the AI Navigation package. Bot speed and route are controlled only through `BotSpeedKnob` and `BotRouteKnob`, which extend `SettingKnob`. Damage the player through `IDamageable`. Find the player through `PlayerMotor.Active`.

P1, P3 and P4 prompts follow the same pattern: name your package, your folders and namespace (`KnownIssues.Core`, `KnownIssues.UI`, `KnownIssues.Feedback`), your sandbox scene, and the deliverables list.

## Schedule for today

| Time | Everyone |
| --- | --- |
| 12:30 to 1:30 PM | Scaffold pushed to `main`. Install Unity 6000.6.0f1 if needed, clone, open the project, read this plan. P4 starts collecting Asset Store audio, UI and particle packs |
| 1:30 to 5:00 PM | Block 1: each package's systems working in its own sandbox scene |
| 5:00 PM | Checkpoint 1: merge every package to `main`, pull, check that the sandboxes still run. P4 starts the deck |
| 5:00 to 8:00 PM | Block 2: build your room prefab, art pass in the retro desktop style, hook up audio and particles |
| 8:00 PM | Integration freeze: all room prefabs on `main`. P1 assembles `Main.unity` |
| 8:00 to 9:30 PM | Play the whole level, fix bugs, apply the cut list if needed. Send deck notes to P4 by 9:00 PM |
| 9:30 PM | Build freeze: Windows build in `Build/`, README final |
| 9:30 to 11:30 PM | Deck finished, submission folder checked |
| 11:30 PM | Submit, with half an hour of buffer |

### Cut list

If the team is behind at 8 PM, cut in this order:

1. Inverted menu navigation in Room 4
2. The fake Loading beat
3. Show Hints in Room 3
4. The swapping Quit dialog on the main menu
5. The steam vent (replace it with a second bridge)

Never cut the lying labels with their sound and particle tells, the bots room, at least one fake screen, or the finale exit. Those are what the rubric grades.

## Git workflow

- Each package works on its own branch: `feat/p1-core`, `feat/p2-bots`, `feat/p3-ui`, `feat/p4-feedback`.
- Merge into `main` at the 5 PM and 8 PM checkpoints, through a pull request or with P1 merging. Pull `main` into your branch after each checkpoint.
- Commit messages use `type(scope): subject`, for example `feat(bots): add patrol and chase states`.
- Always commit `.meta` files together with their assets. Never commit `Library/`, `Temp/`, `Logs/` or `UserSettings/`.
- Asset Store packs go in `Assets/ThirdParty/<PackName>/`. Say in the group chat before you commit one, because the diff is large.
- `Build/` is ignored by git. At the 9:30 PM build freeze the team decides whether the build goes into the repo (delete the `/[Bb]uild/` line from `.gitignore`; every file must stay under 100 MB) or is submitted as a zip or a GitHub release.
- The repo does not use Git LFS: the free LFS bandwidth would run out with four people pulling asset packs. Keep every file under GitHub's 100 MB limit, and import only the parts of a pack you use.
- If you need to edit a file someone else owns, ask them first.

## Asset and package rules

Allowed packages are the ones from the Unity Registry already in the project: URP, Input System, AI Navigation, ProBuilder, uGUI and TextMeshPro, Timeline and the Test Framework. Add another Registry package only after telling the team.

From the Asset Store, only environment assets (3D models, textures, skyboxes), UI assets (including a pixel font), audio and particle effects. Do not import packs that contain gameplay scripts, character controllers, characters or tweening libraries.

The retro desktop look must be original: grey bevelled windows, title bars, pixel fonts and error dialogs are fine, but no real operating system logos, icons or startup sounds.

## Slide deck outline (P4)

The rubric gives 20 points for a deck that fully explains the implementation and framework of the game and its core features.

1. Title: Working as Intended, team members and roles
2. How we interpreted the theme: the UI as an unreliable narrator, the four layers of lies
3. How the theme affects gameplay: the core loop, learnable and escalating lies, the rules of the lies
4. Level walkthrough: v1.0 to v2.0, one slide with a screenshot per room
5. Settings system: diagram of `SettingBinding` to `SettingKnob` to `GameEvents`, with a code snippet
6. Core Feature, Navigation: bot state diagram, the route and speed knobs, NavMesh surfaces and links, snippet
7. Core Feature, Audio: sound played from the real target, the mixer snapshot for real pauses, the Loading beat, snippet
8. Feature, Particles: knob sparks, glitch edges on fake screens, steam vent, snippet
9. UI and animations: fake screens, convention breaks, Animator controllers
10. Architecture: event diagram and folder ownership
11. What we would add with more time

## README

The README in the repository root covers the required fields: game name, group members, a one-paragraph description and the controls. P4 fills in member names and checks the controls against the final build.
