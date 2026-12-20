using Breach.Combat;
using Breach.Enemy;
using UnityEngine;

namespace Breach.Weapons
{
    /// <summary>
    /// The Breach Blaster's projectile: a fast energy sphere with a trail. Sphere-casts ahead each
    /// frame; homes gently onto the target the Blaster locked (so a correctly aimed blast always
    /// lands on a moving boss). Hits an IBlasterTarget (boss / enclosure), or blows through a regular
    /// enemy, then spawns the impact shockwave.
    /// </summary>
    public class BlasterBolt : MonoBehaviour
    {
        [SerializeField] float m_Speed = 24f;
        [SerializeField] float m_Radius = 0.45f;
        [SerializeField] float m_Range = 45f;
        [SerializeField] float m_HomingDegreesPerSecond = 90f;
        [SerializeField] float m_EnemyDamage = 400f;
        [Tooltip("While locked onto a target, colliders smaller than this (bounds diagonal, m) don't stop the blast.")]
        [SerializeField] float m_PropPassSize = 3.5f;
        [SerializeField] LayerMask m_HitMask = ~((1 << 2) | (1 << 5) | (1 << 8) | (1 << 9) | (1 << 10));
        [SerializeField] GameObject m_ImpactTemplate;

        Vector3 m_Dir;
        IBlasterTarget m_Target;
        readonly System.Collections.Generic.HashSet<EnemyHealth> m_Pierced = new System.Collections.Generic.HashSet<EnemyHealth>();
        float m_Travelled;
        bool m_Done;

        public bool done => m_Done;
        public string hitName { get; private set; }

        public void Launch(Vector3 dir, IBlasterTarget target)
        {
            m_Dir = dir.normalized;
            m_Target = target;
            transform.rotation = Quaternion.LookRotation(m_Dir);
        }

        void Update()
        {
            if (m_Done) return;
            var step = m_Speed * Time.deltaTime;
            if (m_Target != null && m_Target.isTargetable)
            {
                var to = m_Target.aimPoint - transform.position;
                if (to.magnitude <= step + 0.5f)
                {
                    Hit(m_Target, m_Target.aimPoint, null);
                    return;
                }
                m_Dir = Vector3.RotateTowards(m_Dir, to.normalized, m_HomingDegreesPerSecond * Mathf.Deg2Rad * Time.deltaTime, 0f);
            }
            if (Physics.SphereCast(transform.position, m_Radius, m_Dir, out var hit, step, m_HitMask, QueryTriggerInteraction.Ignore))
            {
                var t = hit.collider.GetComponentInParent<IBlasterTarget>();
                var locked = m_Target != null && m_Target.isTargetable;
                var enemy = t == null ? hit.collider.GetComponentInParent<EnemyHealth>() : null;
                if (locked && t != null && t != m_Target)
                {
                    // Locked on: pass through other Blaster targets (e.g. the sealed capsule) on the way.
                }
                else if (enemy != null && (locked || m_Target == null) && !enemy.isDead && !(t != null))
                {
                    // Regular specimens in the way take the blast and it carries on through them.
                    if (m_Pierced.Add(enemy)) enemy.TakeDamageDirect(m_EnemyDamage, hit.point, m_Dir);
                }
                else if (locked && t == null && enemy == null && hit.collider.bounds.size.magnitude < m_PropPassSize)
                {
                    // Locked on: the blast tears through loose props and machinery; only structure stops it.
                }
                else
                {
                    Hit(t, hit.point, hit.collider);
                    return;
                }
            }
            transform.position += m_Dir * step;
            transform.rotation = Quaternion.LookRotation(m_Dir);
            m_Travelled += step;
            if (m_Travelled >= m_Range) Hit(null, transform.position, null);
        }

        void Hit(IBlasterTarget target, Vector3 point, Collider col)
        {
            m_Done = true;
            hitName = target != null ? ((Component)target).name : col != null ? col.name : "nothing";
            if (target != null) target.OnBlasterHit(point);
            else if (col != null)
            {
                var enemy = col.GetComponentInParent<EnemyHealth>();
                if (enemy != null) enemy.TakeDamageDirect(m_EnemyDamage, point, m_Dir);
            }
            AudioSource.PlayClipAtPoint(BreachSfx.blasterImpact, point, 1f);
            if (m_ImpactTemplate != null)
            {
                var fx = Instantiate(m_ImpactTemplate, point, Quaternion.identity);
                fx.SetActive(true);
            }
            // Let the trail finish instead of popping.
            var trail = GetComponentInChildren<TrailRenderer>();
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            var light = GetComponentInChildren<Light>();
            if (light != null) light.enabled = false;
            Destroy(gameObject, trail != null ? trail.time + 0.05f : 0f);
        }
    }
}
