using System;
using System.Collections.Generic;
using Breach.Interaction;
using UnityEngine;

namespace Breach.World
{
    /// <summary>Something that can supply a room's live task text (e.g. the boss encounter's phase).</summary>
    public interface ITaskSource
    {
        /// <summary>Current task, or null/empty to fall back to the room's own text.</summary>
        string currentTask { get; }
    }

    /// <summary>
    /// A named room (box volume, from the floor up) for the room task HUD. Its task text advances as the
    /// listed puzzle outcomes complete (the last completed step wins), or comes live from a task source.
    /// An empty task means "show the mission objective".
    /// </summary>
    public class RoomArea : MonoBehaviour
    {
        [Serializable]
        public class Step
        {
            public PuzzleOutcome after;
            [TextArea] public string task;
        }

        public static readonly List<RoomArea> all = new List<RoomArea>();

        [SerializeField] string m_Title;
        [SerializeField] [TextArea] string m_Task;
        [SerializeField] Vector3 m_Size = new Vector3(4f, 5f, 4f);
        [SerializeField] int m_Priority;
        [SerializeField] Step[] m_Steps;
        [SerializeField] MonoBehaviour m_Source;

        public string title => m_Title;
        public int priority => m_Priority;

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public bool Contains(Vector3 world)
        {
            var l = transform.InverseTransformPoint(world);
            return Mathf.Abs(l.x) <= m_Size.x * 0.5f && Mathf.Abs(l.z) <= m_Size.z * 0.5f && l.y >= -0.5f && l.y <= m_Size.y;
        }

        public string CurrentTask()
        {
            if (m_Source is ITaskSource s)
            {
                var live = s.currentTask;
                if (!string.IsNullOrEmpty(live)) return live;
            }
            var text = m_Task;
            if (m_Steps != null)
                foreach (var st in m_Steps)
                    if (st != null && st.after != null && st.after.done) text = st.task;
            return text;
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.3f);
            Gizmos.DrawWireCube(new Vector3(0f, m_Size.y * 0.5f, 0f), m_Size);
        }
#endif
    }
}
