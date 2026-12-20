using Breach.Combat;
using UnityEngine;
using UnityEngine.Events;

namespace Breach.Interaction
{
    /// <summary>
    /// Combination panel: a row of <see cref="ToggleSwitch"/>es that must match a pattern (UP = true).
    /// The pattern itself is shown somewhere in the room (key lamps), so the solution is read from the
    /// environment, not guessed. When every switch matches, the panel locks, its status lamp turns green
    /// and <see cref="onSolved"/> fires once.
    /// </summary>
    [DisallowMultipleComponent]
    public class SwitchPanelPuzzle : MonoBehaviour
    {
        [SerializeField] ToggleSwitch[] m_Switches;
        [SerializeField] bool[] m_Solution;
        [SerializeField] Renderer[] m_StatusLamps;
        [SerializeField] Material m_SolvedMaterial;
        [SerializeField] AudioSource m_Audio;
        public UnityEvent onSolved = new UnityEvent();

        public bool solved { get; private set; }

        void OnEnable()
        {
            foreach (var s in m_Switches) if (s != null) s.changed += OnChanged;
        }

        void OnDisable()
        {
            foreach (var s in m_Switches) if (s != null) s.changed -= OnChanged;
        }

        void OnChanged(ToggleSwitch s) => Check();

        public bool Matches()
        {
            if (m_Switches == null || m_Solution == null || m_Switches.Length != m_Solution.Length) return false;
            for (var i = 0; i < m_Switches.Length; i++)
                if (m_Switches[i] == null || m_Switches[i].isUp != m_Solution[i]) return false;
            return true;
        }

        public void Check()
        {
            if (solved || !Matches()) return;
            solved = true;
            foreach (var s in m_Switches) s.Lock();
            InteractionUtil.SetMaterial(m_StatusLamps, m_SolvedMaterial);
            if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.confirm, 1f);
            onSolved.Invoke();
        }
    }
}
