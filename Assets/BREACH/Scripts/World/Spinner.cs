using Breach.Combat;
using UnityEngine;

namespace Breach.World
{
    /// <summary>Spins a transform about a local axis, optionally only after <see cref="StartSpin"/>, with spin-up.</summary>
    public class Spinner : MonoBehaviour
    {
        [SerializeField] Vector3 m_Axis = Vector3.forward;
        [SerializeField] float m_DegreesPerSecond = 540f;
        [SerializeField] float m_SpinUpSeconds = 2f;
        [SerializeField] bool m_Running;

        float m_Speed;

        public bool running => m_Running;
        public void StartSpin() => m_Running = true;
        public void StopSpin() => m_Running = false;

        void Update()
        {
            var target = m_Running ? m_DegreesPerSecond : 0f;
            m_Speed = Mathf.MoveTowards(m_Speed, target, m_DegreesPerSecond / Mathf.Max(0.01f, m_SpinUpSeconds) * Time.deltaTime);
            if (m_Speed != 0f) transform.Rotate(m_Axis, m_Speed * Time.deltaTime, Space.Self);
        }
    }

}
