using Breach.Combat;
using UnityEngine;

namespace Breach.World
{
    /// <summary>
    /// Damaged-facility light: mostly steady, with random brief dropouts (Flicker) or a slow alarm
    /// pulse (Pulse). Cheap: one intensity write per frame, no allocations.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class FlickerLight : MonoBehaviour
    {
        public enum Pattern { Flicker, Pulse }

        [SerializeField] Pattern m_Pattern = Pattern.Flicker;
        [SerializeField] float m_MinFactor = 0.08f;
        [SerializeField] Vector2 m_SteadySeconds = new Vector2(0.8f, 4f);
        [SerializeField] float m_PulseSpeed = 1.6f;

        Light m_Light;
        float m_Base, m_NextEvent, m_BurstEnd;

        void Awake()
        {
            m_Light = GetComponent<Light>();
            m_Base = m_Light.intensity;
        }

        void Update()
        {
            if (m_Pattern == Pattern.Pulse)
            {
                m_Light.intensity = m_Base * Mathf.Lerp(m_MinFactor, 1f, 0.5f + 0.5f * Mathf.Sin(Time.time * m_PulseSpeed * Mathf.PI * 2f));
                return;
            }
            if (Time.time >= m_NextEvent)
            {
                m_BurstEnd = Time.time + Random.Range(0.08f, 0.45f);
                m_NextEvent = m_BurstEnd + Random.Range(m_SteadySeconds.x, m_SteadySeconds.y);
            }
            m_Light.intensity = Time.time < m_BurstEnd && Random.value < 0.6f ? m_Base * m_MinFactor : m_Base;
        }
    }

}
