using System;
using System.Collections;
using Breach.Combat;
using Breach.Hazards;
using Breach.Mission;
using Breach.World;
using UnityEngine;
using UnityEngine.Events;

namespace Breach.Interaction
{
    /// <summary>
    /// The visible consequence of solving something: one call to <see cref="Trigger"/> (wired from a
    /// puzzle's UnityEvent) unlocks doors, neutralises hazards, powers levers, switches/recolours lights
    /// in a short staggered sequence, starts machinery, wakes encounters, swaps lamp materials and
    /// shows a message. Fires once.
    /// </summary>
    [DisallowMultipleComponent]
    public class PuzzleOutcome : MonoBehaviour
    {
        [Serializable]
        public class LightSetting
        {
            public Light light;
            public bool enabled = true;
            public Color color = Color.white;
            public float intensity = 1f;
        }

        [Header("Message")]
        [SerializeField] string m_Title;
        [SerializeField] [TextArea] string m_Body;
        [SerializeField] float m_MessageSeconds = 4.5f;
        [SerializeField] bool m_PowerUpSound = true;
        [SerializeField] AudioSource m_Audio;

        [Header("Consequences")]
        [SerializeField] MissionDoor[] m_UnlockDoors;
        [SerializeField] HazardZone[] m_NeutralizeHazards;
        [SerializeField] PullLever[] m_PowerLevers;
        [SerializeField] LightSetting[] m_Lights;
        [SerializeField] float m_LightStagger = 0.18f;
        [SerializeField] GameObject[] m_Enable;
        [SerializeField] GameObject[] m_Disable;
        [SerializeField] Spinner[] m_StartSpinners;
        [SerializeField] EncounterActivator[] m_Encounters;
        [SerializeField] float m_EncounterDelay = 1.5f;
        [SerializeField] Renderer[] m_Lamps;
        [SerializeField] Material m_LampMaterial;
        public UnityEvent onTriggered = new UnityEvent();

        public bool done { get; private set; }

        public void Trigger()
        {
            if (done) return;
            done = true;
            if (m_Audio != null && m_PowerUpSound) m_Audio.PlayOneShot(BreachSfx.powerUp, 0.9f);
            foreach (var d in m_UnlockDoors) if (d != null) d.Unlock();
            foreach (var h in m_NeutralizeHazards) if (h != null) h.Neutralize();
            foreach (var l in m_PowerLevers) if (l != null) l.SetPowered(true);
            foreach (var g in m_Disable) if (g != null) g.SetActive(false);
            foreach (var g in m_Enable) if (g != null) g.SetActive(true);
            foreach (var s in m_StartSpinners) if (s != null) s.StartSpin();
            InteractionUtil.SetMaterial(m_Lamps, m_LampMaterial);
            InteractionUtil.Message(m_Title, m_Body, m_MessageSeconds, false);
            if (m_Lights != null && m_Lights.Length > 0) StartCoroutine(LightSequence());
            if (m_Encounters != null && m_Encounters.Length > 0) StartCoroutine(WakeEncounters());
            onTriggered.Invoke();
        }

        IEnumerator LightSequence()
        {
            // Lights come back one after another, like breakers closing down the line.
            foreach (var s in m_Lights)
            {
                if (s == null || s.light == null) continue;
                s.light.color = s.color;
                s.light.intensity = s.intensity;
                s.light.enabled = s.enabled;
                s.light.gameObject.SetActive(true);
                if (m_LightStagger > 0f) yield return new WaitForSeconds(m_LightStagger);
            }
        }

        IEnumerator WakeEncounters()
        {
            yield return new WaitForSeconds(m_EncounterDelay);
            foreach (var e in m_Encounters) if (e != null) e.Fire();
        }
    }
}
