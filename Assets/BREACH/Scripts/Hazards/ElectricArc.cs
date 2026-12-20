using UnityEngine;

namespace Breach.Hazards
{
    /// <summary>
    /// Cheap electric arc: a short LineRenderer between two points that re-jitters every few frames and
    /// flashes on and off at random. No physics, no allocations; disable the GameObject to stop it.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class ElectricArc : MonoBehaviour
    {
        [SerializeField] Transform m_From;
        [SerializeField] Transform m_To;
        [SerializeField] float m_Jitter = 0.12f;
        [SerializeField] Vector2 m_OnTime = new Vector2(0.06f, 0.22f);
        [SerializeField] Vector2 m_OffTime = new Vector2(0.15f, 0.9f);
        [SerializeField] Light m_Flash;

        LineRenderer m_Line;
        float m_NextToggle, m_NextJitter;
        bool m_On;

        void Awake()
        {
            m_Line = GetComponent<LineRenderer>();
            m_Line.useWorldSpace = true;
            m_Line.enabled = false;
        }

        void Update()
        {
            if (Time.time >= m_NextToggle)
            {
                m_On = !m_On;
                m_NextToggle = Time.time + (m_On ? Random.Range(m_OnTime.x, m_OnTime.y) : Random.Range(m_OffTime.x, m_OffTime.y));
                m_Line.enabled = m_On;
                if (m_Flash != null) m_Flash.enabled = m_On;
            }
            if (!m_On || Time.time < m_NextJitter || m_From == null || m_To == null) return;
            m_NextJitter = Time.time + 0.033f;
            var n = m_Line.positionCount;
            var a = m_From.position;
            var b = m_To.position;
            for (var i = 0; i < n; i++)
            {
                var u = n > 1 ? i / (float)(n - 1) : 0f;
                var p = Vector3.Lerp(a, b, u);
                if (i > 0 && i < n - 1) p += Random.insideUnitSphere * m_Jitter;
                m_Line.SetPosition(i, p);
            }
        }

        void OnDisable()
        {
            if (m_Flash != null) m_Flash.enabled = false;
        }
    }
}
