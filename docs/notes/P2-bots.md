# P2: Bots and Navigation (notes for the deck)

Package P2 adds the security bots and the Room 3 puzzle, "v1.2 Security Update". The bots are both the threat and the puzzle tool. The Settings menu lies about what controls them, but the bots never lie: their speed, footsteps, route and sight are always real. Navigation is essential to the room: the only way to open the exit door is to make a bot walk a specific NavMesh route into an alcove the player cannot enter, and to slow every bot down enough to get past the ones guarding the door.

For how to play, playtest, tune and hand off the room, see [P2-room3-guide.md](P2-room3-guide.md).

Code lives in `Assets/_Project/Bots` (assembly `KnownIssues.Bots`). The room is `Assets/_Project/Rooms/Room_v1_2`. You can try it in `Scenes/Sandbox/Sandbox_P2_Bots.unity`.

## The bot state machine

```mermaid
stateDiagram-v2
    [*] --> Patrol
    Patrol --> Chase: player in sight range,\ninside the view cone,\nclear line of sight
    Chase --> Patrol: contact (damage the player,\n1 s before it can chase again)
    Chase --> Return: no sight of the player for 2 s,\nor the player respawned
    Return --> Chase: sees the player again
    Return --> Patrol: back on its route
    Patrol --> Patrol: route switched\n(walks to the nearest waypoint)
    state Patrol {
        [*] --> Walking
        Walking --> Parked: last point of a park route
        Parked --> Walking: route switched
    }
```

- Patrol: The bot walks its current route at its base speed. A looping route returns from the last waypoint to the first. A park route ends on a park point, where the bot stops and holds its position. A parked bot never starts a chase, because its job is to hold the plate.
- Chase: The bot runs at 1.5 times its base speed and keeps re-targeting the player. Sight needs three things: the player is within the sight range, inside a 120° cone, and a line cast from the visor reaches the player without hitting a wall. Bots only sense the player while the player is in the bots' own room.
- Return: After losing sight for 2 seconds, the bot walks back to the nearest waypoint of its route and resumes Patrol.
- Contact: Touching the player in any state calls `IDamageable.Damage(50, botPosition)`. Two hits respawn the player. After the hit, the bot goes back to Patrol and cannot chase or hit again for one second.
- Link hop: Bots cross NavMeshLinks with a custom parabolic hop instead of Unity's default straight slide. The bot ignores the player during a hop, and any route change waits until it lands.

## How the knobs work

Every setting row in the menu drives a `SettingKnob` (the Core contract). Each bot knob holds a list of the bots in its room and passes the knob's 0 to 1 value to every one of them. The knob's feedback point is the bot nearest the player, so Feedback (P4) plays the honest sound and sparks on a real bot. Every bot also flashes its visor white when a knob changes it.

| Label shown | Knob | What it really does |
| --- | --- | --- |
| Difficulty: Easy / Normal / Hard | `BotSpeedKnob` | Bot speed, reversed. The options send 1 / 0.5 / 0, which map to 6.5 / 4.0 / 1.5 m/s on patrol and 9.75 / 6.0 / 2.25 m/s when chasing. The player walks at 5 m/s, so only on Hard can the player outrun a chasing bot. |
| Language: English (US) / English (UK) / Filipino | `BotRouteKnob` | The patrol route of every bot. The options send 0 / 0.5 / 1. The knob turns this into a route index, `round(value × (routeCount − 1))`, and every bot switches to its route with that index. Only Filipino parks a bot on the plate. |
| Show Hints: On / Off | `BotSightKnob` | Bot sight range: 12 m when On, 7 m when Off. Each bot's red spotlight is as long as its sight range, so the change is visible. |

Each bot carries three routes, one per language:

- Bot A: English (US) patrols the hall. English (UK) hops into the alcove, walks to within 1.3 m of the plate and hops back out, which shows the player that bots can get in. Filipino hops in and parks on the plate.
- Bots B and C: They guard the lane to the exit door in every language, on a different loop for each language, so every switch is visible.

## Navigation features

- NavMeshSurface baked into the room prefab: The surface sits on the room's `Geometry` object, and the baked data is saved next to the prefab (`NavMesh_Room_v1_2.asset`). The NavMesh therefore travels with the prefab into `Main.unity`, at whatever position P1 places the room.
- The alcove is a NavMesh island: Its front is a floor-to-ceiling security field. The field is part of the bake, so it cuts the NavMesh in two. A bidirectional `NavMeshLink` through the field is the only connection, and the bots hop through it. The player's CharacterController collides with the field, and no jump height clears a field that reaches the ceiling, so the plate can only ever be held by a bot.
- NotWalkable modifier volumes: These keep bots out of the safe vestibule at the entry (no spawn camping) and out of the doorway, so a chasing bot cannot follow the player into the next room.
- Agents start safely: Each bot keeps its NavMeshAgent disabled until `Start`, then snaps onto the NavMesh and enables the agent. That avoids the "agent is not close enough to the NavMesh" error when the surface loads after the bots.
- PressurePlate and Door: The plate counts the distinct bots and the player that overlap it, every physics step. The door opens while any linked plate is pressed. The door is Animator-driven: its panels slide and carry their colliders with them. It will not close while the player stands in the doorway.

## Code snippet: the route knob

```csharp
public sealed class BotRouteKnob : SettingKnob
{
    [SerializeField] BotController[] bots = Array.Empty<BotController>();
    [SerializeField, Min(1)] int routeCount = 3;

    // "Language" sends 0, 0.5 or 1. With three routes that becomes index 0, 1 or 2.
    public static int IndexFor(float value01, int routeCount) =>
        Mathf.Clamp(Mathf.RoundToInt(value01 * (routeCount - 1)), 0, routeCount - 1);

    protected override void OnValueChanged(float value01, bool instant)
    {
        int index = IndexFor(value01, routeCount);
        foreach (BotController bot in bots)
        {
            bot.SelectRoute(index); // unparks the bot and walks it to the new route's nearest waypoint
        }
    }
}
```

(Trimmed for the slide. The real class also validates its arguments and names any bot that has too few routes.)

## Room 3: puzzle and solution

The patch notes read: Changes "Security bots added for your protection. Difficulty: Easy makes bots slower." Known issues "Difficulty labels may be reversed. Bots follow regional settings." The Known issues list is always true, so it is the player's hint.

1. From the safe vestibule, the player sees the lane to the exit door, two guard bots, and a gold circuit that runs from a plate behind the cyan security field to a lamp over the door.
2. The player tries the Language options and watches bot A. English (UK) sends it into the alcove and back out. Filipino parks it on the plate, the circuit lights up, and the door opens.
3. On Normal or Easy the guards outrun the player, and two hits respawn them. The player sets Difficulty to Hard, the label that claims to make bots faster, which really makes every bot slowest. Then they slip down the lane and through the open door.

## Hooks for P4 (Audio and Particles)

- Each bot has a 3D `Footsteps` AudioSource with no clip yet. Its pitch follows the bot's real speed, from 0.8 at rest to 1.6 at 6 m/s. Assign a looping clip on `Bots/Prefabs/Bot.prefab` and every bot in the room picks it up.
- Each bot has an empty `TrailAnchor` child for a trail particle.
- The Door has an AudioSource and empty `openClip` and `closeClip` slots.
- The three bot knobs point their `FeedbackPoint` at the bot nearest the player.

## Tests

PlayMode tests in `Assets/_Project/Bots/Tests` cover the speed knob, footstep pitch, route switching and parking, the plate opening the door, chase then damage, line of sight and sight range, argument validation, and the Room 3 puzzle itself. The puzzle tests check that only Filipino parks a bot and opens the door, and that the player cannot walk or jump into the alcove.
