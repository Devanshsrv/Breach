using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Mission
{
    /// <summary>
    /// A grabbable mission object (power cell, containment core).
    /// - Fires <see cref="onFirstGrabbed"/> the first time a hand picks it up.
    /// - Returns to its starting pose if it falls out of the level, so progression can't be lost.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public class MissionItem : MonoBehaviour
    {
        [SerializeField] float m_RespawnBelowY = -3f;
        public UnityEvent onFirstGrabbed = new UnityEvent();

        XRGrabInteractable m_Grab;
        Rigidbody m_Body;
        Vector3 m_StartPos;
        Quaternion m_StartRot;
        float m_NextCheck;

        public bool wasGrabbed { get; private set; }

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Body = GetComponent<Rigidbody>();
            m_StartPos = transform.position;
            m_StartRot = transform.rotation;
            m_Grab.selectEntered.AddListener(OnSelectEntered);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (wasGrabbed || args.interactorObject is XRSocketInteractor)
                return;
            wasGrabbed = true;
            onFirstGrabbed.Invoke();
        }

        void Update()
        {
            if (Time.time < m_NextCheck)
                return;
            m_NextCheck = Time.time + 0.5f;
            if (m_Grab.isSelected || transform.position.y > m_RespawnBelowY)
                return;
            if (m_Body != null && !m_Body.isKinematic)
            {
                m_Body.velocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
            }
            transform.SetPositionAndRotation(m_StartPos, m_StartRot);
        }
    }
}
