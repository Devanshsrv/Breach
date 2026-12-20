using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Weapons
{
    /// <summary>
    /// Two-handed weapon grab rules for an <see cref="XRGrabInteractable"/> in Multiple select mode.
    /// - The first hand may grab anywhere; the weapon snaps to the primary grip (attachTransform).
    /// - A second hand is only accepted inside the secondary grip zone (handguard) and becomes the
    ///   support hand. Position stays with the primary hand; the grab transformer only aims the
    ///   weapon toward the support hand (TwoHandedRotationMode.FirstHandDirectedTowardsSecondHand).
    /// - Releasing the support hand leaves the primary hand holding the weapon.
    /// - Grabbing the weapon out of a body slot (XRSocketInteractor) releases it from that slot.
    /// No firing or reload logic lives here.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public class WeaponGrabRules : MonoBehaviour, IXRSelectFilter
    {
        [Tooltip("Centre/orientation of the support-hand zone (usually the handguard).")]
        [SerializeField] Transform m_SecondaryGripZone;

        [Tooltip("Half extents of the support-hand zone, in the zone transform's local space (metres).")]
        [SerializeField] Vector3 m_SecondaryZoneHalfExtents = new Vector3(0.09f, 0.10f, 0.20f);

        [Tooltip("Maximum number of hands that can hold the weapon at once.")]
        [SerializeField] int m_MaxHands = 2;

        XRGrabInteractable m_Grab;
        bool m_ThrowSuppressed;
        bool m_ThrowOnDetachBeforeSuppress;

        public Transform secondaryGripZone { get => m_SecondaryGripZone; set => m_SecondaryGripZone = value; }

        /// <summary>True while at least one hand (non-socket interactor) holds the weapon.</summary>
        public bool isHeld => HandCount() > 0;

        /// <summary>True while two hands hold the weapon.</summary>
        public bool isTwoHanded => HandCount() >= 2;

        public bool canProcess => isActiveAndEnabled;

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
        }

        void OnEnable()
        {
            m_Grab.selectFilters.Add(this); // ignored if already registered
            m_Grab.selectEntered.AddListener(OnSelectEntered);
            m_Grab.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            if (m_Grab == null)
                return;
            m_Grab.selectFilters.Remove(this);
            m_Grab.selectEntered.RemoveListener(OnSelectEntered);
            m_Grab.selectExited.RemoveListener(OnSelectExited);
            if (m_ThrowSuppressed)
            {
                m_Grab.throwOnDetach = m_ThrowOnDetachBeforeSuppress;
                m_ThrowSuppressed = false;
            }
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            // Sockets follow their own rules (they only take an unheld weapon).
            if (interactor is XRSocketInteractor)
                return true;

            // Keep existing selections valid.
            if (m_Grab.interactorsSelecting.Contains(interactor))
                return true;

            var hands = HandCount();
            if (hands == 0)
                return true; // primary hand: grab anywhere, weapon snaps to the primary grip

            if (hands >= m_MaxHands)
                return false;

            // Support hand: must be inside the secondary grip zone.
            if (m_SecondaryGripZone == null)
                return true;

            var handPos = interactor.GetAttachTransform(interactable).position;
            var local = m_SecondaryGripZone.InverseTransformPoint(handPos);
            return Mathf.Abs(local.x) <= m_SecondaryZoneHalfExtents.x
                && Mathf.Abs(local.y) <= m_SecondaryZoneHalfExtents.y
                && Mathf.Abs(local.z) <= m_SecondaryZoneHalfExtents.z;
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor)
                return;

            // A hand took the weapon: release it from any body slot still holding it.
            var manager = m_Grab.interactionManager;
            if (manager == null)
                return;

            for (var i = m_Grab.interactorsSelecting.Count - 1; i >= 0; --i)
            {
                if (m_Grab.interactorsSelecting[i] is XRSocketInteractor socket)
                    manager.SelectExit(socket, (IXRSelectInteractable)m_Grab);
            }
        }

        // When the last hand lets go while a body slot is hovering the weapon, don't throw it:
        // the release velocity (averaged over recent hand motion) could fling it out of the slot
        // trigger before the slot gets a frame to catch it. XRGrabInteractable applies the throw
        // in its Late update phase (after selectExited), so suppress it here and restore at end of frame.
        void OnSelectExited(SelectExitEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor || m_ThrowSuppressed || HandCount() != 0)
                return;
            var slot = GetHoveringSlot();
            if (slot == null)
                return;
            m_ThrowOnDetachBeforeSuppress = m_Grab.throwOnDetach;
            m_Grab.throwOnDetach = false;
            m_ThrowSuppressed = true;
            StartCoroutine(StoreInSlot(slot));
        }

        // Explicit hand-off to the body slot: the socket's own automatic catch can miss the frame
        // in which the hand releases, so select the weapon into the slot directly on the next frame.
        System.Collections.IEnumerator StoreInSlot(XRSocketInteractor slot)
        {
            yield return new WaitForEndOfFrame(); // the throw (if any) is applied during this frame's Late phase
            m_Grab.throwOnDetach = m_ThrowOnDetachBeforeSuppress;
            m_ThrowSuppressed = false;

            yield return null;
            var manager = m_Grab.interactionManager;
            if (manager == null || slot == null || m_Grab.isSelected || slot.hasSelection || !slot.socketActive)
                yield break;
            if (manager.IsSelectPossible(slot, m_Grab))
                manager.SelectEnter((IXRSelectInteractor)slot, (IXRSelectInteractable)m_Grab);
        }

        XRSocketInteractor GetHoveringSlot()
        {
            foreach (var hovering in m_Grab.interactorsHovering)
            {
                if (hovering is XRSocketInteractor socket && socket.socketActive && !socket.hasSelection)
                    return socket;
            }
            return null;
        }

        int HandCount()
        {
            if (m_Grab == null)
                return 0;
            var n = 0;
            foreach (var i in m_Grab.interactorsSelecting)
            {
                if (!(i is XRSocketInteractor))
                    n++;
            }
            return n;
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (m_SecondaryGripZone == null)
                return;
            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.6f);
            Gizmos.matrix = m_SecondaryGripZone.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, m_SecondaryZoneHalfExtents * 2f);
        }
#endif
    }
}
