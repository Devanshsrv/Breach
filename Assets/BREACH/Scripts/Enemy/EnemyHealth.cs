using System;
using Breach.Combat;
using UnityEngine;

namespace Breach.Enemy
{
    /// <summary>Enemy hit points. Rifle raycasts find this via GetComponentInParent on any enemy collider.</summary>
    [DisallowMultipleComponent]
    public class EnemyHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] float m_MaxHealth = 100f;
        [Tooltip("Multiplier on normal hits (armour). Weak points (DamageZone) bypass it.")]
        [SerializeField] float m_DamageMultiplier = 1f;
        [Tooltip("Weapon damage can't take health below this (0 = the enemy can die normally). The boss uses it so only the Breach Blaster can finish it.")]
        [SerializeField] float m_MinHealth = 0f;

        float m_Health;

        public float maxHealth => m_MaxHealth;
        public float health => m_Health;
        public float minHealth { get => m_MinHealth; set => m_MinHealth = Mathf.Max(0f, value); }
        public bool isDead { get; private set; }

        /// <summary>(damage amount, hit point)</summary>
        public event Action<float, Vector3> damaged;
        public event Action died;

        void Awake() => m_Health = m_MaxHealth;

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitDirection)
            => TakeDamageDirect(amount * m_DamageMultiplier, hitPoint, hitDirection);

        /// <summary>Applies damage without the armour multiplier (used by weak points).</summary>
        public void TakeDamageDirect(float amount, Vector3 hitPoint, Vector3 hitDirection)
        {
            if (isDead || amount <= 0f)
                return;
            m_Health = Mathf.Max(m_MinHealth, m_Health - amount);
            damaged?.Invoke(amount, hitPoint);
            if (m_Health <= 0f)
            {
                isDead = true;
                died?.Invoke();
            }
        }

        /// <summary>Kills outright, ignoring the health floor (boss finisher, encounter clean-up).</summary>
        public void Kill()
        {
            if (isDead)
                return;
            m_Health = 0f;
            isDead = true;
            died?.Invoke();
        }
    }
}
