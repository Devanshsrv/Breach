using Breach.Combat;
using UnityEngine;

namespace Breach.World
{
    /// <summary>Hinged locker/cabinet door: <see cref="Open"/> swings it about its local Y axis once.</summary>
    public class SwingDoor : MonoBehaviour
    {
        [SerializeField] float m_OpenAngle = 105f;
        [SerializeField] float m_Seconds = 0.9f;

        Quaternion m_Closed;
        float m_StartTime = -1f;

        public bool isOpen => m_StartTime >= 0f;

        void Awake() => m_Closed = transform.localRotation;

        public void Open()
        {
            if (isOpen) return;
            m_StartTime = Time.time;
            AudioSource.PlayClipAtPoint(BreachSfx.switchClunk, transform.position, 0.9f);
        }

        void Update()
        {
            if (!isOpen) return;
            var u = Mathf.Clamp01((Time.time - m_StartTime) / m_Seconds);
            u = 1f - (1f - u) * (1f - u);
            transform.localRotation = m_Closed * Quaternion.Euler(0f, m_OpenAngle * u, 0f);
            if (u >= 1f) enabled = false;
        }
    }
}
