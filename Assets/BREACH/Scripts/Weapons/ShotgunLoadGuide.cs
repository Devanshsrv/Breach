using UnityEngine;

namespace Breach.Weapons
{
    /// <summary>
    /// Shows where shells go: while the player holds a shotgun shell (and the tube has room), a glowing
    /// ghost shell and a pulsing ring appear at the shotgun's loading port, with a guide line from the
    /// held shell to the port. Hidden otherwise. Purely visual.
    /// </summary>
    public class ShotgunLoadGuide : MonoBehaviour
    {
        [SerializeField] ShotgunController m_Gun;
        [SerializeField] Transform m_Port;
        [SerializeField] GameObject m_Marker;
        [SerializeField] Transform m_Ring;
        [SerializeField] LineRenderer m_Line;

        Vector3 m_RingScale;

        public bool showing => m_Marker != null && m_Marker.activeSelf;

        void Awake()
        {
            if (m_Ring != null) m_RingScale = m_Ring.localScale;
            Show(false);
        }

        void LateUpdate()
        {
            ShotgunShell held = null;
            foreach (var s in ShotgunShell.active)
                if (s != null && s.heldByHand != null) { held = s; break; }
            var show = held != null && m_Gun != null && m_Gun.tubeShells < m_Gun.tubeCapacity;
            Show(show);
            if (!show) return;
            if (m_Ring != null) m_Ring.localScale = m_RingScale * (1f + 0.25f * Mathf.Sin(Time.time * 8f));
            if (m_Line != null && m_Port != null)
            {
                m_Line.SetPosition(0, held.transform.position);
                m_Line.SetPosition(1, m_Port.position);
            }
        }

        void Show(bool on)
        {
            if (m_Marker != null && m_Marker.activeSelf != on) m_Marker.SetActive(on);
            if (m_Line != null && m_Line.enabled != on) m_Line.enabled = on;
        }
    }
}
