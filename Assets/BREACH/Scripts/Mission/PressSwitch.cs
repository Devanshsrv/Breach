using Breach.Combat;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Breach.Mission
{
    /// <summary>
    /// A one-shot wall switch (on an <see cref="XRSimpleInteractable"/>): reach out, touch it and squeeze
    /// grip (or pull trigger). It latches ON, the handle flips, its lamps turn green and
    /// <see cref="onPressed"/> fires once. It can't be switched back off.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    [DisallowMultipleComponent]
    public class PressSwitch : MonoBehaviour
    {
        [Tooltip("Visual part that moves when switched (set to Pressed Local Euler).")]
        [SerializeField] Transform m_Handle;
        [SerializeField] Vector3 m_PressedLocalEuler = new Vector3(-60f, 0f, 0f);
        [SerializeField] Renderer[] m_Lamps;
        [SerializeField] Material m_OffMaterial;
        [SerializeField] Material m_OnMaterial;
        [SerializeField] AudioSource m_Audio;
        public UnityEvent onPressed = new UnityEvent();

        XRSimpleInteractable m_Interactable;

        public bool isOn { get; private set; }

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            m_Interactable.selectEntered.AddListener(OnSelectEntered);
            m_Interactable.activated.AddListener(OnActivated);
            SetLamps(m_OffMaterial);
        }

        void OnSelectEntered(SelectEnterEventArgs args) => Press(args.interactorObject as Component);
        void OnActivated(ActivateEventArgs args) => Press(args.interactorObject as Component);

        public void Press(Component byInteractor = null)
        {
            if (isOn)
                return;
            isOn = true;
            if (m_Handle != null)
                m_Handle.localRotation = Quaternion.Euler(m_PressedLocalEuler);
            SetLamps(m_OnMaterial);
            if (m_Audio != null)
                m_Audio.PlayOneShot(BreachSfx.switchClunk, 1f);
            if (byInteractor != null)
            {
                var haptics = byInteractor.GetComponentInParent<HapticImpulsePlayer>();
                if (haptics != null)
                    haptics.SendHapticImpulse(0.6f, 0.08f);
            }
            m_Interactable.enabled = false;
            onPressed.Invoke();
        }

        void SetLamps(Material m)
        {
            if (m == null || m_Lamps == null)
                return;
            foreach (var r in m_Lamps)
            {
                if (r != null)
                    r.sharedMaterial = m;
            }
        }
    }
}
