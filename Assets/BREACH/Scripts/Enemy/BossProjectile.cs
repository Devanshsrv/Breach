using Breach.Combat;
using Breach.Player;
using UnityEngine;

namespace Breach.Enemy
{
    /// <summary>
    /// Subject Zero's energy orb: a slow, bright sphere that flies straight. It hurts the player on
    /// contact (head-to-feet capsule test), bursts on walls, and can be shot down with the rifle or
    /// shotgun (it is an IDamageable on the Enemy layer). No physics forces, no allocations per frame.
    /// </summary>
    public class BossProjectile : MonoBehaviour, IDamageable
    {
        [SerializeField] float m_HitRadius = 0.42f;
        [SerializeField] float m_Lifetime = 6f;
        [SerializeField] LayerMask m_WorldMask = 1;
        [SerializeField] GameObject m_BurstTemplate;

        Vector3 m_Dir;
        float m_Speed, m_Damage, m_DieAt;
        PlayerHealth m_Player;
        bool m_Done;

        public bool isDead => m_Done;

        public void Launch(Vector3 dir, float speed, float damage, PlayerHealth player)
        {
            m_Dir = dir.normalized;
            m_Speed = speed;
            m_Damage = damage;
            m_Player = player;
            m_DieAt = Time.time + m_Lifetime;
        }

        void Update()
        {
            if (m_Done) return;
            var step = m_Speed * Time.deltaTime;
            if (Physics.Raycast(transform.position, m_Dir, out var hit, step + 0.15f, m_WorldMask, QueryTriggerInteraction.Ignore))
            {
                Burst(hit.point);
                return;
            }
            transform.position += m_Dir * step;
            transform.Rotate(0f, 0f, 360f * Time.deltaTime, Space.Self);
            if (m_Player != null && !m_Player.isDead)
            {
                var head = m_Player.head.position;
                var feet = new Vector3(head.x, head.y - 1.3f, head.z);
                if (DistanceToSegment(transform.position, feet, head) <= m_HitRadius)
                {
                    m_Player.TakeDamage(m_Damage, transform.position, m_Dir);
                    Burst(transform.position);
                    return;
                }
            }
            if (Time.time >= m_DieAt) Burst(transform.position);
        }

        /// <summary>Shot down by the player.</summary>
        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitDirection) => Burst(transform.position);

        void Burst(Vector3 at)
        {
            if (m_Done) return;
            m_Done = true;
            AudioSource.PlayClipAtPoint(BreachSfx.enemyHit, at, 0.8f);
            if (m_BurstTemplate != null)
            {
                var b = Instantiate(m_BurstTemplate, at, Quaternion.identity);
                b.SetActive(true);
                Destroy(b, 1.2f);
            }
            Destroy(gameObject);
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }
    }
}
