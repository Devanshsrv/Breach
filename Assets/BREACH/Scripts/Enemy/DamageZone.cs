using Breach.Combat;
using UnityEngine;

namespace Breach.Enemy
{
    /// <summary>
    /// A weak point on an enemy (its own collider, child of the enemy). Weapons find the nearest
    /// IDamageable with GetComponentInParent, so a hit on this collider lands here first and is
    /// multiplied, bypassing the enemy's armour.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [DisallowMultipleComponent]
    public class DamageZone : MonoBehaviour, IDamageable
    {
        [SerializeField] EnemyHealth m_Health;
        [SerializeField] float m_Multiplier = 2.5f;

        public bool isDead => m_Health == null || m_Health.isDead;

        /// <summary>Damage multiplier; the boss raises it while its core is exposed after an attack.</summary>
        public float multiplier { get => m_Multiplier; set => m_Multiplier = value; }

        void Awake()
        {
            if (m_Health == null)
                m_Health = GetComponentInParent<EnemyHealth>();
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitDirection)
        {
            if (m_Health != null)
                m_Health.TakeDamageDirect(amount * m_Multiplier, hitPoint, hitDirection);
        }
    }
}
