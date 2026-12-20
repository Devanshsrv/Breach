using System.Collections;
using Breach.Combat;
using Breach.Player;
using UnityEngine;
using UnityEngine.AI;

namespace Breach.Enemy
{
    /// <summary>
    /// Melee enemy brain shared by every archetype: Idle → (player within range and in sight, or shot,
    /// or ForceAlert) → Chase (NavMeshAgent) → Attack (cooldown-limited, damage applied once per swing
    /// after a wind-up) → Dead. Decisions run on a fixed think interval, not every frame.
    /// Archetypes (standard monster, Crawler, Brute, Ambusher) are prefabs with different tuning:
    /// speed, ranges, wind-up length, flinch threshold, animation speeds, telegraph glow and voice.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(EnemyHealth))]
    [DisallowMultipleComponent]
    public class EnemyAI : MonoBehaviour
    {
        enum State { Idle, Chase, Attack, Dead }
        public enum Voice { Monster, Crawler, Brute }

        [SerializeField] Animator m_Animator;
        [SerializeField] AudioSource m_Audio;
        [SerializeField] Voice m_Voice = Voice.Monster;

        [Header("Senses")]
        [SerializeField] float m_DetectRange = 11f;
        [SerializeField] float m_LoseRange = 30f;
        [SerializeField] float m_EyeHeight = 1.5f;
        [Tooltip("Geometry that blocks line of sight (environment only).")]
        [SerializeField] LayerMask m_SightBlockers = 1;
        [SerializeField] float m_ThinkInterval = 0.2f;

        [Header("Movement")]
        [SerializeField] float m_ChaseSpeed = 1.9f;
        [SerializeField] float m_TurnSpeed = 420f;
        [Tooltip("Animator speed while moving/idle (e.g. faster scuttle for small enemies).")]
        [SerializeField] float m_MoveAnimSpeed = 1f;

        [Header("Attack")]
        [SerializeField] float m_AttackRange = 1.9f;
        [SerializeField] float m_AttackDamage = 15f;
        [SerializeField] float m_AttackCooldown = 1.9f;
        [Tooltip("Delay from swing start to the damage moment (matches the attack animation).")]
        [SerializeField] float m_AttackHitDelay = 0.6f;
        [Tooltip("Animator speed during the swing (below 1 = slower, more readable wind-up).")]
        [SerializeField] float m_AttackAnimSpeed = 1f;
        [Tooltip("Optional glow that lights up during the wind-up so heavy attacks are readable.")]
        [SerializeField] Renderer m_TelegraphRenderer;
        [SerializeField] Color m_TelegraphColor = new Color(1f, 0.35f, 0.05f);
        [SerializeField] float m_TelegraphIntensity = 6f;

        [Header("Reactions")]
        [SerializeField] float m_HitStun = 0.35f;
        [Tooltip("Hits below this damage don't stagger (heavy enemies only flinch from weak-point hits).")]
        [SerializeField] float m_FlinchMinDamage = 0f;
        [SerializeField] float m_DisableCollidersAfterDeath = 0.2f;

        [Header("Death")]
        [Tooltip("Seconds the body lies on the floor before it dissolves.")]
        [SerializeField] float m_CorpseSeconds = 3f;
        [SerializeField] float m_SinkSeconds = 1.4f;
        [Tooltip("Particle burst spawned when the body dissolves (scaled with the creature).")]
        [SerializeField] GameObject m_DeathFx;

        static readonly int k_Speed = Animator.StringToHash("Speed");
        static readonly int k_Attack = Animator.StringToHash("Attack");
        static readonly int k_Hit = Animator.StringToHash("Hit");
        static readonly int k_Dead = Animator.StringToHash("Dead");
        static readonly int k_Emission = Shader.PropertyToID("_EmissionColor");

        NavMeshAgent m_Agent;
        EnemyHealth m_Health;
        PlayerHealth m_Player;
        State m_State = State.Idle;
        float m_NextThink;
        float m_NextAttack;
        float m_StunnedUntil;
        float m_AnimSpeed;
        float m_NextHitSound;
        Coroutine m_AttackRoutine;
        MaterialPropertyBlock m_Block;
        Color m_TelegraphBase;

        public bool isAlerted => m_State == State.Chase || m_State == State.Attack;
        public bool isDead => m_State == State.Dead;
        public string stateName => m_State.ToString();

        void Awake()
        {
            m_Agent = GetComponent<NavMeshAgent>();
            m_Health = GetComponent<EnemyHealth>();
            m_Agent.speed = m_ChaseSpeed;
            m_Agent.stoppingDistance = m_AttackRange * 0.8f;
            if (m_Audio != null)
                m_Audio.pitch = m_Voice == Voice.Crawler ? 1.35f : m_Voice == Voice.Brute ? 0.75f : 1f;
            if (m_TelegraphRenderer != null)
            {
                m_Block = new MaterialPropertyBlock();
                var mat = m_TelegraphRenderer.sharedMaterial;
                m_TelegraphBase = mat != null && mat.HasProperty(k_Emission) ? mat.GetColor(k_Emission) : Color.black;
            }
        }

        void OnEnable()
        {
            m_Health.damaged += OnDamaged;
            m_Health.died += OnDied;
        }

        void OnDisable()
        {
            m_Health.damaged -= OnDamaged;
            m_Health.died -= OnDied;
        }

        void Start()
        {
            if (m_Player == null)
                m_Player = FindObjectOfType<PlayerHealth>();
            m_NextThink = Time.time + Random.Range(0f, m_ThinkInterval);
            SnapToNavMesh();
        }

        // In a player build the agent can wake before the NavMeshSurface has registered its data
        // ("Failed to create agent because there is no valid NavMesh"); it then never joins the mesh
        // on its own. Re-place it on the nearest NavMesh point once the data is loaded.
        void SnapToNavMesh()
        {
            if (!m_Agent.enabled || m_Agent.isOnNavMesh)
                return;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(transform.position, out hit, 2f, NavMesh.AllAreas))
                m_Agent.Warp(hit.position);
        }

        /// <summary>
        /// Wakes the enemy straight into pursuit (scripted encounters). It holds still for
        /// <paramref name="holdSeconds"/> first (roar / emergence beat) so the player sees it coming.
        /// </summary>
        public void ForceAlert(float holdSeconds = 0f)
        {
            if (m_State == State.Dead)
                return;
            if (m_Player == null)
                m_Player = FindObjectOfType<PlayerHealth>();
            SnapToNavMesh();
            if (m_State == State.Idle)
                Alert();
            m_StunnedUntil = Mathf.Max(m_StunnedUntil, Time.time + holdSeconds);
            m_NextThink = Time.time;
        }

        void Update()
        {
            if (m_State == State.Dead)
                return;

            if (m_Player == null || m_Player.isDead)
            {
                if (m_State != State.Idle)
                    EnterIdle();
                UpdateAnimator();
                return;
            }

            var playerFeet = PlayerFeet();
            var flatDist = FlatDistance(transform.position, playerFeet);

            if (Time.time >= m_NextThink)
            {
                m_NextThink = Time.time + m_ThinkInterval;
                Think(playerFeet, flatDist);
            }

            if (m_State == State.Attack)
            {
                if (m_AttackRoutine == null)
                    FaceTowards(playerFeet);
                if (Time.time >= m_NextAttack && Time.time >= m_StunnedUntil && m_AttackRoutine == null)
                    m_AttackRoutine = StartCoroutine(AttackSwing());
            }

            if (m_Agent.enabled && m_Agent.isOnNavMesh)
                m_Agent.isStopped = m_State != State.Chase || Time.time < m_StunnedUntil;

            UpdateAnimator();
        }

        void Think(Vector3 playerFeet, float flatDist)
        {
            switch (m_State)
            {
                case State.Idle:
                    if (flatDist <= m_DetectRange && HasLineOfSight())
                        Alert();
                    break;
                case State.Chase:
                    if (flatDist > m_LoseRange)
                        EnterIdle();
                    else if (flatDist <= m_AttackRange)
                        m_State = State.Attack;
                    else if (m_Agent.enabled && m_Agent.isOnNavMesh)
                        m_Agent.SetDestination(playerFeet);
                    break;
                case State.Attack:
                    if (flatDist > m_AttackRange * 1.3f && m_AttackRoutine == null)
                    {
                        m_State = State.Chase;
                        if (m_Agent.enabled && m_Agent.isOnNavMesh)
                            m_Agent.SetDestination(playerFeet);
                    }
                    break;
            }
        }

        void Alert()
        {
            m_State = State.Chase;
            Play(m_Voice == Voice.Brute ? BreachSfx.bruteRoar : m_Voice == Voice.Crawler ? BreachSfx.crawlerShriek : BreachSfx.enemyAlert, 1f);
        }

        void EnterIdle()
        {
            m_State = State.Idle;
            if (m_AttackRoutine != null)
            {
                StopCoroutine(m_AttackRoutine);
                m_AttackRoutine = null;
                EndSwingVisuals();
            }
            if (m_Agent.enabled && m_Agent.isOnNavMesh)
                m_Agent.ResetPath();
        }

        IEnumerator AttackSwing()
        {
            m_NextAttack = Time.time + m_AttackCooldown;
            if (m_Animator != null)
            {
                m_Animator.speed = m_AttackAnimSpeed;
                m_Animator.SetTrigger(k_Attack);
            }
            SetTelegraph(true);
            Play(m_Voice == Voice.Brute ? BreachSfx.bruteRoar : BreachSfx.enemyAttack, m_Voice == Voice.Brute ? 0.8f : 0.9f);
            yield return new WaitForSeconds(m_AttackHitDelay);
            SetTelegraph(false);
            // Damage once per swing, only if still alive and the player is still within reach.
            // (Stepping back during a long wind-up avoids the hit.)
            if (m_State != State.Dead && m_Player != null && !m_Player.isDead &&
                FlatDistance(transform.position, PlayerFeet()) <= m_AttackRange * 1.3f)
            {
                m_Player.TakeDamage(m_AttackDamage, transform.position + Vector3.up * m_EyeHeight, transform.forward);
            }
            yield return new WaitForSeconds(0.35f);
            if (m_Animator != null)
                m_Animator.speed = m_MoveAnimSpeed;
            m_AttackRoutine = null;
        }

        void EndSwingVisuals()
        {
            SetTelegraph(false);
            if (m_Animator != null)
                m_Animator.speed = m_MoveAnimSpeed;
        }

        void SetTelegraph(bool on)
        {
            if (m_TelegraphRenderer == null)
                return;
            m_TelegraphRenderer.GetPropertyBlock(m_Block);
            m_Block.SetColor(k_Emission, on ? m_TelegraphColor * m_TelegraphIntensity : m_TelegraphBase);
            m_TelegraphRenderer.SetPropertyBlock(m_Block);
        }

        void OnDamaged(float amount, Vector3 point)
        {
            if (m_State == State.Dead)
                return;
            if (m_State == State.Idle)
                Alert(); // being shot always alerts
            // The killing shot must not queue a hit reaction: it would win over the death transition
            // and leave the corpse standing.
            if (amount >= m_FlinchMinDamage && m_Health.health > 0f)
            {
                m_StunnedUntil = Mathf.Max(m_StunnedUntil, Time.time + m_HitStun);
                if (m_Animator != null && m_AttackRoutine == null)
                    m_Animator.SetTrigger(k_Hit);
            }
            // Shotgun pellets land in the same frame: one hit sound per burst.
            if (Time.time >= m_NextHitSound)
            {
                m_NextHitSound = Time.time + 0.08f;
                Play(BreachSfx.enemyHit, 0.8f);
            }
        }

        void OnDied()
        {
            m_State = State.Dead;
            if (m_AttackRoutine != null)
            {
                StopCoroutine(m_AttackRoutine);
                m_AttackRoutine = null;
            }
            SetTelegraph(false);
            if (m_Agent.enabled)
            {
                if (m_Agent.isOnNavMesh)
                {
                    m_Agent.isStopped = true;
                    m_Agent.ResetPath();
                }
                m_Agent.enabled = false;
            }
            if (m_Animator != null)
            {
                m_Animator.speed = 1f;
                m_Animator.SetFloat(k_Speed, 0f);
                m_Animator.ResetTrigger(k_Hit);
                m_Animator.ResetTrigger(k_Attack);
                m_Animator.SetTrigger(k_Dead);
                // Play the fall directly and keep animating even off-screen, so the body is always
                // lying down when the player looks at it.
                m_Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                m_Animator.CrossFadeInFixedTime("Die", 0.08f, 0, 0f);
            }
            Play(m_Voice == Voice.Brute ? BreachSfx.bruteRoar : BreachSfx.enemyDeath, 1f);
            StartCoroutine(DisableCollidersLater());
            StartCoroutine(DeathSequence());
        }

        /// <summary>
        /// Fall → lie on the floor → dissolve (particle burst while the body sinks into the floor) →
        /// removed. If the animation somehow leaves the body upright, it is tipped over in code.
        /// </summary>
        IEnumerator DeathSequence()
        {
            var head = FindBone("head.x");
            var standing = head != null ? head.position.y - transform.position.y : 0f;
            yield return new WaitForSeconds(1.3f);
            var visual = m_Animator != null ? m_Animator.transform : transform;
            if (head != null && standing > 0.2f && head.position.y - transform.position.y > standing * 0.45f)
            {
                // Safety net: topple backwards about the feet.
                var start = visual.localRotation;
                var t = 0f;
                while (t < 0.45f)
                {
                    t += Time.deltaTime;
                    var u = Mathf.SmoothStep(0f, 1f, t / 0.45f);
                    visual.localRotation = start * Quaternion.Euler(-85f * u, 0f, 0f);
                    yield return null;
                }
            }
            yield return new WaitForSeconds(Mathf.Max(0f, m_CorpseSeconds - 1.3f));

            var size = Mathf.Max(0.4f, visual.lossyScale.x);
            if (m_DeathFx != null)
            {
                var centre = head != null ? Vector3.Lerp(transform.position, head.position, 0.4f) : transform.position + Vector3.up * 0.4f * size;
                var fx = Instantiate(m_DeathFx, centre, Quaternion.identity);
                fx.transform.localScale = Vector3.one * size;
                fx.SetActive(true);
                Destroy(fx, 4f);
            }
            var from = transform.position;
            var sink = 0f;
            while (sink < m_SinkSeconds)
            {
                sink += Time.deltaTime;
                transform.position = from - Vector3.up * (1.3f * size * (sink / m_SinkSeconds));
                yield return null;
            }
            gameObject.SetActive(false);
        }

        Transform FindBone(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>())
                if (t.name == name) return t;
            return null;
        }

        IEnumerator DisableCollidersLater()
        {
            yield return new WaitForSeconds(m_DisableCollidersAfterDeath);
            foreach (var c in GetComponentsInChildren<Collider>())
                c.enabled = false; // corpse no longer blocks shots or the player
        }

        void UpdateAnimator()
        {
            if (m_Animator == null)
                return;
            if (m_AttackRoutine == null)
                m_Animator.speed = m_MoveAnimSpeed;
            var target = m_State == State.Chase && m_Agent.enabled ? m_Agent.velocity.magnitude / Mathf.Max(0.01f, m_ChaseSpeed) : 0f;
            m_AnimSpeed = Mathf.MoveTowards(m_AnimSpeed, target, Time.deltaTime * 4f);
            m_Animator.SetFloat(k_Speed, m_AnimSpeed);
        }

        bool HasLineOfSight()
        {
            var eye = transform.position + Vector3.up * m_EyeHeight;
            return !Physics.Linecast(eye, m_Player.head.position, m_SightBlockers, QueryTriggerInteraction.Ignore);
        }

        Vector3 PlayerFeet()
        {
            var head = m_Player.head.position;
            return new Vector3(head.x, m_Player.transform.position.y, head.z);
        }

        void FaceTowards(Vector3 target)
        {
            var dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f)
                return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), m_TurnSpeed * Time.deltaTime);
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        void Play(AudioClip clip, float volume)
        {
            if (m_Audio != null && clip != null)
                m_Audio.PlayOneShot(clip, volume);
        }
    }
}
