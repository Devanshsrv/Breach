using System;
using System.Collections;
using Breach.Combat;
using Breach.Player;
using Breach.Weapons;
using UnityEngine;
using UnityEngine.AI;

namespace Breach.Enemy
{
    /// <summary>
    /// SUBJECT ZERO, the containment boss. A readable state machine:
    ///   Dormant → Waking (stasis field breaks, roar) → loop of
    ///   Move (approach or reposition) → Slam (1.5 s wind-up, red ring on the floor, 30 damage in the ring)
    ///   or Volley (1.1 s chest charge, 1/3/3 slow energy orbs that can be dodged or shot down)
    ///   → a short gap. After every Slam it is winded (Recover): its chest core glows and takes ×3 damage.
    /// Heavy damage (Stagger Damage accumulated) staggers it. Weapons can't kill it (EnemyHealth floor):
    /// once the Breach Blaster is ready (<see cref="blasterReady"/>) its next Recover becomes EXPOSED
    /// (kneels, core white-hot, long window) — a Blaster hit then kills it. It also overloads into the
    /// exposed state if no slam has happened for a while, so the finisher can never be withheld.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(EnemyHealth))]
    [DisallowMultipleComponent]
    public class BossController : MonoBehaviour, IBlasterTarget
    {
        public enum State { Dormant, Waking, Moving, SlamWindup, Recover, Volley, Stagger, Exposed, Dying, Dead }

        [Header("Parts")]
        [SerializeField] Animator m_Animator;
        [SerializeField] AudioSource m_Audio;
        [SerializeField] Renderer[] m_BodyRenderers;
        [SerializeField] Transform m_Core;
        [SerializeField] Renderer m_CoreRenderer;
        [SerializeField] DamageZone m_CoreZone;
        [SerializeField] Light m_CoreLight;
        [SerializeField] Transform m_Muzzle;
        [SerializeField] BossProjectile m_ProjectileTemplate;
        [SerializeField] Transform m_SlamRing;
        [SerializeField] Renderer m_SlamRingRenderer;
        [SerializeField] GameObject m_ExposedFx;
        [SerializeField] GameObject m_StasisField;
        [SerializeField] Collider[] m_Colliders;

        [Header("Movement")]
        [SerializeField] float m_MoveSpeed = 1.6f;
        [SerializeField] float m_TurnSpeed = 110f;
        [SerializeField] Vector3[] m_Anchors;

        [Header("Slam")]
        [SerializeField] float m_SlamRange = 4.8f;
        [SerializeField] float m_SlamReach = 2.4f;
        [SerializeField] float m_SlamRadius = 3.6f;
        [SerializeField] float m_SlamDamage = 30f;
        [SerializeField] float m_SlamWindup = 1.5f;
        [SerializeField] float m_RecoverTime = 2.6f;

        [Header("Volley")]
        [SerializeField] float m_VolleyWindup = 1.1f;
        [SerializeField] float m_ProjectileSpeed = 7.5f;
        [SerializeField] float m_ProjectileDamage = 15f;
        [SerializeField] float m_SpreadDegrees = 13f;

        [Header("Pacing and vulnerability")]
        [SerializeField] Vector2 m_GapSeconds = new Vector2(1.3f, 2.3f);
        [SerializeField] float m_StaggerDamage = 240f;
        [SerializeField] float m_StaggerTime = 2.0f;
        [SerializeField] float m_ExposedTime = 10f;
        [SerializeField] float m_ForceExposeAfter = 16f;
        [Tooltip("Fraction of max health normal weapons can't go below.")]
        [SerializeField] float m_WeaponFloor = 0.1f;
        [SerializeField] float m_CoreMultiplier = 1.5f;
        [SerializeField] float m_CoreMultiplierOpen = 3f;
        [SerializeField] float m_BlasterChipDamage = 150f;

        [Header("Colours")]
        [SerializeField] Color m_CoreIdle = new Color(0.2f, 0.9f, 1.4f);
        [SerializeField] Color m_CoreCharging = new Color(4f, 1.2f, 0.2f);
        [SerializeField] Color m_CoreOpen = new Color(4f, 2.2f, 0.6f);
        [SerializeField] Color m_CoreExposed = new Color(6f, 6f, 7f);

        static readonly int k_Emission = Shader.PropertyToID("_EmissionColor");
        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        NavMeshAgent m_Agent;
        EnemyHealth m_Health;
        PlayerHealth m_Player;
        MaterialPropertyBlock m_Block;
        Coroutine m_Brain;
        State m_State = State.Dormant;
        float m_DamageSinceStagger, m_FlashUntil, m_ReadySince = -1f, m_LastSlamOrExpose, m_ExposedUntil;
        int m_AttackCount;
        string m_CurrentAnim;

        public State state => m_State;
        public bool blasterReady { get; private set; }
        public bool isExposed => m_State == State.Exposed;
        public bool isDefeated => m_State == State.Dying || m_State == State.Dead;
        public float healthFraction => m_Health.health / m_Health.maxHealth;
        public int phase => healthFraction > 0.66f ? 1 : healthFraction > 0.36f ? 2 : 3;

        public event Action woke, exposedStarted, exposedEnded, defeated;

        // ---- IBlasterTarget
        public Vector3 aimPoint => m_Core != null ? m_Core.position : transform.position + Vector3.up * 2f;
        public bool isTargetable => m_State != State.Dormant && !isDefeated;

        void Awake()
        {
            m_Agent = GetComponent<NavMeshAgent>();
            m_Health = GetComponent<EnemyHealth>();
            m_Block = new MaterialPropertyBlock();
            m_Agent.speed = m_MoveSpeed;
            m_Agent.angularSpeed = 0f; // we turn it ourselves, slowly and readably
            m_Agent.updateRotation = false;
            m_Agent.isStopped = true;
            m_Health.minHealth = m_Health.maxHealth * m_WeaponFloor;
            if (m_CoreZone != null) m_CoreZone.multiplier = m_CoreMultiplier;
            if (m_SlamRing != null) m_SlamRing.gameObject.SetActive(false);
            if (m_ExposedFx != null) m_ExposedFx.SetActive(false);
            if (m_CoreLight != null) m_CoreLight.enabled = false;
            SetCore(m_CoreIdle * 0.25f);
        }

        void OnEnable()
        {
            m_Health.damaged += OnDamaged;
            BreachBlaster.Register(this);
        }

        void OnDisable()
        {
            m_Health.damaged -= OnDamaged;
            BreachBlaster.Unregister(this);
        }

        void Start()
        {
            m_Player = FindObjectOfType<PlayerHealth>();
            Anim("Stunned", 0f);
            if (m_Animator != null) m_Animator.speed = 0f; // frozen, hunched in stasis
            NavMeshHit hit;
            if (NavMesh.SamplePosition(transform.position, out hit, 2f, NavMesh.AllAreas)) m_Agent.Warp(hit.position);
        }

        // ================================================================ public control
        /// <summary>Starts the fight: the stasis field fails and Subject Zero rises.</summary>
        public void Wake()
        {
            if (m_State != State.Dormant) return;
            m_Brain = StartCoroutine(WakeRoutine());
        }

        /// <summary>The encounter tells the boss the Blaster is charged: its next opening becomes EXPOSED.</summary>
        public void SetBlasterReady(bool ready)
        {
            blasterReady = ready;
            m_ReadySince = ready ? Time.time : -1f;
        }

        public bool OnBlasterHit(Vector3 point)
        {
            if (m_State == State.Dormant || isDefeated) return false;
            if (m_State == State.Exposed)
            {
                Defeat();
                return true;
            }
            // Not exposed: it hurts and staggers, but can't finish it.
            m_Health.TakeDamageDirect(m_BlasterChipDamage, point, Vector3.forward);
            Interrupt(StaggerRoutine(m_StaggerTime * 1.2f));
            return true;
        }

        // ================================================================ brain
        IEnumerator WakeRoutine()
        {
            m_State = State.Waking;
            if (m_StasisField != null) StartCoroutine(BreakStasis());
            Play(BreachSfx.glassShatter, 1f);
            yield return new WaitForSeconds(0.6f);
            if (m_Animator != null) m_Animator.speed = 1f;
            Anim("Roar", 0.25f);
            Play(BreachSfx.bossRoar, 1f);
            SetCore(m_CoreIdle);
            woke?.Invoke();
            yield return new WaitForSeconds(2.4f);
            m_LastSlamOrExpose = Time.time;
            m_Brain = StartCoroutine(BrainRoutine());
        }

        IEnumerator BreakStasis()
        {
            var r = m_StasisField.GetComponentInChildren<Renderer>();
            for (var i = 0; i < 6; i++)
            {
                if (r != null) r.enabled = i % 2 == 0;
                yield return new WaitForSeconds(0.07f);
            }
            m_StasisField.SetActive(false);
        }

        IEnumerator BrainRoutine()
        {
            while (true)
            {
                // Overload: the finisher window can't be withheld by never getting close.
                if (blasterReady && Time.time - Mathf.Max(m_LastSlamOrExpose, m_ReadySince) > m_ForceExposeAfter)
                {
                    yield return ExposedRoutine(true);
                    continue;
                }

                m_State = State.Moving;
                var reposition = m_AttackCount > 0 && m_AttackCount % 3 == 2 && m_Anchors != null && m_Anchors.Length > 0;
                var target = reposition ? FarthestAnchorFromPlayer() : PlayerFeet();
                var moveFor = reposition ? 4.5f : UnityEngine.Random.Range(1.8f, 3.2f);
                m_Agent.isStopped = false;
                while (moveFor > 0f)
                {
                    if (!reposition) target = PlayerFeet();
                    if (m_Agent.isOnNavMesh) m_Agent.SetDestination(target);
                    Face(reposition ? m_Agent.steeringTarget : PlayerFeet(), m_TurnSpeed);
                    var d = PlanarDistance(PlayerFeet());
                    if (!reposition && d <= m_SlamRange * 0.8f) break;
                    if (reposition && PlanarDistance(target) < 0.8f) break;
                    AnimMove(m_Agent.velocity.magnitude);
                    moveFor -= Time.deltaTime;
                    yield return null;
                }
                StopMoving();

                if (PlanarDistance(PlayerFeet()) <= m_SlamRange)
                    yield return SlamRoutine();
                else
                    yield return VolleyRoutine();
                m_AttackCount++;

                // Breathing room between attacks.
                var gap = UnityEngine.Random.Range(m_GapSeconds.x, m_GapSeconds.y) * (phase == 3 ? 0.75f : 1f);
                m_State = State.Moving;
                Anim("Idle", 0.2f);
                while (gap > 0f)
                {
                    Face(PlayerFeet(), m_TurnSpeed);
                    gap -= Time.deltaTime;
                    yield return null;
                }
            }
        }

        IEnumerator SlamRoutine()
        {
            m_State = State.SlamWindup;
            var windup = m_SlamWindup * (phase == 3 ? 0.85f : 1f);
            Anim("Slam", 0.15f);
            Play(BreachSfx.bruteRoar, 0.8f);
            var ring = m_SlamRing;
            if (ring != null) ring.gameObject.SetActive(true);
            var t = 0f;
            while (t < windup)
            {
                // It tracks the player for the first 60% of the wind-up, then commits.
                if (t < windup * 0.6f) Face(PlayerFeet(), m_TurnSpeed * 1.4f);
                var u = t / windup;
                if (ring != null)
                {
                    ring.position = SlamCenter() + Vector3.up * 0.03f;
                    var s = Mathf.Lerp(0.3f, 1f, u) * m_SlamRadius * 2f;
                    ring.localScale = new Vector3(s, ring.localScale.y, s);
                    SetRing(new Color(1f, 0.1f, 0.05f, Mathf.Lerp(0.25f, 0.85f, u) * (0.75f + 0.25f * Mathf.Sin(t * 30f))));
                }
                SetCore(Color.Lerp(m_CoreIdle, m_CoreCharging, u));
                t += Time.deltaTime;
                yield return null;
            }
            // Impact.
            Play(BreachSfx.bossSlam, 1f);
            var center = SlamCenter();
            if (m_Player != null && !m_Player.isDead)
            {
                var p = m_Player.head.position;
                var flat = new Vector2(p.x - center.x, p.z - center.z);
                if (flat.magnitude <= m_SlamRadius && p.y - center.y < 3f)
                    m_Player.TakeDamage(m_SlamDamage, p, (p - center).normalized);
            }
            if (ring != null) SetRing(new Color(1f, 0.8f, 0.5f, 1f));
            yield return new WaitForSeconds(0.12f);
            if (ring != null) ring.gameObject.SetActive(false);
            m_LastSlamOrExpose = Time.time;

            // Winded after the slam: the opening (or, with the Blaster ready, the real opening).
            if (blasterReady)
            {
                yield return ExposedRoutine(false);
                yield break;
            }
            m_State = State.Recover;
            Anim("Hit", 0.1f);
            if (m_CoreZone != null) m_CoreZone.multiplier = m_CoreMultiplierOpen;
            var r = 0f;
            while (r < m_RecoverTime)
            {
                SetCore(m_CoreOpen * (0.7f + 0.3f * Mathf.Sin(r * 9f)));
                r += Time.deltaTime;
                if (r > 0.7f && m_CurrentAnim == "Hit") Anim("Idle", 0.3f);
                yield return null;
            }
            if (m_CoreZone != null) m_CoreZone.multiplier = m_CoreMultiplier;
            SetCore(m_CoreIdle);
        }

        IEnumerator VolleyRoutine()
        {
            m_State = State.Volley;
            var windup = m_VolleyWindup * (phase == 3 ? 0.85f : 1f);
            Anim("Shoot", 0.15f);
            Play(BreachSfx.bossOrbCharge, 0.9f);
            var t = 0f;
            while (t < windup)
            {
                Face(PlayerFeet(), m_TurnSpeed * 1.5f);
                SetCore(Color.Lerp(m_CoreIdle, m_CoreCharging, t / windup) * (0.8f + 0.2f * Mathf.Sin(t * 40f)));
                t += Time.deltaTime;
                yield return null;
            }
            var count = phase == 1 ? 1 : 3;
            var speed = m_ProjectileSpeed * (phase == 3 ? 1.15f : 1f);
            var origin = m_Muzzle != null ? m_Muzzle.position : aimPoint;
            var aim = (m_Player.head.position - Vector3.up * 0.45f) - origin;
            for (var i = 0; i < count; i++)
            {
                var yaw = count == 1 ? 0f : (i - 1) * m_SpreadDegrees;
                var dir = Quaternion.AngleAxis(yaw, Vector3.up) * aim.normalized;
                Fire(origin, dir, speed);
            }
            Play(BreachSfx.bossOrbFire, 1f);
            SetCore(m_CoreIdle);
            yield return new WaitForSeconds(0.9f);
        }

        IEnumerator StaggerRoutine(float seconds)
        {
            m_State = State.Stagger;
            StopMoving();
            if (m_SlamRing != null) m_SlamRing.gameObject.SetActive(false);
            Anim("Hit", 0.05f);
            Play(BreachSfx.bruteRoar, 0.7f);
            if (m_CoreZone != null) m_CoreZone.multiplier = m_CoreMultiplierOpen;
            var t = 0f;
            while (t < seconds)
            {
                SetCore(m_CoreOpen * (0.6f + 0.4f * Mathf.Sin(t * 12f)));
                if (t > 0.6f && m_CurrentAnim == "Hit") Anim("Stunned", 0.2f);
                t += Time.deltaTime;
                yield return null;
            }
            if (m_CoreZone != null) m_CoreZone.multiplier = m_CoreMultiplier;
            SetCore(m_CoreIdle);
            Anim("Idle", 0.25f);
            m_Brain = StartCoroutine(BrainRoutine());
        }

        IEnumerator ExposedRoutine(bool overload)
        {
            m_State = State.Exposed;
            StopMoving();
            if (overload)
            {
                // Telegraphed overload: it shudders and roars before it drops.
                Anim("Roar", 0.2f);
                Play(BreachSfx.bossRoar, 0.9f);
                yield return new WaitForSeconds(1.0f);
            }
            Anim("Stunned", 0.2f);
            m_ExposedUntil = Time.time + m_ExposedTime;
            if (m_ExposedFx != null) m_ExposedFx.SetActive(true);
            if (m_CoreLight != null) m_CoreLight.enabled = true;
            if (m_CoreZone != null) m_CoreZone.multiplier = m_CoreMultiplierOpen;
            exposedStarted?.Invoke();
            var nextLoop = Time.time + 2.8f;
            while (Time.time < m_ExposedUntil)
            {
                var pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 7f);
                SetCore(m_CoreExposed * pulse);
                if (m_CoreLight != null) m_CoreLight.intensity = 2.5f * pulse;
                if (Time.time >= nextLoop) { Anim("Stunned", 0.25f, true); nextLoop = Time.time + 2.8f; }
                yield return null;
            }
            // Missed the window: it recovers, angrier, and will expose again after its next slam.
            if (m_ExposedFx != null) m_ExposedFx.SetActive(false);
            if (m_CoreLight != null) m_CoreLight.enabled = false;
            if (m_CoreZone != null) m_CoreZone.multiplier = m_CoreMultiplier;
            exposedEnded?.Invoke();
            m_LastSlamOrExpose = Time.time;
            Anim("Roar", 0.25f);
            Play(BreachSfx.bossRoar, 0.8f);
            SetCore(m_CoreIdle);
            yield return new WaitForSeconds(1.6f);
        }

        void Defeat()
        {
            if (isDefeated) return;
            if (m_Brain != null) StopCoroutine(m_Brain);
            StopAllCoroutines();
            StartCoroutine(DefeatRoutine());
        }

        IEnumerator DefeatRoutine()
        {
            m_State = State.Dying;
            StopMoving();
            if (m_SlamRing != null) m_SlamRing.gameObject.SetActive(false);
            if (m_ExposedFx != null) m_ExposedFx.SetActive(false);
            Anim("Die", 0.1f);
            Play(BreachSfx.bossRoar, 1f);
            m_Agent.enabled = false;
            // The core overloads: flares white, then burns out.
            var t = 0f;
            while (t < 1.6f)
            {
                var u = t / 1.6f;
                SetCore(m_CoreExposed * (1f + 2f * Mathf.Sin(u * Mathf.PI)));
                if (m_Core != null) m_Core.localScale = Vector3.one * Mathf.Lerp(1f, 1.8f, Mathf.Sin(u * Mathf.PI));
                if (m_CoreLight != null) { m_CoreLight.enabled = true; m_CoreLight.intensity = 6f * Mathf.Sin(u * Mathf.PI); }
                t += Time.deltaTime;
                yield return null;
            }
            if (m_Core != null) m_Core.localScale = Vector3.one * 0.6f;
            SetCore(Color.black);
            if (m_CoreLight != null) m_CoreLight.enabled = false;
            if (m_Colliders != null) foreach (var c in m_Colliders) if (c != null) c.enabled = false;
            m_State = State.Dead;
            m_Health.Kill();
            defeated?.Invoke();
        }

        void Interrupt(IEnumerator routine)
        {
            if (isDefeated || m_State == State.Dormant || m_State == State.Waking) return;
            StopAllCoroutines();
            if (m_CoreZone != null) m_CoreZone.multiplier = m_CoreMultiplier;
            if (m_ExposedFx != null && m_State != State.Exposed) m_ExposedFx.SetActive(false);
            m_Brain = StartCoroutine(routine);
        }

        // ================================================================ damage feedback
        void OnDamaged(float amount, Vector3 point)
        {
            if (isDefeated) return;
            m_FlashUntil = Time.time + 0.07f;
            if (m_State == State.Exposed || m_State == State.Stagger || m_State == State.Waking || m_State == State.Dormant) return;
            m_DamageSinceStagger += amount;
            if (m_DamageSinceStagger >= m_StaggerDamage && m_State != State.SlamWindup)
            {
                m_DamageSinceStagger = 0f;
                Interrupt(StaggerRoutine(m_StaggerTime));
            }
        }

        void LateUpdate()
        {
            if (m_BodyRenderers == null) return;
            var flash = Time.time < m_FlashUntil;
            foreach (var r in m_BodyRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(k_Emission, flash ? new Color(1.2f, 0.25f, 0.2f) : (m_State == State.Exposed ? new Color(0.35f, 0.35f, 0.45f) : new Color(0.06f, 0.1f, 0.16f)));
                r.SetPropertyBlock(m_Block);
            }
        }

        // ================================================================ helpers
        void Fire(Vector3 origin, Vector3 dir, float speed)
        {
            if (m_ProjectileTemplate == null) return;
            var p = Instantiate(m_ProjectileTemplate, origin, Quaternion.LookRotation(dir));
            p.gameObject.SetActive(true);
            p.Launch(dir, speed, m_ProjectileDamage, m_Player);
        }

        Vector3 PlayerFeet()
        {
            if (m_Player == null) return transform.position;
            var h = m_Player.head.position;
            return new Vector3(h.x, transform.position.y, h.z);
        }

        Vector3 SlamCenter() => transform.position + transform.forward * m_SlamReach;

        float PlanarDistance(Vector3 p)
        {
            var d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        Vector3 FarthestAnchorFromPlayer()
        {
            var best = transform.position;
            var bestD = -1f;
            var pf = PlayerFeet();
            foreach (var a in m_Anchors)
            {
                var d = (a - pf).sqrMagnitude;
                if (d > bestD && (a - transform.position).sqrMagnitude > 4f) { bestD = d; best = a; }
            }
            return best;
        }

        void Face(Vector3 target, float degPerSec)
        {
            var d = target - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), degPerSec * Time.deltaTime);
        }

        void StopMoving()
        {
            if (m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                m_Agent.isStopped = true;
                m_Agent.ResetPath();
            }
            AnimMove(0f);
        }

        void AnimMove(float speed)
        {
            var want = speed > 0.2f ? "Walk" : "Idle";
            if (m_CurrentAnim != want && (m_CurrentAnim == "Walk" || m_CurrentAnim == "Idle" || m_CurrentAnim == null || m_State == State.Moving))
                Anim(want, 0.25f);
        }

        void Anim(string state, float fade, bool restart = false)
        {
            if (m_Animator == null || (!restart && m_CurrentAnim == state)) return;
            m_CurrentAnim = state;
            m_Animator.CrossFadeInFixedTime(state, fade, 0, restart ? 0f : 0f);
        }

        void SetCore(Color emission)
        {
            if (m_CoreRenderer == null) return;
            m_CoreRenderer.GetPropertyBlock(m_Block);
            m_Block.SetColor(k_Emission, emission);
            m_CoreRenderer.SetPropertyBlock(m_Block);
        }

        void SetRing(Color c)
        {
            if (m_SlamRingRenderer == null) return;
            m_SlamRingRenderer.GetPropertyBlock(m_Block);
            m_Block.SetColor(k_BaseColor, c);
            m_SlamRingRenderer.SetPropertyBlock(m_Block);
        }

        void Play(AudioClip clip, float volume)
        {
            if (m_Audio != null && clip != null) m_Audio.PlayOneShot(clip, volume);
        }
    }
}
