using Breach.Combat;
using Breach.Player;
using UnityEngine;

namespace Breach.World
{
    /// <summary>
    /// One-shot scare event: when the player's head enters the zone, a loose ceiling panel creaks,
    /// drops ahead of them with sparks and clangs on the floor. Harmless (it never damages), the body
    /// goes back to kinematic once it has settled so it costs nothing afterwards.
    /// </summary>
    public class FallingProp : MonoBehaviour
    {
        [SerializeField] Vector3 m_ZoneCenter = new Vector3(0f, 1.2f, 0f);
        [SerializeField] Vector3 m_ZoneHalfExtents = new Vector3(1.5f, 1.6f, 1.5f);
        [SerializeField] Rigidbody m_Body;
        [SerializeField] ParticleSystem m_Sparks;
        [SerializeField] float m_SettleSeconds = 4f;

        PlayerHealth m_Player;
        float m_NextCheck, m_FiredAt = -1f;
        bool m_Clanged;

        public bool fired => m_FiredAt >= 0f;

        void Start()
        {
            m_Player = FindObjectOfType<PlayerHealth>();
            if (m_Body != null) m_Body.isKinematic = true;
        }

        void Update()
        {
            if (fired)
            {
                var t = Time.time - m_FiredAt;
                if (!m_Clanged && t > 0.55f)
                {
                    m_Clanged = true;
                    AudioSource.PlayClipAtPoint(BreachSfx.clang, m_Body.position, 1f);
                }
                if (t > m_SettleSeconds && !m_Body.isKinematic) m_Body.isKinematic = true;
                return;
            }
            if (Time.time < m_NextCheck || m_Player == null || m_Body == null) return;
            m_NextCheck = Time.time + 0.15f;
            var local = transform.InverseTransformPoint(m_Player.head.position) - m_ZoneCenter;
            if (Mathf.Abs(local.x) > m_ZoneHalfExtents.x || Mathf.Abs(local.y) > m_ZoneHalfExtents.y || Mathf.Abs(local.z) > m_ZoneHalfExtents.z) return;
            Fire();
        }

        public void Fire()
        {
            if (fired) return;
            m_FiredAt = Time.time;
            m_Body.isKinematic = false;
            m_Body.AddTorque(new Vector3(0.6f, 0f, 0.4f), ForceMode.VelocityChange);
            if (m_Sparks != null) m_Sparks.Play(true);
            AudioSource.PlayClipAtPoint(BreachSfx.sparkCrackle, m_Body.position, 1f);
        }
    }
}
