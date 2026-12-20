using Breach.Combat;
using Breach.Interaction;
using Breach.Player;
using UnityEngine;

namespace Breach.Hazards
{
    /// <summary>
    /// A readable environmental hazard volume (box in local space, tested against the player's head).
    /// - Constant: hurts the whole time it is live (live current, toxic gas).
    /// - Cycle: rest → warning (lamps blink, warning sound/particles) → active burst (damage) → rest
    ///   (steam vents). The warning always comes first, so the player can time a crossing.
    /// The first time the player comes within Warn Margin of a live hazard a hint message names the
    /// danger and how to deal with it. <see cref="Neutralize"/> switches it off for good (stops
    /// particles, fades its light, silences it, hides "live" visuals).
    /// </summary>
    [DisallowMultipleComponent]
    public class HazardZone : MonoBehaviour
    {
        public enum Mode { Constant, Cycle }
        public enum Kind { Electrical, Steam, Contamination }

        [SerializeField] Mode m_Mode = Mode.Constant;
        [SerializeField] Kind m_Kind = Kind.Electrical;
        [SerializeField] Vector3 m_ZoneCenter = new Vector3(0f, 1.2f, 0f);
        [SerializeField] Vector3 m_ZoneHalfExtents = new Vector3(1f, 1.4f, 1f);
        [SerializeField] float m_Damage = 10f;
        [SerializeField] float m_DamageInterval = 0.5f;

        [Header("Cycle")]
        [SerializeField] float m_Period = 5f;
        [SerializeField] float m_WarnTime = 1.2f;
        [SerializeField] float m_ActiveTime = 1.5f;
        [SerializeField] float m_Offset;

        [Header("Feedback")]
        [SerializeField] ParticleSystem[] m_ActiveParticles;
        [SerializeField] ParticleSystem[] m_WarnParticles;
        [SerializeField] Renderer[] m_WarnLamps;
        [SerializeField] Material m_LampIdle;
        [SerializeField] Material m_LampWarn;
        [SerializeField] Material m_LampSafe;
        [SerializeField] Light m_Light;
        [SerializeField] AudioSource m_Audio;
        [SerializeField] GameObject[] m_LiveOnly;
        [SerializeField] float m_FadeSeconds = 2.5f;

        [Header("Hint")]
        [SerializeField] float m_WarnMargin = 1.8f;
        [SerializeField] string m_HintTitle;
        [SerializeField] string m_HintBody;

        PlayerHealth m_Player;
        float m_NextDamage, m_NextCrackle, m_FadeStart = -1f, m_LightStart;
        int m_Phase = -1; // 0 rest, 1 warn, 2 active
        bool m_Hinted;

        public bool isLive { get; private set; } = true;
        public bool isDamaging => isLive && (m_Mode == Mode.Constant || m_Phase == 2);
        public Kind kind => m_Kind;

        void Start()
        {
            m_Player = FindObjectOfType<PlayerHealth>();
            if (m_Light != null) m_LightStart = m_Light.intensity;
            if (m_Audio != null && m_Mode == Mode.Constant)
            {
                m_Audio.clip = m_Kind == Kind.Contamination ? BreachSfx.gasHiss : BreachSfx.electricHum;
                m_Audio.loop = true;
                m_Audio.Play();
            }
            if (m_Mode == Mode.Constant) SetParticles(m_ActiveParticles, true);
            else { SetParticles(m_ActiveParticles, false); SetParticles(m_WarnParticles, false); }
        }

        void Update()
        {
            if (!isLive)
            {
                FadeOut();
                return;
            }
            if (m_Mode == Mode.Cycle) UpdateCycle();
            else if (m_Kind == Kind.Electrical && m_Audio != null && Time.time >= m_NextCrackle)
            {
                m_NextCrackle = Time.time + Random.Range(0.35f, 1.4f);
                m_Audio.PlayOneShot(BreachSfx.sparkCrackle, Random.Range(0.5f, 1f));
            }

            if (m_Player == null || m_Player.isDead) return;
            var head = m_Player.head.position;
            if (!m_Hinted && Inside(head, m_WarnMargin))
            {
                m_Hinted = true;
                Breach.World.RoomTaskHud.Highlight(); // the room task panel names the danger and the fix
            }
            if (isDamaging && Time.time >= m_NextDamage && Inside(head, 0f))
            {
                m_NextDamage = Time.time + m_DamageInterval;
                m_Player.TakeDamage(m_Damage, head, Vector3.up);
                if (m_Kind == Kind.Electrical && m_Audio != null) m_Audio.PlayOneShot(BreachSfx.sparkCrackle, 1f);
            }
        }

        void UpdateCycle()
        {
            var t = Mathf.Repeat(Time.time + m_Offset, m_Period);
            var rest = m_Period - m_WarnTime - m_ActiveTime;
            var phase = t < rest ? 0 : (t < rest + m_WarnTime ? 1 : 2);
            if (phase != m_Phase)
            {
                m_Phase = phase;
                SetParticles(m_WarnParticles, phase == 1);
                SetParticles(m_ActiveParticles, phase == 2);
                if (m_Audio != null)
                {
                    if (phase == 1) m_Audio.PlayOneShot(BreachSfx.steamWarn, 0.8f);
                    else if (phase == 2) m_Audio.PlayOneShot(BreachSfx.steamBurst, 1f);
                }
                if (phase != 1) InteractionUtil.SetMaterial(m_WarnLamps, m_LampIdle);
            }
            if (phase == 1) // blink while warning
                InteractionUtil.SetMaterial(m_WarnLamps, (t * 6f) % 1f < 0.5f ? m_LampWarn : m_LampIdle);
        }

        public bool Inside(Vector3 world, float margin)
        {
            var local = transform.InverseTransformPoint(world) - m_ZoneCenter;
            return Mathf.Abs(local.x) <= m_ZoneHalfExtents.x + margin && Mathf.Abs(local.y) <= m_ZoneHalfExtents.y + margin
                && Mathf.Abs(local.z) <= m_ZoneHalfExtents.z + margin;
        }

        /// <summary>Switches the hazard off permanently.</summary>
        public void Neutralize()
        {
            if (!isLive) return;
            isLive = false;
            m_FadeStart = Time.time;
            SetParticles(m_ActiveParticles, false);
            SetParticles(m_WarnParticles, false);
            InteractionUtil.SetMaterial(m_WarnLamps, m_LampSafe != null ? m_LampSafe : m_LampIdle);
            if (m_LiveOnly != null) foreach (var g in m_LiveOnly) if (g != null) g.SetActive(false);
        }

        void FadeOut()
        {
            if (m_FadeStart < 0f) return;
            var u = Mathf.Clamp01((Time.time - m_FadeStart) / Mathf.Max(0.01f, m_FadeSeconds));
            if (m_Light != null) m_Light.intensity = Mathf.Lerp(m_LightStart, 0f, u);
            if (m_Audio != null) m_Audio.volume = 1f - u;
            if (u >= 1f)
            {
                if (m_Light != null) m_Light.enabled = false;
                if (m_Audio != null) m_Audio.Stop();
                m_FadeStart = -1f;
            }
        }

        static void SetParticles(ParticleSystem[] systems, bool on)
        {
            if (systems == null) return;
            foreach (var p in systems)
            {
                if (p == null) continue;
                if (on) { if (!p.isPlaying) p.Play(true); }
                else if (p.isPlaying) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = m_Kind == Kind.Electrical ? new Color(0.4f, 0.6f, 1f, 0.35f) : m_Kind == Kind.Steam ? new Color(1f, 1f, 1f, 0.3f) : new Color(0.4f, 1f, 0.2f, 0.3f);
            Gizmos.DrawCube(m_ZoneCenter, m_ZoneHalfExtents * 2f);
        }
#endif
    }
}
