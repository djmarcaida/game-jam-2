using System;
using System.Collections.Generic;
using UnityEngine;

namespace KnownIssues.Bots
{
    /// <summary>
    /// A set of waypoints a bot walks. Non-park routes loop from the last waypoint back to the first.
    /// A park route ends at its last waypoint: the bot stops there and stays.
    /// </summary>
    public sealed class BotRoute : MonoBehaviour
    {
        [SerializeField] Transform[] waypoints = Array.Empty<Transform>();
        [Tooltip("When set, a bot stops at the last waypoint and stays there instead of looping.")]
        [SerializeField] bool parkAtEnd;

        public int Count => waypoints.Length;
        public bool ParksAtEnd => parkAtEnd;

        /// <summary>World position of a waypoint.</summary>
        public Vector3 GetPoint(int index)
        {
            if (index < 0 || index >= waypoints.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"{name} has {waypoints.Length} waypoints.");
            }

            return waypoints[index].position;
        }

        /// <summary>Index of the waypoint nearest to a position, measured in a straight line.</summary>
        public int NearestIndex(Vector3 position)
        {
            if (waypoints.Length == 0)
            {
                throw new InvalidOperationException($"{name} has no waypoints.");
            }

            int nearest = 0;
            float nearestSqr = float.PositiveInfinity;
            for (int i = 0; i < waypoints.Length; i++)
            {
                float sqr = (waypoints[i].position - position).sqrMagnitude;
                if (sqr < nearestSqr)
                {
                    nearestSqr = sqr;
                    nearest = i;
                }
            }

            return nearest;
        }

        internal void Configure(IReadOnlyList<Transform> newWaypoints, bool park)
        {
            if (newWaypoints == null)
            {
                throw new ArgumentNullException(nameof(newWaypoints));
            }

            if (newWaypoints.Count < 1)
            {
                throw new ArgumentException("A route needs at least one waypoint.", nameof(newWaypoints));
            }

            Transform[] copy = new Transform[newWaypoints.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                if (newWaypoints[i] == null)
                {
                    throw new ArgumentException($"Waypoint {i} is null.", nameof(newWaypoints));
                }

                copy[i] = newWaypoints[i];
            }

            waypoints = copy;
            parkAtEnd = park;
        }

#if UNITY_EDITOR
        static readonly Color PathColor = new Color(0.2f, 0.9f, 1f);
        static readonly Color ParkColor = new Color(1f, 0.35f, 0.2f);

        void OnDrawGizmos()
        {
            if (waypoints == null)
            {
                return;
            }

            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i] == null)
                {
                    continue;
                }

                bool isPark = parkAtEnd && i == waypoints.Length - 1;
                Gizmos.color = isPark ? ParkColor : PathColor;
                Gizmos.DrawSphere(waypoints[i].position, isPark ? 0.3f : 0.15f);

                bool hasNext = i + 1 < waypoints.Length;
                bool closesLoop = !parkAtEnd && !hasNext && waypoints.Length > 1;
                if (!hasNext && !closesLoop)
                {
                    continue;
                }

                Transform next = waypoints[hasNext ? i + 1 : 0];
                if (next != null)
                {
                    Gizmos.color = PathColor;
                    Gizmos.DrawLine(waypoints[i].position, next.position);
                }
            }
        }
#endif
    }
}
