using Breach.Combat;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Mission
{
    /// <summary>
    /// A puzzle socket (on an <see cref="XRSocketInteractor"/>) that accepts exactly one specific item.
    /// - Only the accepted item can be socketed; it snaps in when released close to the socket
    ///   (within Snap Distance of the attach point), never from further away.
    /// - Once inserted the item is locked: hands can no longer grab it, so the puzzle can't be undone.
    /// - Fires <see cref="onInserted"/> once.
    /// The same component acts as a select filter on both the socket and the item.
    /// </summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    [DisallowMultipleComponent]
    public class ItemSocket : MonoBehaviour, IXRSelectFilter
    {
        [SerializeField] XRGrabInteractable m_AcceptedItem;
        [Tooltip("The item snaps in when released within this distance (m) of the socket attach point.")]
        [SerializeField] float m_SnapDistance = 0.25f;
        [SerializeField] bool m_LockWhenInserted = true;
        [Tooltip("Optional glow marking the socket; hidden once the item is inserted.")]
        [SerializeField] GameObject m_ZoneIndicator;
        [SerializeField] AudioSource m_Audio;
        public UnityEvent onInserted = new UnityEvent();

        XRSocketInteractor m_Socket;
        Rigidbody m_Body;
        bool m_AllowSelect;
        int m_PendingSeatFrames = -1;

        public bool isInserted { get; private set; }
        public bool canProcess => isActiveAndEnabled;
        public XRGrabInteractable acceptedItem => m_AcceptedItem;

        void Awake()
        {
            m_Socket = GetComponent<XRSocketInteractor>();
            m_Socket.selectFilters.Add(this);
            m_Socket.selectEntered.AddListener(OnSocketSelectEntered);
            if (m_AcceptedItem != null)
            {
                m_AcceptedItem.selectFilters.Add(this);
                m_AcceptedItem.selectExited.AddListener(OnItemReleased);
                m_Body = m_AcceptedItem.GetComponent<Rigidbody>();
            }
        }

        // A hand let go of the item: if it was inside the snap radius, seat it once the grab's deferred
        // detach (which restores physics and applies throw velocity in LateUpdate) has finished. Without
        // the wait the detach can undo the socket's grab and the item drops through the snap radius.
        void OnItemReleased(SelectExitEventArgs args)
        {
            if (isInserted || args.interactorObject is XRSocketInteractor)
                return;
            if (WithinSnap())
                m_PendingSeatFrames = 2;
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            if (ReferenceEquals(interactor, m_Socket))
            {
                // The socket only ever takes the accepted item, and only when it is close.
                if (m_Socket.IsSelecting(interactable))
                    return true;
                if (isInserted || m_AcceptedItem == null || !ReferenceEquals(interactable, m_AcceptedItem))
                    return false;
                return m_AllowSelect || WithinSnap();
            }
            // Filter on the item: once locked into the socket, nothing else may take it.
            return !(isInserted && m_LockWhenInserted);
        }

        void Update()
        {
            if (isInserted || m_AcceptedItem == null || m_AcceptedItem.isSelected)
            {
                if (m_AcceptedItem != null && m_AcceptedItem.isSelected) m_PendingSeatFrames = -1;
                return;
            }
            if (m_PendingSeatFrames > 0)
            {
                m_PendingSeatFrames--;
                return;
            }
            if (m_PendingSeatFrames == 0)
            {
                // Released inside the radius: hold it still at the socket, then seat it.
                m_PendingSeatFrames = -1;
                var attach = m_Socket.attachTransform != null ? m_Socket.attachTransform : transform;
                if (m_Body != null)
                {
                    if (!m_Body.isKinematic)
                    {
                        m_Body.velocity = Vector3.zero;
                        m_Body.angularVelocity = Vector3.zero;
                    }
                    m_Body.position = attach.position;
                }
                m_AcceptedItem.transform.position = attach.position;
                Seat();
                return;
            }
            // The socket's own hover catch can miss the release frame (release velocity can carry the
            // item out of the trigger), so seat it explicitly when it is free and close.
            if (WithinSnap())
                Seat();
        }

        bool WithinSnap()
        {
            var attach = m_Socket.attachTransform != null ? m_Socket.attachTransform : transform;
            return (m_AcceptedItem.transform.position - attach.position).sqrMagnitude <= m_SnapDistance * m_SnapDistance;
        }

        void Seat()
        {
            var manager = m_Socket.interactionManager;
            if (manager == null)
                return;
            m_AllowSelect = true;
            if (manager.IsSelectPossible(m_Socket, m_AcceptedItem))
                manager.SelectEnter((IXRSelectInteractor)m_Socket, (IXRSelectInteractable)m_AcceptedItem);
            m_AllowSelect = false;
        }

        void OnSocketSelectEntered(SelectEnterEventArgs args)
        {
            if (isInserted || !ReferenceEquals(args.interactableObject, m_AcceptedItem))
                return;
            isInserted = true;
            if (m_ZoneIndicator != null)
                m_ZoneIndicator.SetActive(false);
            if (m_Audio != null)
                m_Audio.PlayOneShot(BreachSfx.magIn, 1f);
            onInserted.Invoke();
        }
    }
}
