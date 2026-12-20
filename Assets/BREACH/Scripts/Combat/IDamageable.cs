using UnityEngine;

namespace Breach.Combat
{
    /// <summary>Anything that can take damage from weapons or enemies (enemy, player).</summary>
    public interface IDamageable
    {
        bool isDead { get; }
        void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitDirection);
    }
}
