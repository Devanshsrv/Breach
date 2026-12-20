using Breach.Mission;
using UnityEngine;
using UnityEngine.UI;

namespace Breach.World
{
    /// <summary>
    /// Persistent task panel in the top-left of the player's view: the room you're in and what to do
    /// there (or the mission objective when the room has no task). Follows the head closely (lightly
    /// smoothed, never lagging behind), highlights when you enter a new room or a puzzle wants your
    /// attention, and has a footer line for test/restart status.
    /// </summary>
    public class RoomTaskHud : MonoBehaviour
    {
        [SerializeField] Transform m_Head;
        [SerializeField] Vector3 m_Offset = new Vector3(-0.23f, 0.15f, 0.8f);
        [SerializeField] Text m_Room;
        [SerializeField] Text m_Task;
        [SerializeField] Text m_Footer;
        [SerializeField] Image m_Accent;
        [SerializeField] Color m_AccentColor = new Color(0.35f, 0.8f, 1f, 1f);
        [SerializeField] Color m_HighlightColor = new Color(1f, 0.75f, 0.25f, 1f);

        static RoomTaskHud s_Instance;
        MissionManager m_Mission;
        RoomArea m_Current;
        float m_NextRefresh, m_HighlightUntil;
        bool m_Placed;

        public string roomText => m_Room != null ? m_Room.text : "";
        public string taskText => m_Task != null ? m_Task.text : "";
        public string footerText => m_Footer != null ? m_Footer.text : "";
        public static RoomTaskHud instance => s_Instance;

        void Awake()
        {
            s_Instance = this;
            if (m_Head == null && Camera.main != null) m_Head = Camera.main.transform;
            if (m_Footer != null) m_Footer.text = "";
        }

        void Start() => m_Mission = FindObjectOfType<MissionManager>();

        /// <summary>Flash the panel so the player looks at the task (replaces pop-up hints).</summary>
        public static void Highlight(float seconds = 2.5f)
        {
            if (s_Instance != null) s_Instance.m_HighlightUntil = Time.time + seconds;
        }

        public static void SetFooter(string text)
        {
            if (s_Instance != null && s_Instance.m_Footer != null) s_Instance.m_Footer.text = text ?? "";
        }

        void LateUpdate()
        {
            if (m_Head == null) return;
            var targetPos = m_Head.position + m_Head.rotation * m_Offset;
            var targetRot = m_Head.rotation;
            if (!m_Placed) { transform.SetPositionAndRotation(targetPos, targetRot); m_Placed = true; }
            else
            {
                var k = 1f - Mathf.Exp(-20f * Time.deltaTime);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, targetPos, k), Quaternion.Slerp(transform.rotation, targetRot, k));
            }

            if (m_Accent != null)
                m_Accent.color = Time.time < m_HighlightUntil && (Time.time * 4f) % 1f < 0.6f ? m_HighlightColor : m_AccentColor;

            if (Time.time < m_NextRefresh) return;
            m_NextRefresh = Time.time + 0.25f;
            Refresh();
        }

        public void Refresh()
        {
            RoomArea best = null;
            var head = m_Head.position;
            foreach (var a in RoomArea.all)
                if (a != null && a.Contains(head) && (best == null || a.priority > best.priority)) best = a;
            if (best != m_Current && best != null) Highlight(1.5f);
            m_Current = best;

            var task = best != null ? best.CurrentTask() : null;
            if (string.IsNullOrEmpty(task) && m_Mission != null)
                task = string.IsNullOrEmpty(m_Mission.objective) ? "" : "Objective: " + m_Mission.objective;
            if (m_Room != null) m_Room.text = best != null ? best.title.ToUpperInvariant() : "BREACH FACILITY";
            if (m_Task != null) m_Task.text = task ?? "";
        }
    }
}
