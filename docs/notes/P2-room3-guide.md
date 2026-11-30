# Room 3 guide (P2: Bots and Navigation)

This guide explains how the game and Room 3 work, why the Language setting moves the bots, and how to playtest, tune and hand off the P2 work. The technical notes for the slide deck are in [P2-bots.md](P2-bots.md).

## How the game works

Working as Intended is a first-person puzzle game set inside buggy software whose interface lies to the player. Each room is a new version of the build:

| Room | Version | What lies |
| --- | --- | --- |
| 1 | v1.0 Fresh Install | Nothing. It teaches the player to trust the UI. |
| 2 | v1.1 Relabelled | Setting labels |
| 3 | v1.2 Security Update | Setting values, and the HUD swaps its colours |
| 4 | v1.3 Stability Patch | Fake Pause, Game Over and Loading screens |
| 5 | v2.0 Known Issues: None | Everything at once |

The Settings menu opens with Esc or Tab and never pauses the game, so the world keeps moving while the player changes things. Four channels never lie, and they are what make the puzzles fair:

1. Every setting change plays a sound and makes sparks at the thing it really changed.
2. In patch notes, "Changes" may lie, but "Known issues" is always true.
3. Real system screens freeze the world; fake ones do not.
4. Bots never lie. Their speed, footsteps, route and sight are always real, whatever the menu claims.

## How Room 3 works

### What the player sees

The player spawns in a safe vestibule that bots cannot enter. Through a gate ahead they see a lane leading to the exit door, guarded by two bots (B and C). On the right is a glowing cyan security field, and behind it, in an alcove, a pressure plate. A dashed gold line runs from the plate, across the ceiling, to a lamp over the door, which hints that the plate powers the door.

The patch note reads: Changes "Security bots added for your protection. Difficulty: Easy makes bots slower." Known issues "Difficulty labels may be reversed. Bots follow regional settings." The Known issues list is the honest hint.

### The three settings

| Label shown | What it really does |
| --- | --- |
| Difficulty: Easy / Normal / Hard | Bot speed, reversed. Easy is the fastest (6.5 m/s), Normal is 4 m/s and Hard is the slowest (1.5 m/s). A chasing bot runs 1.5 times faster than that. The player walks at 5 m/s, so only on Hard can the player outrun a chasing bot. |
| Language: English (US) / English (UK) / Filipino | Which patrol route every bot follows. See the next section. |
| Show Hints: On / Off | How far bots can see: 12 m when On and 7 m when Off. Each bot's red spotlight grows or shrinks with it, so the change is visible. |

### The solution

1. Set Language to Filipino. Bot A walks into the alcove and parks on the plate. The gold circuit lights up from the plate to the door, and the door opens.
2. Set Difficulty to Hard, which really makes every bot the slowest.
3. Walk past the slow guards down the lane and through the door.

The plate cannot be reached by the player. The security field runs from the floor to the ceiling and blocks the player's body, so no jump height gets over it. Bots cross it through a NavMesh link, so only a bot can ever hold the plate.

### How a bot behaves

A bot patrols its current route. On a park route it stops at the last point and stays there, and a parked bot never chases. It starts a chase when the player is within its sight range, inside its 120° view cone, with no wall in between. If it loses sight of the player for 2 seconds, it returns to its route. Touching the player does 50 damage, so two hits respawn the player; after a hit the bot goes back to patrolling and cannot hit again for one second.

The visor shows the state. Steady red means patrolling, flickering bright red means chasing, orange means returning, and a dim red visor with the spotlight off means parked. Every time a setting changes a bot, its visor flashes white.

## The Language setting

### What it claims and what it does

In most games, Settings > Language changes the text language, and players treat it as the one setting that cannot affect gameplay. In Room 3 the buggy Security Update wired it to the wrong system: Language translates nothing and instead chooses which patrol route the security bots walk. The label says "Language"; the real effect is "bot routes". That mismatch is the room's lie.

The Known issues line "Bots follow regional settings" points at it. In software, regional settings means the locale, which is the Language setting.

### How it works

Each bot stores three patrol routes, numbered 0, 1 and 2, like three work schedules. The Language dropdown picks the number, and every bot switches to its route with that number. A bot that switches walks to the nearest point of its new route and carries on from there.

| Language option | Route number | What bot A does |
| --- | --- | --- |
| English (US) | 0 | Patrols the open hall and never goes near the plate. |
| English (UK) | 1 | Hops through the field into the alcove, walks near the plate without stepping on it, and hops back out. |
| Filipino | 2 | Hops into the alcove, walks onto the plate and stays there, so the door opens. |

Bots B and C change their loops with each option too, but they always guard the lane to the door. That is why the player still needs Difficulty set to Hard.

### What the player experiences

The player changes Language expecting the menu text to change. The text stays the same, but a bot sparks and the bots start walking new paths, because bots never lie about where they go. On English (UK) the player watches bot A walk into the alcove and learns that bots can get in there. On Filipino bot A stays on the plate, the circuit lights up and the door opens.

The answer is found by trying each option and watching the bots, which is the game's core loop: change a setting, then see what really changed.

### Known weakness and possible improvements

Nothing about "Filipino" logically means "park on the plate", so the answer is discovered by trial rather than deduced. With three options this works as a puzzle, but it can feel arbitrary. None of the following is implemented yet:

1. Make each route fit its region. For example, bots keep to the left of the lane in English (UK) and to the right in English (US), like road traffic. The routes then read as regional, and a third region doing something new feels natural.
2. Add an honest clue inside the room, such as a maintenance sign in the alcove reading "Plate inspection: PH shift". It is world text, not menu text, so it stays within the rules of the lies.
3. Rename the setting to "Region". The link becomes clearer, but the lie becomes weaker.

## Working on Room 3

### Playtest checklist

Open the project with Unity 6000.6.0f1 on the `feat/p2-bots` branch, open `Assets/_Project/Scenes/Sandbox/Sandbox_P2_Bots.unity`, turn on Mute Audio in the Game view and press Play. Then check that:

1. At the defaults (Normal, English (US)) the door stays shut.
2. English (UK) sends bot A into the alcove and back out.
3. Filipino parks bot A, lights the circuit and opens the door.
4. On Filipino with Hard the player can walk through the door.
5. On Filipino with Normal the guards catch and respawn the player. The automated tests cannot check this one; if the door is easy to reach on Normal, the room needs tuning.

### Tuning

The room is generated by a builder script, so change the builder instead of editing the prefab by hand:

| What to change | Where |
| --- | --- |
| Bot routes and room coordinates | `Assets/_Project/Bots/Editor/Room3Layout.cs` |
| Speed range (1.5 to 6.5 m/s) and sight range (7 to 12 m) | `Assets/_Project/Bots/Editor/Room3RoomBuilder.cs`, where the knobs are configured |
| Contact damage and other bot prefab settings | `Assets/_Project/Bots/Editor/BotPrefabBuilder.cs` |

After a change, run the menu item Working as Intended > P2 > Rebuild Bots and Room v1.2. It rebuilds the bot prefab, the room and its NavMesh, then runs self-checks and stops with an error if anything is wrong. Then run the tests in Window > General > Test Runner > PlayMode > Run All; all 67 should pass (17 Core, 50 Bots).

The tests can also run from the command line while the editor is closed:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe" -batchmode -projectPath "D:\Projects\GAMEDEV\Game Jam 2" -runTests -testPlatform PlayMode -testResults results.xml -logFile tests.log
```

### Files Unity changes on its own

Every batch-mode Unity run rewrote `ProjectSettings/Packages/com.unity.probuilder/Settings.json`, and sometimes `ProjectSettings/QualitySettings.asset`, and opening the editor may do the same. These are Unity's own format upgrades. Check `git status` before each commit and revert them:

```powershell
git checkout -- ProjectSettings
```

### Pushing and merging

Push only the P2 branch, never `main`:

```powershell
git push origin HEAD:feat/p2-bots
```

At the 5 PM checkpoint, open a pull request from `feat/p2-bots` or let P1 merge it, then pull `main` back into the branch.

### Notes for teammates

For P1: no Core change is needed. Room 3 stays 18 m long, so the room positions in `Main.unity` do not move. The room prefab was edited in place, and its root keeps the IDs that `Main.unity` relies on. When a scene holding the room is saved, Unity may add an empty added-component entry from the TextMeshPro sign; it is harmless.

For P4: `Assets/_Project/Bots/Prefabs/Bot.prefab` has a `Footsteps` AudioSource with no clip yet, and its pitch already follows the bot's real speed, so a looping footstep clip works without code. The empty `TrailAnchor` child is for a trail particle. The Door has an AudioSource with empty open and close clip slots. Sound and sparks for the three bot settings play at the bot nearest the player.
