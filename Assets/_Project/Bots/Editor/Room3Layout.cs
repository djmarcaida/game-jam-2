using UnityEngine;

namespace KnownIssues.Bots.EditorTools
{
    /// <summary>
    /// Every coordinate of Room 3 (v1.2 Security Update), local to the room root (floor y = 0, +Z runs
    /// into the room). One place to tune the puzzle; the builder and the self-check both read it.
    ///
    /// Plan view (x across, z up the page):
    ///
    ///   z 18   ---------------- open far end ----------------
    ///   z 16.8 ######## exit wall ####[ DOOR ]#### exit wall ##
    ///          ##############|  lane: B, C   |##############
    ///          # left block  |  (guards)     | alcove back  #
    ///   z 13.85# (solid)     |               |##############
    ///          #             |   ^ gold line | [PLATE]      #
    ///          #             |   | overhead  |   alcove: A  #
    ///   z 9    ##############|               |  (bots only) #
    ///   z 8.5                 mouth          ~~field~~[link]~
    ///          hall: bot A patrols (US); A walks to the link (UK, Filipino)
    ///   z 4    ######## checkpoint wall ##[ GATE ]## checkpoint wall
    ///          vestibule (bots can never enter): respawn, patch-note pedestal
    ///   z 0    ######## entry wall ######[ DOOR ]###### entry wall
    /// </summary>
    internal static class Room3Layout
    {
        public const float Length = 18f;
        public const float Width = 14f;
        public const float Height = 5f;
        public const float Wall = 0.3f;
        public const float DoorWidth = 3f;
        public const float DoorHeight = 3.5f;

        public const float HalfWidth = Width / 2f;

        // Vestibule and checkpoint: a safe zone bots can never enter, with cover beside the gate.
        public const float CheckpointZ = 4f;
        public const float GateWidth = 3f;
        public static readonly Vector3 Respawn = new Vector3(0f, 0.05f, 1.5f);
        public static readonly Vector3 Pedestal = new Vector3(-4.5f, 0.55f, 2.0f);
        public const float SafeZoneEndZ = 4.65f;

        // Alcove (right side). The field across its front is floor-to-ceiling and part of the bake.
        public const float AlcoveInnerX = 2.5f;          // centre of the alcove's inner side wall
        public const float AlcoveInnerFaceX = AlcoveInnerX + Wall / 2f;  // 2.65, alcove interior starts here
        public const float LaneFaceX = AlcoveInnerX - Wall / 2f;         // 2.35, lane side of that wall
        public const float FieldZ = 8.5f;
        public const float FieldThickness = 0.2f;
        public const float AlcoveBackZ = 13.85f;         // face of the solid block behind the alcove

        // Left block that closes the left side of the lane.
        public const float LeftBlockFrontZ = 9f;

        // Exit.
        public const float ExitWallZ = 16.8f;
        public const float ExitFaceZ = ExitWallZ - Wall / 2f;  // 16.65
        public const float ExitNoWalkZ = 15.85f;               // bots stay clear of the door panels

        // Bots-only crossing through the field.
        public static readonly Vector3 LinkCenter = new Vector3(3.9f, 0f, FieldZ);
        public const float LinkHalfLength = 1.3f;
        public const float LinkWidth = 1.2f;

        // Pressure plate (trigger box) deep in the alcove.
        public static readonly Vector3 PlateCenter = new Vector3(5.2f, 0f, 12.2f);
        public const float PlateSize = 1.4f;
        public static readonly Vector3 PlateTriggerCenter = new Vector3(0f, 0.4f, 0f);
        public static readonly Vector3 PlateTriggerSize = new Vector3(PlateSize, 1f, PlateSize);

        // Door, centred in the exit wall's doorway.
        public static readonly Vector3 DoorPosition = new Vector3(0f, 0f, ExitWallZ);

        // Probe points for the self-check.
        public static readonly Vector3 HallProbe = new Vector3(0f, 0f, 6.5f);
        public static readonly Vector3 LaneProbe = new Vector3(0f, 0f, 14f);

        // Language index: 0 English (US), 1 English (UK), 2 Filipino.
        public static readonly string[] LanguageNames = { "English (US)", "English (UK)", "Filipino" };
        public const int ParkingLanguage = 2;

        /// <summary>One bot: its name, start position and its three routes (index = Language).</summary>
        public sealed class BotPlan
        {
            public BotPlan(string botName, RoutePlan[] routes)
            {
                Name = botName;
                Routes = routes;
            }

            public string Name { get; }
            public RoutePlan[] Routes { get; }
            public Vector3 Start => Routes[0].Points[0];
        }

        public sealed class RoutePlan
        {
            public RoutePlan(bool park, params Vector2[] points)
            {
                Park = park;
                Points = new Vector3[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    Points[i] = new Vector3(points[i].x, 0f, points[i].y);
                }
            }

            public bool Park { get; }
            public Vector3[] Points { get; }
        }

        static RoutePlan Loop(params Vector2[] points) => new RoutePlan(false, points);
        static RoutePlan Parks(params Vector2[] points) => new RoutePlan(true, points);
        static Vector2 P(float x, float z) => new Vector2(x, z);

        /// <summary>
        /// A: the plate bot. US patrols the hall; UK walks into the alcove, stops 1.3 m short of the plate
        /// trigger and walks out again (bots can get in); Filipino walks in and parks on the plate.
        /// B and C: the lane guards, a different pattern per Language so every switch is visible.
        /// US: parallel sweeps up and down the lane in opposite phase. UK: two stacked boxes.
        /// Filipino: crossing diagonals.
        /// </summary>
        public static readonly BotPlan[] Bots =
        {
            new BotPlan("Bot_A", new[]
            {
                Loop(P(-5.5f, 6.0f), P(0f, 7.8f), P(5.5f, 6.0f), P(0f, 5.8f)),
                Loop(P(-4.5f, 6.2f), P(5.2f, 10.2f)),
                Parks(P(-4.5f, 6.2f), P(PlateCenter.x, PlateCenter.z)),
            }),
            new BotPlan("Bot_B", new[]
            {
                Loop(P(-1.2f, 9.6f), P(-1.2f, 15.3f)),
                Loop(P(-1.3f, 9.6f), P(1.3f, 9.6f), P(1.3f, 12.2f), P(-1.3f, 12.2f)),
                Loop(P(-1.3f, 9.6f), P(1.3f, 15.3f)),
            }),
            new BotPlan("Bot_C", new[]
            {
                Loop(P(1.2f, 15.3f), P(1.2f, 9.6f)),
                Loop(P(1.3f, 15.3f), P(-1.3f, 15.3f), P(-1.3f, 12.8f), P(1.3f, 12.8f)),
                Loop(P(1.3f, 9.6f), P(-1.3f, 15.3f)),
            }),
        };

        // Gold circuit from the plate to the door: up the alcove back wall, under the ceiling, down the lane.
        public const float StripY = 4.86f;
        public static readonly Vector3[][] PowerPath =
        {
            new[]
            {
                new Vector3(PlateCenter.x, 0.03f, PlateCenter.z + PlateSize / 2f + 0.08f),
                new Vector3(PlateCenter.x, 0.03f, AlcoveBackZ - 0.05f),
                new Vector3(PlateCenter.x, StripY, AlcoveBackZ - 0.05f),
                new Vector3(AlcoveInnerFaceX + 0.07f, StripY, AlcoveBackZ - 0.05f),
            },
            new[]
            {
                new Vector3(LaneFaceX - 0.07f, StripY, AlcoveBackZ - 0.05f),
                new Vector3(0f, StripY, AlcoveBackZ - 0.05f),
                new Vector3(0f, StripY, ExitFaceZ - 0.06f),
                new Vector3(0f, DoorHeight + 0.3f, ExitFaceZ - 0.06f),
            },
        };
    }
}
