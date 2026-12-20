using System;
using System.Collections;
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
    /// The rifle's magazine well (an <see cref="XRSocketInteractor"/>).
    /// - Removal: grabbing the seated magazine with a hand pulls it out (normal XRI select transfer).
    /// - Insertion: a magazine HELD by a hand snaps in only when it is pushed to within a few
    ///   centimetres of the seated position and roughly aligned. The socket never grabs loose
    ///   magazines on its own (select filter), so nothing snaps in from a distance or off the floor.
    /// </summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    [DisallowMultipleComponent]
    public class MagazineWell : MonoBehaviour, IXRSelectFilter
    {
        [Tooltip("Magazine spawned into the well when the rifle starts.")]
        [SerializeField] Magazine m_StartingMagazinePrefab;

        [Tooltip("Max distance (m) between the held magazine and its seated position for it to snap in.")]
        [SerializeField] float m_InsertDistance = 0.07f;

        [Tooltip("Max angle (deg) between the magazine's up axis and the well's up axis.")]
        [SerializeField] float m_InsertMaxAngle = 40f;

        [Tooltip("A magazine just pulled out must move this far (m) from the well before it can be re-inserted.")]
        [SerializeField] float m_ClearDistance = 0.15f;

        [SerializeField] AudioSource m_Audio;

        XRSocketInteractor m_Socket;
        bool m_AllowSelect;
        Magazine m_LastRemoved;
        bool m_LastRemovedCleared = true;
        Collider[] m_RifleColliders;

        public Magazine current { get; private set; }
        public event Action<Magazine> magazineChanged;
        public bool canProcess => isActiveAndEnabled;

        void Awake()
        {
            m_Socket = GetComponent<XRSocketInteractor>();
            m_Socket.selectFilters.Add(this);
            m_Socket.selectEntered.AddListener(OnSelectEntered);
            m_Socket.selectExited.AddListener(OnSelectExited);
        }

        IEnumerator Start()
        {
            if (m_StartingMagazinePrefab == null)
                yield break;
            var attach = m_Socket.attachTransform != null ? m_Socket.attachTransform : transform;
            var mag = Instantiate(m_StartingMagazinePrefab, attach.position, attach.rotation);
            IgnoreRifleCollisions(mag);
            yield return null; // let the magazine register with the interaction manager
            Seat(mag, silent: true);
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
            => m_AllowSelect || m_Socket.IsSelecting(interactable);

        void Update()
        {
            if (current != null)
                return;
            var attach = m_Socket.attachTransform != null ? m_Socket.attachTransform : transform;
            var maxSqr = m_InsertDistance * m_InsertDistance;
            var clearSqr = m_ClearDistance * m_ClearDistance;
            var list = Magazine.active;
            for (var i = 0; i < list.Count; ++i)
            {
                var mag = list[i];
                if (mag.heldByHand == null)
                    continue;
                var t = mag.transform;
                var sqr = (t.position - attach.position).sqrMagnitude;
                // The magazine the player just pulled out starts right at the seat: it must travel
                // clear of the well first, otherwise it would be re-inserted on the very next frame.
                if (mag == m_LastRemoved && !m_LastRemovedCleared)
                {
                    if (sqr > clearSqr)
                        m_LastRemovedCleared = true;
                    continue;
                }
                if (sqr > maxSqr)
                    continue;
                if (Vector3.Angle(t.up, attach.up) > m_InsertMaxAngle || Vector3.Angle(t.forward, attach.forward) > 75f)
                    continue;
                Seat(mag, silent: false);
                return;
            }
        }

        void Seat(Magazine mag, bool silent)
        {
            var manager = m_Socket.interactionManager;
            if (manager == null || mag == null || current != null)
                return;
            var hand = mag.heldByHand;
            if (hand != null)
                manager.SelectExit(hand, (IXRSelectInteractable)mag.grab);
            m_AllowSelect = true;
            manager.SelectEnter((IXRSelectInteractor)m_Socket, (IXRSelectInteractable)mag.grab);
            m_AllowSelect = false;
            if (!silent)
            {
                Play(BreachSfx.magIn);
                Pulse(hand, 0.5f, 0.06f);
            }
        }

        // A seated magazine overlaps the rifle's receiver colliders. If they collide, the (kinematic)
        // magazine keeps shoving the rifle, which slides off whatever it rests on. Magazines never need
        // to collide with the rifle, so ignore those pairs permanently.
        void IgnoreRifleCollisions(Magazine mag)
        {
            if (mag == null)
                return;
            if (m_RifleColliders == null)
            {
                var body = GetComponentInParent<Rigidbody>();
                m_RifleColliders = body != null ? body.GetComponentsInChildren<Collider>(true) : new Collider[0];
            }
            var magColliders = mag.GetComponentsInChildren<Collider>(true);
            foreach (var a in magColliders)
                foreach (var b in m_RifleColliders)
                    if (a != null && b != null && !b.isTrigger)
                        Physics.IgnoreCollision(a, b, true);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            IgnoreRifleCollisions(args.interactableObject.transform.GetComponent<Magazine>());
            current = args.interactableObject.transform.GetComponent<Magazine>();
            magazineChanged?.Invoke(current);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            var mag = args.interactableObject.transform.GetComponent<Magazine>();
            if (mag != current)
                return;
            current = null;
            m_LastRemoved = mag;
            m_LastRemovedCleared = false;
            magazineChanged?.Invoke(null);
            if (!args.isCanceled)
                Play(BreachSfx.magOut);
        }

        void Play(AudioClip clip)
        {
            if (m_Audio != null && clip != null)
                m_Audio.PlayOneShot(clip, 0.8f);
        }

        static void Pulse(IXRSelectInteractor hand, float amplitude, float duration)
        {
            if (hand is Component c)
            {
                var haptics = c.GetComponentInParent<HapticImpulsePlayer>();
                if (haptics != null)
                    haptics.SendHapticImpulse(amplitude, duration);
            }
        }
    }
}
