using Breach.Combat;
using Breach.Enemy;
using Breach.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Breach.Mission
{
    /// <summary>
    /// Linear mission flow for the BREACH level:
    /// RestorePower → UnlockContainment (two security switches) → RetrieveCore → Extract → Complete.
    /// Puzzle components call the public step methods (wired with UnityEvents in the scene); each step
    /// only advances from the step before it, so nothing fires twice or out of order.
    /// Shows the current objective on the wrist panel and brief messages on a world-space panel.
    /// </summary>
    [DisallowMultipleComponent]
    public class MissionManager : MonoBehaviour
    {
        public enum Stage { RestorePower, UnlockContainment, RetrieveCore, Extract, Complete }

        [Header("Progression")]
        [SerializeField] MissionDoor m_PowerDoor;
        [SerializeField] MissionDoor m_ContainmentDoor;
        [SerializeField] int m_SecuritySwitchesRequired = 2;
        [SerializeField] ExtractionZone m_Extraction;
        [Tooltip("Lamps above the containment door: [0] power, [1] security.")]
        [SerializeField] Renderer[] m_ContainmentLockLamps;
        [SerializeField] Material m_LockedMaterial;
        [SerializeField] Material m_UnlockedMaterial;
        [Tooltip("Objects switched on when power is restored (lights, glows).")]
        [SerializeField] GameObject[] m_ShowWhenPowered;

        [Header("UI")]
        [SerializeField] Text m_ObjectiveText;
        [SerializeField] GameObject m_MessagePanel;
        [SerializeField] Text m_MessageTitle;
        [SerializeField] Text m_MessageBody;
        [SerializeField] float m_MessageSeconds = 4f;
        [SerializeField] float m_MessageDistance = 1.5f;
        [SerializeField] GameObject m_CompletePanel;

        [Header("Feedback")]
        [SerializeField] AudioSource m_Audio;

        PlayerHealth m_Player;
        int m_SwitchesOn;
        float m_HideMessageAt;

        public Stage stage { get; private set; }
        public string objective { get; private set; }
        public int switchesOn => m_SwitchesOn;

        void Awake()
        {
            if (m_MessagePanel != null) m_MessagePanel.SetActive(false);
            if (m_CompletePanel != null) m_CompletePanel.SetActive(false);
            SetLamp(0, m_LockedMaterial);
            SetLamp(1, m_LockedMaterial);
            SetPoweredObjects(false);
        }

        void Start()
        {
            m_Player = FindObjectOfType<PlayerHealth>();
            if (m_Player != null)
                m_Player.died += OnPlayerDied;
            stage = Stage.RestorePower;
            SetObjective("Restore facility power", "Bring a power cell from the lab to the power socket.");
            ShowMessage("OBJECTIVE", "Restore facility power.", false);
        }

        void OnDestroy()
        {
            if (m_Player != null)
                m_Player.died -= OnPlayerDied;
        }

        // ---- Steps (wired from puzzle components) ------------------------------------------------

        /// <summary>Power cell inserted into the lab socket.</summary>
        public void PowerRestored()
        {
            if (stage != Stage.RestorePower)
                return;
            stage = Stage.UnlockContainment;
            if (m_PowerDoor != null) m_PowerDoor.Unlock();
            SetLamp(0, m_UnlockedMaterial);
            SetPoweredObjects(true);
            Play(BreachSfx.powerUp, 0.9f);
            SetObjective("Unlock containment access", "Throw both security switches. (0 / " + m_SecuritySwitchesRequired + ")");
            ShowMessage("POWER RESTORED", "Security wing open. Throw both security switches.", false);
        }

        /// <summary>One security switch thrown.</summary>
        public void SecuritySwitchThrown()
        {
            if (stage != Stage.UnlockContainment)
                return;
            m_SwitchesOn++;
            if (m_SwitchesOn < m_SecuritySwitchesRequired)
            {
                SetObjective("Unlock containment access", "Throw both security switches. (" + m_SwitchesOn + " / " + m_SecuritySwitchesRequired + ")");
                ShowMessage("SWITCH " + m_SwitchesOn + " / " + m_SecuritySwitchesRequired, "Throw the other security switch.");
                return;
            }
            stage = Stage.RetrieveCore;
            SetLamp(1, m_UnlockedMaterial);
            if (m_ContainmentDoor != null) m_ContainmentDoor.Unlock();
            SetObjective("Retrieve containment core", "Take the core from the shield generator.");
            ShowMessage("CONTAINMENT ACCESS GRANTED", "Retrieve the containment core.");
        }

        /// <summary>Containment core picked up.</summary>
        public void CoreCollected()
        {
            if (stage != Stage.RetrieveCore)
                return;
            stage = Stage.Extract;
            if (m_Extraction != null && m_Player != null)
                m_Extraction.Activate(m_Player.head);
            SetObjective("Reach extraction", "Return to the facility entrance (green beacon).");
            ShowMessage("CORE SECURED", "Reach extraction at the facility entrance.");
        }

        /// <summary>Player reached the extraction zone with the core collected.</summary>
        public void Extracted()
        {
            if (stage != Stage.Extract)
                return;
            stage = Stage.Complete;
            if (m_Player != null)
                m_Player.invulnerable = true;
            // Stand down any remaining enemies.
            foreach (var ai in FindObjectsOfType<EnemyAI>())
            {
                ai.enabled = false;
                var agent = ai.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                    agent.isStopped = true;
                var anim = ai.GetComponentInChildren<Animator>();
                if (anim != null)
                    anim.SetFloat("Speed", 0f);
            }
            SetObjective("Mission complete", "");
            m_HideMessageAt = 0f;
            if (m_MessagePanel != null) m_MessagePanel.SetActive(false);
            PlaceInFront(m_CompletePanel, m_MessageDistance + 0.3f);
            if (m_CompletePanel != null) m_CompletePanel.SetActive(true);
            Play(BreachSfx.powerUp, 1f);
        }

        void OnPlayerDied()
        {
            m_HideMessageAt = 0f;
            if (m_MessagePanel != null) m_MessagePanel.SetActive(false);
        }

        // ---- UI -----------------------------------------------------------------------------------

        public void ShowMessage(string title, string body, bool playSound = true) => ShowMessage(title, body, playSound, m_MessageSeconds);

        public void ShowMessage(string title, string body, bool playSound, float seconds)
        {
            if (stage == Stage.Complete || (m_Player != null && m_Player.isDead))
                return;
            if (m_MessageTitle != null) m_MessageTitle.text = title;
            if (m_MessageBody != null) m_MessageBody.text = body;
            PlaceInFront(m_MessagePanel, m_MessageDistance);
            if (m_MessagePanel != null) m_MessagePanel.SetActive(true);
            m_HideMessageAt = Time.time + seconds;
            if (playSound)
                Play(BreachSfx.confirm, 0.7f);
        }

        void SetObjective(string title, string detail)
        {
            objective = title;
            if (m_ObjectiveText != null)
                m_ObjectiveText.text = string.IsNullOrEmpty(detail) ? title.ToUpperInvariant() : title.ToUpperInvariant() + "\n<size=9>" + detail + "</size>";
        }

        void Update()
        {
            if (m_HideMessageAt > 0f && Time.time >= m_HideMessageAt)
            {
                m_HideMessageAt = 0f;
                if (m_MessagePanel != null) m_MessagePanel.SetActive(false);
            }
        }

        void PlaceInFront(GameObject panel, float distance)
        {
            if (panel == null)
                return;
            var head = m_Player != null ? m_Player.head : (Camera.main != null ? Camera.main.transform : null);
            if (head == null)
                return;
            // Follow the actual gaze (crouching, looking down at a pickup or up at the boss), with the
            // pitch limited so the panel never ends up flat on the floor or overhead.
            var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f)
                flat = Vector3.ProjectOnPlane(head.up, Vector3.up);
            flat.Normalize();
            // Positive = looking down (rotation about the head's right axis): up to 25° down (stays above
            // the floor even when crouched) and 30° up.
            var pitch = Mathf.Clamp(Vector3.SignedAngle(flat, head.forward, Vector3.Cross(Vector3.up, flat)), -30f, 25f);
            var dir = Quaternion.AngleAxis(pitch, Vector3.Cross(Vector3.up, flat)) * flat;

            // Never behind a wall or prop: if something is closer than the panel along the gaze, pull
            // the panel in front of it and shrink it by the same ratio, so it keeps the same apparent
            // size and stereo depth stays consistent. (Its overlay material also draws it over geometry.)
            if (!m_BaseScales.TryGetValue(panel, out var baseScale))
            {
                baseScale = panel.transform.localScale;
                m_BaseScales[panel] = baseScale;
            }
            var d = distance;
            const int mask = ~((1 << 2) | (1 << 5) | (1 << 8) | (1 << 9) | (1 << 10));
            if (Physics.SphereCast(head.position, 0.12f, dir, out var hit, distance, mask, QueryTriggerInteraction.Ignore))
                d = Mathf.Clamp(hit.distance - 0.08f, 0.45f, distance);
            panel.transform.localScale = baseScale * (d / distance);
            panel.transform.SetPositionAndRotation(head.position + dir * d, Quaternion.LookRotation(dir, Vector3.up));
        }

        readonly System.Collections.Generic.Dictionary<GameObject, Vector3> m_BaseScales = new System.Collections.Generic.Dictionary<GameObject, Vector3>();

        void SetPoweredObjects(bool on)
        {
            if (m_ShowWhenPowered == null)
                return;
            foreach (var g in m_ShowWhenPowered)
            {
                if (g != null)
                    g.SetActive(on);
            }
        }

        void SetLamp(int index, Material m)
        {
            if (m_ContainmentLockLamps != null && index < m_ContainmentLockLamps.Length && m_ContainmentLockLamps[index] != null && m != null)
                m_ContainmentLockLamps[index].sharedMaterial = m;
        }

        void Play(AudioClip clip, float volume)
        {
            if (m_Audio != null && clip != null)
                m_Audio.PlayOneShot(clip, volume);
        }
    }
}
