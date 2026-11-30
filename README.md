# Working as Intended

Game Jam 2 entry for the theme "Adversarial Interfaces". Unity 6000.6.0f1, Universal Render Pipeline.

## Group members

| Member | Role |
| --- | --- |
| Duncan Joseph Marcaida | P1: Core, settings menu and integration |
| Elkan Ainer La Madrid | P2: Bots and Navigation |
| Andrea Neli Bayos | P3: HUD, fake screens and patch notes |
| Aaron James Gonzales | P4: Audio, particles, slide deck and README |

## Description

Working as Intended is a first-person puzzle game set inside a buggy piece of software whose interface misleads the player. Each room is a new version of the build, and the only way through is the Settings menu, which never pauses the game and whose labels lie: "Brightness" might set your jump height and "Subtitles" might lower a bridge. Every change plays a sound and makes sparks at the thing it really affected, so careful players learn to trust their ears and eyes over the text. Security bots patrol the rooms, and hidden settings control their speed and route, so the player has to configure them out of the way. Between rooms the game's own screens lie too: a pause that does not pause, a Game Over you can walk away from, and a victory screen that is not the end. In the patch notes, the "Changes" may lie, but the "Known issues" are always true.

## Controls

| Input | Action |
| --- | --- |
| W A S D | Move (works even while Settings is open) |
| Mouse | Look |
| Space | Jump |
| E | Interact (read patch notes, press buttons, use exit terminal) |
| Esc or Tab | Open or close Settings (the game keeps running) |
| Mouse, or Arrow keys and Enter | Navigate and change Settings / menus (E, Enter, or Esc closes patch notes) |

A gamepad also works: left stick to move, right stick to look, South button to jump, West button to interact, Start for Settings, and D-pad + South button for menus.

## Running the project

- **Packaged build (Windows 64-bit):** Run [Build/Working as Intended.exe](Build/Working%20as%20Intended.exe) directly (no Unity installation required).
- **Unity Editor:** Open the repository folder in Unity Hub with Unity 6000.6.0f1, open `Assets/_Project/UI/Scenes/MainMenu.unity` (or `Assets/_Project/Scenes/Main.unity` to start directly in Room 1), and press **Play**.

Both scenes are registered in Build Settings (`MainMenu` at index `0`, `Main` at index `1`). To rebuild the standalone Windows executable into `Build/`, run **Working as Intended > Build Windows (Win64)** (or use **File > Build Profiles / Build Settings > Build**). To run the automated test suite (96 PlayMode tests across `Core`, `Bots`, `UI`, `Feedback`, and `Integration`), open **Window > General > Test Runner > PlayMode > Run All**.

The team plan and room designs are in [docs/PLAN.md](docs/PLAN.md), with technical notes in [docs/notes/](docs/notes/).
