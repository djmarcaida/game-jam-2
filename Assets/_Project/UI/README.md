# UI (P3)

Owner: P3. Namespace `KnownIssues.UI`.

HUD, Integrity bar, convention breaks, fake screens, patch-note cards, toasts, main menu, end screen, and Room 4.
See docs/PLAN.md, section "P3: HUD, fake screens and patch notes", and docs/notes/P3-ui.md.

## Setup

Run **Working as Intended > P3 > Build All P3 Assets** once after pulling. It creates the Animator controllers in
`Animations/`, `Resources/GameUI.prefab`, `Scenes/MainMenu.unity`, and rebuilds `Rooms/Room_v1_3/Room_v1_3.prefab`.

**Working as Intended > P3 > Add Main Menu To Build Settings** puts MainMenu first and Main second (ask P1 before running it).

The in-game UI spawns itself in any scene with a player; nothing has to be placed in `Main.unity`.

## For other packages

- `Toasts.Show("message")` shows a toast.
- `GameEvents.RaiseFakeScreenRequested(FakeScreenType.X)` shows a fake screen (it closes itself after a timeout).
- `GameEvents.RaiseLevelCompleted()` shows the real end screen.
- Add `PromptDecoy` to props where the wrong `[E]` prompt may land.
- P4: on `Resources/GameUI.prefab`, assign the chime clip, the UI mixer group and the glitch-edge particle prefab.

## Test keys (editor and development builds)

F1 fake Pause, F2 fake Game Over, F3 fake Loading, F4 fake Victory, F5 real end screen, F6 toast, F7 take damage, F8 test patch note.
