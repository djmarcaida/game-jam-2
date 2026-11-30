# Working as Intended

Game Jam 2 entry for the theme "Adversarial Interfaces". Unity 6000.6.0f1, Universal Render Pipeline.

## Group members

| Member | Role |
| --- | --- |
| _(name)_ | P1: Core, settings menu and integration |
| _(name)_ | P2: Bots and Navigation |
| _(name)_ | P3: HUD, fake screens and patch notes |
| _(name)_ | P4: Audio, particles, slide deck and README |

## Description

Working as Intended is a first-person puzzle game set inside a buggy piece of software whose interface misleads the player. Each room is a new version of the build, and the only way through is the Settings menu, which never pauses the game and whose labels lie: "Brightness" might set your jump height and "Subtitles" might lower a bridge. Every change plays a sound and makes sparks at the thing it really affected, so careful players learn to trust their ears and eyes over the text. Security bots patrol the rooms, and hidden settings control their speed and route, so the player has to configure them out of the way. Between rooms the game's own screens lie too: a pause that does not pause, a Game Over you can walk away from, and a victory screen that is not the end. In the patch notes, the "Changes" may lie, but the "Known issues" are always true.

## Controls

| Input | Action |
| --- | --- |
| W A S D | Move |
| Mouse | Look |
| Space | Jump |
| E | Interact (read patch notes, press buttons) |
| Esc or Tab | Open or close Settings (the game keeps running) |
| Mouse, or arrow keys and Enter | Use menus |

A gamepad also works: left stick to move, right stick to look, South button to jump, West button to interact, Start for Settings.

## Running the project

Open the repository folder in Unity Hub with Unity 6000.6.0f1. The level is `Assets/_Project/Scenes/Main.unity`. The packaged Windows build goes in `Build/`.

The team plan, room designs and work split are in [docs/PLAN.md](docs/PLAN.md).
