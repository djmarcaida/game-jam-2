using KnownIssues.Core;
using UnityEngine;

namespace KnownIssues.UI.Room4
{
    /// <summary>
    /// A simple security bot for Room 4's corridors: walks a fixed waypoint route, plays honest footsteps
    /// from where it really is, and drains Integrity on contact. Bots never lie, so its footsteps are the
    /// way through the fake Pause and Loading screens. (P2's NavMesh bots drive Room 3; Room 4's corridors
    /// only need straight lines.)
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class CorridorSentry : MonoBehaviour
    {
        [SerializeField] Transform[] waypoints = new Transform[0];
        [SerializeField, Min(0.1f)] float speed = 3f;
        [Tooltip("Walk back and forth forever. Off: stop at the last waypoint.")]
        [SerializeField] bool pingPong = true;
        [Tooltip("Off: stands still until WakeUp() is called, for example by a FakeScreenTrigger.")]
        [SerializeField] bool startAwake = true;
        [SerializeField, Min(0f)] float damage = 30f;
        [SerializeField, Min(0.1f)] float hitRadius = 0.95f;
        [SerializeField, Min(0.1f)] float stepLength = 0.85f;
        [Tooltip("Empty uses a generated step sound, played once per step.")]
        [SerializeField] AudioClip footstepClip;
        [Tooltip("The clip is a walking loop (like P4's Loop_Bot_Footsteps): play it while walking, pitch follows speed.")]
        [SerializeField] bool footstepClipLoops;
        [SerializeField] Light eye;

        Vector3[] points = new Vector3[0];
        AudioSource steps;
        Vector3 homePosition;
        Quaternion homeRotation;
        int target;
        int direction = 1;
        bool started;
        bool awake;
        bool walking;
        float stepTimer;
        float pausedUntil;

        public void Configure(Transform[] route, float walkSpeed, bool loop, bool awakeAtStart, float hitDamage, Light eyeLight)
        {
            waypoints = route;
            speed = walkSpeed;
            pingPong = loop;
            startAwake = awakeAtStart;
            damage = hitDamage;
            eye = eyeLight;
        }

        public void ConfigureFootsteps(AudioClip clip, bool loops)
        {
            footstepClip = clip;
            footstepClipLoops = clip != null && loops;
        }

        bool LoopMode => footstepClipLoops && footstepClip != null;

        /// <summary>Starts walking the route. Hook this to a trigger's event.</summary>
        public void WakeUp()
        {
            awake = true;
            if (eye != null)
            {
                eye.enabled = true;
            }
        }

        void Awake()
        {
            steps = GetComponent<AudioSource>();
            steps.playOnAwake = false;
            steps.loop = LoopMode;
            steps.spatialBlend = 1f;
            steps.rolloffMode = AudioRolloffMode.Linear;
            steps.minDistance = 1.5f;
            steps.maxDistance = 22f;
            steps.dopplerLevel = 0f;
            if (steps.clip == null)
            {
                steps.clip = footstepClip != null ? footstepClip : ProceduralClips.Footstep;
            }
        }

        void Start()
        {
            homePosition = transform.position;
            homeRotation = transform.rotation;
            points = new Vector3[waypoints.Length];
            for (int i = 0; i < waypoints.Length; i++)
            {
                points[i] = waypoints[i] != null ? waypoints[i].position : transform.position;
            }

            started = true;
            ResetState();
        }

        void OnEnable() => GameEvents.PlayerRespawned += ResetState;

        void OnDisable() => GameEvents.PlayerRespawned -= ResetState;

        void ResetState()
        {
            if (!started)
            {
                return; // Start calls this itself once the route is cached.
            }

            transform.SetPositionAndRotation(homePosition, homeRotation);
            target = points.Length > 1 ? 1 : 0;
            direction = 1;
            awake = false;
            if (eye != null)
            {
                eye.enabled = false;
            }

            if (startAwake)
            {
                WakeUp();
            }
        }

        void Update()
        {
            walking = false;
            if (!awake || points.Length == 0 || PauseService.IsPaused)
            {
                return;
            }

            HurtPlayerOnContact();
            if (Time.time < pausedUntil)
            {
                return;
            }

            Vector3 goal = points[target];
            goal.y = transform.position.y;
            Vector3 next = Vector3.MoveTowards(transform.position, goal, speed * Time.deltaTime);
            Vector3 heading = next - transform.position;
            walking = heading.sqrMagnitude > 1e-6f;
            if (walking)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(heading.normalized, Vector3.up), 10f * Time.deltaTime);
            }

            transform.position = next;
            if ((next - goal).sqrMagnitude < 0.0004f)
            {
                AdvanceTarget();
            }
        }

        // After Update, so every early return there still stops the footsteps.
        void LateUpdate() => PlayFootsteps();

        void AdvanceTarget()
        {
            if (points.Length < 2)
            {
                return;
            }

            int nextTarget = target + direction;
            if (nextTarget >= 0 && nextTarget < points.Length)
            {
                target = nextTarget;
                return;
            }

            if (pingPong)
            {
                direction = -direction;
                target += direction;
            }
        }

        void PlayFootsteps()
        {
            if (LoopMode)
            {
                steps.pitch = Mathf.Clamp(0.6f + speed * 0.12f, 0.6f, 1.6f);
                if (walking && !steps.isPlaying)
                {
                    steps.Play();
                }
                else if (!walking && steps.isPlaying)
                {
                    steps.Pause();
                }

                return;
            }

            if (!walking)
            {
                return;
            }

            stepTimer -= Time.deltaTime;
            if (stepTimer > 0f)
            {
                return;
            }

            stepTimer = stepLength / speed;
            steps.pitch = Mathf.Clamp(0.75f + speed * 0.08f, 0.6f, 1.6f) * Random.Range(0.95f, 1.05f);
            steps.PlayOneShot(steps.clip);
        }

        void HurtPlayerOnContact()
        {
            PlayerMotor player = PlayerMotor.Active;
            if (player == null)
            {
                return;
            }

            Vector3 offset = player.transform.position - transform.position;
            if (Mathf.Abs(offset.y) > 1.6f || new Vector2(offset.x, offset.z).magnitude > hitRadius)
            {
                return;
            }

            if (player.TryGetComponent(out IDamageable damageable))
            {
                damageable.Damage(damage, transform.position);
                pausedUntil = Time.time + 1f;
            }
        }
    }
}
