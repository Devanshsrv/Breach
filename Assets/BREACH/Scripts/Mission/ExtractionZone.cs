using UnityEngine;

namespace Breach.Mission
{
    /// <summary>
    /// Extraction area. Hidden until <see cref="Activate"/>; then a beacon shows and the zone checks
    /// (five times a second) whether the player's head is inside its box, reporting once to the
    /// <see cref="MissionManager"/>. A cheap bounds test instead of physics triggers, so it works with
    /// any locomotion setup.
    /// </summary>
    [DisallowMultipleComponent]
    public class ExtractionZone : MonoBehaviour
    {
        [SerializeField] Vector3 m_HalfExtents = new Vector3(1.6f, 1.5f, 1.6f);
        [SerializeField] Vector3 m_Center = new Vector3(0f, 1.2f, 0f);
        [Tooltip("Shown only while extraction is available.")]
        [SerializeField] GameObject m_Beacon;
        [SerializeField] MissionManager m_Mission;

        Transform m_Head;
        float m_NextCheck;
        bool m_Done;

        public bool isActive { get; private set; }

        void Awake()
        {
            if (m_Beacon != null)
                m_Beacon.SetActive(false);
        }

        public void Activate(Transform head)
        {
            m_Head = head;
            isActive = true;
            if (m_Beacon != null)
                m_Beacon.SetActive(true);
        }

        public bool Contains(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world) - m_Center;
            return Mathf.Abs(local.x) <= m_HalfExtents.x && Mathf.Abs(local.y) <= m_HalfExtents.y && Mathf.Abs(local.z) <= m_HalfExtents.z;
        }

        void Update()
        {
            if (!isActive || m_Done || m_Head == null || Time.time < m_NextCheck)
                return;
            m_NextCheck = Time.time + 0.2f;
            if (!Contains(m_Head.position))
                return;
            m_Done = true;
            if (m_Beacon != null)
                m_Beacon.SetActive(false);
            if (m_Mission != null)
                m_Mission.Extracted();
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.5f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(m_Center, m_HalfExtents * 2f);
        }
#endif
    }
}
