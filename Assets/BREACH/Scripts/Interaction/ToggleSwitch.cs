using System;
using Breach.Combat;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Breach.Interaction
{
    /// <summary>
    /// A two-position toggle (on an <see cref="XRSimpleInteractable"/>): touch it and squeeze grip or
    /// trigger to flip it UP or DOWN. Unlike PressSwitch it can be flipped back, so it suits
    /// combination panels. Its lamp is lit while UP.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    [DisallowMultipleComponent]
    public class ToggleSwitch : MonoBehaviour
    {
        [SerializeField] Transform m_Handle;
        [SerializeField] Vector3 m_UpLocalEuler = new Vector3(-35f, 0f, 0f);
        [SerializeField] Vector3 m_DownLocalEuler = new Vector3(35f, 0f, 0f);
        [SerializeField] bool m_StartUp;
        [SerializeField] Renderer m_Lamp;
        [SerializeField] Material m_UpMaterial;
        [SerializeField] Material m_DownMaterial;
        [SerializeField] AudioSource m_Audio;

        XRSimpleInteractable m_Interactable;
        float m_NextToggle;

        public bool isUp { get; private set; }
        public bool locked { get; private set; }
        public event Action<ToggleSwitch> changed;

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            m_Interactable.selectEntered.AddListener(a => Toggle(a.interactorObject));
            m_Interactable.activated.AddListener(a => Toggle(a.interactorObject));
            Set(m_StartUp);
        }

        public void Toggle(UnityEngine.XR.Interaction.Toolkit.Interactors.IXRInteractor by = null)
        {
            if (locked || Time.time < m_NextToggle) return;
            m_NextToggle = Time.time + 0.35f; // one press = one flip, even if grip and trigger both fire
            Set(!isUp);
            if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.switchClunk, 0.8f);
            if (by != null) InteractionUtil.Haptic(by, 0.45f, 0.05f);
            changed?.Invoke(this);
        }

        public void Set(bool up)
        {
            isUp = up;
            if (m_Handle != null) m_Handle.localRotation = Quaternion.Euler(up ? m_UpLocalEuler : m_DownLocalEuler);
            if (m_Lamp != null)
            {
                var m = up ? m_UpMaterial : m_DownMaterial;
                if (m != null) m_Lamp.sharedMaterial = m;
            }
        }

        public void Lock()
        {
            locked = true;
            m_Interactable.enabled = false;
        }
    }
}
