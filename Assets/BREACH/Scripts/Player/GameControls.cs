using Breach.Mission;
using Breach.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Breach.Player
{
    /// <summary>
    /// Test and session controls on the left controller (Input System, independent of the XRI actions):
    ///   X (primary)   — toggle infinite health (test mode). Heals to full when turned on.
    ///   Y (secondary) — restart: hold 1.5 s any time, or a single press on the death / mission-complete screen.
    /// Keyboard G / R do the same in the Editor. Status shows in the room task HUD footer.
    /// </summary>
    public class GameControls : MonoBehaviour
    {
        [SerializeField] float m_RestartHoldSeconds = 1.5f;

        InputAction m_GodAction, m_RestartAction;
        PlayerHealth m_Player;
        MissionManager m_Mission;
        float m_HoldStart = -1f;
        bool m_GodMode;

        public bool godMode => m_GodMode;

        void OnEnable()
        {
            m_GodAction = new InputAction("BreachGodMode", InputActionType.Button);
            m_GodAction.AddBinding("<XRController>{LeftHand}/primaryButton");
            m_GodAction.AddBinding("<Keyboard>/g");
            m_RestartAction = new InputAction("BreachRestart", InputActionType.Button);
            m_RestartAction.AddBinding("<XRController>{LeftHand}/secondaryButton");
            m_RestartAction.AddBinding("<Keyboard>/r");
            m_GodAction.Enable();
            m_RestartAction.Enable();
        }

        void OnDisable()
        {
            m_GodAction?.Disable(); m_GodAction?.Dispose();
            m_RestartAction?.Disable(); m_RestartAction?.Dispose();
        }

        void Start()
        {
            m_Player = FindObjectOfType<PlayerHealth>();
            m_Mission = FindObjectOfType<MissionManager>();
        }

        void Update()
        {
            if (m_GodAction.WasPressedThisFrame()) ToggleGodMode();

            var over = (m_Player != null && m_Player.isDead) || (m_Mission != null && m_Mission.stage == MissionManager.Stage.Complete);
            if (m_RestartAction.WasPressedThisFrame())
            {
                if (over) { Restart(); return; }
                m_HoldStart = Time.unscaledTime;
            }
            if (m_HoldStart >= 0f)
            {
                if (!m_RestartAction.IsPressed()) { m_HoldStart = -1f; UpdateFooter(); }
                else
                {
                    var p = (Time.unscaledTime - m_HoldStart) / m_RestartHoldSeconds;
                    if (p >= 1f) { Restart(); return; }
                    RoomTaskHud.SetFooter("RESTARTING… " + Mathf.RoundToInt(p * 100f) + "%  (keep holding Y)");
                }
            }
        }

        public void ToggleGodMode()
        {
            if (m_Player == null) return;
            m_GodMode = !m_GodMode;
            m_Player.invulnerable = m_GodMode;
            if (m_GodMode) m_Player.Heal(m_Player.maxHealth);
            UpdateFooter();
        }

        void UpdateFooter() => RoomTaskHud.SetFooter(m_GodMode ? "TEST MODE: INFINITE HEALTH (X to turn off)" : "");

        public void Restart()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
