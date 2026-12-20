using Breach.Combat;
using Breach.Enemy;
using Breach.Player;
using UnityEngine;

namespace Breach.Mission
{
    /// <summary>
    /// One-shot encounter trigger. Activates a set of (initially inactive) enemies either when the
    /// mission reaches a stage (e.g. power restored, core collected) or when the player's head enters a
    /// box. Optionally wakes them straight into pursuit after a short hold (roar / emergence beat),
    /// and switches lights for atmosphere (ambush). Polls a few times per second; no physics triggers.
    /// </summary>
    [DisallowMultipleComponent]
    public class EncounterActivator : MonoBehaviour
    {
        public enum Trigger { MissionStage, PlayerZone }

        [SerializeField] Trigger m_Trigger = Trigger.PlayerZone;
        [SerializeField] MissionManager.Stage m_Stage = MissionManager.Stage.UnlockContainment;
        [SerializeField] Vector3 m_ZoneCenter = new Vector3(0f, 1.2f, 0f);
        [SerializeField] Vector3 m_ZoneHalfExtents = new Vector3(2f, 1.6f, 2f);

        [Header("On trigger")]
        [SerializeField] GameObject[] m_Activate;
        [SerializeField] bool m_AlertImmediately = true;
        [SerializeField] float m_AlertHold = 0.6f;
        [SerializeField] Light[] m_LightsOff;
        [SerializeField] GameObject[] m_EnableObjects;
        [SerializeField] bool m_PlaySting = true;

        MissionManager m_Mission;
        PlayerHealth m_Player;
        float m_NextCheck;

        public bool fired { get; private set; }

        void Start()
        {
            m_Mission = FindObjectOfType<MissionManager>();
            m_Player = FindObjectOfType<PlayerHealth>();
            foreach (var g in m_Activate) if (g != null) g.SetActive(false);
            foreach (var g in m_EnableObjects) if (g != null) g.SetActive(false);
        }

        void Update()
        {
            if (fired || Time.time < m_NextCheck) return;
            m_NextCheck = Time.time + 0.2f;
            if (m_Trigger == Trigger.MissionStage)
            {
                if (m_Mission == null || m_Mission.stage < m_Stage) return;
            }
            else
            {
                if (m_Player == null || m_Player.isDead || !Contains(m_Player.head.position)) return;
            }
            Fire();
        }

        public bool Contains(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world) - m_ZoneCenter;
            return Mathf.Abs(local.x) <= m_ZoneHalfExtents.x && Mathf.Abs(local.y) <= m_ZoneHalfExtents.y && Mathf.Abs(local.z) <= m_ZoneHalfExtents.z;
        }

        public void Fire()
        {
            if (fired) return;
            fired = true;
            foreach (var l in m_LightsOff) if (l != null) l.enabled = false;
            foreach (var g in m_EnableObjects) if (g != null) g.SetActive(true);
            foreach (var g in m_Activate)
            {
                if (g == null) continue;
                g.SetActive(true);
                if (m_AlertImmediately)
                {
                    var ai = g.GetComponent<EnemyAI>();
                    if (ai != null) ai.ForceAlert(m_AlertHold);
                }
            }
            if (m_PlaySting && m_Player != null)
                AudioSource.PlayClipAtPoint(BreachSfx.enemyAlert, m_Player.head.position + m_Player.head.forward * 2f, 0.6f);
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            if (m_Trigger != Trigger.PlayerZone) return;
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.5f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(m_ZoneCenter, m_ZoneHalfExtents * 2f);
        }
#endif
    }
}
