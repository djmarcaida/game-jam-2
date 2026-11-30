using System;
using System.Collections.Generic;
using KnownIssues.Core;
using UnityEngine;
using UnityEngine.AI;

namespace KnownIssues.Bots
{
    /// <summary>
    /// A security bot. Patrols a <see cref="BotRoute"/>, chases the player it can see, returns to its route
    /// when it loses them, and hurts the player on contact. Speed, route and sight range are changed only
    /// through the setting knobs. The NavMeshAgent starts disabled and is enabled in Start once the bot
    /// has been snapped onto the NavMesh.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class BotController : MonoBehaviour
    {
        public const string AnimatorSpeedParam = "Speed";
        public const string AnimatorChasingParam = "Chasing";

        const float NavMeshSnapDistance = 2f;
        const float ArrivalSlack = 0.15f;
        const float ChaseRefreshSeconds = 0.2f;
        const float LoseSightSeconds = 2f;
        const float ReacquireCooldownSeconds = 1f;
        const float HopHeight = 0.6f;
        const float MinHopSeconds = 0.35f;
        const float PlayerChestHeight = 1.2f;
        const float EyeFallbackHeight = 1.5f;
        const float ContactHeightLimit = 2f;
        const float MovingSpeedThreshold = 0.2f;
        const float PitchAtRest = 0.8f;
        const float PitchAtFullSpeed = 1.6f;
        const float FullSpeedForPitch = 6f;

        static readonly int SpeedHash = Animator.StringToHash(AnimatorSpeedParam);
        static readonly int ChasingHash = Animator.StringToHash(AnimatorChasingParam);

        [SerializeField] BotRoute[] routes = Array.Empty<BotRoute>();
        [SerializeField] Transform eye;
        [SerializeField] Transform trailAnchor;
        [SerializeField] AudioSource footsteps;
        [SerializeField] Animator animator;
        [SerializeField, Min(0f)] float baseSpeed = 4f;
        [SerializeField, Min(0.01f)] float chaseSpeedMultiplier = 1.5f;
        [SerializeField, Min(0.1f)] float sightRange = 12f;
        [SerializeField, Range(1f, 360f)] float sightAngle = 120f;
        [SerializeField, Min(0f)] float contactDamage = 35f;
        [SerializeField, Min(0f)] float contactRange = 1f;

        NavMeshAgent agent;
        RoomController room;
        BotState state = BotState.Patrol;
        int routeIndex;
        int waypointIndex;
        bool agentReady;
        bool parked;

        float lastSeenTime;
        float nextChaseRefresh;
        float reacquireUntil = float.NegativeInfinity;

        bool hopping;
        Vector3 hopStart;
        Vector3 hopEnd;
        float hopElapsed;
        float hopDuration;
        float hopSpeed;
        // Requests that arrive while the agent cannot be steered (mid-hop, on a link, inactive or off the mesh)
        // wait here and are applied by the next Update that can steer.
        bool routeSwitchPending;
        bool returnPending;

        PlayerMotor cachedPlayer;
        IDamageable cachedDamageable;

        public BotState State => state;
        public bool IsParked => parked;
        public bool IsHopping => hopping;
        public int RouteIndex => routeIndex;
        public float BaseSpeed => baseSpeed;
        public float ChaseSpeedMultiplier => chaseSpeedMultiplier;
        public float SightRange => sightRange;
        public float SightAngle => sightAngle;
        public float ContactDamage => contactDamage;
        public float ContactRange => contactRange;
        public Transform Eye => eye != null ? eye : transform;
        public Transform TrailAnchor => trailAnchor;
        public AudioSource Footsteps => footsteps;

        /// <summary>Number of routes this bot can walk. The route knob checks it before switching.</summary>
        internal int RouteCount => routes.Length;

        /// <summary>Raised on every state change.</summary>
        public event Action<BotState> StateChanged;

        /// <summary>Raised when speed, route or sight range changes, so the visuals can acknowledge it.</summary>
        public event Action Reconfigured;

        Vector3 EyePosition => eye != null ? eye.position : transform.position + Vector3.up * EyeFallbackHeight;

        BotRoute CurrentRoute => routes[routeIndex];

        /// <summary>Sets the patrol and return speed. Chasing uses this times the chase multiplier.</summary>
        public void SetBaseSpeed(float metersPerSecond)
        {
            if (float.IsNaN(metersPerSecond) || float.IsInfinity(metersPerSecond) || metersPerSecond < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(metersPerSecond), metersPerSecond,
                    "Speed must be a finite number, zero or more.");
            }

            baseSpeed = metersPerSecond;
            if (agentReady)
            {
                ApplyAgentSpeed();
            }

            Reconfigured?.Invoke();
        }

        /// <summary>Switches to another route and unparks. Before Start, the choice is applied when the bot starts.</summary>
        public void SelectRoute(int index)
        {
            if (index < 0 || index >= routes.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"{name} has {routes.Length} routes.");
            }

            routeIndex = index;
            RequestRouteSwitch();
            Reconfigured?.Invoke();
        }

        /// <summary>Sets how far the bot can see.</summary>
        public void SetSightRange(float meters)
        {
            if (float.IsNaN(meters) || float.IsInfinity(meters) || meters <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(meters), meters, "Sight range must be a finite number above zero.");
            }

            sightRange = meters;
            Reconfigured?.Invoke();
        }

        internal void Configure(IReadOnlyList<BotRoute> newRoutes, Transform newEye, AudioSource newFootsteps,
            Transform newTrailAnchor, Animator newAnimator)
        {
            if (newRoutes == null)
            {
                throw new ArgumentNullException(nameof(newRoutes));
            }

            if (newRoutes.Count < 1)
            {
                throw new ArgumentException("A bot needs at least one route.", nameof(newRoutes));
            }

            BotRoute[] copy = new BotRoute[newRoutes.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                if (newRoutes[i] == null)
                {
                    throw new ArgumentException($"Route {i} is null.", nameof(newRoutes));
                }

                copy[i] = newRoutes[i];
            }

            routes = copy;
            routeIndex = 0;
            eye = newEye;
            footsteps = newFootsteps;
            trailAnchor = newTrailAnchor;
            animator = newAnimator;
            RequestRouteSwitch();
        }

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.enabled = false;
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }

        void OnEnable() => GameEvents.PlayerRespawned += OnPlayerRespawned;

        void OnDisable() => GameEvents.PlayerRespawned -= OnPlayerRespawned;

        void Start()
        {
            if (!RoutesAreValid())
            {
                enabled = false;
                return;
            }

            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, NavMeshSnapDistance, NavMesh.AllAreas))
            {
                Debug.LogError($"{name}: no NavMesh within {NavMeshSnapDistance} m. Bake the room's NavMesh. The bot is disabled.", this);
                enabled = false;
                return;
            }

            transform.position = hit.position;
            agent.enabled = true;
            if (!agent.isOnNavMesh)
            {
                agent.enabled = false;
                Debug.LogError($"{name}: the agent could not be placed on the NavMesh. Check its agent type. The bot is disabled.", this);
                enabled = false;
                return;
            }

            agent.autoTraverseOffMeshLink = false;
            room = GetComponentInParent<RoomController>();
            agentReady = true;
            ApplyAgentSpeed();
            EnterPatrol(CurrentRoute.NearestIndex(transform.position));
        }

        void Update()
        {
            if (!agentReady)
            {
                return;
            }

            if (agent.isOnNavMesh)
            {
                RunBehaviour();
            }

            PublishOutputs();
        }

        void RunBehaviour()
        {
            if (hopping)
            {
                AdvanceHop();
                return;
            }

            if (agent.isOnOffMeshLink)
            {
                BeginHop();
                return;
            }

            ApplyPendingRequests();

            float now = Time.time;
            PlayerMotor player = PlayerMotor.Active;
            if (player != null && TryContact(player, now))
            {
                return;
            }

            bool sees = CanSee(player);
            switch (state)
            {
                case BotState.Patrol:
                    TickPatrol(sees, now);
                    break;
                case BotState.Chase:
                    TickChase(player, sees, now);
                    break;
                case BotState.Return:
                    TickReturn(sees, now);
                    break;
            }
        }

        // ---- State machine ----

        void TickPatrol(bool sees, float now)
        {
            if (parked)
            {
                return;
            }

            if (sees && now >= reacquireUntil)
            {
                EnterChase(now);
                return;
            }

            if (HasArrived())
            {
                AdvanceWaypoint();
            }
        }

        void TickChase(PlayerMotor player, bool sees, float now)
        {
            if (sees)
            {
                lastSeenTime = now;
            }
            else if (now - lastSeenTime > LoseSightSeconds)
            {
                EnterReturn();
                return;
            }

            if (player != null && now >= nextChaseRefresh)
            {
                agent.SetDestination(player.transform.position);
                nextChaseRefresh = now + ChaseRefreshSeconds;
            }
        }

        void TickReturn(bool sees, float now)
        {
            if (sees && now >= reacquireUntil)
            {
                EnterChase(now);
            }
            else if (HasArrived())
            {
                EnterPatrol(waypointIndex);
            }
        }

        void EnterPatrol(int index)
        {
            parked = false;
            waypointIndex = index;
            SetState(BotState.Patrol);
            agent.isStopped = false;
            agent.SetDestination(CurrentRoute.GetPoint(index));
        }

        void EnterChase(float now)
        {
            SetState(BotState.Chase);
            lastSeenTime = now;
            agent.isStopped = false;
            PlayerMotor player = PlayerMotor.Active;
            if (player != null)
            {
                agent.SetDestination(player.transform.position);
            }

            nextChaseRefresh = now + ChaseRefreshSeconds;
        }

        void EnterReturn()
        {
            SetState(BotState.Return);
            waypointIndex = CurrentRoute.NearestIndex(transform.position);
            agent.isStopped = false;
            agent.SetDestination(CurrentRoute.GetPoint(waypointIndex));
        }

        void AdvanceWaypoint()
        {
            BotRoute route = CurrentRoute;
            if (route.ParksAtEnd && waypointIndex >= route.Count - 1)
            {
                parked = true;
                agent.isStopped = true;
                agent.velocity = Vector3.zero; // hold the park point instead of braking past it
                return;
            }

            int next = route.ParksAtEnd ? waypointIndex + 1 : (waypointIndex + 1) % route.Count;
            if (next == waypointIndex)
            {
                return; // a one-point loop: stand there
            }

            waypointIndex = next;
            agent.SetDestination(route.GetPoint(next));
        }

        bool HasArrived() => !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + ArrivalSlack;

        void SetState(BotState next)
        {
            if (state == next)
            {
                return;
            }

            state = next;
            ApplyAgentSpeed();
            StateChanged?.Invoke(next);
        }

        void ApplyAgentSpeed()
        {
            agent.speed = state == BotState.Chase ? baseSpeed * chaseSpeedMultiplier : baseSpeed;
        }

        /// <summary>
        /// Applies the selected route now, or as soon as the agent can be steered again. Before Start nothing is
        /// needed, because Start begins patrolling the selected route.
        /// </summary>
        void RequestRouteSwitch()
        {
            if (!agentReady)
            {
                return;
            }

            if (!CanSteer())
            {
                routeSwitchPending = true;
                return;
            }

            ApplyRouteSwitch();
        }

        /// <summary>SetDestination is only legal on an active agent that stands on the NavMesh and not on a link.</summary>
        bool CanSteer() => !hopping && agent.isActiveAndEnabled && agent.isOnNavMesh && !agent.isOnOffMeshLink;

        void ApplyPendingRequests()
        {
            if (routeSwitchPending)
            {
                routeSwitchPending = false;
                ApplyRouteSwitch();
            }

            if (returnPending)
            {
                returnPending = false;
                if (state == BotState.Chase)
                {
                    EnterReturn();
                }
            }
        }

        void ApplyRouteSwitch()
        {
            parked = false;
            if (state == BotState.Chase)
            {
                return; // the new route is used when the bot returns
            }

            if (state == BotState.Return)
            {
                EnterReturn();
            }
            else
            {
                EnterPatrol(CurrentRoute.NearestIndex(transform.position));
            }
        }

        void OnPlayerRespawned()
        {
            if (!agentReady || state != BotState.Chase)
            {
                return;
            }

            if (CanSteer())
            {
                EnterReturn();
            }
            else
            {
                returnPending = true;
            }
        }

        // ---- Contact ----

        bool TryContact(PlayerMotor player, float now)
        {
            if (now < reacquireUntil)
            {
                return false;
            }

            Vector3 offset = player.transform.position - transform.position;
            if (Mathf.Abs(offset.y) >= ContactHeightLimit)
            {
                return false;
            }

            offset.y = 0f;
            if (offset.sqrMagnitude > contactRange * contactRange)
            {
                return false;
            }

            IDamageable target = DamageableOf(player);
            if (target == null)
            {
                return false;
            }

            reacquireUntil = now + ReacquireCooldownSeconds;
            target.Damage(contactDamage, transform.position);

            // Damage can respawn the player, which raises PlayerRespawned and may already have moved this bot.
            if (parked)
            {
                SetState(BotState.Patrol);
            }
            else
            {
                EnterPatrol(CurrentRoute.NearestIndex(transform.position));
            }

            return true;
        }

        IDamageable DamageableOf(PlayerMotor player)
        {
            if (!ReferenceEquals(cachedPlayer, player))
            {
                cachedPlayer = player;
                cachedDamageable = player.GetComponent<IDamageable>();
            }

            return cachedDamageable;
        }

        // ---- Sensing ----

        bool CanSee(PlayerMotor player)
        {
            if (player == null)
            {
                return false;
            }

            if (room != null && RoomController.Current != room)
            {
                return false;
            }

            Vector3 from = EyePosition;
            Vector3 chest = player.transform.position + Vector3.up * PlayerChestHeight;
            Vector3 toChest = chest - from;
            if (toChest.sqrMagnitude > sightRange * sightRange)
            {
                return false;
            }

            if (Vector3.Angle(transform.forward, toChest) > sightAngle * 0.5f)
            {
                return false;
            }

            if (!Physics.Linecast(from, chest, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            return hit.collider.GetComponentInParent<PlayerMotor>() == player;
        }

        // ---- Off-mesh link hop ----

        void BeginHop()
        {
            Vector3 lift = Vector3.up * agent.baseOffset;
            hopStart = transform.position;
            hopEnd = agent.currentOffMeshLinkData.endPos + lift;
            float distance = Vector3.Distance(hopStart, hopEnd);
            hopDuration = Mathf.Max(MinHopSeconds, distance / Mathf.Max(agent.speed, 0.1f));
            hopSpeed = distance / hopDuration;
            hopElapsed = 0f;
            hopping = true;
        }

        void AdvanceHop()
        {
            hopElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(hopElapsed / hopDuration);
            Vector3 position = Vector3.Lerp(hopStart, hopEnd, t);
            position.y += 4f * HopHeight * t * (1f - t);
            transform.position = position;

            Vector3 flat = hopEnd - hopStart;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(flat);
            }

            if (t < 1f)
            {
                return;
            }

            transform.position = hopEnd;
            agent.CompleteOffMeshLink();
            hopping = false;
            if (CanSteer())
            {
                ApplyPendingRequests();
            }
        }

        // ---- Animator and footsteps ----

        void PublishOutputs()
        {
            float speed = hopping ? hopSpeed : agent.velocity.magnitude;

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.SetFloat(SpeedHash, speed);
                animator.SetBool(ChasingHash, state == BotState.Chase);
            }

            if (footsteps == null)
            {
                return;
            }

            footsteps.pitch = Mathf.Lerp(PitchAtRest, PitchAtFullSpeed, Mathf.InverseLerp(0f, FullSpeedForPitch, speed));
            bool walking = !hopping && speed > MovingSpeedThreshold && footsteps.clip != null;
            if (walking)
            {
                footsteps.loop = true;
                if (!footsteps.isPlaying)
                {
                    footsteps.Play();
                }
            }
            else if (footsteps.isPlaying)
            {
                footsteps.Stop();
            }
        }

        bool RoutesAreValid()
        {
            if (routes == null || routes.Length == 0)
            {
                Debug.LogError($"{name}: the bot has no routes. The bot is disabled.", this);
                return false;
            }

            for (int i = 0; i < routes.Length; i++)
            {
                if (routes[i] == null || routes[i].Count < 1)
                {
                    Debug.LogError($"{name}: route {i} is missing or has no waypoints. The bot is disabled.", this);
                    return false;
                }
            }

            if (routeIndex < 0 || routeIndex >= routes.Length)
            {
                Debug.LogError($"{name}: route index {routeIndex} is outside 0..{routes.Length - 1}. The bot is disabled.", this);
                return false;
            }

            return true;
        }
    }
}
