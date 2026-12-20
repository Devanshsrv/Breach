using System.Collections;
using System.Collections.Generic;
using Breach.Combat;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Weapons
{
    /// <summary>
    /// A body holster (XRSocketInteractor) for one weapon type, so the rifle and shotgun slots never
    /// catch each other's weapon (filters hover and select).
    /// Auto-return: if the player lets go of that weapon anywhere and no hand or holster has it a moment
    /// later (dropped by mistake, not a hand-to-hand swap), it snaps back into this holster instead of
    /// falling to the floor. Weapons still lying where the level placed them are never pulled in.
    /// </summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    [DisallowMultipleComponent]
    public class WeaponSlot : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
    {
        [Tooltip("Script class name the weapon must have, e.g. RifleController or ShotgunController.")]
        [SerializeField] string m_RequiredComponent = "RifleController";
        [Tooltip("Return a dropped weapon of this type to the holster.")]
        [SerializeField] bool m_AutoReturn = true;
        [Tooltip("Seconds after the last hand lets go before the weapon returns (time to catch it with the other hand).")]
        [SerializeField] float m_ReturnDelay = 0.5f;

        XRSocketInteractor m_Socket;
        readonly List<XRGrabInteractable> m_Weapons = new List<XRGrabInteractable>();
        readonly Dictionary<XRGrabInteractable, Coroutine> m_Pending = new Dictionary<XRGrabInteractable, Coroutine>();

        public bool canProcess => isActiveAndEnabled;
        public int returns { get; private set; }

        void Awake()
        {
            m_Socket = GetComponent<XRSocketInteractor>();
            m_Socket.selectFilters.Add(this);
            m_Socket.hoverFilters.Add(this);
        }

        void Start()
        {
            // Watch every weapon of this type in the scene (the rifle, the shotgun on its table).
            foreach (var mb in FindObjectsOfType<MonoBehaviour>(true))
            {
                if (mb.GetType().Name != m_RequiredComponent) continue;
                var grab = mb.GetComponent<XRGrabInteractable>();
                if (grab == null || m_Weapons.Contains(grab)) continue;
                m_Weapons.Add(grab);
                grab.selectExited.AddListener(OnWeaponReleased);
                grab.selectEntered.AddListener(OnWeaponGrabbed);
            }
        }

        void OnDestroy()
        {
            foreach (var g in m_Weapons)
            {
                if (g == null) continue;
                g.selectExited.RemoveListener(OnWeaponReleased);
                g.selectEntered.RemoveListener(OnWeaponGrabbed);
            }
        }

        bool Accepts(Transform t) => t != null && t.GetComponent(m_RequiredComponent) != null;

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Accepts(interactable.transform);

        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Accepts(interactable.transform);

        void OnWeaponGrabbed(SelectEnterEventArgs args)
        {
            var grab = args.interactableObject as XRGrabInteractable;
            if (grab != null && m_Pending.TryGetValue(grab, out var c))
            {
                if (c != null) StopCoroutine(c);
                m_Pending.Remove(grab);
            }
        }

        void OnWeaponReleased(SelectExitEventArgs args)
        {
            if (!m_AutoReturn || args.isCanceled || args.interactorObject is XRSocketInteractor) return;
            var grab = args.interactableObject as XRGrabInteractable;
            if (grab == null || grab.isSelected || !isActiveAndEnabled) return; // other hand still holds it
            if (m_Pending.TryGetValue(grab, out var old) && old != null) StopCoroutine(old);
            m_Pending[grab] = StartCoroutine(ReturnLater(grab, args.interactorObject));
        }

        IEnumerator ReturnLater(XRGrabInteractable grab, IXRSelectInteractor lastHand)
        {
            yield return new WaitForSeconds(m_ReturnDelay);
            m_Pending.Remove(grab);
            if (grab == null || grab.isSelected || m_Socket.hasSelection || !m_Socket.isActiveAndEnabled) yield break;
            ReturnNow(grab);
            if (lastHand is Component c)
            {
                var h = c.GetComponentInParent<HapticImpulsePlayer>();
                if (h != null) h.SendHapticImpulse(0.3f, 0.06f);
            }
        }

        /// <summary>Snaps the weapon into this holster now (also used by tests).</summary>
        public bool ReturnNow(XRGrabInteractable grab)
        {
            var manager = m_Socket.interactionManager;
            if (manager == null || grab == null || grab.isSelected) return false;
            var body = grab.GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            var attach = m_Socket.attachTransform != null ? m_Socket.attachTransform : transform;
            grab.transform.position = attach.position;
            if (body != null) body.position = attach.position;
            manager.SelectEnter((IXRSelectInteractor)m_Socket, (IXRSelectInteractable)grab);
            if (!grab.isSelected) return false;
            returns++;
            AudioSource.PlayClipAtPoint(BreachSfx.magIn, attach.position, 0.5f);
            return true;
        }
    }
}
