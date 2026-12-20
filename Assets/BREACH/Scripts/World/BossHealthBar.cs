using Breach.Enemy;
using Breach.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Breach.World
{
    /// <summary>
    /// World-space boss bar that floats above Subject Zero and turns to face the player (yaw only).
    /// The last 10% (the part weapons can't remove) is drawn as a separate "Blaster only" segment;
    /// the status line says EXPOSED when the finisher window is open.
    /// </summary>
    public class BossHealthBar : MonoBehaviour
    {
        [SerializeField] BossController m_Boss;
        [SerializeField] EnemyHealth m_Health;
        [SerializeField] Image m_Fill;
        [SerializeField] Text m_Status;
        [SerializeField] float m_Height = 4.7f;
        [SerializeField] Color m_FillColor = new Color(0.9f, 0.15f, 0.2f);
        [SerializeField] Color m_ExposedColor = new Color(1f, 0.95f, 0.6f);

        PlayerHealth m_Player;
        float m_Shown = 1f;

        void Start()
        {
            m_Player = FindObjectOfType<PlayerHealth>();
            gameObject.SetActive(m_Boss != null && m_Boss.state != BossController.State.Dormant);
        }

        void LateUpdate()
        {
            if (m_Boss == null) return;
            transform.position = m_Boss.transform.position + Vector3.up * m_Height;
            if (m_Player != null)
            {
                var d = transform.position - m_Player.head.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
            }
            var frac = m_Health != null ? m_Health.health / m_Health.maxHealth : 0f;
            m_Shown = Mathf.MoveTowards(m_Shown, frac, Time.deltaTime * 0.8f);
            if (m_Fill != null)
            {
                m_Fill.fillAmount = m_Shown;
                m_Fill.color = m_Boss.isExposed ? Color.Lerp(m_FillColor, m_ExposedColor, 0.5f + 0.5f * Mathf.Sin(Time.time * 10f)) : m_FillColor;
            }
            if (m_Status != null)
            {
                if (m_Boss.isDefeated) m_Status.text = "NEUTRALISED";
                else if (m_Boss.isExposed) m_Status.text = "EXPOSED  ·  FIRE THE BLASTER";
                else if (m_Boss.blasterReady) m_Status.text = "WAIT FOR IT TO DROP";
                else if (frac <= 0.101f) m_Status.text = "ARMOUR BROKEN  ·  BLASTER NEEDED";
                else m_Status.text = "";
            }
        }
    }
}
