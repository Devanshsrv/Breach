using System;
using System.Collections;
using System.Collections.Generic;
using Breach.Combat;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Weapons
{
    /// <summary>
    /// Body-mounted magazine pouch (an <see cref="XRSocketInteractor"/>) with a small, limited supply.
    /// One spare magazine is physically shown in the pouch; when the player pulls it out, the next
    /// spare is stocked until the supply runs out. The pouch only holds magazines it stocked itself,
    /// plus unused (full) magazines the player lets go of right next to it, which go back in.
    /// </summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    [DisallowMultipleComponent]
    public class MagazinePouch : MonoBehaviour, IXRSelectFilter
    {
        [SerializeField] Magazine m_MagazinePrefab;
        [Tooltip("Total spare magazines carried (including the one shown in the pouch).")]
        [SerializeField] int m_SpareMagazines = 3;
        [SerializeField] float m_RestockDelay = 0.35f;
        [Tooltip("An unused (full) magazine let go within this distance (m) of the pouch goes back into it.")]
        [SerializeField] float m_ReturnDistance = 0.3f;

        XRSocketInteractor m_Socket;
        Magazine m_Stocked;
        int m_NotYetStocked;
        bool m_AllowSelect;
        bool m_Restocking;
        readonly List<Magazine> m_HeldLastFrame = new List<Magazine>();

        public bool canProcess => isActiveAndEnabled;
        public event Action changed;

        /// <summary>Spare magazines left (including the one currently in the pouch).</summary>
        public int sparesRemaining => m_NotYetStocked + (m_Stocked != null ? 1 : 0);

        /// <summary>Rounds held in reserve in the pouch.</summary>
        public int reserveRounds
        {
            get
            {
                var cap = m_MagazinePrefab != null ? m_MagazinePrefab.capacity : 0;
                return m_NotYetStocked * cap + (m_Stocked != null ? m_Stocked.rounds : 0);
            }
        }

        void Awake()
        {
            m_Socket = GetComponent<XRSocketInteractor>();
            m_Socket.selectFilters.Add(this);
            m_Socket.selectExited.AddListener(OnSelectExited);
            m_NotYetStocked = Mathf.Max(0, m_SpareMagazines);
        }

        void Start() => StartCoroutine(Restock(0f));

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
            => m_AllowSelect || m_Socket.IsSelecting(interactable);

        IEnumerator Restock(float delay)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);
            if (m_Stocked != null || m_Restocking || m_NotYetStocked <= 0 || m_MagazinePrefab == null)
                yield break;
            m_Restocking = true;
            var attach = m_Socket.attachTransform != null ? m_Socket.attachTransform : transform;
            var mag = Instantiate(m_MagazinePrefab, attach.position, attach.rotation);
            m_NotYetStocked--;
            yield return null; // let it register with the interaction manager
            m_Restocking = false;
            var manager = m_Socket.interactionManager;
            if (manager == null)
                yield break;
            m_AllowSelect = true;
            manager.SelectEnter((IXRSelectInteractor)m_Socket, (IXRSelectInteractable)mag.grab);
            m_AllowSelect = false;
            m_Stocked = mag;
            changed?.Invoke();
        }

        /// <summary>Adds spare magazines to the supply (e.g. from a reward crate).</summary>
        public void AddSpares(int count)
        {
            if (count <= 0)
                return;
            m_NotYetStocked += count;
            changed?.Invoke();
            if (m_Stocked == null && isActiveAndEnabled)
                StartCoroutine(Restock(0f));
        }

        // Watch for magazines being let go. A full (unused) magazine released next to the pouch goes
        // back in instead of dropping: into the empty slot if there is one, otherwise back into the
        // supply count (the pouch only ever shows one magazine).
        void Update()
        {
            for (var i = m_HeldLastFrame.Count - 1; i >= 0; --i)
            {
                var mag = m_HeldLastFrame[i];
                if (mag == null)
                {
                    m_HeldLastFrame.RemoveAt(i);
                    continue;
                }
                if (mag.heldByHand != null)
                    continue;
                m_HeldLastFrame.RemoveAt(i);
                if (mag.grab.isSelected || mag.rounds < mag.capacity)
                    continue; // went into a socket (e.g. the rifle), or has been used
                var attach = m_Socket.attachTransform != null ? m_Socket.attachTransform : transform;
                if ((mag.transform.position - attach.position).sqrMagnitude <= m_ReturnDistance * m_ReturnDistance)
                    ReturnToPouch(mag);
            }

            var list = Magazine.active;
            for (var i = 0; i < list.Count; ++i)
            {
                var mag = list[i];
                if (mag.heldByHand != null && !m_HeldLastFrame.Contains(mag))
                    m_HeldLastFrame.Add(mag);
            }
        }

        void ReturnToPouch(Magazine mag)
        {
            var manager = m_Socket.interactionManager;
            if (m_Stocked == null && !m_Restocking && !m_Socket.hasSelection && manager != null)
            {
                m_AllowSelect = true;
                manager.SelectEnter((IXRSelectInteractor)m_Socket, (IXRSelectInteractable)mag.grab);
                m_AllowSelect = false;
                if (m_Socket.IsSelecting(mag.grab))
                {
                    m_Stocked = mag;
                    AudioSource.PlayClipAtPoint(BreachSfx.magIn, transform.position, 0.6f);
                    changed?.Invoke();
                    return;
                }
            }
            // The slot already shows a magazine: this one goes back into the supply count.
            m_NotYetStocked++;
            Destroy(mag.gameObject);
            AudioSource.PlayClipAtPoint(BreachSfx.magIn, transform.position, 0.6f);
            changed?.Invoke();
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (m_Stocked == null || args.interactableObject.transform != m_Stocked.transform)
                return;
            m_Stocked = null;
            changed?.Invoke();
            if (isActiveAndEnabled)
                StartCoroutine(Restock(m_RestockDelay));
        }
    }
}
