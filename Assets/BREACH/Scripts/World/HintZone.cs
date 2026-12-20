using Breach.Interaction;
using Breach.Player;
using UnityEngine;

namespace Breach.World
{
    /// <summary>
    /// Shows a mission message once, the first time the player's head enters this box — used to point
    /// at a puzzle when the player first walks into its room. Skipped if Unless Done is already done.
    /// </summary>
    public class HintZone : MonoBehaviour
    {
        [SerializeField] Vector3 m_ZoneCenter = new Vector3(0f, 1.2f, 0f);
        [SerializeField] Vector3 m_ZoneHalfExtents = new Vector3(2f, 1.6f, 2f);
        [SerializeField] string m_Title;
        [SerializeField] string m_Body;
        [SerializeField] float m_Seconds = 4.5f;
        [SerializeField] PuzzleOutcome m_UnlessDone;

        PlayerHealth m_Player;
        float m_NextCheck;

        public bool shown { get; private set; }

        void Start() => m_Player = FindObjectOfType<PlayerHealth>();

        void Update()
        {
            if (shown || Time.time < m_NextCheck || m_Player == null) return;
            m_NextCheck = Time.time + 0.2f;
            if (m_UnlessDone != null && m_UnlessDone.done) { shown = true; return; }
            var local = transform.InverseTransformPoint(m_Player.head.position) - m_ZoneCenter;
            if (Mathf.Abs(local.x) > m_ZoneHalfExtents.x || Mathf.Abs(local.y) > m_ZoneHalfExtents.y || Mathf.Abs(local.z) > m_ZoneHalfExtents.z) return;
            shown = true;
            RoomTaskHud.Highlight(); // the persistent room task panel carries the instructions
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.25f);
            Gizmos.DrawWireCube(m_ZoneCenter, m_ZoneHalfExtents * 2f);
        }
#endif
    }
}
